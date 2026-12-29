#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Gameplay.Player;
using QuackQuack.Gameplay.Upgrades;
using QuackQuack.Systems.Run;
using QuackQuack.Systems.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    // Observe real PlayerLoop ordering; these probes do not implement a barrier.
    [DefaultExecutionOrder(-32000)] public sealed class StableCaptureEarlyProbe : MonoBehaviour
    {
        public Action UpdateAction, FixedAction;
        private void Update() => UpdateAction?.Invoke();
        private void FixedUpdate() => FixedAction?.Invoke();
    }
    [DefaultExecutionOrder(32000)] public sealed class StableCaptureLateProbe : MonoBehaviour
    {
        public Action UpdateAction, FixedAction;
        private void Update() => UpdateAction?.Invoke();
        private void FixedUpdate() => FixedAction?.Invoke();
    }

    public class StableCaptureBoundaryTests
    {
        private const string Revision="T010-boundary-fixture";
        private static readonly string[] HookPhases={"early-update","late-update","early-fixed","late-fixed"};
        private static readonly string[] FrameSchedules={"60","30","mixed"};
        private static readonly string[] LoopScenarios=HookPhases.SelectMany(phase=>FrameSchedules.Select(schedule=>phase+"|"+schedule)).ToArray();
        private static readonly int[] Seeds={0,-1,42,int.MaxValue};
        private RunDirector director;
        private PlayerController player;
        private LakeBuildProgression progression;
        private GameBootstrap bootstrap;
        private RunState run;
        private Coordinator coordinator;
        private FakeProducer producer;
        private GameObject probeRoot;
        private StableCaptureEarlyProbe early;
        private StableCaptureLateProbe late;
        private string directory;
        private Func<string> previousSavePath;
        private float previousCaptureDelta,previousFixedDelta;
        private SimulationMode2D previousPhysicsMode;
        private bool prepared;
        private int exports,requestedFrame,exportFrame;

        [UnitySetUp] public IEnumerator SetUp()
        {
            prepared=false;
            ContractType(); // Missing T011 is an assertion, never a compiler error or a successful Throws test.
            previousSavePath=RunDirector.SavePathProvider;
            previousCaptureDelta=Time.captureDeltaTime; previousFixedDelta=Time.fixedDeltaTime;
            previousPhysicsMode=Physics2D.simulationMode; prepared=true;
            Time.captureDeltaTime=1f/60; Time.fixedDeltaTime=0.02f; Physics2D.simulationMode=SimulationMode2D.FixedUpdate;
            directory=Path.Combine(Path.GetTempPath(),"QuackQuack-T010-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
            RunDirector.SavePathProvider=()=>Path.Combine(directory,"progress.json");
            if(GameBootstrap.Instance!=null)Object.Destroy(GameBootstrap.Instance.gameObject);
            yield return null; yield return SceneManager.LoadSceneAsync("RunBootstrap");
            for(int i=0;i<240;i++){director=Object.FindAnyObjectByType<RunDirector>();if(director!=null&&director.Ready)break;yield return null;}
            Assert.That(director!=null&&director.Ready,Is.True,"Production run did not initialize.");
            director.AutomaticTick=false;
            bootstrap=GameBootstrap.Instance; run=bootstrap.Run;
            player=Object.FindAnyObjectByType<PlayerController>(); progression=Object.FindAnyObjectByType<LakeBuildProgression>();
            Assert.That(player!=null&&progression!=null&&progression.Ready,Is.True);
            coordinator=new Coordinator(GetCoordinator(director));
            Assert.That(GetCoordinator(player),Is.SameAs(coordinator.Instance),"Director and physical player must share the boundary.");
            player.enabled=false; // Scripted producers own their steps; native cases explicitly re-enable the player.
            producer=new FakeProducer(42); exports=0; requestedFrame=exportFrame=-1;
            probeRoot=new GameObject("T010 loop observers"); early=probeRoot.AddComponent<StableCaptureEarlyProbe>();late=probeRoot.AddComponent<StableCaptureLateProbe>();
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(!prepared)yield break;
            if(probeRoot!=null)Object.Destroy(probeRoot);
            if(coordinator!=null && !coordinator.Pending)coordinator.Release();
            if(director!=null)director.TryAbandon();
            if(GameBootstrap.Instance!=null)Object.Destroy(GameBootstrap.Instance.gameObject);
            yield return SceneManager.LoadSceneAsync("Bootstrap"); yield return null;
            if(GameBootstrap.Instance!=null)Object.Destroy(GameBootstrap.Instance.gameObject);
            yield return null;
            RunDirector.SavePathProvider=previousSavePath;
            Time.captureDeltaTime=previousCaptureDelta; Time.fixedDeltaTime=previousFixedDelta; Physics2D.simulationMode=previousPhysicsMode;
            if(directory!=null)
            {
                string resolved=Path.GetFullPath(directory),temp=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
                Assert.That(resolved.StartsWith(temp,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(resolved).StartsWith("QuackQuack-T010-",StringComparison.Ordinal),Is.True);
                if(Directory.Exists(resolved))Directory.Delete(resolved,true);
            }
            coordinator=null; director=null; player=null; probeRoot=null; prepared=false;
        }

        [UnityTest] public IEnumerator IdleCaptureFreezesExactlyOnceWithoutAdvancingTheRunOrRandomness()
        {
            double before=run.ElapsedSeconds; var rng=bootstrap.RandomStreams.ExportStates();
            Assert.That(Request(),Is.True); yield return Captured();
            Assert.That(coordinator.Frozen,Is.True); Assert.That(coordinator.Pending,Is.False); Assert.That(exports,Is.EqualTo(1));
            Assert.That(run.ElapsedSeconds,Is.EqualTo(before)); AssertRandom(rng,bootstrap.RandomStreams.ExportStates());
            var saved=coordinator.Snapshot; long playerTick=Read<long>(player,"tick");
            for(int i=0;i<5;i++){director.Advance(1,new Rect(-2,-2,4,4));yield return null;}
            Assert.That(coordinator.Snapshot,Is.SameAs(saved)); Assert.That(exports,Is.EqualTo(1));
            Assert.That(run.ElapsedSeconds,Is.EqualTo(before)); Assert.That(Read<long>(player,"tick"),Is.EqualTo(playerTick));
            AssertRandom(rng,bootstrap.RandomStreams.ExportStates());
            RunSessionSchema.Validate(saved,Revision,1,4096,24);
        }

        [UnityTest] public IEnumerator NestedMutationsMustUnwindBeforeAConsistentExport()
        {
            var outer=coordinator.Enter("fake-update"); var inner=coordinator.Enter("fake-callback");
            producer.Begin(); producer.Step(0.02,1); Assert.That(Request(),Is.True);
            Assert.That(exports,Is.Zero,"No synchronous export inside an unfinished producer.");
            inner.Dispose(); inner.Dispose(); producer.Step(0.01,2);
            for(int i=0;i<3;i++){yield return null;Assert.That(exports,Is.Zero,"Outer transaction still owns the boundary.");}
            producer.End(); outer.Dispose(); yield return Captured(false);
            Assert.That(coordinator.Snapshot.Payload.ProducerClocks[0].Tick,Is.EqualTo(2));
            Assert.That(coordinator.Snapshot.Payload.Result.Statistics.ExperienceEarned,Is.EqualTo(2));
            Assert.That(producer.ExportedWhileBusy,Is.False);
        }

        [UnityTest] public IEnumerator AcceptedCommandQueueAndPartialAccumulatorAreCopiedWithoutDraining()
        {
            using(coordinator.Enter("accepted-update"))
            {
                producer.Begin(); producer.Step(0.005,1); producer.Commands.Add(1);
                Assert.That(Request(),Is.True); producer.Commands.Add(2); producer.End();
            }
            yield return Captured(); var snapshot=coordinator.Snapshot;
            Assert.That(snapshot.Payload.PendingCommands.Select(c=>c.Ordinal),Is.EqualTo(new[]{1L,2L}));
            Assert.That(snapshot.Payload.ProducerClocks[0].Accumulator,Is.EqualTo(0.005));
            Assert.That(producer.Commands,Is.EqualTo(new[]{1L,2L}),"Export cannot execute accepted commands.");
            producer.Commands.Clear(); producer.Value=99;
            Assert.That(snapshot.Payload.PendingCommands.Length,Is.EqualTo(2));
            Assert.That(snapshot.Payload.Result.Statistics.ExperienceEarned,Is.EqualTo(1),"Exported fake state must be detached.");
        }

        [UnityTest] public IEnumerator DamageAndNestedEventCallbacksFinishBeforeSnapshotPublication()
        {
            int callbacks=0; float before=player.State.Health;
            Action<CombatEvent> handler=value=>
            {
                if(value.Type!=CombatEventType.DamageApplied)return;
                callbacks++; Assert.That(Request(),Is.True); Assert.That(exports,Is.Zero);
                bootstrap.Events.Publish(new PresentationEvent(7,1,PresentationEventType.DangerTelegraphed,EventPriority.Essential,1,Vector2.zero));
                producer.Value=2;
            };
            Action<PresentationEvent> nested=value=>{if(value.Type==PresentationEventType.DangerTelegraphed){Assert.That(exports,Is.Zero);producer.Value=1;}};
            bootstrap.Events.Combat+=handler; bootstrap.Events.Presentation+=nested;
            using(coordinator.Enter("fake-damage"))
            {
                producer.Begin(); Assert.That(player.State.TakeDamage(7,1,0),Is.True);
                bootstrap.Events.Publish(new CombatEvent(7,1,1,1,Vector2.zero,7,CombatEventType.DamageApplied)); producer.End();
            }
            yield return Captured();
            Assert.That(callbacks,Is.EqualTo(1)); Assert.That(coordinator.Snapshot.Payload.Player.Health,Is.EqualTo(before-7));
            Assert.That(coordinator.Snapshot.Payload.Result.Statistics.ExperienceEarned,Is.EqualTo(2));
        }

        [UnityTest] public IEnumerator ClaimCallbackCannotPublishAnInFlightOrDuplicatedReward()
        {
            var random=new RandomStream(42,"drops"); var ledger=new RewardLedger(1,random.NextDouble,0.1,0.15f,0.5f,4);
            Assert.That(ledger.ProcessDefeat(1,1,RewardOrigin.Common,2,0,0,true),Is.True);
            var xp=ledger.Entries.First(e=>e.Kind==RewardKind.Experience); Assert.That(ledger.TryMaterialize(xp.Id,true),Is.True);
            int grants=0; producer.OnExport=()=>{Assert.That(ledger.Closure.InFlight,Is.Zero);Assert.That(xp.State,Is.EqualTo(RewardState.Claimed));};
            using(coordinator.Enter("fake-claim-owner"))
            {
                producer.Begin();
                Assert.That(ledger.TryClaimExperience(xp.Id,amount=>
                {
                    Assert.That(ledger.Closure.InFlight,Is.EqualTo(1)); Assert.That(Request(),Is.True); Assert.That(exports,Is.Zero);
                    grants++; producer.Value+=amount; return true;
                }),Is.True);
                Assert.That(ledger.TryClaimExperience(xp.Id,_=>{grants++;return true;}),Is.False); producer.End();
            }
            yield return Captured(); Assert.That(grants,Is.EqualTo(1)); Assert.That(exports,Is.EqualTo(1));
            Assert.That(coordinator.Snapshot.Payload.Result.Statistics.ExperienceEarned,Is.EqualTo(2));
        }

        [UnityTest] public IEnumerator CaptureDoesNotRerollOrResolveAnExistingUpgradeOffer()
        {
            var offer=progression.Upgrades.GenerateOffer("T010-open",new[]{"bolhas","ovos"});
            Assert.That(offer,Is.Not.Null); Assert.That(run.Phase,Is.EqualTo(RunPhase.ChoosingUpgrade));
            var choices=offer.Choices.ToArray(); var random=progression.Upgrades.ExportRandomState(); int history=progression.Upgrades.Build.History.Count;
            Assert.That(Request(),Is.True); yield return Captured();
            Assert.That(progression.Upgrades.CurrentOffer,Is.SameAs(offer));
            Assert.That(progression.Upgrades.CurrentOffer.Choices,Is.EqualTo(choices));
            Assert.That(progression.Upgrades.Build.History.Count,Is.EqualTo(history));
            Assert.That(progression.Upgrades.ExportRandomState().StateBytes,Is.EqualTo(random.StateBytes));
            Assert.That(coordinator.Snapshot.Payload.SourcePhase,Is.EqualTo(RunPhase.ChoosingUpgrade));
            Assert.That(coordinator.Snapshot.Payload.Progression.OpenOffer.Candidates,Is.EqualTo(choices));
            Assert.That(coordinator.Release(),Is.True); Assert.That(run.Phase,Is.EqualTo(RunPhase.ChoosingUpgrade));
        }

        [UnityTest] public IEnumerator CapturePauseDoesNotResumeItsPreviouslyPausedParent()
        {
            Assert.That(run.TryTransition(RunPhase.Paused),Is.True); double time=run.ElapsedSeconds;
            Assert.That(Request(),Is.True); yield return Captured(); Assert.That(coordinator.Source,Is.EqualTo(RunPhase.Paused));
            Assert.That(coordinator.Release(),Is.True); Assert.That(run.Phase,Is.EqualTo(RunPhase.Paused)); Assert.That(run.ElapsedSeconds,Is.EqualTo(time));
        }

        [UnityTest] public IEnumerator PendingAndFrozenCaptureRejectDuplicateRequestsAndNewPlayerEdges()
        {
            player.enabled=true; int quacks=0; bootstrap.Events.Combat+=e=>{if(e.Type==CombatEventType.QuackActivated)quacks++;};
            using(coordinator.Enter("fake-update"))
            {
                long tick=Read<long>(player,"tick"); Assert.That(Request(),Is.True); Assert.That(Request(),Is.False);
                player.ApplyCommand(new PlayerCommand(Vector2.right,true));
                for(int i=0;i<3;i++)yield return null;
                Assert.That(Read<long>(player,"tick"),Is.EqualTo(tick),"A pending request cannot start another player step.");
                Assert.That(quacks,Is.Zero); Assert.That(exports,Is.Zero);
            }
            yield return Captured(false); Assert.That(Request(),Is.False);
            player.ApplyCommand(new PlayerCommand(Vector2.right,true,true));
            Assert.That(run.IsSimulating,Is.False,"Pause edge cannot bypass a capture pause.");
            player.ApplyCommand(new PlayerCommand(Vector2.right,true));
            Assert.That(coordinator.Release(),Is.True); Assert.That(run.IsSimulating,Is.True);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Assert.That(quacks,Is.Zero,"Rejected held/queued input cannot become an attack on resume.");
        }

        [UnityTest] public IEnumerator ExportFailureKeepsPriorSnapshotAndFrozenContextWithoutPublishingPartialData()
        {
            Assert.That(Request(),Is.True); yield return Captured(); var previous=coordinator.Snapshot;
            Assert.That(coordinator.Release(),Is.True);
            Assert.That(Request(()=>{var partial=Export();partial.Payload.Player.Health=1;throw new InvalidOperationException("T010 injected export failure");}),Is.True);
            for(int i=0;i<12 && coordinator.Failure==null;i++)yield return null;
            Assert.That(coordinator.Failure,Is.TypeOf<InvalidOperationException>()); Assert.That(coordinator.Pending,Is.False);
            Assert.That(coordinator.Frozen,Is.True); Assert.That(run.IsSimulating,Is.False);
            Assert.That(coordinator.Snapshot,Is.SameAs(previous)); Assert.That(previous.Payload.Player.Health,Is.EqualTo(player.State.Health));
        }

        [UnityTest] public IEnumerator ReentrantRequestFromExporterIsRefusedAndDoesNotExportTwice()
        {
            Assert.That(Request(()=>{Assert.That(Request(),Is.False);return Export();}),Is.True);
            yield return Captured(); Assert.That(exports,Is.EqualTo(1)); Assert.That(coordinator.Failure,Is.Null);
        }

        [UnityTest] public IEnumerator RealDirectorEncounterCallbackDoesNotSplitItsUpdateTransaction()
        {
            bool requested=false,returned=false;
            director.EncounterStarted+=_=>
            {
                if(requested)return; requested=true; Assert.That(Request(),Is.True);
                Assert.That(exports,Is.Zero,"RunDirector.Advance is still inside its synchronous callback.");
                Assert.That(run.IsSimulating,Is.True,"Do not pause halfway through an accepted director transaction.");
            };
            producer.OnExport=()=>Assert.That(returned,Is.True,"Cannot export halfway through the real director.");
            double before=run.ElapsedSeconds; director.Advance(300,new Rect(-2,-2,4,4)); returned=true;
            Assert.That(requested,Is.True); double completed=run.ElapsedSeconds;
            Assert.That(completed,Is.EqualTo(before+300)); yield return Captured();
            Assert.That(run.ElapsedSeconds,Is.EqualTo(completed));
            Assert.That(coordinator.Snapshot.Payload.ElapsedSeconds,Is.EqualTo(completed));
        }

        [UnityTest] public IEnumerator RealQuackEventInsideFixedUpdateFinishesAllSubscribersBeforeExport()
        {
            player.enabled=true; int quacks=0,tail=0;
            bootstrap.Events.Combat+=e=>{if(e.Type==CombatEventType.QuackActivated){quacks++;Assert.That(Request(),Is.True);Assert.That(exports,Is.Zero);Assert.That(run.IsSimulating,Is.True,"Finish the current physical producer before changing its phase.");}};
            bootstrap.Events.Combat+=e=>{if(e.Type==CombatEventType.QuackActivated){Assert.That(exports,Is.Zero);tail++;}};
            producer.OnExport=()=>{Assert.That(quacks,Is.EqualTo(1));Assert.That(tail,Is.EqualTo(1));};
            player.ApplyCommand(new PlayerCommand(Vector2.zero,true));
            for(int i=0;i<20 && quacks==0;i++)yield return null;
            Assert.That(quacks,Is.EqualTo(1)); yield return Captured();
            long tick=coordinator.Snapshot.Payload.ProducerClocks[1].Tick;
            for(int i=0;i<4;i++)yield return null;
            Assert.That(Read<long>(player,"tick"),Is.EqualTo(tick)); Assert.That(quacks,Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator NativeLoopInterleavingsCaptureAfterTheCurrentPhysicsStep(
            [ValueSource(nameof(LoopScenarios))] string scenario)
        {
            string[] parts=scenario.Split('|');string phase=parts[0],schedule=parts[1];
            player.enabled=true; var body=player.GetComponent<Rigidbody2D>(); body.position=new Vector2(-6,-2); Physics2D.SyncTransforms();
            int frame=0; bool armed=false,fired=false; Vector2 fixedStart=default,velocity=default;
            var trace=new List<string>();
            Action hook=()=>
            {
                if(!armed||fired)return; fired=true; fixedStart=body.position; velocity=body.linearVelocity;
                Assert.That(Request(),Is.True); Assert.That(exports,Is.Zero,"A PlayerLoop callback is not a completed frame boundary.");
            };
            early.UpdateAction=()=>{trace.Add(Observe("Update",Time.deltaTime));float[] deltas=schedule=="mixed"?new[]{1f/120,1f/40,1f/60}:new[]{schedule=="30"?1f/30:1f/60};Time.captureDeltaTime=deltas[frame++%deltas.Length];if(phase=="early-update")hook();};
            late.UpdateAction=()=>{if(phase=="late-update")hook();};
            early.FixedAction=()=>{trace.Add(Observe("FixedUpdate",Time.fixedDeltaTime));player.ApplyCommand(new PlayerCommand(Vector2.right));if(phase=="early-fixed")hook();};
            late.FixedAction=()=>{if(phase=="late-fixed")hook();};
            try
            {
            for(int i=0;i<6;i++)yield return null; armed=true; // Activate the schedule before arming the request.
            for(int i=0;i<20 && !fired;i++)yield return null;
            Assert.That(fired,Is.True); yield return Captured();
            var saved=coordinator.Snapshot.Payload;
            Assert.That(saved.ProducerClocks[1].Tick,Is.EqualTo(Read<long>(player,"tick")));
            Assert.That(saved.ProducerClocks[1].Accumulator,Is.EqualTo(Read<double>(player,"simulationSeconds")));
            Assert.That(saved.PhysicsAccumulator,Is.GreaterThanOrEqualTo(0));
            Assert.That(double.IsNaN(saved.PhysicsAccumulator)||double.IsInfinity(saved.PhysicsAccumulator),Is.False);
            if(phase=="late-fixed")
            {
                Assert.That(velocity.sqrMagnitude,Is.GreaterThan(0));
                var expected=fixedStart+velocity*Time.fixedDeltaTime;
                Assert.That(Vector2.Distance(new Vector2((float)saved.Player.X,(float)saved.Player.Y),expected),Is.LessThanOrEqualTo(0.001f),"The already-started physical step must finish before pause clears velocity.");
            }
            Vector2 paused=body.position; long tick=Read<long>(player,"tick");
            for(int i=0;i<4;i++)yield return null;
            Assert.That(body.position,Is.EqualTo(paused)); Assert.That(Read<long>(player,"tick"),Is.EqualTo(tick));
            }
            finally
            {
            TestContext.WriteLine("T010_LOOP_TRACE scenario="+scenario+" unity="+Application.unityVersion+" seed="+run.Seed+" requestFrame="+requestedFrame+" exportFrame="+exportFrame+" steps="+string.Join(";",trace));
            }
        }

        [UnityTest] public IEnumerator FakeProducerContinuationPreservesExactConsumedRandomState(
            [ValueSource(nameof(Seeds))] int seed)
        {
            producer=new FakeProducer(seed);
            using(coordinator.Enter("fake-rng-update"))
            {
                producer.Begin();producer.Step(0.005,1);Assert.That(Request(),Is.True);producer.Step(0.015,2);producer.End();
            }
            var expected=producer.Random.ExportState(); yield return Captured();
            var saved=coordinator.Snapshot.Payload.RandomStreams.Single(s=>s.StreamId=="auto-choice");
            Assert.That(saved.DrawCount,Is.EqualTo(expected.DrawCount)); Assert.That(saved.StateBytes,Is.EqualTo(expected.StateBytes));
            var a=RandomStream.FromState(expected);var b=RandomStream.FromState(saved);
            for(int i=0;i<1024;i++)Assert.That(a.NextUInt32(),Is.EqualTo(b.NextUInt32()));
        }

        [UnityTest] public IEnumerator FrozenMotionAndDetachedClockObservationsSurviveRelease()
        {
            var body=player.GetComponent<Rigidbody2D>();var velocity=new Vector2(2,0.25f);body.linearVelocity=velocity;
            Assert.That(Request(),Is.True);yield return Captured();
            Assert.That(body.simulated,Is.False);Assert.That(body.linearVelocity,Is.EqualTo(velocity));
            var service=(SimulationCaptureCoordinator)coordinator.Instance;var clocks=service.CapturedClocks;
            Assert.That(clocks.Select(c=>c.ProducerId),Is.EqualTo(new[]{"run-update","player-fixed"}));
            long tick=clocks[1].Tick;double elapsed=clocks[1].Accumulator;clocks[1].Tick=long.MaxValue;clocks[1].Accumulator=999;
            Assert.That(service.CapturedClocks[1].Tick,Is.EqualTo(tick));Assert.That(service.CapturedClocks[1].Accumulator,Is.EqualTo(elapsed));
            Vector2 position=body.position;for(int i=0;i<3;i++)yield return null;
            Assert.That(body.position,Is.EqualTo(position));Assert.That(coordinator.Release(),Is.True);
            Assert.That(body.simulated,Is.True);Assert.That(body.linearVelocity,Is.EqualTo(velocity),"Resume must not erase the retained physical state while discarding input edges.");
        }

        [UnityTest] public IEnumerator DisposalRestoresPhysicsUnbindsThePlayerAndDoesNotResumeTheRun()
        {
            var body=player.GetComponent<Rigidbody2D>();Assert.That(Request(),Is.True);yield return Captured();
            var service=(SimulationCaptureCoordinator)coordinator.Instance;service.Dispose();service.Dispose();
            Assert.That(player.CaptureCoordinator,Is.Null);Assert.That(body.simulated,Is.True);Assert.That(run.Phase,Is.EqualTo(RunPhase.Paused));
            Assert.That(service.TryRequestCapture(Export),Is.False);Assert.That(service.TryReleaseCapture(),Is.False);
            for(int i=0;i<3;i++)yield return null;
        }

        [UnityTest] public IEnumerator RejectedWorkerDisposalDoesNotLoseTheOwningMutation()
        {
            var token=coordinator.Enter("thread-owner");Exception error=null;
            var worker=new System.Threading.Thread(()=>{try{token.Dispose();}catch(Exception caught){error=caught;}});
            worker.Start();Assert.That(worker.Join(1000),Is.True);Assert.That(error,Is.TypeOf<InvalidOperationException>());
            Assert.That(Request(),Is.True);Assert.That(exports,Is.Zero);token.Dispose();yield return Captured();
            Assert.That(exports,Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator PendingBoundaryAlsoHoldsBodiesCreatedByTheAcceptedProducerTail()
        {
            using(coordinator.Enter("pending-body-creation"))
            {
                Assert.That(Request(),Is.True);yield return null;
                var created=new GameObject("T011 late accepted body",typeof(Rigidbody2D));created.transform.SetParent(probeRoot.transform);
                var body=created.GetComponent<Rigidbody2D>();body.gravityScale=0;created.transform.position=new Vector3(50,50,0);body.position=new Vector2(50,50);Physics2D.SyncTransforms();body.linearVelocity=Vector2.right;
                Vector2 position=body.position;
                yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();
                Assert.That(body.simulated,Is.False);Assert.That(body.position,Is.EqualTo(position));Assert.That(exports,Is.Zero);
            }
            yield return Captured(false);
        }

        [UnityTest] public IEnumerator RegistryCaptureWaitsForFakeProducerTailWithoutDrawingOrPublishing()
        {
            var registry=new SessionSnapshotRegistry(bootstrap.Events);
            var participant=new RegistryProbe();registry.Register(participant);registry.Seal("fake-registry");
            participant.OnExport=state=>
            {
                Assert.That(producer.Busy,Is.False);Assert.That(registry.IsBusy,Is.True);
                Assert.That(state.Result.Statistics.ExperienceEarned,Is.EqualTo(2));
                Assert.That(state.PendingCommands.Length,Is.EqualTo(2));
            };
            using(coordinator.Enter("fake-registry-tail"))
            {
                producer.Begin();producer.Step(0.02,1);producer.Commands.Add(1);
                Assert.That(registry.TryCapture((SimulationCaptureCoordinator)coordinator.Instance,bootstrap.RandomStreams,Export,Revision,1),Is.True);
                producer.Step(0.01,2);producer.Commands.Add(2);
                yield return null;Assert.That(participant.Exports,Is.Zero);producer.End();
            }
            var before=bootstrap.RandomStreams.ExportStates();yield return Captured(false);
            Assert.That(participant.Exports,Is.EqualTo(1));Assert.That(participant.Validations,Is.EqualTo(1));
            Assert.That(registry.IsBusy,Is.False);Assert.That(registry.LastFailure,Is.Null);
            Assert.That(coordinator.Snapshot.Payload.ProducerClocks[0].Tick,Is.EqualTo(2));
            AssertRandom(before,bootstrap.RandomStreams.ExportStates());
        }

        private static readonly string[] InvalidRegistryActions={"event","random","clock","validation"};
        [UnityTest] public IEnumerator RegistryFailedExportKeepsThePreviousSnapshot([ValueSource(nameof(InvalidRegistryActions))] string action)
        {
            Assert.That(Request(),Is.True);yield return Captured();var previous=coordinator.Snapshot;
            Assert.That(coordinator.Release(),Is.True);
            var registry=new SessionSnapshotRegistry(bootstrap.Events);var participant=new RegistryProbe();registry.Register(participant);registry.Seal("fake-registry");
            int published=0;Action<CombatEvent> listener=_=>published++;bootstrap.Events.Combat+=listener;
            participant.OnExport=state=>
            {
                if(action=="event")bootstrap.Events.Publish(default(CombatEvent));
                else if(action=="random")bootstrap.RandomStreams.Spawn.NextInt(2);
                else if(action=="clock")run.Advance(1);
                else state.Player.Health=-1;
            };
            var before=bootstrap.RandomStreams.ExportStates();double elapsed=run.ElapsedSeconds;
            Assert.That(registry.TryCapture((SimulationCaptureCoordinator)coordinator.Instance,bootstrap.RandomStreams,Export,Revision,1),Is.True);
            for(int i=0;i<24&&coordinator.Pending;i++)yield return null;
            Assert.That(coordinator.Pending,Is.False);Assert.That(coordinator.Frozen,Is.True);Assert.That(registry.LastFailure,Is.Not.Null);
            Assert.That(coordinator.Failure,Is.SameAs(registry.LastFailure));Assert.That(coordinator.Snapshot,Is.SameAs(previous));
            Assert.That(published,Is.Zero);Assert.That(run.ElapsedSeconds,Is.EqualTo(elapsed));AssertRandom(before,bootstrap.RandomStreams.ExportStates());
            bootstrap.Events.Combat-=listener;
        }

        private sealed class RegistryProbe : ISessionSnapshotParticipant
        {
            public string ParticipantId=>"fake-registry";public SessionRestoreStage RestoreStage=>SessionRestoreStage.TimelineAndUI;
            public int Exports,Validations;public Action<RunSessionSnapshot> OnExport;
            public void Export(RunSessionSnapshot state){Exports++;OnExport?.Invoke(state);}
            public void Validate(RunSessionSnapshot state){Validations++;}
            public void Restore(SessionRestoreContext context){}public void ValidateRestored(SessionRestoreContext context){}public void Rollback(SessionRestoreContext context){}
        }

        private bool Request(Func<SaveEnvelope> export=null)
        {
            bool accepted=coordinator.Request(export??Export);
            if(accepted)requestedFrame=Time.frameCount;
            return accepted;
        }
        private IEnumerator Captured(bool enforceLatency=true)
        {
            for(int i=0;i<24 && (coordinator.Pending || coordinator.Snapshot==null);i++)yield return null;
            Assert.That(coordinator.Pending,Is.False,"Boundary did not finish.");Assert.That(coordinator.Failure,Is.Null);Assert.That(coordinator.Snapshot,Is.Not.Null);
            if(enforceLatency)Assert.That(exportFrame-requestedFrame,Is.InRange(0,2),"S06 counts actual presented frames, not simulated catch-up ticks.");
        }

        private SaveEnvelope Export()
        {
            exports++; exportFrame=Time.frameCount; producer.OnExport?.Invoke();
            Assert.That(producer.Busy,Is.False,"Export inside an unfinished producer.");
            var body=player.GetComponent<Rigidbody2D>(); long wave=Read<long>(player,"wave");
            var envelope=new SaveEnvelope{ContentRevision=Revision,GeneratorVersion=1,BuildVersion="T010-test-exporter",SessionId="a67dba2c-caf6-4da7-9d6a-b0236cd28eef",SaveRevision=1,Generation=1,SimulationTick=Read<long>(director,"tick")};
            var s=envelope.Payload;s.SourcePhase=coordinator.Source;s.ResumePhase=run.ResumePhase;s.ElapsedSeconds=run.ElapsedSeconds;s.PhysicsAccumulator=coordinator.Accumulator;
            s.NextEntityId=2;s.NextAttackOrdinal=wave+1;s.NextEventOrdinal=1000;
            s.Entities=new[]{new SessionIdentityRecord{EntityId=1}};
            s.RandomStreams=bootstrap.RandomStreams.ExportStates();s.RandomStreams[4]=producer.Random.ExportState();
            s.Player.EntityId=1;s.Player.ContentId="pato";s.Player.X=body.position.x;s.Player.Y=body.position.y;
            s.Player.Health=player.State.Health;s.Player.MaxHealth=player.State.MaxHealth;s.Player.Breath=player.State.Breath.Current;s.Player.MaxBreath=player.State.Breath.Capacity;
            s.Player.PrimaryAttack.AttackOrdinal=wave;s.Player.PrimaryAttack.RemainingCooldown=Math.Max(0,Read<double>(player,"nextQuack")-Read<double>(player,"simulationSeconds"));
            s.World.GeneratorVersion=1;s.World.Seed=run.Seed;s.World.Regions=new[]{new SessionRegion()};
            s.Build.PrimaryWeaponId=progression.Upgrades.Build.Weapons.Keys.First();
            s.Build.Weapons=progression.Upgrades.Build.Weapons.Select(kv=>new SessionItem{ContentId=kv.Key,Level=kv.Value}).ToArray();
            s.Progression.Level=progression.Upgrades.Level;s.Progression.Experience=progression.Upgrades.Experience;
            var offer=progression.Upgrades.CurrentOffer;if(offer!=null)s.Progression.OpenOffer=new SessionOffer{OfferId=offer.OfferId,Candidates=offer.Choices.ToArray(),IsClosed=offer.IsClosed};
            s.ProducerClocks=new[]{producer.Export(),new SessionClock{ProducerId="player-fixed",Tick=Read<long>(player,"tick"),Accumulator=Read<double>(player,"simulationSeconds")}};
            s.PendingCommands=producer.Commands.Select(id=>new SessionCommand{Ordinal=id,SourceEntityId=1,Kind=SessionCommandKind.Move,MoveX=1}).ToArray();
            s.Result.Statistics.ExperienceEarned=producer.Value;
            return envelope;
        }

        private sealed class FakeProducer
        {
            public bool Busy,ExportedWhileBusy;
            public long Tick,Value;public double Accumulator;
            public readonly RandomStream Random;
            public readonly List<long> Commands=new List<long>();
            public Action OnExport;
            public FakeProducer(int seed){Random=new RandomStream(seed,"auto-choice");}
            public void Begin(){Busy=true;}
            public void Step(double delta,long value){Tick++;Accumulator+=delta;Value=value;Random.NextUInt32();}
            public void End(){Busy=false;}
            public SessionClock Export(){ExportedWhileBusy|=Busy;return new SessionClock{ProducerId="fake",Tick=Tick,Accumulator=Accumulator};}
        }

        private static Type ContractType()
        {
            var type=typeof(RunDirector).Assembly.GetType("QuackQuack.Systems.Run.SimulationCaptureCoordinator",false);
            Assert.That(type,Is.Not.Null,"T011_PENDING: SimulationCaptureCoordinator is not implemented. T010 defines boundary tests only.");return type;
        }
        private static object GetCoordinator(object owner)
        {
            var property=owner.GetType().GetProperty("CaptureCoordinator",BindingFlags.Public|BindingFlags.Instance);
            Assert.That(property,Is.Not.Null,"T011_CONTRACT: missing "+owner.GetType().Name+".CaptureCoordinator");
            var value=property.GetValue(owner);Assert.That(value,Is.Not.Null);Assert.That(ContractType().IsInstanceOfType(value),Is.True);return value;
        }
        private static T Read<T>(object owner,string field)
        {var member=owner.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic);Assert.That(member,Is.Not.Null,"Existing producer observation: "+field);return (T)member.GetValue(owner);}
        private string Observe(string phase,float delta) => Time.frameCount+":"+phase+":"+delta.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+":playerTick="+Read<long>(player,"tick");
        private static void AssertRandom(RandomStreamState[] before,RandomStreamState[] after)
        {for(int i=0;i<before.Length;i++){Assert.That(after[i].StreamId,Is.EqualTo(before[i].StreamId));Assert.That(after[i].DrawCount,Is.EqualTo(before[i].DrawCount));Assert.That(after[i].StateBytes,Is.EqualTo(before[i].StateBytes));}}
        private sealed class Coordinator
        {
            public object Instance {get;}
            public Coordinator(object instance){Instance=instance;}
            public bool Pending=>Get<bool>("IsPending");public bool Frozen=>Get<bool>("IsFrozen");
            public SaveEnvelope Snapshot=>Get<SaveEnvelope>("LastSnapshot");public Exception Failure=>Get<Exception>("LastFailure");
            public RunPhase Source=>Get<RunPhase>("SourcePhase");public double Accumulator=>Get<double>("PhysicsAccumulator");
            public bool Request(Func<SaveEnvelope> export)=>Call<bool>("TryRequestCapture",new[]{typeof(Func<SaveEnvelope>)},export);
            public bool Release()=>Call<bool>("TryReleaseCapture",Type.EmptyTypes);
            public IDisposable Enter(string id)=>Call<IDisposable>("EnterMutation",new[]{typeof(string)},id);
            private T Get<T>(string name){var property=ContractType().GetProperty(name,BindingFlags.Public|BindingFlags.Instance);Assert.That(property,Is.Not.Null,"T011_CONTRACT: property "+name);return (T)property.GetValue(Instance);}
            private T Call<T>(string name,Type[] signature,params object[] args)
            {
                var method=ContractType().GetMethod(name,BindingFlags.Public|BindingFlags.Instance,null,signature,null);Assert.That(method,Is.Not.Null,"T011_CONTRACT: method "+name);
                try{return (T)method.Invoke(Instance,args);}catch(TargetInvocationException ex) when(ex.InnerException!=null){ExceptionDispatchInfo.Capture(ex.InnerException).Throw();throw;}
            }
        }
    }
}
#endif
