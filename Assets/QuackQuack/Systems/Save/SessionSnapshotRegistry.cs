using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Pooling;
using QuackQuack.Systems.Run;

namespace QuackQuack.Systems.Save
{
    public enum SessionRestoreStage { Terrain, PoolsAndIds, Actors, Relationships, EffectsAndRewards, TimelineAndUI }
    public enum SessionRestorePhase { Validated, Restoring, ValidatingRestored, PausedReady, Failed, Disposed }

    /// <summary>Callbacks are synchronous, read-only during export/preflight, and must not publish events.
    /// Restore stages resources privately; Rollback must undo even a partially failed Restore.
    /// Producer adapters supply concrete state; whole-world activation belongs to the session composition.</summary>
    public interface ISessionSnapshotParticipant
    {
        string ParticipantId { get; }
        SessionRestoreStage RestoreStage { get; }
        void Export(RunSessionSnapshot target);
        void Validate(RunSessionSnapshot source);
        void Restore(SessionRestoreContext context);
        void ValidateRestored(SessionRestoreContext context);
        void Rollback(SessionRestoreContext context);
    }

    /// <summary>Owns the detached snapshot supplied by the caller. Never pass a live/shared mutable DTO.</summary>
    public sealed class SessionRestoreContext : IDisposable
    {
        private readonly Dictionary<long,int> runtimeIds=new Dictionary<long,int>();
        private readonly HashSet<int> boundRuntimeIds=new HashSet<int>();
        private readonly List<Action> relationships=new List<Action>();
        private readonly List<IDisposable> resources=new List<IDisposable>();
        private bool linking;
        public void BindRuntimeEntity(long entityId,int runtimeId)
        {
            if(Phase!=SessionRestorePhase.Restoring||runtimeId==0||!Array.Exists(Snapshot.Payload.Entities,e=>e.EntityId==entityId)||runtimeIds.ContainsKey(entityId)||boundRuntimeIds.Contains(runtimeId))
                throw new ArgumentException("Invalid/aliased runtime entity binding.");
            runtimeIds.Add(entityId,runtimeId);boundRuntimeIds.Add(runtimeId);
        }
        public int ResolveRuntimeEntity(long entityId)
        {
            if(Phase==SessionRestorePhase.Failed||Phase==SessionRestorePhase.Disposed||!runtimeIds.TryGetValue(entityId,out int value))
                throw new ArgumentException("Unresolved durable entity: "+entityId);
            return value;
        }
        public void DeferRelationships(Action bind)
        {if(Phase!=SessionRestorePhase.Restoring||linking||bind==null)throw new InvalidOperationException("Relationships must be scheduled during restore.");relationships.Add(bind);}
        public void Own(IDisposable resource)
        {if(Phase!=SessionRestorePhase.Restoring||resource==null||resources.Contains(resource))throw new InvalidOperationException("Invalid staged owner.");resources.Add(resource);}
        internal void ResolveRelationships()
        {linking=true;try{foreach(var bind in relationships)bind();}finally{relationships.Clear();linking=false;}}
        public SaveEnvelope Snapshot { get; }
        public RunState Run { get; }
        public SimulationRandomStreams RandomStreams { get; }
        public SimulationIdentity Identities { get; }
        public GameplayEventBus Events { get; }
        public PoolService Pools { get; } = new PoolService();
        public SessionRestorePhase Phase { get; internal set; } = SessionRestorePhase.Validated;
        public bool IsReady => Phase==SessionRestorePhase.PausedReady;
        internal SessionRestoreContext(SaveEnvelope snapshot, GameplayEventBus events)
        {
            Snapshot=snapshot;Events=events;var source=snapshot.Payload;
            Run=RunState.CreateRestorePaused(source);
            RandomStreams=SimulationRandomStreams.FromStates(source.RandomStreams);
            int count=source.Entities.Length;var ids=new long[count];var owners=new long[count];var targets=new long[count];
            for(int i=0;i<count;i++){ids[i]=source.Entities[i].EntityId;owners[i]=source.Entities[i].OwnerEntityId;targets[i]=source.Entities[i].TargetEntityId;}
            Identities=new SimulationIdentity(new Guid(snapshot.SessionId),source.NextEntityId,source.NextAttackOrdinal,source.NextEventOrdinal,ids,owners,targets);
        }
        public void Dispose()
        {
            var failures=new List<Exception>();
            for(int i=resources.Count-1;i>=0;i--)try{resources[i].Dispose();}catch(Exception e){failures.Add(e);}
            resources.Clear();relationships.Clear();runtimeIds.Clear();boundRuntimeIds.Clear();
            try{Pools.Dispose();}finally{if(Phase!=SessionRestorePhase.Failed)Phase=SessionRestorePhase.Disposed;}
            if(failures.Count>0)throw new AggregateException("Staged restore cleanup failed.",failures);
        }
    }

