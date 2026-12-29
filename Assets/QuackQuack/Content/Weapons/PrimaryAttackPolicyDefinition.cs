using System;
using QuackQuack.Content.Shared;
using UnityEngine;

namespace QuackQuack.Content.Weapons
{
    /// <summary>Authored manual-primary data. No input, clocks, attacks or automatic scheduling.</summary>
    [CreateAssetMenu(menuName="QuackQuack/Primary attack policy")]
    public sealed class PrimaryAttackPolicyDefinition : ContentDefinition
    {
        [SerializeField] private WeaponDefinition weapon, evolutionWeapon;
        [SerializeField] private float capacity=100, cost=50, cooldown=0.3f;
        [SerializeField] private float landRecovery=12, waterRecovery=24;
        [SerializeField] private float push=2, interruption=0.6f, fullMultiplier=2, reflectionSpeed=7;
        [SerializeField] private int maximumUses=3;
        [SerializeField] private float recoveryThreshold=0.75f;
        public WeaponDefinition Weapon=>weapon;
        public WeaponDefinition EvolutionWeapon=>evolutionWeapon;
        public float Capacity=>capacity;
        public float Cost=>cost;
        public float Cooldown=>cooldown;
        public float LandRecovery=>landRecovery;
        public float WaterRecovery=>waterRecovery;
        public float Push=>push;
        public float Interruption=>interruption;
        public float FullMultiplier=>fullMultiplier;
        public float ReflectionSpeed=>reflectionSpeed;
        public int MaximumUses=>maximumUses;
        public float RecoveryThreshold=>recoveryThreshold;

        public override bool IsValid(out string reason)
        {
            if(!base.IsValid(out reason))return false;
            if(weapon==null||evolutionWeapon==null){reason="Primary and evolution definitions are required.";return false;}
            if(!weapon.IsValid(out reason)||!evolutionWeapon.IsValid(out reason))return false;
            if(weapon.Id==evolutionWeapon.Id||weapon.EvolutionWeaponId!=evolutionWeapon.Id)
                reason="Primary must reference its distinct declared evolution.";
            else if(weapon.Behavior!=WeaponBehavior.FrontalQuack||evolutionWeapon.Behavior!=WeaponBehavior.FrontalQuack ||
                weapon.TargetMode!=WeaponTargetMode.Forward||evolutionWeapon.TargetMode!=WeaponTargetMode.Forward ||
                weapon.ConeAngle>180||evolutionWeapon.ConeAngle>180)
                reason="The primary and its evolution require forward sectors of at most 180 degrees.";
            else if(!Positive(capacity)||!Positive(cost)||cost>capacity)reason="Cost must be positive, finite and no greater than base capacity.";
            else if(!Positive(cooldown))reason="Manual cooldown must be finite and positive.";
            else if(!NonNegative(landRecovery)||!Positive(waterRecovery)||waterRecovery<=landRecovery)
                reason="Recovery must be finite, nonnegative on land and faster in water.";
            else if(!NonNegative(push)||!NonNegative(interruption)||!Positive(fullMultiplier)||fullMultiplier<=1||!Positive(reflectionSpeed))
                reason="Invalid authored control, full-charge multiplier or reflection speed.";
            else if(maximumUses!=3||recoveryThreshold!=0.75f)reason="The approved sequence requires three uses and a 75 percent recovery threshold.";
            return reason==null;
        }

        /// <summary>Conservative authoring check, not an extra runtime lock timer.
        /// Even a third use starting full must recover longer than cooldown plus one reference step.</summary>
        public bool SupportsPenaltyEnvelope(float maximumCapacity,float maximumRecovery,float slowestCooldown,float referenceStep,out string reason)
        {
            if(!IsValid(out reason))return false;
            if(!Positive(maximumCapacity)||maximumCapacity<capacity||!Positive(maximumRecovery)||maximumRecovery<waterRecovery ||
                !Positive(slowestCooldown)||slowestCooldown<cooldown||!Positive(referenceStep))
            {reason="Invalid or incomplete authoring envelope.";return false;}
            double reserve=Math.Max(0,(double)maximumCapacity-cost);
            double recovery=((double)maximumCapacity*recoveryThreshold-reserve)/maximumRecovery;
            if(recovery<=slowestCooldown+referenceStep)
            {reason="The third use can recover before the cooldown penalty is perceptible in the reference envelope.";return false;}
            return true;
        }
        private static bool Positive(float value)=>NonNegative(value)&&value>0;
        private static bool NonNegative(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value)&&value>=0;
    }
}
