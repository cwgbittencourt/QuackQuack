using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using QuackQuack.Core.Run;
using QuackQuack.Gameplay.Player;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.SceneManagement;

namespace QuackQuack.Systems.Run
{
    /// <summary>
    /// Main-thread capture barrier. It does not serialize, restore, run catch-up
    /// simulation or supply producer snapshots; the caller owns that composition.
    /// </summary>
    public sealed class SimulationCaptureCoordinator : IDisposable
    {
        private readonly RunState run;
        private readonly PlayerController player;
        private readonly Func<SessionClock> directorClock;
        private readonly Scene scene;
        private readonly int thread;
        private readonly Dictionary<Rigidbody2D, Motion> motions=new Dictionary<Rigidbody2D, Motion>();
        private int mutations;
        private bool disposed,physicsHeld,ownsPause;
        private double frameTime,requestTime,completedPhysicsTime;
        private Func<SaveEnvelope> exporter;
        private SessionClock[] clocks=Array.Empty<SessionClock>();
        public bool IsPending { get; private set; }
        public bool IsFrozen { get; private set; }
        public bool BlocksNewSteps => disposed || IsPending || IsFrozen;
        public SaveEnvelope LastSnapshot { get; private set; }
        public Exception LastFailure { get; private set; }
        public RunPhase SourcePhase { get; private set; }
        public double PhysicsAccumulator { get; private set; }

        // A detached observation of the two currently integrated clock producers.
        public SessionClock[] CapturedClocks
        {
            get
            {
                var copy=new SessionClock[clocks.Length];
                for(int i=0;i<copy.Length;i++){var c=clocks[i];copy[i]=new SessionClock{ProducerId=c.ProducerId,Tick=c.Tick,Accumulator=c.Accumulator,NextEventTime=c.NextEventTime,EventOrdinal=c.EventOrdinal};}
                return copy;
            }
        }

        public SimulationCaptureCoordinator(RunState run,PlayerController player,Func<SessionClock> directorClock)
        {
            this.run=run??throw new ArgumentNullException(nameof(run));
            this.player=player!=null?player:throw new ArgumentNullException(nameof(player));
            this.directorClock=directorClock??throw new ArgumentNullException(nameof(directorClock));
            thread=Thread.CurrentThread.ManagedThreadId;scene=player.gameObject.scene;
            frameTime=Time.timeAsDouble; completedPhysicsTime=Time.fixedTimeAsDouble;
            player.BindCaptureCoordinator(this);
            try{Loop.Add(this);}catch{player.UnbindCaptureCoordinator(this);throw;}
        }

        internal RunState CaptureRun => run;
        internal bool ExportBodySimulated(Rigidbody2D body)=>motions.TryGetValue(body,out var motion)?motion.Simulated:body.simulated;
        internal bool ExportBodyAwake(Rigidbody2D body)=>motions.TryGetValue(body,out var motion)?motion.Awake:body.IsAwake();

        public bool TryRequestCapture(Func<SaveEnvelope> export)
        {
            CheckThread();
            if(export==null)throw new ArgumentNullException(nameof(export));
            if(BlocksNewSteps)return false;
            if(Physics2D.simulationMode!=SimulationMode2D.FixedUpdate)
                throw new InvalidOperationException("Capture requires the configured FixedUpdate 2D simulation mode.");
            // Freeze the scheduling observation at the request, not at a later
            // rendered frame spent waiting for an already accepted transaction.
            requestTime=Time.inFixedTimeStep?frameTime:Time.timeAsDouble;
            SourcePhase=run.Phase; exporter=export;LastFailure=null;IsPending=true;
            return true;
        }

        public IDisposable EnterMutation(string producerId)
        {
            CheckThread();
            if(string.IsNullOrWhiteSpace(producerId)||Encoding.UTF8.GetByteCount(producerId)>128)
                throw new ArgumentException("A bounded producer ID is required.",nameof(producerId));
            Enter(); return new Mutation(this);
        }