    /// <summary>Thread-affine registry with an explicit, exact participant manifest.
    /// No codec, file I/O, catalog migration or automatic discovery/fallback to NewGame.</summary>
    public sealed class SessionSnapshotRegistry
    {
        private sealed class Entry
        {
            public readonly string Id;public readonly SessionRestoreStage Stage;public readonly ISessionSnapshotParticipant Value;
            public Entry(ISessionSnapshotParticipant value){Id=value.ParticipantId;Stage=value.RestoreStage;Value=value;}
        }
        private readonly List<Entry> entries=new List<Entry>();
        private readonly GameplayEventBus events;
        private readonly int thread=Thread.CurrentThread.ManagedThreadId;
        private bool sealedRegistry,executing;
        private SimulationCaptureCoordinator scheduled;
        public Exception LastFailure { get; private set; }
        public bool IsBusy => executing || (scheduled!=null&&scheduled.IsPending);
        public SessionSnapshotRegistry(GameplayEventBus events){this.events=events??throw new ArgumentNullException(nameof(events));}
        private void CheckThread(){if(Thread.CurrentThread.ManagedThreadId!=thread)throw new InvalidOperationException("Snapshot registry requires its simulation thread.");}
        private void RequireReady(){CheckThread();if(!sealedRegistry||IsBusy)throw new InvalidOperationException("Registry must be sealed and idle.");}
        private static void CheckId(string id)
        {if(string.IsNullOrWhiteSpace(id)||Encoding.UTF8.GetByteCount(id)>128)throw new ArgumentException("A bounded participant ID is required.");}
        public void Register(ISessionSnapshotParticipant participant)
        {
            CheckThread();if(sealedRegistry||IsBusy)throw new InvalidOperationException("Participant membership is frozen.");
            if(participant==null)throw new ArgumentNullException(nameof(participant));
            var entry=new Entry(participant);CheckId(entry.Id);
            if(!Enum.IsDefined(typeof(SessionRestoreStage),entry.Stage))throw new ArgumentException("Unknown restore stage.");
            if(entries.Exists(e=>e.Id==entry.Id))throw new ArgumentException("Duplicate participant ID.");
            entries.Add(entry);
        }
        public void Seal(params string[] expectedParticipantIds)
        {
            CheckThread();if(sealedRegistry||IsBusy)throw new InvalidOperationException("Registry already sealed or busy.");
            if(expectedParticipantIds==null)throw new ArgumentNullException(nameof(expectedParticipantIds));
            var manifest=new HashSet<string>(StringComparer.Ordinal);
            foreach(string id in expectedParticipantIds){CheckId(id);if(!manifest.Add(id))throw new ArgumentException("Duplicate manifest ID.");}
            if(manifest.Count!=entries.Count||entries.Exists(e=>!manifest.Contains(e.Id)))throw new ArgumentException("Incomplete participant manifest.");
            entries.Sort((a,b)=>a.Stage!=b.Stage?a.Stage.CompareTo(b.Stage):StringComparer.Ordinal.Compare(a.Id,b.Id));
            sealedRegistry=true;
        }

