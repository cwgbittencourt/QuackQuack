#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using QuackQuack.Content.Relics;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Gameplay.Player;
using QuackQuack.Systems.Save;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Run;
using QuackQuack.Platform.Input;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    public sealed class PrimaryBuildSnapshotTests
    {
        [Test] public void ACapacityUpgradeChosenDuringLockDoesNotGrantBreathOrUnlockAtLoad()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                for(int use=0;use<3;use++){if(use>0)for(int i=0;i<16;i++)rig.Tick(false);rig.Player.ActivateQuack();}
                Assert.That(rig.Player.PrimaryAttack.RecoveryLocked,Is.True);float reserve=rig.Player.State.Breath.Current;
                rig.Choose("pulmao-poderoso");Assert.That(rig.Player.State.Breath.Capacity,Is.EqualTo(100));
                using(var r=new PrimaryRoundTrip(rig))
                {
                    var p=r.Adapter.RestoredPlayer;Assert.That(p.State.Breath.Capacity,Is.EqualTo(100));Assert.That(p.State.Breath.Current,Is.EqualTo(reserve));
                    Assert.That(p.PrimaryAttack.RecoveryLocked,Is.True);r.Adapter.RestoredRunner.AutomaticTick=false;p.gameObject.SetActive(true);r.Context.Run.TryResume();
                    rig.Tick(false);p.SendMessage("Update");p.SendMessage("FixedUpdate");
                    Assert.That(p.State.Breath.Capacity,Is.EqualTo(108));Assert.That(p.State.Breath.Current,Is.EqualTo(rig.Player.State.Breath.Current));
                    Assert.That(p.PrimaryAttack.RecoveryLocked,Is.True);
                }
            }
        }
        [Test] public void AFactoryReturningAnExistingActorCannotTransferOrDestroyItsOwnership()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                var source=PrimaryRoundTrip.Capture(rig,Array.Empty<QuackTarget>());
                using(var adapter=PrimaryRoundTrip.CreateAdapter(rig,()=>rig.Player.gameObject))
                {
                    var registry=new SessionSnapshotRegistry(new GameplayEventBus());registry.Register(adapter);registry.Seal(adapter.ParticipantId);
                    Assert.Throws<InvalidOperationException>(()=>registry.Restore(source,"T012-fixture",1,1024,16));
                    Assert.That(rig.Player!=null&&rig.Player.gameObject.activeInHierarchy,Is.True);Assert.That(rig.Player.State,Is.Not.Null);
                    Assert.That(adapter.RestoredRoot,Is.Null);
                }
            }
        }
        [Test] public void ExportPreservesMetadataAlreadyOwnedByTerrainAndEffectParticipants()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                var dto=PrimaryRoundTrip.Capture(rig,Array.Empty<QuackTarget>()).Payload;
                dto.Player.RegionX=3;dto.Player.LastDamageEventOrdinal=7;dto.Player.BaseAttributes.DefinitionId="other-producer";
                using(var a=new PrimaryBuildSnapshotAdapter(rig.Player.Definition,rig.Catalog,rig.Player,rig.Runner,id=>1))a.Export(dto);
                Assert.That(dto.Player.RegionX,Is.EqualTo(3));Assert.That(dto.Player.LastDamageEventOrdinal,Is.EqualTo(7));
                Assert.That(dto.Player.BaseAttributes.DefinitionId,Is.EqualTo("other-producer"));Assert.That(dto.Player.PrimaryAttack,Is.Not.Null);
            }
        }
        [UnityTest] public IEnumerator ConcreteParticipantCapturesAtTheRealStableBoundaryWithoutAcceptingQueuedInput()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            using(var boundary=new SimulationCaptureCoordinator(rig.Run,rig.Player,()=>new SessionClock{ProducerId="test-director"}))
            using(var adapter=new PrimaryBuildSnapshotAdapter(rig.Player.Definition,rig.Catalog,rig.Player,rig.Runner,id=>id==rig.Player.GetInstanceID()?1:throw new ArgumentException()))
            {
                Assert.That(rig.Player.ActivateQuack(),Is.True);rig.Commands.Next=new PlayerCommand(Vector2.left,true);
                var registry=new SessionSnapshotRegistry(rig.Events);registry.Register(adapter);registry.Seal(adapter.ParticipantId);
                var random=new SimulationRandomStreams(42);long draws=rig.Upgrades.ExportRandomState().DrawCount;
                Assert.That(registry.TryCapture(boundary,random,()=>
                {
                    var e=SessionSnapshotRegistryTests.Envelope();e.Payload.SourcePhase=boundary.SourcePhase;e.Payload.ElapsedSeconds=rig.Run.ElapsedSeconds;
                    e.Payload.NextAttackOrdinal=1000000;e.Payload.NextEventOrdinal=1000000;e.SimulationTick=rig.Player.ExportSimulationClock().Tick;return e;
                },"T012-fixture",1),Is.True);
                for(int i=0;i<120&&!boundary.IsFrozen;i++)yield return null;
                Assert.That(boundary.LastFailure,Is.Null);Assert.That(registry.LastFailure,Is.Null);Assert.That(boundary.LastSnapshot,Is.Not.Null);
                Assert.That(boundary.LastSnapshot.Payload.Player.PrimaryAttack.UsesInSequence,Is.EqualTo(1));
                Assert.That(boundary.LastSnapshot.Payload.Player.Breath,Is.EqualTo(60));Assert.That(rig.Activations.Count,Is.EqualTo(1));
                Assert.That(rig.Upgrades.ExportRandomState().DrawCount,Is.EqualTo(draws));
            }
        }
        [Test] public void PlayerHealthInvulnerabilitySlowAndBodyRestoreWithoutGrantingResources()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                rig.Player.State.TakeDamage(30,0,1);rig.Run.Advance(.2);rig.Player.SetEnemySlow(.5f);
                var body=rig.Player.GetComponent<Rigidbody2D>();body.position=new Vector2(-1.25f,2.5f);body.linearVelocity=new Vector2(-2,3);body.rotation=30;
                rig.Player.transform.localScale=new Vector3(1.2f,1.2f,1);
                using(var r=new PrimaryRoundTrip(rig))
                {
                    var p=r.Adapter.RestoredPlayer;Assert.That(p.State.Health,Is.EqualTo(70));Assert.That(p.EnemySlowMultiplier,Is.EqualTo(.5f));
                    Assert.That(p.State.InvulnerableUntil,Is.EqualTo(rig.Player.State.InvulnerableUntil));
                    Assert.That(p.GetComponent<Rigidbody2D>().position,Is.EqualTo(body.position));
                    var paused=p.ExportPrimarySnapshot(id=>1);Assert.That(new Vector2((float)paused.VelocityX,(float)paused.VelocityY),Is.EqualTo(body.linearVelocity));
                    Assert.That(p.transform.localScale,Is.EqualTo(rig.Player.transform.localScale));Assert.That(r.Events,Is.Zero);
                    p.gameObject.SetActive(true);Assert.That(p.GetComponent<Rigidbody2D>().linearVelocity,Is.EqualTo(Vector2.zero),"Loading stays paused.");
                    r.Context.Run.TryResume();Assert.That(p.GetComponent<Rigidbody2D>().linearVelocity,Is.EqualTo(body.linearVelocity),"Explicit resume restores native motion once.");
                }
            }
        }
        [Test] public void HeldCommandsAreSuppressedUntilNeutralAfterRestore()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                var input=new HeldInput{Command=new PlayerCommand(Vector2.right,true,true)};
                using(var r=new PrimaryRoundTrip(rig,input:input))
                {
                    var p=r.Adapter.RestoredPlayer;r.Adapter.RestoredRunner.AutomaticTick=false;r.Adapter.RestoredRoot.SetActive(true);r.Context.Run.TryResume();
                    for(int i=0;i<5;i++){p.SendMessage("Update");p.SendMessage("FixedUpdate");}
                    Assert.That(p.PrimaryAttack.UsesInSequence,Is.Zero);Assert.That(r.Context.Run.IsSimulating,Is.True);Assert.That(r.Events,Is.Zero);
                    Assert.That(p.GetComponent<Rigidbody2D>().linearVelocity,Is.EqualTo(Vector2.zero));
                    input.Command=new PlayerCommand(Vector2.zero);p.SendMessage("Update");
                    input.Command=new PlayerCommand(Vector2.zero,true);p.SendMessage("Update");p.SendMessage("FixedUpdate");
                    Assert.That(p.PrimaryAttack.UsesInSequence,Is.EqualTo(1));
                }
            }
        }
        private sealed class HeldInput:IPlayerInput {public PlayerCommand Command;public PlayerCommand Read()=>Command;}
        [TestCase(InputSource.Keyboard)] [TestCase(InputSource.Gamepad)]
        public void RestoredNativeInputKeepsGameplayContextMenuBlockingAndSuspension(InputSource source)
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            using(var devices=new PrimaryInputDevices())
            using(var input=new UnifiedPlayerInput())
            using(var r=new PrimaryRoundTrip(rig,input:input))
            {
                var p=r.Adapter.RestoredPlayer;r.Adapter.RestoredRunner.AutomaticTick=false;r.Adapter.RestoredRoot.SetActive(true);
                devices.Set(source,false);p.SendMessage("Update");r.Context.Run.TryResume();
                devices.Set(source,true);p.SendMessage("Update");p.SendMessage("FixedUpdate");
                Assert.That(p.PrimaryAttack.UsesInSequence,Is.EqualTo(1));Assert.That(p.HintInputSource,Is.EqualTo(source));
                p.SetMenuInputBlocked(true);devices.Set(source,false);input.Read();devices.Set(source,true);
                Assert.That(input.Read().QuackPressed,Is.False,"A restored input still belongs to the player's menu context.");
                p.SetMenuInputBlocked(false);devices.Set(source,false);input.Read();
                p.SendMessage("OnApplicationPause",true);devices.Set(source,true);
                Assert.That(input.Read().QuackPressed,Is.False,"Application suspension must reach the original adapter.");
                p.SendMessage("OnApplicationPause",false);
            }
        }
        [Test] public void BanishingTheLastCandidateIsPreservedWithoutInventingAUserSkip()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                rig.Upgrades.GenerateOffer("banish-last",new[]{"bolhas"});rig.Upgrades.TryBanish("banish-last","bolhas");
                using(var r=new PrimaryRoundTrip(rig))
                {
                    var dto=new RunSessionSnapshot();r.Adapter.RestoredUpgrades.ExportSnapshot(dto);
                    Assert.That(dto.Build.SkipsUsed,Is.Zero);Assert.That(dto.Build.BanishesRemaining,Is.Zero);
                    Assert.That(dto.Build.ChoiceHistory.Single().BanishedOut,Is.True);
                    r.Context.Run.TryResume();r.Adapter.RestoredUpgrades.GenerateOffer("empty",Array.Empty<string>());r.Adapter.RestoredUpgrades.TrySkip("empty");
                    r.Adapter.RestoredUpgrades.ExportSnapshot(dto);Assert.That(dto.Build.SkipsUsed,Is.EqualTo(1));
                }
            }
        }
        [Test] public void ASecondFailedRestoreCannotDisposeAnAlreadyReadyPrivateSession()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            using(var r=new PrimaryRoundTrip(rig))
            {
                var root=r.Adapter.RestoredRoot;var registry=new SessionSnapshotRegistry(new GameplayEventBus());registry.Register(r.Adapter);registry.Seal(r.Adapter.ParticipantId);
                Assert.Throws<InvalidOperationException>(()=>registry.Restore(r.Envelope,"T012-fixture",1,1024,16));
                Assert.That(r.Adapter.RestoredRoot,Is.SameAs(root));Assert.That(r.Context.IsReady,Is.True);
            }
        }
        [Test] public void MissingProjectileParticipantFailsRatherThanDroppingAnActiveWeaponAttack()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                var e=PrimaryRoundTrip.Capture(rig,Array.Empty<QuackTarget>());e.Payload.Build.Scheduler.ActiveProjectiles=1;
                using(var a=PrimaryRoundTrip.CreateAdapter(rig,PrimaryRoundTrip.Actor))
                {
                    var registry=new SessionSnapshotRegistry(new GameplayEventBus());registry.Register(a);registry.Seal(a.ParticipantId);
                    Assert.Throws<ArgumentException>(()=>registry.Restore(e,"T012-fixture",1,1024,16));Assert.That(a.RestoredRoot,Is.Null);
                    Assert.That(rig.Player.State.Health,Is.EqualTo(100));
                }
            }
        }
        [TestCase(1,false,1)] [TestCase(5,false,3)] [TestCase(5,true,3)]
        public void RoundTripRetainsEvolutionReserveFacingAndCooldownWithoutReplaying(int level,bool evolved,int uses)
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                rig.LevelPrimary(level);if(evolved)rig.Evolve();rig.EquipDamageRelic();rig.Tick(false);
                rig.Commands.Next=new PlayerCommand(Vector2.up);rig.Tick(false);rig.Player.State.Breath.RecoverAtRate(1,1000);
                for(int use=0;use<uses;use++){if(use>0)for(int i=0;i<16;i++)rig.Tick(false);Assert.That(rig.Player.ActivateQuack(),Is.True);}
                using(var restored=new PrimaryRoundTrip(rig))
                {
                    var p=restored.Adapter.RestoredPlayer;var saved=restored.Envelope.Payload;
                    Assert.That(restored.Events,Is.Zero);Assert.That(restored.Context.Run.Phase,Is.EqualTo(RunPhase.Paused));
                    Assert.That(p.gameObject.activeInHierarchy,Is.False);Assert.That(p.QuackFacing,Is.EqualTo(Vector2.up));
                    Assert.That(p.State.Breath.Current,Is.EqualTo(rig.Player.State.Breath.Current));
                    Assert.That(p.PrimaryAttack.RemainingCooldown,Is.EqualTo(rig.Player.PrimaryAttack.RemainingCooldown));
                    Assert.That(p.PrimaryAttack.RecoveryLocked,Is.EqualTo(rig.Player.PrimaryAttack.RecoveryLocked));
                    Assert.That(p.PrimaryAttack.UsesInSequence,Is.EqualTo(uses));Assert.That(p.Relics.Version,Is.EqualTo(rig.Player.Relics.Version));
                    Assert.That(restored.Adapter.RestoredUpgrades.Build.WeaponCapacity,Is.EqualTo(4));
                    Assert.That(restored.Adapter.RestoredUpgrades.Build.PrimaryWeaponId,Is.EqualTo(rig.Build.PrimaryWeaponId));
                    Assert.That(JsonUtility.ToJson(p.ExportSimulationClock()),Is.EqualTo(JsonUtility.ToJson(rig.Player.ExportSimulationClock())));
                    var exported=new RunSessionSnapshot();restored.Adapter.RestoredUpgrades.ExportSnapshot(exported);
                    Assert.That(exported.Build.Changes.Select(c=>c.Kind+":"+c.ItemId+":"+c.PreviousId+":"+c.Level),Is.EqualTo(saved.Build.Changes.Select(c=>c.Kind+":"+c.ItemId+":"+c.PreviousId+":"+c.Level)));
                    Assert.That(exported.Build.Weapons.Select(w=>w.ContentId+":"+w.Level),Is.EqualTo(saved.Build.Weapons.Select(w=>w.ContentId+":"+w.Level)));
                    Assert.That(p.ActivateQuack(),Is.False);restored.Adapter.RestoredRunner.AutomaticTick=false;
                    p.gameObject.SetActive(true);Assert.That(restored.Context.Run.TryResume(),Is.True);
                    for(int i=0;i<600&&!p.QuackReady;i++)
                    {
                        rig.Tick(false);p.ApplyCommand(new PlayerCommand(Vector2.zero));p.SendMessage("FixedUpdate");restored.Context.Run.Advance(Time.fixedDeltaTime);
                        Assert.That(p.State.Breath.Current,Is.EqualTo(rig.Player.State.Breath.Current));
                        Assert.That(p.PrimaryAttack.RecoveryLocked,Is.EqualTo(rig.Player.PrimaryAttack.RecoveryLocked));
                    }
                    Assert.That(p.QuackReady,Is.True);Assert.That(p.ActivateQuack(),Is.True);
                    Assert.That(p.PrimaryAttack.UsesInSequence,Is.EqualTo(rig.Player.PrimaryAttack.UsesInSequence+1));
                }
            }
        }
        [Test] public void OpenOfferPendingLevelsRerollBanishAndRngContinueIdentically()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                var ids=rig.Catalog.Weapons.Select(w=>w.Id).Concat(rig.Catalog.Passives.Select(p=>p.Id)).Concat(rig.Catalog.Evolutions.Select(e=>e.Id)).ToArray();
                rig.Upgrades.InitializeProgression(rig.Run,new[]{2,4,6,8},ids);Assert.That(rig.Upgrades.TryCollectExperience(7),Is.True);
                Assert.That(rig.Upgrades.TryReroll(rig.Upgrades.CurrentOffer.OfferId),Is.True);
                Assert.That(rig.Upgrades.TryBanish(rig.Upgrades.CurrentOffer.OfferId,rig.Upgrades.CurrentOffer.Choices[0]),Is.True);
                using(var restored=new PrimaryRoundTrip(rig))
                {
                    var u=restored.Adapter.RestoredUpgrades;Assert.That(restored.Events,Is.Zero);
                    Assert.That(u.CurrentOffer.Choices,Is.EqualTo(rig.Upgrades.CurrentOffer.Choices));Assert.That(u.PendingLevels,Is.EqualTo(2));
                    restored.Context.Run.TryResume();Assert.That(restored.Context.Run.Phase,Is.EqualTo(RunPhase.ChoosingUpgrade));
                    while(rig.Upgrades.CurrentOffer!=null&&!rig.Upgrades.CurrentOffer.IsClosed)
                    {
                        string id=rig.Upgrades.CurrentOffer.OfferId;Assert.That(u.CurrentOffer.OfferId,Is.EqualTo(id));Assert.That(u.CurrentOffer.Choices,Is.EqualTo(rig.Upgrades.CurrentOffer.Choices));
                        Assert.That(u.TrySkip(id),Is.True);Assert.That(rig.Upgrades.TrySkip(id),Is.True);Assert.That(u.TrySkip(id),Is.False);
                    }
                    Assert.That(u.ExportRandomState().StateBytes,Is.EqualTo(rig.Upgrades.ExportRandomState().StateBytes));
                    Assert.That(u.ExportRandomState().DrawCount,Is.EqualTo(rig.Upgrades.ExportRandomState().DrawCount));Assert.That(u.RerollsRemaining,Is.EqualTo(1));Assert.That(u.BanishRemaining,Is.Zero);
                    var a=new RunSessionSnapshot();var b=new RunSessionSnapshot();u.ExportSnapshot(a);rig.Upgrades.ExportSnapshot(b);
                    Assert.That(JsonUtility.ToJson(a.Progression),Is.EqualTo(JsonUtility.ToJson(b.Progression)));Assert.That(JsonUtility.ToJson(a.Build),Is.EqualTo(JsonUtility.ToJson(b.Build)));
                }
            }
        }
        [Test] public void EmptyPendingOfferRemainsExplicitAndDoesNotResolveOrDrawDuringLoad()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                rig.Upgrades.GenerateOffer("empty",Array.Empty<string>());
                using(var restored=new PrimaryRoundTrip(rig))
                {
                    var u=restored.Adapter.RestoredUpgrades;Assert.That(u.CurrentOffer.OfferId,Is.EqualTo("empty"));Assert.That(u.CurrentOffer.Choices,Is.Empty);Assert.That(u.CurrentOffer.IsClosed,Is.False);
                    Assert.That(restored.Context.RandomStreams.Offers.DrawCount,Is.EqualTo(rig.Upgrades.ExportRandomState().DrawCount));
                    restored.Context.Run.TryResume();Assert.That(u.TrySkip("empty"),Is.True);Assert.That(u.TrySkip("empty"),Is.False);
                }
            }
        }
        [Test] public void SchedulerPreservesSlotOrderAndRemainingTimersWithoutFiringAtLoad()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                rig.Choose("aura-energia");rig.Runner.Advance(.25f);
                using(var restored=new PrimaryRoundTrip(rig))
                {
                    var runner=restored.Adapter.RestoredRunner;Assert.That(JsonUtility.ToJson(runner.ExportSchedule()),Is.EqualTo(JsonUtility.ToJson(rig.Runner.ExportSchedule())));
                    Assert.That(restored.Events,Is.Zero);runner.AutomaticTick=false;restored.Adapter.RestoredRoot.SetActive(true);restored.Context.Run.TryResume();
                    rig.Runner.Advance(.2f);runner.Advance(.2f);Assert.That(JsonUtility.ToJson(runner.ExportSchedule()),Is.EqualTo(JsonUtility.ToJson(rig.Runner.ExportSchedule())));
                }
            }
        }
        [Test] public void StableTargetRebindingPreservesHitAndEventDedupAfterAllActorsExist()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                var target=rig.Target(0);Assert.That(rig.Player.ActivateQuack(),Is.True);
                using(var restored=new PrimaryRoundTrip(rig,new[]{target.Target}))
                {
                    var id=restored.Context.ResolveRuntimeEntity(2);Assert.That(id,Is.Not.EqualTo(target.Target.GetInstanceID()));
                    var system=(QuackSystem)typeof(PlayerController).GetField("quack",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(restored.Adapter.RestoredPlayer);
                    Assert.That(system.TryHit(id,true,false,true,3,2,.6f,2,out _),Is.False,"The target was already hit.");
                    Assert.That(system.TryEmitHitEvents(id,999,1,Vector2.zero),Is.False,"The backend already resolved this hit's events.");
                    Assert.That(restored.Events,Is.Zero);Assert.That(target.Damage.Count,Is.EqualTo(1));
                    var records=system.ExportHits(instance=>instance==id?2:throw new ArgumentException());Assert.That(records[0].HitEmitted,Is.True);
                }
            }
        }
        [TestCase("content")] [TestCase("primary")] [TestCase("cooldown")] [TestCase("history")] [TestCase("rng")]
        public void InvalidSnapshotFailsBeforeFactoryAndDoesNotTouchLiveSource(string defect)
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                var e=PrimaryRoundTrip.Capture(rig,Array.Empty<QuackTarget>());int factories=0;
                if(defect=="content")e.Payload.Build.Weapons[0].ContentId="missing";if(defect=="primary")e.Payload.Build.PrimaryWeaponId="missing";
                if(defect=="cooldown")e.Payload.Player.PrimaryAttack.RemainingCooldown=double.NaN;if(defect=="history")e.Payload.Build.Changes[0].Level=99;
                if(defect=="rng")e.Payload.RandomStreams=Array.Empty<RandomStreamState>();
                using(var adapter=PrimaryRoundTrip.CreateAdapter(rig,()=>{factories++;return PrimaryRoundTrip.Actor();}))
                {
                    var registry=new SessionSnapshotRegistry(new GameplayEventBus());registry.Register(adapter);registry.Seal(adapter.ParticipantId);
                    Assert.Throws<ArgumentException>(()=>registry.Restore(e,"T012-fixture",1,1024,16));
                    Assert.That(factories,Is.Zero);Assert.That(rig.Player.State.Breath.Current,Is.EqualTo(100));Assert.That(adapter.RestoredRoot,Is.Null);
                }
            }
        }
        [Test] public void MissingHitBindingRollsBackThePrivateGraphAndKeepsSourceAlive()
        {
            using(var rig=new PrimaryIntegrationRig(true,true))
            {
                var target=rig.Target(0);rig.Player.ActivateQuack();var e=PrimaryRoundTrip.Capture(rig,new[]{target.Target});
                using(var adapter=PrimaryRoundTrip.CreateAdapter(rig,PrimaryRoundTrip.Actor))
                {
                    var registry=new SessionSnapshotRegistry(new GameplayEventBus());registry.Register(adapter);registry.Seal(adapter.ParticipantId);
                    Assert.Throws<ArgumentException>(()=>registry.Restore(e,"T012-fixture",1,1024,16));Assert.That(adapter.RestoredRoot,Is.Null);Assert.That(rig.Player.State,Is.Not.Null);
                }
            }
        }
    }
    internal sealed class PrimaryRoundTrip : IDisposable
    {
        public readonly PrimaryBuildSnapshotAdapter Adapter;public readonly SaveEnvelope Envelope;public readonly SessionRestoreContext Context;
        private readonly TargetBindings links;public int Events;
        public static GameObject Actor(){var result=new GameObject("T021 private actor");result.SetActive(false);return result;}
        public static PrimaryBuildSnapshotAdapter CreateAdapter(PrimaryIntegrationRig rig,Func<GameObject> factory,IPlayerInput input=null)
            =>new PrimaryBuildSnapshotAdapter(rig.Player.Definition,rig.Catalog,relicCatalog:PrimaryIntegrationRig.Load<PrototypeRelicCatalog>("Relics/PrototypeRelicCatalog.asset"),createPlayer:factory,restoreInput:input);
        public static SaveEnvelope Capture(PrimaryIntegrationRig rig,QuackTarget[] targets)
        {
            var map=new Dictionary<int,long>{{rig.Player.GetInstanceID(),1}};for(int i=0;i<targets.Length;i++)map.Add(targets[i].GetInstanceID(),i+2);
            var e=SessionSnapshotRegistryTests.Envelope();var s=e.Payload;s.SourcePhase=rig.Run.Phase;s.ResumePhase=rig.Run.ResumePhase;s.ElapsedSeconds=rig.Run.ElapsedSeconds;
            s.NextEntityId=targets.Length+2;s.NextAttackOrdinal=1000000;s.NextEventOrdinal=1000000;s.Entities=map.Values.Select(id=>new SessionIdentityRecord{EntityId=id}).ToArray();
            using(var adapter=new PrimaryBuildSnapshotAdapter(rig.Player.Definition,rig.Catalog,rig.Player,rig.Runner,id=>map[id]))adapter.Export(s);
            e.SimulationTick=s.Player.SimulationTick;RunSessionSchema.ValidateDomain(e,"T012-fixture",1);return e;
        }
        public PrimaryRoundTrip(PrimaryIntegrationRig rig,QuackTarget[] targets=null,IPlayerInput input=null)
        {
            targets=targets??Array.Empty<QuackTarget>();Envelope=Capture(rig,targets);Adapter=CreateAdapter(rig,Actor,input);
            var events=new GameplayEventBus();events.Combat+=_=>Events++;events.Presentation+=_=>Events++;
            var registry=new SessionSnapshotRegistry(events);registry.Register(Adapter);
            if(targets.Length>0){links=new TargetBindings(targets.Length);registry.Register(links);registry.Seal(Adapter.ParticipantId,links.ParticipantId);}else registry.Seal(Adapter.ParticipantId);
            Context=registry.Restore(Envelope,"T012-fixture",1,1024,16);
        }
        public void Dispose()
        {
            var root=Adapter.RestoredRoot;var other=links?.Root;Context?.Dispose();Adapter.Dispose();if(root!=null)Object.DestroyImmediate(root);if(other!=null)Object.DestroyImmediate(other);
        }
        private sealed class TargetBindings : ISessionSnapshotParticipant,IDisposable
        {
            public string ParticipantId=>"target-links";public SessionRestoreStage RestoreStage=>SessionRestoreStage.Actors;
            private readonly int count;public GameObject Root;public TargetBindings(int count){this.count=count;}
            public void Export(RunSessionSnapshot target){}public void Validate(RunSessionSnapshot source){}
            public void Restore(SessionRestoreContext context)
            {
                Root=Actor();context.Own(this);for(int i=0;i<count;i++){var child=new GameObject("Restored target");child.transform.SetParent(Root.transform);var t=child.AddComponent<QuackTarget>();context.BindRuntimeEntity(i+2,t.GetInstanceID());}
            }
            public void ValidateRestored(SessionRestoreContext context){}public void Rollback(SessionRestoreContext context)=>Dispose();
            public void Dispose(){if(Root!=null){Object.Destroy(Root);Root=null;}}
        }
    }
}
#endif