        // Production steps use a struct: no per-Update/FixedUpdate boxing/token allocation.
        internal StepScope BeginStep() { CheckThread();Enter();return new StepScope(this); }
        private void Enter()
        {
            if(disposed||IsFrozen||(IsPending&&mutations==0))throw new InvalidOperationException("New mutation during capture.");
            mutations=checked(mutations+1);
        }
        private void Exit()
        {
            CheckThread();if(disposed)return;
            if(mutations<=0)throw new InvalidOperationException("Unbalanced capture mutation.");
            mutations--; // Never export from a scope's Dispose/callback stack.
        }
        internal struct StepScope : IDisposable
        {
            private SimulationCaptureCoordinator owner;
            internal StepScope(SimulationCaptureCoordinator owner){this.owner=owner;}
            public void Dispose(){var value=owner;value?.CheckThread();owner=null;value?.Exit();}
        }
        private sealed class Mutation : IDisposable
        {
            private SimulationCaptureCoordinator owner;
            public Mutation(SimulationCaptureCoordinator owner){this.owner=owner;}
            public void Dispose(){var value=owner;value?.CheckThread();owner=null;value?.Exit();}
        }

        private void BeforeFrame() { if(!disposed)frameTime=Time.timeAsDouble; }
        private void BeforePhysics()
        {
            // A request from a preceding Update must not let another native step
            // move the bodies while a slow producer still owns its transaction.
            if(IsPending){if(!physicsHeld)HoldPhysics();else ScanBodies();}
        }
        private void AfterPhysics()
        {
            if(!physicsHeld)completedPhysicsTime=Time.fixedTimeAsDouble;
            if(IsPending){if(!physicsHeld)HoldPhysics();Pump();}
        }
        private void AfterFrame()
        {
            if(IsPending){if(!physicsHeld)HoldPhysics();Pump();}
        }
        private void HoldPhysics()
        {
            physicsHeld=true;
            PhysicsAccumulator=Math.Max(0,requestTime-completedPhysicsTime);
            ScanBodies();
        }
        private void ScanBodies()
        {
            if(!scene.IsValid()||!scene.isLoaded)return;
            foreach(var root in scene.GetRootGameObjects())
                foreach(var body in root.GetComponentsInChildren<Rigidbody2D>(true))
                {
                    if(!motions.ContainsKey(body))motions.Add(body,new Motion(body));
                    body.simulated=false;
                }
        }
        private void Pump()
        {
            if(disposed||!IsPending||mutations!=0)return;
            // Include bodies created by the tail of the transaction after an
            // earlier physics hold. Refresh motion before phase notifications.
            ScanBodies();
            foreach(var entry in motions)if(entry.Key!=null)entry.Value.Observe(entry.Key);
            IsFrozen=true;SourcePhase=run.Phase; ownsPause=run.IsSimulating;
            if(ownsPause)run.TryTransition(RunPhase.Paused);
            var export=exporter;
            try
            {
                clocks=new[]{directorClock(),player.ExportSimulationClock()};
                var snapshot=export();
                if(snapshot==null)throw new ArgumentException("Capture exporter returned no snapshot.");
                if(!disposed)LastSnapshot=snapshot;
            }
            catch(Exception error){if(!disposed)LastFailure=error;}
            finally{exporter=null;IsPending=false;}
        }

        public bool TryReleaseCapture()
        {
            CheckThread();
            if(disposed||IsPending||!IsFrozen)return false;
            player.DiscardCaptureInput(); RestorePhysics();IsFrozen=false;
            if(ownsPause && run.Phase==RunPhase.Paused)run.TryResume();
            ownsPause=false;player.DiscardCaptureInput();
            completedPhysicsTime=Time.fixedTimeAsDouble;frameTime=Time.timeAsDouble;
            return true;
        }
        private void RestorePhysics()
        {
            foreach(var pair in motions)if(pair.Key!=null)pair.Value.Restore(pair.Key);
            motions.Clear();physicsHeld=false;
        }
        public void Dispose()
        {
            CheckThread();if(disposed)return;
            disposed=true;exporter=null;IsPending=false;IsFrozen=false;
            RestorePhysics();Loop.Remove(this);player.UnbindCaptureCoordinator(this);
            clocks=Array.Empty<SessionClock>();LastSnapshot=null;LastFailure=null;
        }
        private void CheckThread()
        {if(Thread.CurrentThread.ManagedThreadId!=thread)throw new InvalidOperationException("Capture belongs to the simulation thread.");}
        private sealed class Motion
        {
            public bool Simulated=>simulated;
            public bool Awake=>awake;
            private readonly bool simulated,awake;
            private Vector2 velocity;
            private float angular;
            public Motion(Rigidbody2D body){simulated=body.simulated;awake=body.IsAwake();Observe(body);}
            public void Observe(Rigidbody2D body){velocity=body.linearVelocity;angular=body.angularVelocity;}
            public void Restore(Rigidbody2D body){body.simulated=simulated;body.linearVelocity=velocity;body.angularVelocity=angular;if(simulated&&!awake)body.Sleep();}
        }

