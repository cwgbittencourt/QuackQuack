using System;
using System.Threading;
using QuackQuack.Content.Enemies;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Run;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Pooling;
using UnityEngine;

namespace QuackQuack.Gameplay.Enemies
{
    [RequireComponent(typeof(Rigidbody2D),typeof(CircleCollider2D))]
    public sealed class PooledEnemy : MonoBehaviour, IPoolLifecycle
    {
        private static long nextLease;
        private long combatCorrelation;
        private bool restoringNative,restoredAwake;
        private Vector2 restoredPosition,restoredVelocity;
        private float restoredHeading,restoredAngular;
        private long lease;
        private bool acquired;
        private PoolService owner;
        private RunState run;
        private GameplayEventBus events;
        private Action<EnemyReward> rewardSink;
        private Rigidbody2D body;
        private CircleCollider2D shape;
        private QuackQuack.Gameplay.Player.CartoonActorVisual visual;
        private LayerMask originalExcludedLayers;
        private bool contactFilterOverridden;
        public Rigidbody2D Body=>body;
        public CircleCollider2D Shape=>shape;
        public Vector3 SpecialBarAnchor
        {
            get
            {
                var bounds=shape.bounds;var anchor=new Vector3(bounds.center.x,bounds.max.y,transform.position.z);
                return visual!=null?visual.RaiseHudAnchor(anchor):anchor;
            }
        }
        public EnemyState State { get; } = new EnemyState();
        public EnemyDefinition Definition { get; private set; }
        public Transform Target { get; private set; }
        public long LeaseId => lease;
        public float DamageMultiplier { get; private set; } = 1;
        internal bool ContactsSuppressed => contactFilterOverridden;
        internal long DamageOrdinal=>combatCorrelation;
        internal bool SnapshotAwake=>restoringNative?restoredAwake:body.IsAwake();
        internal Vector2 SnapshotPosition=>restoringNative?restoredPosition:body.position;
        internal Vector2 SnapshotVelocity=>restoringNative?restoredVelocity:body.linearVelocity;
        internal float SnapshotHeading=>restoringNative?restoredHeading:body.rotation;
        internal float SnapshotAngular=>restoringNative?restoredAngular:body.angularVelocity;
        internal void CompleteRestoreMotion(SessionActor saved)
        {
            restoringNative=false;var native=saved.EnemyRuntime;
            body.bodyType=(RigidbodyType2D)native.BodyType;body.constraints=(RigidbodyConstraints2D)native.Constraints;
            body.simulated=native.Simulated;
            body.linearVelocity=new Vector2(SnapshotValue.Single(saved.VelocityX),SnapshotValue.Single(saved.VelocityY));
            body.angularVelocity=SnapshotValue.Single(saved.AngularVelocity);if(!native.Awake)body.Sleep();
        }
        internal void RestoreActive(PoolService pools, EnemyDefinition definition, RunState restoredRun, GameplayEventBus bus,
            Transform target, SessionActor data, Action<EnemyReward> reward)
        {
            if(!acquired||State.IsActive||!restoredRun.IsRestorePreparing||!pools.IsActive(this,PoolFamily.Enemy))
                throw new InvalidOperationException("Restore needs a fresh acquired enemy and staged run.");
            if(shape==null)Awake();
            owner=pools;run=restoredRun;events=bus;rewardSink=reward;Definition=definition;Target=target;
            State.RestoreActive(lease,data,target==null?0:target.GetInstanceID());
            DamageMultiplier=SnapshotValue.Single(data.EnemyRuntime.DamageMultiplier);
            combatCorrelation=data.EnemyRuntime.DamageOrdinal;gameObject.layer=data.EnemyRuntime.Layer;
            restoringNative=true;restoredAwake=data.EnemyRuntime.Awake;
            body.bodyType=(RigidbodyType2D)data.EnemyRuntime.BodyType;body.constraints=(RigidbodyConstraints2D)data.EnemyRuntime.Constraints;
            body.simulated=data.EnemyRuntime.Simulated;
            transform.localScale=new Vector3(SnapshotValue.Single(data.ScaleX),SnapshotValue.Single(data.ScaleY),1);
            var position=new Vector2(SnapshotValue.Single(data.X),SnapshotValue.Single(data.Y));var rotation=SnapshotValue.Single(data.Heading);
            restoredPosition=position;restoredHeading=rotation;
            restoredVelocity=new Vector2(SnapshotValue.Single(data.VelocityX),SnapshotValue.Single(data.VelocityY));restoredAngular=SnapshotValue.Single(data.AngularVelocity);
            transform.SetPositionAndRotation(position,Quaternion.Euler(0,0,rotation));
            body.position=position;body.rotation=rotation;
            body.linearVelocity=new Vector2(SnapshotValue.Single(data.VelocityX),SnapshotValue.Single(data.VelocityY));
            body.angularVelocity=SnapshotValue.Single(data.AngularVelocity);
            enabled=data.EnemyRuntime.Enabled;if(data.EnemyRuntime.ContactsSuppressed)SuppressUnneededContacts();
        }
        public bool ConfigureEncounter(float healthMultiplier, float damageMultiplier)
        {
            if (!IsReady || float.IsNaN(damageMultiplier) || float.IsInfinity(damageMultiplier) || damageMultiplier <= 0
                || !State.TryScaleEncounter(lease, healthMultiplier)) return false;
            DamageMultiplier = damageMultiplier; return true;
        }
        public bool IsReady => acquired && owner != null && !owner.IsDisposed && State.IsActive;
        public bool VisualSimulationActive => IsReady && run != null && run.IsSimulating;

