using System;
using System.Linq;
using NUnit.Framework;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;

namespace QuackQuack.Tests.EditMode
{
    public sealed class PrimaryBuildStateSnapshotTests
    {
        [TestCase(-20f,false)] [TestCase(74.99f,false)] [TestCase(75f,true)]
        public void RestoredLockWaitsForTheSameLaterTickAndThreshold(float reserve,bool unlocks)
        {
            var breath=new BreathSystem(100,12,24);var primary=new PrimaryAttackState(.75f);
            for(int tick=1;tick<=3;tick++)Assert.That(primary.TryUse(breath,40,0,tick),Is.True);
            breath.RecoverAtRate(1,reserve-breath.Current);
            var saved=primary.Export();var restored=PrimaryAttackState.Restore(saved,.75f);
            var copy=PlayerState.Restore(new SessionPlayer{Health=100,MaxHealth=100,Breath=breath.Current,MaxBreath=100,PrimaryAttack=saved},12,24,0).Breath;
            restored.Advance(copy,0,3,true);Assert.That(restored.RecoveryLocked,Is.True,"Loading must not bypass the later-tick rule.");
            restored.Advance(copy,99,3,false);Assert.That(restored.RemainingCooldown,Is.EqualTo(primary.RemainingCooldown));
            primary.Advance(breath,0,4,true);restored.Advance(copy,0,4,true);
            Assert.That(restored.RecoveryLocked,Is.EqualTo(!unlocks));Assert.That(restored.UsesInSequence,Is.EqualTo(primary.UsesInSequence));
            Assert.That(copy.Current,Is.EqualTo(breath.Current));
        }
        [Test] public void CapacityRecompositionDoesNotClearTheRestoredLock()
        {
            var breath=new BreathSystem(100,12,24);var state=new PrimaryAttackState(.75f);
            for(int t=1;t<=3;t++)state.TryUse(breath,40,0,t);
            breath.SetCapacity(140);breath.RecoverAtRate(1,124.99f);
            var saved=state.Export();var clone=PrimaryAttackState.Restore(saved,.75f);
            var copy=PlayerState.Restore(new SessionPlayer{Health=100,MaxHealth=100,Breath=breath.Current,MaxBreath=140,PrimaryAttack=saved},12,24,0).Breath;
            clone.Advance(copy,0,4,true);Assert.That(clone.RecoveryLocked,Is.True);Assert.That(copy.Current,Is.LessThan(105));
            copy.SetCapacity(100);Assert.That(clone.RecoveryLocked,Is.True);clone.Advance(copy,0,5,true);Assert.That(clone.RecoveryLocked,Is.False);
        }
        [Test] public void BuildRestoresEvolutionAndExactHistoryWithoutKeepingMutableDtos()
        {
            var b=new BuildState("primary");for(int i=1;i<5;i++)b.TryUpgradeWeapon("primary");
            b.TryAddPassive("lung");b.TryEvolveWeapon("primary","lung","evolved");b.TryUseReroll();b.TryUseBanish();
            var saved=b.Export();var copy=BuildState.Restore(saved);saved.Weapons[0].Level=1;saved.Changes[0].ItemId="mutated";
            Assert.That(copy.PrimaryWeaponId,Is.EqualTo("evolved"));Assert.That(copy.Weapons["evolved"],Is.EqualTo(5));
            Assert.That(copy.History.Select(c=>c.Kind+":"+c.ItemId+":"+c.Level),Is.EqualTo(b.History.Select(c=>c.Kind+":"+c.ItemId+":"+c.Level)));
            Assert.That(copy.RerollsRemaining,Is.EqualTo(1));Assert.That(copy.BanishRemaining,Is.Zero);Assert.That(copy.CanAddWeapon("primary"),Is.False);
        }
        [Test] public void WaveRestoresReflectionCollisionAndNotificationSetsUsingNewRuntimeIds()
        {
            var wave=new QuackSystem();wave.BeginWave(9);
            wave.TryHit(1,true,false,true,3,2,.6f,2,out _);wave.MarkHitEventsHandled(1);
            wave.TryHit(2,true,true,false,3,2,.6f,2,out _);wave.TryEmitHitEvents(2,1,1,default);
            wave.TryHit(3,true,false,false,3,2,.6f,2,out _);wave.TryCollision(3);wave.TryEmitCollisionEvent(3,1,1,default);
            var saved=wave.ExportHits(id=>id+100L);var copy=QuackSystem.Restore(9,saved,id=>(int)id+900);
            int events=0;copy.Resolved+=_=>events++;
            Assert.That(copy.TryHit(1001,true,false,true,3,2,.6f,2,out _),Is.False);Assert.That(copy.TryEmitHitEvents(1001,2,1,default),Is.False);
            Assert.That(copy.TryEmitHitEvents(1002,2,1,default),Is.False);Assert.That(copy.TryCollision(1002),Is.False);
            Assert.That(copy.TryCollision(1003),Is.False);Assert.That(copy.TryEmitCollisionEvent(1003,2,1,default),Is.False);
            Assert.That(events,Is.Zero);Assert.That(copy.WaveId,Is.EqualTo(9));
            copy.BeginWave(10);Assert.That(copy.TryHit(1001,true,false,false,3,2,.6f,2,out _),Is.True);
            Assert.Throws<ArgumentException>(()=>QuackSystem.Restore(9,saved,id=>1));
        }
        [Test] public void RejectsInconsistentTicksNaNCooldownAndDuplicateBuildIds()
        {
            Assert.Throws<ArgumentException>(()=>PrimaryAttackState.Restore(new SessionPrimaryAttack{SimulationTick=1,RecoveryLockedTick=2},.75f));
            Assert.Throws<ArgumentException>(()=>PrimaryAttackState.Restore(new SessionPrimaryAttack{RemainingCooldown=double.NaN},.75f));
            var dto=new BuildState("primary").Export();dto.Weapons=new[]{dto.Weapons[0],dto.Weapons[0]};Assert.Throws<ArgumentException>(()=>BuildState.Restore(dto));
        }
    }
}
