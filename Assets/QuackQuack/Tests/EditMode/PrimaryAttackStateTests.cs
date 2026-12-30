using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using QuackQuack.Core.Combat;

namespace QuackQuack.Tests.EditMode
{
    // T013 defines the red contract. Reflection crosses only the missing T017 API;
    // there is no replacement sequence/lock implementation in this fixture.
    public class PrimaryAttackStateTests
    {
        [SetUp] public void RequireProductionContract() { ContractType(); }

        [Test] public void FreshStateHasNoUsesLockCooldownOrSimulationProgress()
        {
            var state=New();
            Assert.That(state.Uses,Is.Zero);Assert.That(state.Locked,Is.False);
            Assert.That(state.Cooldown,Is.Zero);Assert.That(state.Tick,Is.Zero);
            Assert.That(ContractType().Assembly,Is.SameAs(typeof(BreathSystem).Assembly));
        }

        [TestCase(4)] [TestCase(10)]
        public void RecoveryBetweenUsesPermitsAnyNumberWithoutAnArtificialLimit(int uses)
        {
            var state=New();var breath=Breath();
            for(int i=1;i<=uses;i++)
            {
                breath.RecoverAtRate(4,10);state.Advance(breath,4,i,true);
                Assert.That(state.Use(breath,40,0.3,i),Is.True);
                Assert.That(breath.Current,Is.EqualTo(60));Assert.That(state.Locked,Is.False);
            }
        }

        [TestCase(0f)] [TestCase(-0.01f)] [TestCase(1.01f)]
        [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)] [TestCase(float.NegativeInfinity)]
        public void RejectsInvalidRecoveryThreshold(float threshold)
        {Assert.Throws<ArgumentOutOfRangeException>(()=>New(threshold));}

        [Test] public void ThreeRapidUsesPayFortyEachAndLockOnlyWhenTheReserveIsDepleted()
        {
            var state=New();var breath=Breath();
            for(int use=1;use<=3;use++)
            {
                Assert.That(state.Use(breath,40,0,use),Is.True);
                Assert.That(state.Uses,Is.EqualTo(use));Assert.That(breath.Current,Is.EqualTo(100-40*use));
                Assert.That(state.Locked,Is.EqualTo(use==3));
            }
            Assert.That(state.Use(breath,10,0,3),Is.False);
            Assert.That(state.Uses,Is.EqualTo(3));Assert.That(breath.Current,Is.EqualTo(-20));
        }

        [Test] public void RecoveryRepaysNegativeBreathBeforeTheBarFillsAndUnlocksAtSeventyFive()
        {
            var state=New();var breath=Breath();LockThree(state,breath);
            breath.RecoverAtRate(1,10);state.Advance(breath,1,4,true);
            Assert.That(breath.Current,Is.EqualTo(-10));Assert.That(state.Locked,Is.True);
            breath.RecoverAtRate(1,10);state.Advance(breath,1,5,true);
            Assert.That(breath.Current,Is.Zero);Assert.That(state.Locked,Is.True);
            breath.RecoverAtRate(7.49f,10);state.Advance(breath,7.49,6,true);Assert.That(state.Locked,Is.True);
            breath.RecoverAtRate(0.02f,10);state.Advance(breath,0.02,7,true);Assert.That(state.Locked,Is.False);
        }

        [TestCase(100f)] [TestCase(60f)]
        public void DepletionLocksBeforeTheThirdUseIncludingPartialPositiveReserve(float cost)
        {
            var state=New();var breath=Breath();
            Assert.That(state.Use(breath,cost,0,1),Is.True);
            if(cost<100)Assert.That(state.Use(breath,cost,0,2),Is.True);
            Assert.That(breath.Current,Is.EqualTo(cost==100?0:-20));Assert.That(state.Locked,Is.True);
            int uses=cost==100?1:2;Assert.That(state.Uses,Is.EqualTo(uses));
            Assert.That(state.Use(breath,cost,0,3),Is.False);Assert.That(state.Uses,Is.EqualTo(uses));
        }