        public bool TryCapture(SimulationCaptureCoordinator boundary, SimulationRandomStreams random,
            Func<SaveEnvelope> createEnvelope, string contentRevision, int generatorVersion)
        {
            RequireReady();if(boundary==null||random==null||createEnvelope==null)throw new ArgumentNullException();
            bool accepted=boundary.TryRequestCapture(()=>
            {
                CheckThread();executing=true;LastFailure=null;
                try
                {
                    using(events.PreventPublication())using(random.PreventConsumption())using(boundary.CaptureRun.PreventMutation())
                    {
                        var envelope=createEnvelope();if(envelope?.Payload==null)throw new ArgumentException("Missing capture envelope.");
                        foreach(var entry in entries)entry.Value.Export(envelope.Payload);
                        RunSessionSchema.ValidateDomain(envelope,contentRevision,generatorVersion);
                        foreach(var entry in entries)entry.Value.Validate(envelope.Payload);
                        RunSessionSchema.ValidateDomain(envelope,contentRevision,generatorVersion);
                        return envelope;
                    }
                }
                catch(Exception error){LastFailure=error;throw;}
                finally{executing=false;scheduled=null;}
            });
            if(accepted){scheduled=boundary;LastFailure=null;}return accepted;
        }

        /// <param name="serializedBytes">Actual bounded parser length; not a value from the save header.</param>
        /// <param name="structuralDepth">Actual bounded parser depth. Capture uses ValidateDomain instead.</param>
        public SessionRestoreContext Restore(SaveEnvelope ownedSnapshot, string contentRevision, int generatorVersion,
            long serializedBytes, int structuralDepth, GameBootstrap inactiveBootstrap=null)
        {
            RequireReady();executing=true;LastFailure=null;
            SessionRestoreContext context=null;var touched=new List<Entry>();bool configured=false;
            try
            {
                using(events.PreventPublication())
                {
                    RunSessionSchema.Validate(ownedSnapshot,contentRevision,generatorVersion,serializedBytes,structuralDepth);
                    context=new SessionRestoreContext(ownedSnapshot,events);
                    using(context.RandomStreams.PreventConsumption())using(context.Run.PreventMutation())
                    {
                        foreach(var entry in entries)entry.Value.Validate(ownedSnapshot.Payload);
                        if(inactiveBootstrap!=null){inactiveBootstrap.ConfigureRestore(context);configured=true;}
                        context.Phase=SessionRestorePhase.Restoring;
                        foreach(var entry in entries){touched.Add(entry);entry.Value.Restore(context);}
                        context.ResolveRelationships();
                        context.Phase=SessionRestorePhase.ValidatingRestored;
                        foreach(var entry in entries)entry.Value.ValidateRestored(context);
                        RunSessionSchema.ValidateDomain(ownedSnapshot,contentRevision,generatorVersion);
                        if(inactiveBootstrap!=null)inactiveBootstrap.ActivateRestore(context);
                    }
                    context.Run.CompleteRestorePreparation();
                    context.Phase=SessionRestorePhase.PausedReady;
                    return context;
                }
            }
            catch(Exception error)
            {
                LastFailure=error;var failures=new List<Exception>{error};
                if(context!=null)
                {
                    context.Phase=SessionRestorePhase.Failed;
                    using(events.PreventPublication())using(context.RandomStreams.PreventConsumption())using(context.Run.PreventMutation())
                        for(int i=touched.Count-1;i>=0;i--)try{touched[i].Value.Rollback(context);}catch(Exception cleanup){failures.Add(cleanup);}
                    try{if(configured)inactiveBootstrap.AbortRestore(context);}catch(Exception cleanup){failures.Add(cleanup);}
                    try{context.Dispose();}catch(Exception cleanup){failures.Add(cleanup);}
                }
                if(failures.Count>1){LastFailure=new AggregateException("Restore and rollback failed.",failures);throw LastFailure;}
                throw;
            }
            finally{executing=false;}
        }
    }
}