        // Install relative to native 2D physics, preserving all unrelated systems.
        // Hook lifetime follows initialized directors; no global solver/timeScale change.
        private static class Loop
        {
            private sealed class FrameStart { }
            private sealed class PhysicsStart { }
            private sealed class PhysicsEnd { }
            private sealed class FrameEnd { }
            private static readonly List<SimulationCaptureCoordinator> owners=new List<SimulationCaptureCoordinator>();
            public static void Add(SimulationCaptureCoordinator owner)
            {
                if(owners.Count==0)
                {
                    var loop=PlayerLoop.GetCurrentPlayerLoop();Clean(ref loop);
                    bool frame=Insert(ref loop,typeof(UnityEngine.PlayerLoop.EarlyUpdate),new PlayerLoopSystem{type=typeof(FrameStart),updateDelegate=OnFrame},true,true);
                    bool start=Insert(ref loop,typeof(UnityEngine.PlayerLoop.FixedUpdate.ScriptRunBehaviourFixedUpdate),new PlayerLoopSystem{type=typeof(PhysicsStart),updateDelegate=OnBeforePhysics},true,false);
                    bool physics=Insert(ref loop,typeof(UnityEngine.PlayerLoop.FixedUpdate.Physics2DFixedUpdate),new PlayerLoopSystem{type=typeof(PhysicsEnd),updateDelegate=OnAfterPhysics},false,false);
                    bool end=Insert(ref loop,typeof(UnityEngine.PlayerLoop.PreLateUpdate.ScriptRunBehaviourLateUpdate),new PlayerLoopSystem{type=typeof(FrameEnd),updateDelegate=OnAfterFrame},false,false);
                    if(!frame||!start||!physics||!end)throw new InvalidOperationException("Required native capture boundaries are missing.");
                    PlayerLoop.SetPlayerLoop(loop);
                }
                owners.Add(owner);
            }
            public static void Remove(SimulationCaptureCoordinator owner)
            { owners.Remove(owner);if(owners.Count==0){var loop=PlayerLoop.GetCurrentPlayerLoop();Clean(ref loop);PlayerLoop.SetPlayerLoop(loop);} }
            private static void OnFrame(){for(int i=owners.Count-1;i>=0;i--)if(i<owners.Count)owners[i].BeforeFrame();}
            private static void OnBeforePhysics(){for(int i=owners.Count-1;i>=0;i--)if(i<owners.Count)owners[i].BeforePhysics();}
            private static void OnAfterPhysics(){for(int i=owners.Count-1;i>=0;i--)if(i<owners.Count)owners[i].AfterPhysics();}
            private static void OnAfterFrame(){for(int i=owners.Count-1;i>=0;i--)if(i<owners.Count)owners[i].AfterFrame();}
            private static bool Marker(Type type)=>type==typeof(FrameStart)||type==typeof(PhysicsStart)||type==typeof(PhysicsEnd)||type==typeof(FrameEnd);
            private static void Clean(ref PlayerLoopSystem root)
            {
                if(root.subSystemList==null)return;
                var result=new List<PlayerLoopSystem>();
                foreach(var child in root.subSystemList){if(Marker(child.type))continue;var node=child;Clean(ref node);result.Add(node);}
                root.subSystemList=result.ToArray();
            }
            private static bool Insert(ref PlayerLoopSystem root,Type target,PlayerLoopSystem marker,bool before,bool child)
            {
                if(child && root.type==target){var list=new List<PlayerLoopSystem>(root.subSystemList??Array.Empty<PlayerLoopSystem>());list.Insert(before?0:list.Count,marker);root.subSystemList=list.ToArray();return true;}
                if(root.subSystemList==null)return false;
                for(int i=0;i<root.subSystemList.Length;i++)
                {
                    if(!child && root.subSystemList[i].type==target){var list=new List<PlayerLoopSystem>(root.subSystemList);list.Insert(before?i:i+1,marker);root.subSystemList=list.ToArray();return true;}
                    var node=root.subSystemList[i];if(Insert(ref node,target,marker,before,child)){root.subSystemList[i]=node;return true;}
                }
                return false;
            }
        }
    }
}