        [TestCase(80f,0.7499f,false)] [TestCase(80f,0.75f,true)] [TestCase(80f,0.7501f,true)]
        [TestCase(100f,0.7499f,false)] [TestCase(100f,0.75f,true)] [TestCase(100f,0.7501f,true)]
        [TestCase(200f,0.7499f,false)] [TestCase(200f,0.75f,true)] [TestCase(200f,0.7501f,true)]
        public void LaterSimulationTickUsesExactEffectiveCapacityBoundary(float capacity,float fraction,bool unlocked)
        {
            var state=New();var breath=Breath(capacity);LockThree(state,breath);
            SetReserve(breath,capacity*fraction);state.Advance(breath,0.01,4,true);
            Assert.That(state.Locked,Is.EqualTo(!unlocked));Assert.That(state.Uses,Is.EqualTo(unlocked?0:3));
            float before=breath.Current;Assert.That(state.Use(breath,capacity*0.1f,0,4),Is.EqualTo(unlocked));
            Assert.That(breath.Current,Is.EqualTo(unlocked?before-capacity*0.1f:before).Within(0.0001f));
        }

        [TestCase(0.75f)] [TestCase(1f)]
        public void RefilledReserveCannotResetOrAcceptAnotherUseOnTheLockingTick(float fraction)
        {
            var state=New();var breath=Breath();LockThree(state,breath);SetReserve(breath,100*fraction);
            state.Advance(breath,10,3,true);
            Assert.That(state.Locked,Is.True);Assert.That(state.Uses,Is.EqualTo(3));
            Assert.That(state.Use(breath,10,0,3),Is.False);Assert.That(breath.Current,Is.EqualTo(100*fraction));
            state.Advance(breath,0.01,4,true);Assert.That(state.Locked,Is.False);Assert.That(state.Uses,Is.Zero);
        }

        [Test] public void ThirdAndFourthUsesDoNotLockWhenBreathRemainsPositive()
        {
            var state=New();var breath=Breath();
            for(int i=1;i<=3;i++)Assert.That(state.Use(breath,1,0,i),Is.True);
            Assert.That(breath.Current,Is.EqualTo(97));Assert.That(state.Locked,Is.False);
            state.Advance(breath,0.1,3,true);
            Assert.That(state.Use(breath,1,0,3),Is.True);Assert.That(state.Uses,Is.EqualTo(4));
            Assert.That(breath.Current,Is.EqualTo(96));Assert.That(state.Locked,Is.False);
        }

        [TestCase(1)] [TestCase(2)]
        public void RecoveryBetweenUsesDoesNotResetAnUnfinishedSequence(int accepted)
        {
            var state=New();var breath=Breath();
            for(int i=1;i<=accepted;i++)Assert.That(state.Use(breath,10,0,i),Is.True);
            SetReserve(breath,100);state.Advance(breath,1,accepted+1,true);
            Assert.That(state.Uses,Is.EqualTo(accepted));Assert.That(state.Locked,Is.False);
            for(int i=accepted+1;i<=3;i++)Assert.That(state.Use(breath,10,0,i+1),Is.True);
            Assert.That(state.Locked,Is.False);Assert.That(state.Uses,Is.EqualTo(3));
        }

        [Test] public void UnlockStartsANewSequenceInsteadOfPermanentlyRejectingTheFourthUse()
        {
            var state=New();var breath=Breath();LockThree(state,breath);
            SetReserve(breath,75);state.Advance(breath,0.01,4,true);
            Assert.That(state.Use(breath,10,0,4),Is.True);Assert.That(state.Uses,Is.EqualTo(1));
            Assert.That(state.Locked,Is.False);Assert.That(breath.Current,Is.EqualTo(65));
            Assert.That(state.Use(breath,10,0,5),Is.True);Assert.That(state.Use(breath,10,0,6),Is.True);
            Assert.That(state.Locked,Is.False);Assert.That(state.Uses,Is.EqualTo(3));
        }

        [Test] public void PauseCannotAdvanceCooldownOrUnlockEvenWithFullReserve()
        {
            var state=New();var breath=Breath();
            Assert.That(state.Use(breath,10,2,1),Is.True);state.Advance(breath,100,1,false);
            Assert.That(state.Cooldown,Is.EqualTo(2));Assert.That(state.Tick,Is.EqualTo(1));
            state.Advance(breath,2,2,true);Assert.That(state.Use(breath,10,0,2),Is.True);
            Assert.That(state.Use(breath,100,0,3),Is.True);SetReserve(breath,100);
            state.Advance(breath,100,3,false);Assert.That(state.Locked,Is.True);Assert.That(state.Uses,Is.EqualTo(3));
            state.Advance(breath,0.01,4,true);Assert.That(state.Locked,Is.False);Assert.That(state.Uses,Is.Zero);
        }

