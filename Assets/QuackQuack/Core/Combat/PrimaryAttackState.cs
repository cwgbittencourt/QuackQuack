using System;

namespace QuackQuack.Core.Combat
{
    /// <summary>Simulation-owned exhaustion/cooldown. The caller owns recovery and command edges.</summary>
    public sealed class PrimaryAttackState
    {
        private readonly float recoveryThreshold;
        public int UsesInSequence { get; private set; }
        public bool RecoveryLocked { get; private set; }
        public double RemainingCooldown { get; private set; }
        public long SimulationTick { get; private set; }
        public long RecoveryLockedTick { get; private set; }
        public bool CanUse => !RecoveryLocked && RemainingCooldown<=0;
        public PrimaryAttackState(float recoveryThreshold)
        {
            if(float.IsNaN(recoveryThreshold)||float.IsInfinity(recoveryThreshold)||recoveryThreshold<=0||recoveryThreshold>1)
                throw new ArgumentOutOfRangeException(nameof(recoveryThreshold));
            this.recoveryThreshold=recoveryThreshold;
        }
        public bool TryUse(BreathSystem breath,float cost,double cooldownSeconds,long simulationTick)
        {
            if(breath==null)throw new ArgumentNullException(nameof(breath));CheckTick(simulationTick);
            if(double.IsNaN(cooldownSeconds)||double.IsInfinity(cooldownSeconds)||cooldownSeconds<0)throw new ArgumentOutOfRangeException(nameof(cooldownSeconds));
            if(!CanUse||!breath.TryConsumeWithOverdraft(cost,out _))return false;
            SimulationTick=simulationTick;if(UsesInSequence<int.MaxValue)UsesInSequence++;RemainingCooldown=cooldownSeconds;
            if(breath.Current<=0){RecoveryLocked=true;RecoveryLockedTick=simulationTick;}
            return true;
        }
        public void Advance(BreathSystem breath,double seconds,long simulationTick,bool isSimulating)
        {
            if(breath==null)throw new ArgumentNullException(nameof(breath));
            if(double.IsNaN(seconds)||double.IsInfinity(seconds)||seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
            CheckTick(simulationTick);if(!isSimulating)return;
            SimulationTick=simulationTick;RemainingCooldown=Math.Max(0,RemainingCooldown-seconds);
            if(RecoveryLocked&&simulationTick>RecoveryLockedTick&&breath.Current>=breath.Capacity*recoveryThreshold)
            {RecoveryLocked=false;UsesInSequence=0;}
        }
        private void CheckTick(long tick)
        {if(tick<0||tick<SimulationTick)throw new ArgumentOutOfRangeException(nameof(tick),"Simulation ticks cannot move backwards.");}
    }
}
