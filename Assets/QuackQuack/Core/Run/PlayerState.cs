using QuackQuack.Core.Combat;
using System;

namespace QuackQuack.Core.Run
{
    public enum TerrainType { Land, Water }
    public sealed class PlayerState
    {
        public float MaxHealth { get; }
        public float Health { get; private set; }
        public double InvulnerableUntil { get; private set; }
        private TerrainType terrain;
        public TerrainType Terrain
        {
            get => terrain;
            set
            {
                if (value != TerrainType.Land && value != TerrainType.Water)
                    throw new ArgumentOutOfRangeException(nameof(value));
                terrain = value;
            }
        }
        public BreathSystem Breath { get; }
        public static PlayerState Restore(SessionPlayer saved,float landRecovery,float waterRecovery,double elapsed)
        {
            if(saved==null)throw new ArgumentNullException(nameof(saved));
            var health=SnapshotValue.Single(saved.Health);var maximum=SnapshotValue.Single(saved.MaxHealth);
            var breath=SnapshotValue.Single(saved.Breath);var capacity=SnapshotValue.Single(saved.MaxBreath);
            SnapshotValue.Require(health>=0&&health<=maximum&&breath<=capacity&&(breath>0||saved.PrimaryAttack.RecoveryLocked),"Invalid saved resources.");
            SnapshotValue.Require(saved.InvulnerabilityRemaining>=0&&!double.IsInfinity(saved.InvulnerabilityRemaining)&&elapsed>=0&&!double.IsInfinity(elapsed),"Invalid invulnerability clock.");
            var result=new PlayerState(maximum,capacity,landRecovery,waterRecovery){Health=health,Terrain=saved.Terrain,InvulnerableUntil=elapsed+saved.InvulnerabilityRemaining};
            result.Breath.RestoreReserve(breath);return result;
        }
        public PlayerState(float health, float breathCapacity, float landRecovery, float waterRecovery)
        {
            if (float.IsNaN(health) || float.IsInfinity(health) || health <= 0)
                throw new ArgumentOutOfRangeException(nameof(health));
            MaxHealth = Health = health;
            Breath = new BreathSystem(breathCapacity, landRecovery, waterRecovery);
        }
        public float Heal(float fraction)
        {
            if (Health <= 0 || float.IsNaN(fraction) || float.IsInfinity(fraction) || fraction <= 0 || fraction > 1)
                return 0;
            float before = Health;
            float amount = Math.Min(MaxHealth - Health, MaxHealth * fraction);
            Health = Math.Min(MaxHealth, Health + amount);
            // Return the representable gain, so a rounded-away heal cannot consume a pickup.
            return Health - before;
        }

        public bool TakeDamage(float amount, double time, float invulnerability)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) ||
                double.IsNaN(time) || double.IsInfinity(time) || time < 0 ||
                float.IsNaN(invulnerability) || float.IsInfinity(invulnerability) || invulnerability < 0)
                return false;
            if (amount <= 0 || Health <= 0 || time < InvulnerableUntil) return false;
            Health = Math.Max(0, Health - amount);
            InvulnerableUntil = time + invulnerability;
            return true;
        }
    }
    public sealed class RiskRewardState
    {
        public bool Claimed { get; private set; }
        public bool TryClaim() { if (Claimed) return false; Claimed = true; return true; }
    }
}