        [Test] public void CooldownDenialDoesNotChargeBreathOrIncrementUses()
        {
            var state=New();var breath=Breath();Assert.That(state.Use(breath,10,0.5,1),Is.True);
            state.Advance(breath,0.25,2,true);Assert.That(state.Cooldown,Is.EqualTo(0.25).Within(1e-9));
            Assert.That(state.Use(breath,10,0.5,2),Is.False);Assert.That(state.Uses,Is.EqualTo(1));Assert.That(breath.Current,Is.EqualTo(90));
            state.Advance(breath,0.25,3,true);Assert.That(state.Cooldown,Is.Zero);
            Assert.That(state.Use(breath,10,0.5,3),Is.True);Assert.That(state.Uses,Is.EqualTo(2));Assert.That(breath.Current,Is.EqualTo(80));
        }

        [TestCase(0f)] [TestCase(-1f)] [TestCase(101f)]
        [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)] [TestCase(float.NegativeInfinity)]
        public void InvalidOrUnaffordableCostDoesNotMutateState(float cost)
        {
            var state=New();var breath=Breath();Assert.That(state.Use(breath,10,0,1),Is.True);
            Assert.That(state.Use(breath,cost,0,1),Is.False);
            Assert.That(state.Uses,Is.EqualTo(1));Assert.That(state.Locked,Is.False);
            Assert.That(state.Cooldown,Is.Zero);Assert.That(breath.Current,Is.EqualTo(90));
        }

        [Test] public void EmptyReserveRejectsWithoutCreatingAnAcceptedUse()
        {
            var state=New();var breath=Breath();SetReserve(breath,0);
            Assert.That(state.Use(breath,10,0,1),Is.False);Assert.That(state.Uses,Is.Zero);Assert.That(breath.Current,Is.Zero);
        }

        [Test] public void CapacityIncreaseUsesTheNewRecoveryThresholdAndDoesNotRefill()
        {
            var state=New();var breath=Breath();LockThree(state,breath);breath.SetCapacity(200);
            Assert.That(breath.Current,Is.EqualTo(-20));Assert.That(state.Uses,Is.EqualTo(3));Assert.That(state.Locked,Is.True);
            SetReserve(breath,75);state.Advance(breath,0.01,4,true);Assert.That(state.Locked,Is.True);
            SetReserve(breath,149.98f);state.Advance(breath,0.01,5,true);Assert.That(state.Locked,Is.True);
            SetReserve(breath,150);state.Advance(breath,0.01,6,true);Assert.That(state.Locked,Is.False);Assert.That(state.Uses,Is.Zero);
        }

        [Test] public void CapacityShrinkCannotClearLockDuringRecompositionOrOnTheSameTick()
        {
            var state=New();var breath=Breath();LockThree(state,breath);SetReserve(breath,100);breath.SetCapacity(50);
            Assert.That(breath.Current,Is.EqualTo(50));Assert.That(state.Locked,Is.True);Assert.That(state.Uses,Is.EqualTo(3));
            state.Advance(breath,1,3,true);Assert.That(state.Use(breath,10,0,3),Is.False);
            Assert.That(state.Locked,Is.True);Assert.That(state.Uses,Is.EqualTo(3));
            state.Advance(breath,0.01,4,true);Assert.That(state.Locked,Is.False);Assert.That(state.Uses,Is.Zero);
        }

        [Test] public void ReplacingEffectiveBreathDuringRecompositionDoesNotResetTheSequence()
        {
            var state=New();var breath=Breath();LockThree(state,breath);
            var recomposed=Breath(200);SetReserve(recomposed,149.98f);
            state.Advance(recomposed,1,4,true);Assert.That(state.Locked,Is.True);Assert.That(state.Uses,Is.EqualTo(3));
            SetReserve(recomposed,150);state.Advance(recomposed,0.01,5,true);
            Assert.That(state.Locked,Is.False);Assert.That(state.Uses,Is.Zero);
        }

        [TestCase(1)] [TestCase(2)]
        public void CapacityChangePreservesAcceptedUsesBeforeLock(int accepted)
        {
            var state=New();var breath=Breath();for(int i=1;i<=accepted;i++)Assert.That(state.Use(breath,10,0,i),Is.True);
            breath.SetCapacity(200);state.Advance(breath,0.01,accepted+1,true);
            Assert.That(state.Uses,Is.EqualTo(accepted));Assert.That(state.Locked,Is.False);
        }

        [Test] public void CompletingCooldownDoesNotBypassRecoveryLock()
        {
            var state=New();var breath=Breath();
            for(int i=1;i<=3;i++)
            {
                Assert.That(state.Use(breath,40,0.5,i),Is.True);
                if(i<3)state.Advance(breath,0.5,i+1,true);
            }
            state.Advance(breath,100,4,true);Assert.That(state.Cooldown,Is.Zero);
            Assert.That(state.Locked,Is.True);Assert.That(state.Use(breath,10,0.5,4),Is.False);Assert.That(breath.Current,Is.EqualTo(-20));
        }

        private static BreathSystem Breath(float capacity=100)=>new BreathSystem(capacity,10,20);
        private static void SetReserve(BreathSystem breath,float reserve)
        {
            if(breath.Current>reserve)Assert.That(breath.TryConsume(breath.Current-reserve,out _),Is.True);
            else if(breath.Current<reserve)breath.RecoverAtRate(1,reserve-breath.Current);
            Assert.That(breath.Current,Is.EqualTo(reserve).Within(0.00001f));
        }
        private static void LockThree(Contract state,BreathSystem breath)
        {for(int tick=1;tick<=3;tick++)Assert.That(state.Use(breath,breath.Capacity*0.4f,0,tick),Is.True);Assert.That(state.Locked,Is.True);}
        private static Contract New(float recoveryThreshold=0.75f)
        {
            var constructor=ContractType().GetConstructor(new[]{typeof(float)});
            Assert.That(constructor,Is.Not.Null,"T017_CONTRACT: PrimaryAttackState(float recoveryThreshold).");
            return new Contract(Unwrap(()=>constructor.Invoke(new object[]{recoveryThreshold})));
        }
        private static Type ContractType()
        {
            var type=typeof(BreathSystem).Assembly.GetType("QuackQuack.Core.Combat.PrimaryAttackState",false);
            Assert.That(type,Is.Not.Null,"T017_PENDING: PrimaryAttackState is not implemented. T013 defines executable contracts only.");
            return type;
        }
        private static object Unwrap(Func<object> action)
        {
            try{return action();}
            catch(TargetInvocationException error) when(error.InnerException!=null)
            {ExceptionDispatchInfo.Capture(error.InnerException).Throw();throw;}
        }
        // Invocation bridge only. Expected transitions above are not implemented here.
        private sealed class Contract
        {
            private readonly object value;public Contract(object value){this.value=value;}
            public int Uses=>Get<int>("UsesInSequence");public bool Locked=>Get<bool>("RecoveryLocked");
            public double Cooldown=>Get<double>("RemainingCooldown");public long Tick=>Get<long>("SimulationTick");
            public bool Use(BreathSystem breath,float cost,double cooldown,long tick)=>(bool)Call("TryUse",new[]{typeof(BreathSystem),typeof(float),typeof(double),typeof(long)},breath,cost,cooldown,tick);
            public void Advance(BreathSystem breath,double seconds,long tick,bool simulating)=>Call("Advance",new[]{typeof(BreathSystem),typeof(double),typeof(long),typeof(bool)},breath,seconds,tick,simulating);
            private T Get<T>(string name)
            {
                var property=ContractType().GetProperty(name,BindingFlags.Public|BindingFlags.Instance);
                Assert.That(property,Is.Not.Null,"T017_CONTRACT: missing property "+name);Assert.That(property.PropertyType,Is.EqualTo(typeof(T)));
                return (T)property.GetValue(value);
            }
            private object Call(string name,Type[] signature,params object[] args)
            {
                var method=ContractType().GetMethod(name,BindingFlags.Public|BindingFlags.Instance,null,signature,null);
                Assert.That(method,Is.Not.Null,"T017_CONTRACT: missing method "+name);return Unwrap(()=>method.Invoke(value,args));
            }
        }
    }
}