        // Enemy/enemy and enemy/XP pairs do not drive gameplay. Keep physical player
        // and terrain contacts, and keep this collider visible to combat queries.
        public void SuppressUnneededContacts()
        {
            if (!IsReady) throw new InvalidOperationException("An active enemy lease is required.");
            if (!contactFilterOverridden) originalExcludedLayers = shape.excludeLayers;
            shape.excludeLayers |= (1 << 9) | (1 << QuackQuack.Gameplay.Pickups.ExperiencePickup.PhysicsLayer);
            contactFilterOverridden = true;
        }

        private void Awake() { body = GetComponent<Rigidbody2D>(); shape=GetComponent<CircleCollider2D>(); visual=GetComponentInChildren<QuackQuack.Gameplay.Player.CartoonActorVisual>(true); body.gravityScale = 0; body.freezeRotation=true; }

        public static void RegisterPool(PoolService pools, EnemyDefinition definition, Transform parent = null)
        {
            if (pools == null) throw new ArgumentNullException(nameof(pools));
            if (definition == null || !definition.IsValid(out _) || definition.Prefab.GetComponent<PooledEnemy>() == null)
                throw new ArgumentException("A valid enemy definition with a root PooledEnemy prefab is required.");
            pools.Register(definition.PoolKey, PoolFamily.Enemy,
                () => Instantiate(definition.Prefab, parent).GetComponent<PooledEnemy>(), definition.PoolMaxSize);
        }

        public static PooledEnemy Spawn(PoolService pools, EnemyDefinition definition, RunState run,
            GameplayEventBus events, Transform target, Vector2 position, Action<EnemyReward> rewardSink)
            => SpawnCore(pools, definition, run, events, target, position, rewardSink, true);

        // SpawnDirector validates immutable definitions once at composition, outside the spawn loop.
        internal static PooledEnemy SpawnPrepared(PoolService pools, EnemyDefinition definition, RunState run,
            GameplayEventBus events, Transform target, Vector2 position, Action<EnemyReward> rewardSink)
            => SpawnCore(pools, definition, run, events, target, position, rewardSink, false);

