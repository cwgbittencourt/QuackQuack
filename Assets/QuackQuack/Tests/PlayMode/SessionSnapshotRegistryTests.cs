#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Run;
using QuackQuack.Systems.Save;
using QuackQuack.Gameplay.Player;
using QuackQuack.Gameplay.Upgrades;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    public class SessionSnapshotRegistryTests
    {
        private const string Revision="T012-fixture";
        private GameplayEventBus events;
        private SessionSnapshotRegistry registry;
        private List<string> calls;
        [SetUp] public void SetUp(){events=new GameplayEventBus();registry=new SessionSnapshotRegistry(events);calls=new List<string>();}
        private Fake Add(string id,SessionRestoreStage stage=SessionRestoreStage.Actors)
        {var fake=new Fake(id,stage,calls);registry.Register(fake);return fake;}
        private SessionRestoreContext Restore(SaveEnvelope source=null,GameBootstrap bootstrap=null)
            => registry.Restore(source??Envelope(),Revision,1,1024,16,bootstrap);

        [Test] public void RequiresSealAndAnExactManifest()
        {
            Assert.Throws<InvalidOperationException>(()=>Restore());Add("a");
            Assert.Throws<ArgumentException>(()=>registry.Seal());Assert.Throws<ArgumentException>(()=>registry.Seal("b"));
            Assert.Throws<ArgumentException>(()=>registry.Seal("a","a"));registry.Seal("a");
            Assert.Throws<InvalidOperationException>(()=>registry.Register(new Fake("b",0,calls)));
            using(var context=Restore())Assert.That(context.IsReady,Is.True);
        }
        [TestCase("")] [TestCase(" ")] [TestCase(null)]
        public void RejectsMissingParticipantIds(string id){Assert.Throws<ArgumentException>(()=>Add(id));}
        [Test] public void RejectsDuplicateLongAndUnknownStageParticipants()
        {
            Add("a");Assert.Throws<ArgumentException>(()=>Add("a"));
            Assert.Throws<ArgumentException>(()=>Add(new string('a',129)));
            Assert.Throws<ArgumentException>(()=>Add("b",(SessionRestoreStage)99));
        }
        [Test] public void AllPreflightRunsBeforeStageOrderedApplyAndBeforePublication()
        {
            var last=Add("z",SessionRestoreStage.TimelineAndUI);Add("b",SessionRestoreStage.Terrain);Add("a",SessionRestoreStage.Terrain);
            registry.Seal("z","a","b");
            last.OnRestore=c=>{Assert.That(c.IsReady,Is.False);Assert.Throws<InvalidOperationException>(()=>c.Run.TryResume());};
            using(var context=Restore())
            {
                Assert.That(calls,Is.EqualTo(new[]{"validate:a","validate:b","validate:z","restore:a","restore:b","restore:z","check:a","check:b","check:z"}));
                Assert.That(context.Run.Phase,Is.EqualTo(RunPhase.Paused));Assert.That(context.Run.ElapsedSeconds,Is.EqualTo(27.5));
                Assert.That(context.Run.TryResume(),Is.True);Assert.That(context.Run.Phase,Is.EqualTo(RunPhase.Playing));
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void FailureAtEveryStageRollsBackIncludingThePartiallyAppliedParticipant(int stage)
        {
            var participants=new List<Fake>();for(int i=0;i<6;i++)participants.Add(Add("p"+i,(SessionRestoreStage)i));
            registry.Seal(participants.Select(p=>p.ParticipantId).ToArray());SessionRestoreContext failed=null;
            participants[stage].OnRestore=c=>{failed=c;throw new InvalidOperationException("injected");};
            Assert.Throws<InvalidOperationException>(()=>Restore());
            Assert.That(calls.Where(c=>c.StartsWith("rollback:")),Is.EqualTo(Enumerable.Range(0,stage+1).Reverse().Select(i=>"rollback:p"+i)));
            Assert.That(participants.All(p=>!p.Applied),Is.True);Assert.That(failed.IsReady,Is.False);
            Assert.That(failed.Phase,Is.EqualTo(SessionRestorePhase.Failed));Assert.That(failed.Pools.IsDisposed,Is.True);
            Assert.That(registry.IsBusy,Is.False);
        }
        [Test] public void PreflightFailureNeverStartsARestore()
        {
            Add("a");var b=Add("b");b.OnValidate=()=>throw new InvalidOperationException("invalid");registry.Seal("a","b");
            Assert.Throws<InvalidOperationException>(()=>Restore());Assert.That(calls,Is.EqualTo(new[]{"validate:a","validate:b"}));
        }
        [Test] public void InvalidSchemaNeverInvokesParticipantsAndDoesNotRewriteSource()
        {
            Add("a");registry.Seal("a");var source=Envelope();source.SchemaVersion=99;
            Assert.Throws<ArgumentException>(()=>Restore(source));Assert.That(calls,Is.Empty);Assert.That(source.SchemaVersion,Is.EqualTo(99));
            source=Envelope();source.Payload.Entities[0].TargetEntityId=99;
            Assert.Throws<ArgumentException>(()=>Restore(source));Assert.That(calls,Is.Empty);
        }
        [Test] public void RealWireLimitsStillApplyToRestore()
        {
            registry.Seal();Assert.Throws<ArgumentException>(()=>registry.Restore(Envelope(),Revision,1,0,16));
            Assert.Throws<ArgumentException>(()=>registry.Restore(Envelope(),Revision,1,1024,33));
        }
        [Test] public void ValidationAfterApplyCanFailAndCleanupContinuesAfterRollbackErrors()
        {
            var a=Add("a");var b=Add("b");b.OnCheck=()=>throw new InvalidOperationException("check");
            b.OnRollback=()=>throw new ArgumentException("rollback");registry.Seal("a","b");
            var error=Assert.Throws<AggregateException>(()=>Restore());Assert.That(error.InnerExceptions.Count,Is.EqualTo(2));
            Assert.That(calls.Last(),Is.EqualTo("rollback:a"));Assert.That(a.Applied,Is.False);
        }
        [Test] public void ImportsConsumedStreamsAndCountersBeforeFirstParticipantWithoutDrawing()
        {
            var source=Envelope();var random=new SimulationRandomStreams(42);random.Spawn.NextInt(5);random.Offers.NextDouble();
            source.Payload.RandomStreams=random.ExportStates();source.Payload.NextEntityId=70;source.Payload.NextAttackOrdinal=12;source.Payload.NextEventOrdinal=48;
            Add("a").OnRestore=c=>
            {
                Assert.That(c.Identities.NextEntityId,Is.EqualTo(70));Assert.That(c.Identities.NextAttackOrdinal,Is.EqualTo(12));
                Assert.That(c.Identities.NextEventOrdinal,Is.EqualTo(48));Assert.That(c.RandomStreams.Spawn.DrawCount,Is.EqualTo(1));
                Assert.That(c.RandomStreams.Spawn.ExportState().StateBytes,Is.EqualTo(random.Spawn.ExportState().StateBytes));
            };
            registry.Seal("a");using(var context=Restore(source))Assert.That(context.RandomStreams.Spawn.NextUInt32(),Is.EqualTo(random.Spawn.NextUInt32()));
        }
        [TestCase("event")] [TestCase("random")] [TestCase("phase")]
        public void RestoreCallbacksCannotPublishDrawOrChangeRun(string action)
        {
            int published=0;events.Combat+=_=>published++;SessionRestoreContext observed=null;
            Add("a").OnRestore=c=>{observed=c;if(action=="event")c.Events.Publish(default(CombatEvent));else if(action=="random")c.RandomStreams.Spawn.NextInt(10);else c.Run.CompleteRestorePreparation();};
            registry.Seal("a");Assert.Throws<InvalidOperationException>(()=>Restore());
            Assert.That(published,Is.Zero);Assert.That(observed.RandomStreams.Spawn.DrawCount,Is.Zero);
            events.Publish(default(CombatEvent));Assert.That(published,Is.EqualTo(1),"Guard released without deleting subscribers.");
        }
        [Test] public void ReentrantOperationsAreRejectedWithoutCorruptingTheOuterTransaction()
        {
            Add("a").OnValidate=()=>Assert.Throws<InvalidOperationException>(()=>Restore());registry.Seal("a");
            using(var context=Restore())Assert.That(context.IsReady,Is.True);
        }
        [Test] public void GuardsNestDisposeIdempotentlyAndLeaveStateUnchanged()
        {
            var random=new RandomStream(42,"spawn");var run=new RunState(42);run.TryTransition(RunPhase.Playing);
            using(random.PreventConsumption())
            {
                var inner=random.PreventConsumption();inner.Dispose();inner.Dispose();
                Assert.Throws<InvalidOperationException>(()=>random.NextDouble());Assert.Throws<InvalidOperationException>(()=>random.NextUInt32());
            }
            Assert.That(random.DrawCount,Is.Zero);random.NextInt(3);Assert.That(random.DrawCount,Is.EqualTo(1));
            using(run.PreventMutation()){Assert.Throws<InvalidOperationException>(()=>run.Advance(1));Assert.Throws<InvalidOperationException>(()=>run.TryResume());}
            Assert.That(run.ElapsedSeconds,Is.Zero);run.Advance(1);Assert.That(run.ElapsedSeconds,Is.EqualTo(1));
        }
        [TestCase(RunPhase.Playing,RunPhase.ChoosingUpgrade)] [TestCase(RunPhase.Boss,RunPhase.ChoosingUpgrade)]
        [TestCase(RunPhase.Playing,RunPhase.Paused)] [TestCase(RunPhase.Boss,RunPhase.Paused)]
        public void RestoredOfferRemainsPendingUntilExplicitResumeAndChoice(RunPhase resume,RunPhase sourcePhase)
        {
            registry.Seal();var source=Envelope();source.Payload.SourcePhase=sourcePhase;source.Payload.ResumePhase=resume;
            source.Payload.Progression.OpenOffer=new SessionOffer{OfferId="saved-offer",Candidates=new[]{"bolhas"}};
            using(var context=Restore(source))
            {
                Assert.That(context.Run.Phase,Is.EqualTo(RunPhase.Paused));Assert.That(context.Run.ResumePhase,Is.EqualTo(resume));
                Assert.That(context.Run.TryResume(),Is.True);Assert.That(context.Run.Phase,Is.EqualTo(RunPhase.ChoosingUpgrade));
                Assert.That(context.Run.ResumePhase,Is.EqualTo(resume));Assert.That(context.Run.TryResume(),Is.True);Assert.That(context.Run.Phase,Is.EqualTo(resume));
            }
        }

        [UnityTest] public IEnumerator RestoreBootstrapBindsImportedServicesWithoutRunningNewGameStart()
        {
            yield return ClearBootstrap();var scene=SceneManager.CreateScene("T012-restore");SceneManager.SetActiveScene(scene);
            var root=new GameObject("Restore bootstrap");root.SetActive(false);var bootstrap=root.AddComponent<GameBootstrap>();
            registry.Seal();SessionRestoreContext context=null;
            try
            {
                context=Restore(bootstrap:bootstrap);yield return null;yield return null;
                Assert.That(GameBootstrap.Instance,Is.SameAs(bootstrap));Assert.That(bootstrap.Mode,Is.EqualTo(BootstrapMode.Restore));
                Assert.That(bootstrap.RestoreReady,Is.True);Assert.That(bootstrap.Run,Is.SameAs(context.Run));
                Assert.That(bootstrap.RandomStreams,Is.SameAs(context.RandomStreams));Assert.That(bootstrap.Pools,Is.SameAs(context.Pools));
                Assert.That(SceneManager.GetActiveScene(),Is.EqualTo(scene));Assert.That(context.Run.Phase,Is.EqualTo(RunPhase.Paused));
                Assert.That(context.Run.ElapsedSeconds,Is.EqualTo(27.5));Assert.That(context.RandomStreams.ExportStates().All(s=>s.DrawCount==0),Is.True);
            }
            finally{Object.DestroyImmediate(root);context?.Dispose();}
        }
        [UnityTest] public IEnumerator FailedRestoreDoesNotActivateBootstrapOrEraseExistingEventListeners()
        {
            yield return ClearBootstrap();var root=new GameObject("Failed restore");root.SetActive(false);var bootstrap=root.AddComponent<GameBootstrap>();
            Add("a").OnCheck=()=>throw new InvalidOperationException("check");registry.Seal("a");
            try
            {
                Assert.Throws<InvalidOperationException>(()=>Restore(bootstrap:bootstrap));yield return null;
                Assert.That(root.activeSelf,Is.False);Assert.That(GameBootstrap.Instance,Is.Null);Assert.That(bootstrap.RestoreReady,Is.False);
                Assert.That(bootstrap.Mode,Is.EqualTo(BootstrapMode.Restore));Assert.That(bootstrap.Run,Is.Null);
            }
            finally{Object.DestroyImmediate(root);}
        }
        [UnityTest] public IEnumerator RestoreModeDoesNotGrantANewBuildOrInitializeNormalSceneProducers()
        {
            yield return ClearBootstrap();var root=new GameObject("Restore scene guard");root.SetActive(false);
            var bootstrap=root.AddComponent<GameBootstrap>();registry.Seal();SessionRestoreContext context=null;
            try
            {
                context=Restore(bootstrap:bootstrap);yield return SceneManager.LoadSceneAsync("LakeRun");
                yield return null;yield return null;
                Assert.That(Object.FindAnyObjectByType<PlayerController>().State,Is.Null);
                Assert.That(Object.FindAnyObjectByType<LakeBuildProgression>().Ready,Is.False);
                Assert.That(Object.FindAnyObjectByType<LakeRelics>().Ready,Is.False);
                Assert.That(Object.FindAnyObjectByType<RunDirector>().Ready,Is.False);
                Assert.That(context.Run.ElapsedSeconds,Is.EqualTo(27.5));Assert.That(context.Run.Phase,Is.EqualTo(RunPhase.Paused));
                Assert.That(context.RandomStreams.ExportStates().All(s=>s.DrawCount==0),Is.True);
            }
            finally
            {
                // Remove the staged scene first, while its shared bootstrap still exists.
                foreach(var go in SceneManager.GetActiveScene().GetRootGameObjects())Object.DestroyImmediate(go);
                Object.DestroyImmediate(root);context?.Dispose();
            }
        }
        private static IEnumerator ClearBootstrap()
        {if(GameBootstrap.Instance!=null)Object.Destroy(GameBootstrap.Instance.gameObject);yield return null;}

        internal static SaveEnvelope Envelope()
        {
            var e=new SaveEnvelope{ContentRevision=Revision,GeneratorVersion=1,BuildVersion="T012-test",SessionId="a67dba2c-caf6-4da7-9d6a-b0236cd28eef",SaveRevision=1,Generation=1};
            var s=e.Payload;s.SourcePhase=RunPhase.Playing;s.ElapsedSeconds=27.5;s.NextEntityId=2;s.NextAttackOrdinal=1;s.NextEventOrdinal=1;
            s.RandomStreams=new SimulationRandomStreams(42).ExportStates();s.World.Seed=42;s.World.GeneratorVersion=1;s.World.Regions=new[]{new SessionRegion()};
            s.Player.EntityId=1;s.Player.ContentId="pato";s.Player.Health=100;s.Player.MaxHealth=100;s.Player.Breath=100;s.Player.MaxBreath=100;
            s.Player.LastFacingX=1;s.Player.PrimaryAttack.LastFacingX=1;s.Build.PrimaryWeaponId="quack-frontal";
            s.Build.Weapons=new[]{new SessionItem{ContentId="quack-frontal",Level=1}};s.Progression.Level=1;s.Entities=new[]{new SessionIdentityRecord{EntityId=1}};
            return e;
        }
        private sealed class Fake : ISessionSnapshotParticipant
        {
            public string ParticipantId{get;}public SessionRestoreStage RestoreStage{get;}
            private readonly List<string> calls;public bool Applied;
            public Action OnValidate,OnCheck,OnRollback;public Action<SessionRestoreContext> OnRestore;
            public Fake(string id,SessionRestoreStage stage,List<string> calls){ParticipantId=id;RestoreStage=stage;this.calls=calls;}
            public void Export(RunSessionSnapshot target){calls.Add("export:"+ParticipantId);}
            public void Validate(RunSessionSnapshot source){calls.Add("validate:"+ParticipantId);OnValidate?.Invoke();}
            public void Restore(SessionRestoreContext context){calls.Add("restore:"+ParticipantId);Applied=true;OnRestore?.Invoke(context);}
            public void ValidateRestored(SessionRestoreContext context){calls.Add("check:"+ParticipantId);OnCheck?.Invoke();}
            public void Rollback(SessionRestoreContext context){calls.Add("rollback:"+ParticipantId);Applied=false;OnRollback?.Invoke();}
        }
    }
}
#endif
