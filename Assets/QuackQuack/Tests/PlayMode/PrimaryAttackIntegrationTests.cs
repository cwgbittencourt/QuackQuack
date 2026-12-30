#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using QuackQuack.Content.Catalogs;
using QuackQuack.Content.Characters;
using QuackQuack.Content.Relics;
using QuackQuack.Content.Weapons;
using QuackQuack.Content.Passives;
using QuackQuack.Content.Enemies;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Gameplay.Player;
using QuackQuack.Gameplay.Enemies;
using QuackQuack.Gameplay.Weapons;
using QuackQuack.Platform.Input;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Pooling;
using QuackQuack.Systems.Upgrades;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    public class PrimaryAttackIntegrationTests
    {
        private PrimaryIntegrationRig rig;
        [SetUp] public void SetUp()
        {
            var state=typeof(BreathSystem).Assembly.GetType("QuackQuack.Core.Combat.PrimaryAttackState",false);
            Assert.That(state,Is.Not.Null,"T017_PENDING: manual primary state/resolver is not implemented. T015 defines integration contracts only.");
            Assert.That(typeof(PlayerController).GetProperty("PrimaryAttack")?.PropertyType,Is.EqualTo(state),"T017_PENDING: PlayerController.PrimaryAttack must expose its live state.");
            Assert.That(typeof(PlayerController).GetProperty("PrimaryAttackCost")?.PropertyType,Is.EqualTo(typeof(float)),"T017_PENDING: expose the resolved authored cost.");
            Assert.That(typeof(WeaponRunner).GetProperty("PrimaryWeaponId")?.PropertyType,Is.EqualTo(typeof(string)),"T017_PENDING: bind the manual role explicitly to the runner.");
            rig=new PrimaryIntegrationRig(true);
            Assert.That(typeof(PlayerController).GetProperty("PrimaryAttack").GetValue(rig.Player),Is.Not.Null,"T017_CONTRACT: initialize the manual state before consuming commands.");
        }
        [TearDown] public void TearDown(){rig?.Dispose();rig=null;}
        private object State=>typeof(PlayerController).GetProperty("PrimaryAttack").GetValue(rig.Player);
        private T StateValue<T>(string name)
        {var member=State.GetType().GetProperty(name);Assert.That(member,Is.Not.Null,"T017_CONTRACT: "+name);return (T)member.GetValue(State);}
        private float Cost=>(float)typeof(PlayerController).GetProperty("PrimaryAttackCost").GetValue(rig.Player);
        [Test] public void SnapshotRoundTripKeepsTheFourthPositiveUseWithoutInventingAPenalty()
        {
            rig.Dispose();rig=new PrimaryIntegrationRig(true,true);
            for(int i=0;i<5;i++)rig.Choose("pulmao-poderoso");rig.Tick(false);rig.Player.State.Breath.RecoverAtRate(1,1000);
            for(int use=0;use<3;use++){if(use>0)for(int i=0;i<16;i++)rig.Tick(false);Assert.That(rig.Player.ActivateQuack(),Is.True);}
            for(int i=0;i<16;i++)rig.Tick(false);rig.Player.State.Breath.RecoverAtRate(1,30);
            Assert.That(rig.Player.ActivateQuack(),Is.True);Assert.That(rig.Player.State.Breath.Current,Is.GreaterThan(0));
            using(var restored=new PrimaryRoundTrip(rig))
            {
                Assert.That(restored.Adapter.RestoredPlayer.PrimaryAttack.UsesInSequence,Is.EqualTo(4));
                Assert.That(restored.Adapter.RestoredPlayer.PrimaryAttack.RecoveryLocked,Is.False);
                Assert.That(restored.Adapter.RestoredPlayer.State.Breath.Current,Is.EqualTo(rig.Player.State.Breath.Current));
                Assert.That(restored.Events,Is.Zero);
            }
        }
        private void Pulse(InputSource source=InputSource.Keyboard)
        {rig.Commands.Next=new PlayerCommand(Vector2.zero,true,source:source);rig.Tick();}
        private void Ready()
        {
            for(int i=0;i<2000&&!rig.Player.QuackReady;i++)rig.Tick();
            Assert.That(rig.Player.QuackReady,Is.True,"Authored profile must recover within the bounded test window.");
            Assert.That(StateValue<double>("RemainingCooldown"),Is.EqualTo(0).Within(1e-9));Assert.That(StateValue<bool>("RecoveryLocked"),Is.False);
        }

        [TestCase(InputSource.Keyboard)] [TestCase(InputSource.Gamepad)] [TestCase(InputSource.Touch)]
        public void CommonCommandEmitsOneWaveAndOneChargePerEdge(InputSource source)
        {
            rig.Target(0);float before=rig.Player.State.Breath.Current;
            Pulse(source);
            Assert.That(rig.Activations.Count,Is.EqualTo(1));Assert.That(rig.Consumptions.Count,Is.EqualTo(1));
            Assert.That(rig.Player.State.Breath.Current,Is.EqualTo(before-Cost).Within(0.001f));
            Assert.That(StateValue<int>("UsesInSequence"),Is.EqualTo(1));
            Assert.That(rig.Player.QuackReady,Is.False);
            Assert.That(rig.Activations[0].CorrelationId,Is.EqualTo(rig.Consumptions[0].CorrelationId));
            Assert.That(rig.Activations[0].Direction,Is.EqualTo(Vector2.right));
            Assert.That(rig.Activations[0].ConeAngle,Is.EqualTo(rig.Definition.ConeAngle));
            Assert.That(rig.Activations[0].Amount,Is.EqualTo(rig.Stats.Range));
            Assert.That(rig.Activations[0].Enhanced,Is.True);
            for(int i=0;i<5;i++)rig.Tick();Assert.That(rig.Activations.Count,Is.EqualTo(1));
        }

        [TestCase(InputSource.Keyboard)] [TestCase(InputSource.Gamepad)]
        public void HoldingTheRealAdapterButtonPastCooldownDoesNotEmitAnotherWave(InputSource source)
        {
            using(var devices=new PrimaryInputDevices())using(var input=new UnifiedPlayerInput())
            {
                rig.Commands.Upstream=input;devices.Set(source,false);rig.Tick();devices.Set(source,true);rig.Tick();
                Assert.That(rig.Activations.Count,Is.EqualTo(1));
                Assert.That(rig.Player.QuackReady,Is.False);
                for(int i=0;i<2000&&!rig.Player.QuackReady;i++){InputSystem.Update();rig.Tick();}
                Assert.That(rig.Player.QuackReady,Is.True);Assert.That(StateValue<double>("RemainingCooldown"),Is.EqualTo(0).Within(1e-9));
                Assert.That(StateValue<bool>("RecoveryLocked"),Is.False);Assert.That(rig.Activations.Count,Is.EqualTo(1));Assert.That(rig.Consumptions.Count,Is.EqualTo(1));
                devices.Set(source,false);rig.Tick();devices.Set(source,true);rig.Tick();Assert.That(rig.Activations.Count,Is.EqualTo(2));
            }
        }

        [TestCase(1,false)] [TestCase(5,false)] [TestCase(5,true)]
        public void AcceptedFeedbackCapturesEffectiveSectorWithoutReapplyingBonuses(int level,bool evolved)
        {
            rig.LevelPrimary(level);if(evolved)rig.Evolve();rig.EquipDamageRelic();
            Assert.That(rig.Player.ActivateQuack(),Is.True);
            var accepted=rig.Activations.Single();
            Assert.That(accepted.Amount,Is.EqualTo(rig.Stats.Range));
            Assert.That(accepted.ConeAngle,Is.EqualTo(rig.Definition.ConeAngle));
            Assert.That(accepted.Direction,Is.EqualTo(Vector2.right));Assert.That(accepted.Enhanced,Is.True);
            var snapshot=rig.Player.Snapshot();Assert.That(snapshot.RecoveryThreshold,Is.EqualTo(.75f));
            Assert.That(snapshot.RecoveryLocked,Is.False);
        }
        [TestCase(0f,false)] [TestCase(25f,true)]
        public void FourthAttackWithLungLocksOnlyIfItsActualReserveIsDepleted(float extraRecovery,bool remainsPositive)
        {
            var lung=rig.Catalog.Passives.Single(p=>p.Attribute==PassiveAttribute.BreathCapacity);
            for(int i=0;i<5;i++)rig.Choose(lung.Id);
            rig.Tick();rig.Player.State.Breath.RecoverAtRate(1,float.MaxValue);
            Assert.That(rig.Player.State.Breath.Capacity,Is.EqualTo(140));Assert.That(Cost,Is.EqualTo(40));
            for(int i=0;i<3;i++)
            {
                Assert.That(rig.Player.ActivateQuack(),Is.True);
                Assert.That(rig.Player.PrimaryAttack.RecoveryLocked,Is.False);
                for(int step=0;step<16;step++)rig.Tick();
            }
            rig.Player.State.Breath.RecoverAtRate(1,extraRecovery);
            Assert.That(rig.Player.ActivateQuack(),Is.True);
            Assert.That(rig.Player.State.Breath.Current>0,Is.EqualTo(remainsPositive));
            Assert.That(rig.Player.PrimaryAttack.RecoveryLocked,Is.EqualTo(!remainsPositive));
            Assert.That(rig.Activations.Count,Is.EqualTo(4));Assert.That(rig.Consumptions.Count,Is.EqualTo(4));
        }

        [TestCase(InputSource.Keyboard)] [TestCase(InputSource.Gamepad)]
        public void LockedPrimarySignalsEachNewRejectedEdgeWithoutChargingOrEmittingAnAttack(InputSource source)
        {
            int denied=0;rig.Player.QuackRecoveryDenied+=()=>denied++;
            for(int i=0;i<3;i++){Ready();Pulse();}
            Assert.That(rig.Player.PrimaryAttack.RecoveryLocked,Is.True);
            using(var devices=new PrimaryInputDevices())using(var input=new UnifiedPlayerInput())
            {
                rig.Commands.Upstream=input;devices.Set(source,false);rig.Tick();
                float before=rig.Player.State.Breath.Current;
                devices.Set(source,true);rig.Tick();Assert.That(denied,Is.EqualTo(1));
                Assert.That(rig.Player.State.Breath.Current,Is.GreaterThanOrEqualTo(before));
                for(int i=0;i<20;i++){InputSystem.Update();rig.Tick();}
                Assert.That(denied,Is.EqualTo(1),"Held input must not retrigger the warning.");
                devices.Set(source,false);rig.Tick();devices.Set(source,true);rig.Tick();
                Assert.That(denied,Is.EqualTo(2));Assert.That(rig.Activations.Count,Is.EqualTo(3));Assert.That(rig.Consumptions.Count,Is.EqualTo(3));
                rig.Run.TryTransition(RunPhase.Paused);Assert.That(rig.Player.ActivateQuack(),Is.False);Assert.That(denied,Is.EqualTo(2));
            }
        }

        [UnityTest] public IEnumerator NativePlayerLoopConsumesAQueuedEdgeOnlyOnce()
        {
            yield return null; // Let native Awake/OnEnable/Start settle before delivering the edge.
            rig.Commands.Next=new PlayerCommand(Vector2.zero,true);
            for(int i=0;i<12&&rig.Activations.Count==0;i++)yield return new WaitForFixedUpdate();
            Assert.That(rig.Activations.Count,Is.EqualTo(1));
            for(int i=0;i<4;i++)yield return new WaitForFixedUpdate();
            Assert.That(rig.Activations.Count,Is.EqualTo(1));Assert.That(rig.Consumptions.Count,Is.EqualTo(1));
        }

        [TestCase(0f,true)] [TestCase(180f,false)] [TestCase(90f,false)] [TestCase(-90f,false)]
        public void DamageIsRestrictedToTheActualForwardSector(float angle,bool hit)
        {
            var target=rig.Target(angle);Assert.That(rig.Player.ActivateQuack(),Is.True);
            Assert.That(target.Damage.Count,Is.EqualTo(hit?1:0));Assert.That(target.Controls.Count,Is.EqualTo(hit?1:0));
        }
        [TestCase(true)] [TestCase(false)]
        public void AuthoredConeBoundaryExcludesTheOutsideTarget(bool inside)
        {
            float angle=rig.Definition.ConeAngle*0.5f+(inside?-2:2);var target=rig.Target(angle);
            Assert.That(rig.Player.ActivateQuack(),Is.True);Assert.That(target.Damage.Count,Is.EqualTo(inside?1:0));
        }
        [Test] public void FrontTargetBeyondEffectiveRangeReceivesNoDamageOrControl()
        {
            var target=rig.Target(0);target.Target.transform.position=rig.Player.transform.position+Vector3.right*(rig.Stats.Range+0.1f);Physics2D.SyncTransforms();
            Assert.That(rig.Player.ActivateQuack(),Is.True);Assert.That(target.Damage,Is.Empty);Assert.That(target.Controls,Is.Empty);
        }
        [Test] public void TerrainBlocksTheFrontalDamageAndControl()
        {
            var target=rig.Target(0);var wall=new GameObject("T017 terrain wall");wall.layer=8;
            try
            {
                wall.transform.position=rig.Player.transform.position+Vector3.right*rig.Stats.Range*0.25f;
                wall.AddComponent<BoxCollider2D>();Physics2D.SyncTransforms();
                Assert.That(rig.Player.ActivateQuack(),Is.True);
                Assert.That(target.Damage,Is.Empty);Assert.That(target.Controls,Is.Empty);
            }
            finally{Object.DestroyImmediate(wall);}
        }
        [Test] public void ExceedingTheIdentityBudgetRejectsBeforeChargingOrPublishingAPartialWave()
        {
            var targets=new List<PrimaryIntegrationRig.Receiver>();
            for(int i=0;i<513;i++)targets.Add(rig.Target(0));
            float breath=rig.Player.State.Breath.Current;
            Assert.Throws<InvalidOperationException>(()=>rig.Player.ActivateQuack());
            Assert.That(rig.Player.State.Breath.Current,Is.EqualTo(breath));
            Assert.That(rig.Player.PrimaryAttack.UsesInSequence,Is.Zero);
            Assert.That(rig.Activations,Is.Empty);Assert.That(rig.Consumptions,Is.Empty);
            foreach(var target in targets){Assert.That(target.Damage,Is.Empty);Assert.That(target.Controls,Is.Empty);}
        }
        [Test] public void StoppingPreservesTheLastValidFacing()
        {
            rig.Commands.Next=new PlayerCommand(Vector2.left);rig.Tick();rig.Commands.Next=new PlayerCommand(Vector2.zero);rig.Tick();
            var front=rig.Target(180);var rear=rig.Target(0);Pulse();
            Assert.That(front.Damage.Count,Is.EqualTo(1));Assert.That(rear.Damage,Is.Empty);
        }
        [Test] public void MultipleCollidersAndSubsequentTicksDoNotApplyTheSameWaveTwice()
        {
            var target=rig.Target(0);target.Target.gameObject.AddComponent<BoxCollider2D>().isTrigger=true;Physics2D.SyncTransforms();
            Pulse();for(int i=0;i<40;i++)rig.Tick();
            Assert.That(target.Damage.Count,Is.EqualTo(1));Assert.That(target.Controls.Count,Is.EqualTo(1));Assert.That(rig.Activations.Count,Is.EqualTo(1));
        }

        [TestCase(200)] [TestCase(400)]
        public void DenseTargetsWithTwoCollidersAreNotSilentlyLostOrHitTwice(int count)
        {
            var targets=new List<PrimaryIntegrationRig.Receiver>();
            for(int i=0;i<count;i++)
            {
                var target=rig.Target(0);var extra=target.Target.gameObject.AddComponent<BoxCollider2D>();extra.isTrigger=true;extra.size=Vector2.one*0.02f;targets.Add(target);
            }
            Physics2D.SyncTransforms();Assert.That(rig.Player.ActivateQuack(),Is.True);
            foreach(var target in targets){Assert.That(target.Damage.Count,Is.EqualTo(1));Assert.That(target.Controls.Count,Is.EqualTo(1));}
            Assert.That(rig.Activations.Count,Is.EqualTo(1));Assert.That(rig.Consumptions.Count,Is.EqualTo(1));
        }

        [Test] public void RecycledEnemyBetweenQueryAndResolutionDoesNotReceiveThePreviousLeaseHit()
        {
            using(var pools=new PoolService())
            {
                var definition=PrimaryIntegrationRig.Load<EnemyDefinition>("Enemies/Prototype/formiga.asset");
                PooledEnemy.RegisterPool(pools,definition);
                Vector2 position=rig.Player.transform.position+Vector3.right;
                var enemy=PooledEnemy.Spawn(pools,definition,rig.Run,rig.Events,rig.Player.transform,position,_=>{});
                var target=enemy.GetComponent<QuackTarget>();
                target.BindCombat(()=>enemy.State.Health,(amount,source,tick,attacker)=>enemy.TakeDamage(enemy.LeaseId,amount,source,tick),(push,interruption)=>{});
                long previousLease=enemy.LeaseId;
                rig.Events.Combat+=e=>
                {
                    if(e.Type!=CombatEventType.QuackActivated)return;
                    Assert.That(enemy.Despawn(previousLease),Is.True);
                    var replacement=PooledEnemy.Spawn(pools,definition,rig.Run,rig.Events,rig.Player.transform,position,_=>{});
                    Assert.That(replacement,Is.SameAs(enemy));
                    Assert.That(replacement.LeaseId,Is.Not.EqualTo(previousLease));
                };
                Physics2D.SyncTransforms();
                Assert.That(rig.Player.ActivateQuack(),Is.True);
                Assert.That(enemy.State.Health,Is.EqualTo(definition.Health));
                Assert.That(rig.Combat.Count(e=>e.Type==CombatEventType.DamageApplied),Is.Zero);
                Assert.That(rig.Consumptions.Count,Is.EqualTo(1));
            }
        }

        [TestCase(1)] [TestCase(5)]
        public void DamagePassivesAndRelicsAreAppliedOnceWithoutAddingTheOldCircularDamage(int level)
        {
            rig.LevelPrimary(level);
            foreach(var passive in rig.Catalog.Passives.Where(p=>p.Attribute==PassiveAttribute.Damage))rig.Choose(passive.Id);
            rig.EquipDamageRelic();var target=rig.Target(0);float before=rig.Player.State.Breath.Current;
            float expected=rig.Stats.Damage*rig.Player.Definition.Quack.FullMultiplier;
            Assert.That(rig.Player.ActivateQuack(),Is.True);rig.Runner.Advance(20);
            Assert.That(target.Damage.Count,Is.EqualTo(1));Assert.That(target.Damage[0],Is.EqualTo(expected).Within(0.001f));
            Assert.That(rig.Player.State.Breath.Current,Is.EqualTo(before-Cost).Within(0.001f));
            Assert.That(rig.Activations.Count,Is.EqualTo(1));Assert.That(rig.Consumptions.Count,Is.EqualTo(1));
        }
        [TestCase(true,true)] [TestCase(true,false)] [TestCase(false,true)]
        public void MigratedPushAndEligibleInterruptionStayInFront(bool front,bool interruptible)
        {
            var target=rig.Target(front?0:180);target.Target.Interruptible=interruptible;
            Assert.That(rig.Player.ActivateQuack(),Is.True);
            Assert.That(target.Controls.Count,Is.EqualTo(front?1:0));
            if(front)
            {
                var q=rig.Player.Definition.Quack;Assert.That(target.Controls[0].magnitude,Is.EqualTo(q.Push*q.FullMultiplier).Within(0.001f));
                Assert.That(target.Interruptions[0],Is.EqualTo(interruptible?q.Interruption*q.FullMultiplier:0).Within(0.001f));
                Assert.That(target.Controls[0].x,Is.GreaterThan(0));
            }
        }
        [TestCase(true,true,true,true)] [TestCase(false,true,true,false)]
        [TestCase(true,false,true,false)] [TestCase(true,true,false,false)]
        public void ReflectionRequiresFrontLightAndReflectable(bool front,bool light,bool reflectable,bool expected)
        {
            var target=rig.Target(front?0:180);target.Target.IsProjectile=true;target.Target.Light=light;target.Target.Reflectable=reflectable;
            Assert.That(rig.Player.ActivateQuack(),Is.True);Assert.That(target.Target.Reflected,Is.EqualTo(expected));
            Assert.That(rig.Combat.Count(e=>e.Type==CombatEventType.ProjectileReflected),Is.EqualTo(expected?1:0));
            if(expected)Assert.That(target.Target.Velocity.magnitude,Is.EqualTo(rig.Player.Definition.Quack.ReflectionSpeed).Within(0.001f));
        }
        [TestCase(false)] [TestCase(true)]
        public void NeitherPrimaryNorItsEvolutionIsScheduledAutomatically(bool evolved)
        {
            if(evolved)rig.Evolve();var target=rig.Target(0);
            for(int i=0;i<300;i++)rig.Tick();
            Assert.That(target.Damage,Is.Empty);Assert.That(rig.Activations,Is.Empty);Assert.That(rig.Consumptions,Is.Empty);
            Pulse();Assert.That(target.Damage.Count,Is.EqualTo(1));Assert.That(rig.Activations.Count,Is.EqualTo(1));
        }
        [Test] public void ExcludingThePrimaryDoesNotDisableOtherAutomaticWeapons()
        {
            var target=rig.Target(0);target.Target.transform.position=rig.Player.transform.position+Vector3.right*0.1f;Physics2D.SyncTransforms();
            Assert.That(rig.Build.TryAddWeapon("aura-energia"),Is.True);rig.Runner.Advance(0);
            Assert.That(target.Damage.Count,Is.EqualTo(1));Assert.That(rig.Activations,Is.Empty);
            Pulse();Assert.That(target.Damage.Count,Is.EqualTo(2));Assert.That(rig.Activations.Count,Is.EqualTo(1));Assert.That(rig.Consumptions.Count,Is.EqualTo(1));
        }
        [Test] public void EvolutionKeepsManualSequenceAndCooldownWithItsPassiveAndRelic()
        {
            rig.LevelPrimary(5);rig.Choose(rig.Recipe.RequiredPassive.Id);rig.EquipDamageRelic();var target=rig.Target(0);
            Pulse();object state=State;int uses=StateValue<int>("UsesInSequence");double cooldown=StateValue<double>("RemainingCooldown");
            rig.Choose(rig.Recipe.Id);
            Assert.That(State,Is.SameAs(state));Assert.That(StateValue<int>("UsesInSequence"),Is.EqualTo(uses));
            Assert.That(StateValue<double>("RemainingCooldown"),Is.EqualTo(cooldown));
            rig.Runner.Advance(20);Assert.That(rig.Activations.Count,Is.EqualTo(1));
            Ready();Assert.That(rig.Activations.Count,Is.EqualTo(1));rig.Player.State.Breath.RecoverAtRate(1,float.MaxValue);
            float expected=rig.Stats.Damage*rig.Player.Definition.Quack.FullMultiplier;Pulse();Assert.That(rig.Activations.Count,Is.EqualTo(2));
            Assert.That(target.Damage.Last(),Is.EqualTo(expected).Within(0.001f));
            Assert.That(StateValue<int>("UsesInSequence"),Is.EqualTo(uses+1));
        }
        [Test] public void CapacityAndRecoveryPassivesRecomputeWithoutRefillOrStacking()
        {
            var capacity=rig.Catalog.Passives.Single(p=>p.Attribute==PassiveAttribute.BreathCapacity);
            var recovery=rig.Catalog.Passives.Single(p=>p.Attribute==PassiveAttribute.BreathRecovery);
            for(int i=0;i<5;i++){rig.Choose(capacity.Id);rig.Choose(recovery.Id);}
            float before=rig.Player.State.Breath.Current;var expected=rig.Upgrades.ResolvePlayerAttributes(rig.Player.Definition,TerrainType.Land,rig.Player.Relics);
            rig.Run.TryTransition(RunPhase.Paused);rig.Tick();Assert.That(rig.Player.State.Breath.Current,Is.EqualTo(before));
            rig.Run.TryResume();rig.Tick();Assert.That(rig.Player.State.Breath.Capacity,Is.EqualTo(expected.BreathCapacity).Within(0.001f));
            Assert.That(rig.Player.State.Breath.Current,Is.EqualTo(Mathf.Min(expected.BreathCapacity,before+expected.BreathRecovery*Time.fixedDeltaTime)).Within(0.001f));
            for(int i=0;i<10;i++)rig.Tick();Assert.That(rig.Player.State.Breath.Capacity,Is.EqualTo(expected.BreathCapacity).Within(0.001f));
        }
        [Test] public void BuildRecompositionDoesNotReplaceTheLockedPrimaryState()
        {
            for(int i=0;i<3;i++){Ready();Pulse();}Assert.That(StateValue<bool>("RecoveryLocked"),Is.True);object state=State;
            rig.Player.State.Breath.TryConsume(rig.Player.State.Breath.Capacity,out _);
            rig.Choose(rig.Catalog.Passives.Single(p=>p.Attribute==PassiveAttribute.BreathCapacity).Id);
            Assert.That(State,Is.SameAs(state));Assert.That(StateValue<int>("UsesInSequence"),Is.EqualTo(3));
            rig.Tick();Assert.That(StateValue<bool>("RecoveryLocked"),Is.True);Assert.That(rig.Player.ActivateQuack(),Is.False);
        }
        [TestCase(false)] [TestCase(true)]
        public void ClosingPauseOrConfirmingAnUpgradeDoesNotReplayAQueuedQuack(bool upgrade)
        {
            if(upgrade)
            {
                string id=rig.Catalog.Passives[0].Id;var offer=rig.Upgrades.GenerateOffer("confirmation-edge",new[]{id});Assert.That(offer,Is.Not.Null);
                rig.Commands.Next=new PlayerCommand(Vector2.zero,true,source:InputSource.Gamepad);
                Assert.That(rig.Upgrades.TryConfirm(offer.OfferId,id),Is.True);
            }
            else {rig.Run.TryTransition(RunPhase.Paused);rig.Player.ApplyCommand(new PlayerCommand(Vector2.zero,true));rig.Run.TryResume();}
            rig.Tick();Assert.That(rig.Activations,Is.Empty);Assert.That(rig.Consumptions,Is.Empty);
            Pulse();Assert.That(rig.Activations.Count,Is.EqualTo(1));
        }
    }

    public class PrimaryIntegrationFixtureTests
    {
        [Test] public void ProductionCatalogAndEvolutionUsedByTheFixtureAreValid()
        {
            var catalog=PrimaryIntegrationRig.Load<PrototypeBuildCatalog>("Catalogs/PrototypeBuildCatalog.asset");
            Assert.That(catalog.IsValid(out var reason),Is.True,reason);
            Assert.That(catalog.Weapons.Single(w=>w.Id==PrimaryIntegrationRig.Primary).Behavior,Is.EqualTo(WeaponBehavior.FrontalQuack));
            Assert.That(catalog.Evolutions.Single(e=>e.BaseWeapon.Id==PrimaryIntegrationRig.Primary).ResultWeapon.Id,Is.EqualTo("quack-supersonico"));
        }
        [Test] public void LegacyControllerAndTargetBindingVerifyTheHarnessWithoutFutureState()
        {
            using(var rig=new PrimaryIntegrationRig(false))
            {
                var target=rig.Target(0);float before=rig.Player.State.Breath.Current;
                rig.Commands.Next=new PlayerCommand(Vector2.zero,true);rig.Tick(false);
                Assert.That(rig.Activations.Count,Is.EqualTo(1));Assert.That(target.Damage.Count,Is.EqualTo(1));
                Assert.That(target.Damage[0],Is.GreaterThan(0));Assert.That(rig.Player.State.Breath.Current,Is.LessThan(before));
            }
        }
        [TestCase(InputSource.Keyboard)] [TestCase(InputSource.Gamepad)]
        public void RealInputDevicesProduceOneEdgeWhileHeldAndAnotherAfterRelease(InputSource source)
        {
            using(var devices=new PrimaryInputDevices())using(var input=new UnifiedPlayerInput())
            {
                devices.Set(source,false);input.Read();devices.Set(source,true);Assert.That(input.Read().QuackPressed,Is.True);
                for(int i=0;i<6;i++){InputSystem.Update();Assert.That(input.Read().QuackPressed,Is.False);}
                devices.Set(source,false);input.Read();devices.Set(source,true);Assert.That(input.Read().QuackPressed,Is.True);
            }
        }
    }

    internal sealed class PrimaryIntegrationRig : IDisposable
    {
        public const string Primary="quack-frontal";
        public readonly PrototypeBuildCatalog Catalog;
        public readonly BuildState Build;
        public readonly RunState Run=new RunState(42);
        public readonly PlayerController Player;
        public readonly WeaponRunner Runner;
        public readonly UpgradeSystem Upgrades;
        public readonly ForwardInput Commands=new ForwardInput();
        public readonly List<CombatEvent> Combat=new List<CombatEvent>();
        public readonly List<PresentationEvent> Presentation=new List<PresentationEvent>();
        public readonly GameplayEventBus Events=new GameplayEventBus();
        private readonly GameObject root;
        private readonly CharacterDefinition character;
        private readonly PoolService pools=new PoolService();
        private int offers;
        public List<CombatEvent> Activations=>Combat.Where(e=>e.Type==CombatEventType.QuackActivated).ToList();
        public List<PresentationEvent> Consumptions=>Presentation.Where(e=>e.Type==PresentationEventType.BreathConsumed).ToList();
        public EvolutionDefinition Recipe=>Catalog.Evolutions.Single(e=>e.BaseWeapon.Id==Primary);
        public WeaponDefinition Definition=>Catalog.GetAllWeapons().Single(w=>Build.Weapons.ContainsKey(w.Id));
        public EffectiveAttributes Stats=>Upgrades.ResolveWeaponAttributes(Definition,Build.Weapons[Definition.Id],TerrainType.Land,Player.Relics);
        public PrimaryIntegrationRig(bool manual,bool reserved=false)
        {
            Build=reserved?new BuildState(Primary):new BuildState();
            try
            {
            Catalog=Load<PrototypeBuildCatalog>("Catalogs/PrototypeBuildCatalog.asset");Assert.That(Catalog.IsValid(out var reason),Is.True,reason);
            character=Object.Instantiate(Load<CharacterDefinition>("Characters/Pato.asset"));
            if(!reserved)Assert.That(Build.TryAddWeapon(Primary),Is.True);Run.TryTransition(RunPhase.Playing);
            Upgrades=new UpgradeSystem(42,Build,Catalog.GetAllWeapons(),Catalog.Passives,Catalog.Evolutions);Upgrades.BindRun(Run);
            root=new GameObject("T015 component integration");var playerRoot=new GameObject("Pato");playerRoot.transform.SetParent(root.transform);playerRoot.SetActive(false);
            Player=playerRoot.AddComponent<PlayerController>();Player.Upgrades=Upgrades;
            var bus=Events;bus.Combat+=Combat.Add;bus.Presentation+=Presentation.Add;
            Player.Initialize(character,Commands,Run,bus);playerRoot.SetActive(true);
            WeaponRunner.RegisterProjectilePool(pools,"T015-projectiles",8,root.transform);
            Runner=root.AddComponent<WeaponRunner>();Runner.AutomaticTick=false;Runner.Upgrades=Upgrades;
            if(manual)typeof(WeaponRunner).GetProperty("PrimaryWeaponId").SetValue(Runner,Primary);
            Runner.Initialize(Run,Build,pools,bus,Player.transform,()=>TerrainType.Land,Catalog.GetAllWeapons(),"T015-projectiles",8);
            }
            catch {Dispose();throw;}
        }
        public void Tick(bool weapons=true)
        {
            Player.SendMessage("Update");Player.SendMessage("FixedUpdate");
            if(weapons)Runner.Advance(Time.fixedDeltaTime);Run.Advance(Time.fixedDeltaTime);Physics2D.SyncTransforms();
        }
        public Receiver Target(float angle)
        {
            Vector2 direction=Quaternion.Euler(0,0,angle)*Vector2.right;
            var go=new GameObject("T015 target");go.transform.SetParent(root.transform);go.layer=9;
            go.transform.position=Player.transform.position+(Vector3)(direction*Stats.Range*0.5f);
            var target=go.AddComponent<QuackTarget>();target.GetComponent<Rigidbody2D>().bodyType=RigidbodyType2D.Kinematic;
            var collider=target.GetComponent<CircleCollider2D>();collider.radius=0.01f;collider.isTrigger=true;
            var receiver=new Receiver(target);Physics2D.SyncTransforms();return receiver;
        }
        public void Choose(string id)
        {var offer=Upgrades.GenerateOffer("T015-"+(++offers),new[]{id});Assert.That(offer,Is.Not.Null);Assert.That(Upgrades.TryConfirm(offer.OfferId,id),Is.True);}
        public void LevelPrimary(int level){while(Build.Weapons[Primary]<level)Choose(Primary);}
        public void Evolve(){LevelPrimary(5);Choose(Recipe.RequiredPassive.Id);Choose(Recipe.Id);}
        public void EquipDamageRelic()
        {
            var catalog=Load<PrototypeRelicCatalog>("Relics/PrototypeRelicCatalog.asset");var relic=catalog.Relics.First(r=>r.Modifier.Attribute==RelicAttribute.Damage&&r.Modifier.Terrain!=RelicTerrain.Water);
            var loadout=catalog.CreateLoadout();Assert.That(loadout.Unlock(relic.Id),Is.True);Assert.That(loadout.Equip(relic.Id),Is.True);
            Player.Relics=loadout;Runner.Relics=loadout;
        }
        internal static T Load<T>(string path) where T:Object
        {var asset=AssetDatabase.LoadAssetAtPath<T>("Assets/QuackQuack/Content/"+path);Assert.That(asset,Is.Not.Null,path);return asset;}
        public void Dispose(){if(root!=null)Object.DestroyImmediate(root);Upgrades?.Dispose();pools.Dispose();if(character!=null)Object.DestroyImmediate(character);}
        public sealed class ForwardInput:IPlayerInput
        {
            public IPlayerInput Upstream;public PlayerCommand Next;
            public PlayerCommand Read(){if(Upstream!=null)return Upstream.Read();var value=Next;Next=new PlayerCommand(Vector2.zero,source:value.Source);return value;}
        }
        public sealed class Receiver
        {
            public readonly QuackTarget Target;public readonly List<float> Damage=new List<float>(),Interruptions=new List<float>();
            public readonly List<Vector2> Controls=new List<Vector2>();private float health=10000;
            public Receiver(QuackTarget target)
            {Target=target;target.BindCombat(()=>health,(amount,source,tick,attacker)=>{Damage.Add(amount);health-=amount;return true;},(push,interruption)=>{Controls.Add(push);Interruptions.Add(interruption);});}
        }
    }

    internal sealed class PrimaryInputDevices:IDisposable
    {
        private readonly List<InputDevice> disabled=new List<InputDevice>();
        private readonly Keyboard previousKeyboard=Keyboard.current;
        private readonly Gamepad previousPad=Gamepad.current;
        private readonly Keyboard keyboard;
        private readonly Gamepad pad;
        private readonly InputSettings.BackgroundBehavior background;
        private readonly InputSettings.EditorInputBehaviorInPlayMode editor;
        public PrimaryInputDevices()
        {
            background=InputSystem.settings.backgroundBehavior;editor=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&(device is Keyboard||device is Gamepad||device is Touchscreen)){disabled.Add(device);InputSystem.DisableDevice(device);}
            keyboard=InputSystem.AddDevice<Keyboard>();pad=InputSystem.AddDevice<Gamepad>();keyboard.MakeCurrent();pad.MakeCurrent();
        }
        public void Set(InputSource source,bool down)
        {if(source==InputSource.Keyboard)InputSystem.QueueStateEvent(keyboard,down?new KeyboardState(Key.Space):new KeyboardState());else InputSystem.QueueStateEvent(pad,down?new GamepadState().WithButton(GamepadButton.South):new GamepadState());InputSystem.Update();}
        public void Dispose()
        {
            if(keyboard.added)InputSystem.RemoveDevice(keyboard);if(pad.added)InputSystem.RemoveDevice(pad);
            foreach(var device in disabled)if(device.added)InputSystem.EnableDevice(device);
            if(previousKeyboard!=null&&previousKeyboard.added)previousKeyboard.MakeCurrent();if(previousPad!=null&&previousPad.added)previousPad.MakeCurrent();
            InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editor;
        }
    }
}
#endif