        private static PooledEnemy SpawnCore(PoolService pools, EnemyDefinition definition, RunState run,
            GameplayEventBus events, Transform target, Vector2 position, Action<EnemyReward> rewardSink, bool validate)
        {
            if (pools == null || pools.IsDisposed || run == null || !run.IsSimulating) return null;
            if (definition == null || (validate && !definition.IsValid(out _))) throw new ArgumentException("Invalid enemy definition.");
            var instance = pools.Acquire<PooledEnemy>(definition.PoolKey);
            if (instance == null) return null;
            try { instance.InitializeCore(pools, definition, run, events, target, position, rewardSink, false); return instance; }
            catch { pools.Release(instance); throw; }
        }

        public void Initialize(PoolService pools, EnemyDefinition definition, RunState run, GameplayEventBus events,
            Transform target, Vector2 position, Action<EnemyReward> rewardSink)
            => InitializeCore(pools, definition, run, events, target, position, rewardSink, true);

        private void InitializeCore(PoolService pools, EnemyDefinition definition, RunState run, GameplayEventBus events,
            Transform target, Vector2 position, Action<EnemyReward> rewardSink, bool validate)
        {
            if (!acquired || pools == null || !pools.IsActive(this, PoolFamily.Enemy) || State.IsActive)
                throw new InvalidOperationException("Enemy must be acquired once from its owning enemy pool.");
            if (definition == null || (validate && !definition.IsValid(out _)) || run == null || !run.IsSimulating || events == null || rewardSink == null)
                throw new ArgumentException("Valid enemy services and reward consumer are required.");
            if (!State.TryActivate(lease, definition.Id, definition.Health, definition.ExperienceReward, definition.CoinReward,
                position, target == null ? 0 : target.GetInstanceID())) throw new ArgumentException("Invalid enemy lease data.");
            owner = pools; this.run = run; this.events = events; this.rewardSink = rewardSink;
            Definition = definition; Target = target; transform.position = position; body.position = position;
        }

        public bool TakeDamage(long expectedLease, float damage, int source, long tick)
        {
            if (!IsReady || expectedLease != lease || !run.IsSimulating || !owner.IsActive(this, PoolFamily.Enemy)) return false;
            State.TrySetPosition(lease, body.position);
            if (!State.TryDamage(expectedLease, damage, out float applied, out EnemyReward? reward)) return false;
            var bus = events; var sink = rewardSink; var position = State.Position;
            int targetId = GetInstanceID(); long correlation = Interlocked.Increment(ref combatCorrelation);
            if (reward.HasValue) owner.Release(this); // Cleanup before notifications/reentrant callbacks.
            try
            {
                bus.Publish(new CombatEvent(tick, correlation, source, targetId, position, applied, CombatEventType.DamageApplied));
                if (reward.HasValue) bus.Publish(new CombatEvent(tick, correlation, source, targetId, position, 0, CombatEventType.EntityDefeated));
            }
            finally { if (reward.HasValue) sink(reward.Value); }
            return true;
        }

        public bool Despawn(long expectedLease) => expectedLease == lease && IsReady && owner.Release(this);
        public void OnAcquire() { acquired = true; lease = Interlocked.Increment(ref nextLease); }
        public void OnRelease() { acquired = false; }
        public void ResetState()
        {
            if (contactFilterOverridden && shape != null) shape.excludeLayers = originalExcludedLayers;
            contactFilterOverridden = false;
            if (State.IsActive) State.Reset(State.LeaseId);
            acquired = false; lease = 0; owner = null; run = null; events = null; rewardSink = null; DamageMultiplier = 1;
            combatCorrelation=0;
            restoringNative=restoredAwake=false;
            restoredPosition=restoredVelocity=Vector2.zero;restoredHeading=restoredAngular=0;
            Definition = null; Target = null;
            if (body == null) body = GetComponent<Rigidbody2D>();
            body.linearVelocity = Vector2.zero; body.angularVelocity = 0;
            body.position = Vector2.zero; body.rotation = 0;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
    }
}
