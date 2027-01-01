using UnityEngine;

namespace QuackQuack.Gameplay.Enemies
{
    // Current-tick read model of an existing area: no second clock or accumulated buff.
    // Runtime references/leases guard pooled reuse, not persistent identity. T030 maps
    // the source and author to durable EntityIds when capturing/restoring effects.
    public readonly struct SpiderWebState
    {
        public long LeaseId { get; }
        public PooledEnemy Owner { get; }
        public long OwnerLease { get; }
        public Vector2 Position { get; }
        public float Radius { get; }
        public float Age { get; }
        public float Duration { get; }
        public float Remaining => Mathf.Max(0, Duration - Age);
        public bool Warning { get; }
        public bool IsActive => LeaseId > 0 && !Warning && Age < Duration;

        internal SpiderWebState(long leaseId, PooledEnemy owner, long ownerLease, Vector2 position,
            float radius, float age, float duration, bool warning)
        {
            LeaseId = leaseId; Owner = owner; OwnerLease = ownerLease; Position = position;
            Radius = radius; Age = age; Duration = duration; Warning = warning;
        }

        public bool Contains(Vector2 point) => LeaseId > 0 && (point - Position).sqrMagnitude <= Radius * Radius;
        public bool GrantsSpeedTo(PooledEnemy candidate, Vector2 playerPosition) =>
            IsActive && candidate != null && candidate.isActiveAndEnabled && candidate.IsReady &&
            candidate.Definition.ReceivesSpiderWebHaste && Contains(playerPosition);
    }
}
