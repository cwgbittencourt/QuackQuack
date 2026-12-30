using System;
using System.Collections.Generic;
using QuackQuack.Content.Weapons;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;
using QuackQuack.Gameplay.Player;
using QuackQuack.Gameplay.Enemies;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Pooling;
using QuackQuack.Systems.Upgrades;
using QuackQuack.Presentation.Weapons;
using UnityEngine;

namespace QuackQuack.Gameplay.Weapons
{
    public sealed class WeaponRunner : MonoBehaviour
    {
        private interface IAttackPattern
        { void Fire(WeaponRunner runner, WeaponDefinition definition, WeaponLevel stats, float hitRadius, Vector2 direction, QuackTarget target); }
        private sealed class ProjectilePattern : IAttackPattern
        {
            private readonly ProjectileMotion motion;
            public ProjectilePattern(ProjectileMotion motion) { this.motion = motion; }
            public void Fire(WeaponRunner r, WeaponDefinition d, WeaponLevel s, float hitRadius, Vector2 direction, QuackTarget target)
            {
                int count = Mathf.Min(s.ProjectileCount, r.capacity - r.active.Count);
                for (int i = 0; i < count; i++)
                {
                    float angle = count <= 1 ? 0 : d.ConeAngle * (i / (float)(count - 1) - 0.5f);
                    Vector2 shotDirection = Quaternion.Euler(0, 0, angle) * direction;
                    r.Launch(d, s, hitRadius, motion, shotDirection, target);
                }
            }
        }
        private sealed class AreaPattern : IAttackPattern
        {
            private readonly bool cone;
            public AreaPattern(bool cone) { this.cone = cone; }
            public void Fire(WeaponRunner r, WeaponDefinition d, WeaponLevel s, float hitRadius, Vector2 direction, QuackTarget target) =>
                r.AreaHit(d, s, r.owner.position, direction, cone, null);
        }
        private static readonly IAttackPattern[] patterns =
        {
            new ProjectilePattern(ProjectileMotion.Returning), new ProjectilePattern(ProjectileMotion.Trap),
            new AreaPattern(true), new AreaPattern(false), new ProjectilePattern(ProjectileMotion.Homing),
            new ProjectilePattern(ProjectileMotion.Straight)
        };
        private struct Slot { public WeaponDefinition Definition; public int Level; public double Next; }
        private readonly Slot[] slots = new Slot[BuildState.SlotLimit];
        private readonly Dictionary<string, WeaponDefinition> catalog = new Dictionary<string, WeaponDefinition>(StringComparer.Ordinal);
        private readonly Collider2D[] overlaps = new Collider2D[128];
        private readonly RaycastHit2D[] contacts = new RaycastHit2D[128];
        private readonly long[] contactLeases = new long[128];
        private readonly int[] areaHits = new int[128];
        private List<WeaponProjectile> active;
        private PoolService pools;
        private RunState run;
        private BuildState build;
        private GameplayEventBus events;
        private Transform owner;
        private Func<TerrainType> terrain;
        private string poolKey;
        private int capacity, historyVersion = -1, areaHitCount;
        private long tick, correlation;
        private double clock;
        private bool initialized;
        private WeaponVisuals visuals;
        public bool AutomaticTick { get; set; } = true;
        private string primaryWeaponId;
        public string PrimaryWeaponId
        {
            get=>primaryWeaponId;
            set
            {
                if(value!=null&&string.IsNullOrWhiteSpace(value))throw new ArgumentException("A nonempty primary ID is required.",nameof(value));
                if(primaryWeaponId==value)return;primaryWeaponId=value;historyVersion=-1;
            }
        }
        public RelicLoadout Relics { get; set; }
        public UpgradeSystem Upgrades { get; set; }
        public Vector2 Facing { get; set; } = Vector2.right;
        public int ActiveProjectileCount => active == null ? 0 : active.Count;
        public SessionWeaponScheduler ExportSchedule()
        {
            if(!initialized)throw new InvalidOperationException("No weapon scheduler to capture.");
            var saved=new List<SessionWeaponSlot>();
            for(int i=0;i<slots.Length;i++)if(slots[i].Definition!=null)
                saved.Add(new SessionWeaponSlot{Index=i,ContentId=slots[i].Definition.Id,Level=slots[i].Level,Next=slots[i].Next});
            return new SessionWeaponScheduler{Clock=clock,Tick=tick,Correlation=correlation,FacingX=Facing.x,FacingY=Facing.y,
                HistoryVersion=historyVersion,Capacity=capacity,ActiveProjectiles=ActiveProjectileCount,Slots=saved.ToArray()};
        }
        public void RestoreSchedule(SessionWeaponScheduler saved)
        {
            if(!initialized||gameObject.activeInHierarchy||active.Count!=0)throw new InvalidOperationException("Schedule restore requires a fresh inactive runner.");
            SnapshotValue.Require(saved!=null&&saved.Clock>=0&&!double.IsInfinity(saved.Clock)&&saved.Tick>=0&&saved.Correlation>=0&&saved.Capacity==capacity&&
                saved.HistoryVersion>=-1&&saved.HistoryVersion<=build.History.Count&&saved.Slots!=null&&saved.Slots.Length<=slots.Length,"Invalid weapon schedule.");
            var restored=new Slot[slots.Length];var used=new HashSet<int>();var ids=new HashSet<string>();
            foreach(var item in saved.Slots)
            {
                SnapshotValue.Require(item!=null&&item.Index>=0&&item.Index<slots.Length&&used.Add(item.Index)&&item.ContentId!=null&&ids.Add(item.ContentId)&&
                    catalog.TryGetValue(item.ContentId,out var definition)&&item.Level>=1&&item.Level<=definition.LevelCount&&
                    item.Next>=0&&!double.IsInfinity(item.Next)&&!IsManualPrimary(item.ContentId),"Invalid scheduled slot.");
                restored[item.Index]=new Slot{Definition=catalog[item.ContentId],Level=item.Level,Next=item.Next};
            }
            var facing=new Vector2(SnapshotValue.Single(saved.FacingX),SnapshotValue.Single(saved.FacingY));
            Array.Copy(restored,slots,slots.Length);clock=saved.Clock;tick=saved.Tick;correlation=saved.Correlation;Facing=facing;historyVersion=saved.HistoryVersion;
        }
        private static ContactFilter2D TargetFilter => new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = 1 << 9 };
        private static ContactFilter2D TravelFilter => new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = (1 << 8) | (1 << 9) };

        public static void RegisterProjectilePool(PoolService pools, string key, int capacity, Transform parent = null)
        {
            pools.Register(key, PoolFamily.Projectile, () =>
            {
                var instance = new GameObject("Weapon projectile");
                instance.SetActive(false);
                if (parent != null) instance.transform.SetParent(parent, false);
                return instance.AddComponent<WeaponProjectile>();
            }, capacity);
        }

        public void Initialize(RunState run, BuildState build, PoolService pools, GameplayEventBus events,
            Transform owner, Func<TerrainType> terrain, IEnumerable<WeaponDefinition> definitions, string poolKey, int capacity)
        {
            if (initialized) throw new InvalidOperationException("Weapon runner is already initialized.");
            if (run == null || build == null || pools == null || events == null || owner == null || terrain == null || definitions == null)
                throw new ArgumentNullException("Weapon runner services");
            if (capacity <= 0 || string.IsNullOrWhiteSpace(poolKey)) throw new ArgumentException("A bounded projectile pool is required.");
            foreach (var definition in definitions)
            {
                if (definition == null || !definition.IsValid(out _)) throw new ArgumentException("Invalid weapon definition.");
                catalog.Add(definition.Id, definition);
            }
            this.run = run; this.build = build; this.pools = pools; this.events = events; this.owner = owner;
            this.terrain = terrain; this.poolKey = poolKey; this.capacity = capacity;
            if(primaryWeaponId==null)
            {
                var player=owner.GetComponentInParent<QuackQuack.Gameplay.Player.PlayerController>();
                if(player!=null&&player.PrimaryAttack!=null)PrimaryWeaponId=player.Definition.PrimaryAttackPolicy.Weapon.Id;
            }
            active = new List<WeaponProjectile>(capacity);
            visuals = gameObject.AddComponent<WeaponVisuals>();
            visuals.Initialize(slots.Length, capacity);
            run.Changed += OnRunChanged;
            initialized = true;
        }

        private void Update() { if (AutomaticTick) Advance(Time.deltaTime); }

        public void Advance(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!initialized || !isActiveAndEnabled) return;
            if (pools.IsDisposed) { ReleaseAll(); return; }
            if (owner == null || run.Outcome.HasValue || run.Phase == RunPhase.Results) { ReleaseAll(); return; }
            if (!run.IsSimulating) return;
            clock += seconds; tick++;
            visuals.Advance(clock);
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (i >= active.Count) continue;
                var projectile = active[i];
                if (!pools.IsActive(projectile, PoolFamily.Projectile) || Step(projectile, seconds))
                {
                    pools.Release(projectile);
                    if (i < active.Count && active[i] == projectile) active.RemoveAt(i);
                }
                if (!isActiveAndEnabled || !run.IsSimulating)
                { if (run.Outcome.HasValue) ReleaseAll(); return; }
            }
            RefreshSlots();
            visuals.HideAuras();
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot.Definition == null) continue;
                var ground = terrain();
                var stats = slot.Definition.GetLevel(slot.Level, ground);
                float hitRadius = slot.Definition.HitRadius;
                if (Upgrades != null)
                {
                    var effective = Upgrades.ResolveWeaponAttributes(slot.Definition, slot.Level, ground, Relics);
                    hitRadius = effective.HitRadius;
                    stats = new WeaponLevel(effective.Damage, effective.AttackInterval, effective.Range,
                        stats.ProjectileCount, effective.AreaRadius);
                }
                else if (Relics != null)
                {
                    if (slot.Definition.Behavior == WeaponBehavior.Bubbles)
                        hitRadius = Relics.ApplyEffects(hitRadius, RelicAttribute.Area, ground);
                    stats = new WeaponLevel(Relics.ApplyEffects(stats.Damage, RelicAttribute.Damage, ground),
                        stats.Cooldown / (1 + Relics.GetBonus(RelicAttribute.AttackSpeed, ground)),
                        Relics.ApplyEffects(stats.Range, RelicAttribute.Range, ground), stats.ProjectileCount,
                        Relics.ApplyEffects(stats.AreaRadius, RelicAttribute.Area, ground));
                }
                if (slot.Definition.Behavior == WeaponBehavior.EnergyAura)
                    visuals.ShowAura(i, owner.position, Mathf.Max(stats.AreaRadius, slot.Definition.HitRadius),
                        slot.Definition.ProjectileSprite, clock, slot.Definition.ProjectileMaterial);
                if (clock < slot.Next) continue;
                var target = Nearest(owner.position, stats.Range);
                Vector2 direction = Facing.sqrMagnitude > 0 && Finite(Facing) ? Facing.normalized : Vector2.right;
                if (slot.Definition.TargetMode == WeaponTargetMode.NearestEnemy)
                {
                    if (target == null) continue;
                    direction = ((Vector2)target.transform.position - (Vector2)owner.position).normalized;
                }
                if (slot.Definition.Behavior == WeaponBehavior.FrontalQuack)
                    visuals.PulseFrontal(i, owner.position, direction, stats.Range, slot.Definition.ConeAngle, clock,
                        slot.Definition.ProjectileSprite,slot.Definition.ProjectileMaterial);
                patterns[(int)slot.Definition.Behavior].Fire(this, slot.Definition, stats, hitRadius, direction, target);
                slot.Next = clock + stats.Cooldown; slots[i] = slot;
                if (!isActiveAndEnabled || !run.IsSimulating)
                { if (run.Outcome.HasValue) ReleaseAll(); return; }
            }
        }

        private void RefreshSlots()
        {
            if (historyVersion == build.History.Count) return;
            historyVersion = build.History.Count;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Definition != null && (!build.Weapons.ContainsKey(slots[i].Definition.Id)||IsManualPrimary(slots[i].Definition.Id))) slots[i] = default;
            foreach (var entry in build.Weapons)
            {
                if(IsManualPrimary(entry.Key))continue;
                if (!catalog.TryGetValue(entry.Key, out var definition)) continue;
                int slot = -1;
                for (int i = 0; i < slots.Length; i++) if (slots[i].Definition == definition) { slot = i; break; }
                if (slot < 0) for (int i = 0; i < slots.Length; i++) if (slots[i].Definition == null) { slot = i; break; }
                if (slot < 0) continue;
                slots[slot].Definition = definition; slots[slot].Level = entry.Value;
            }
        }

        private bool IsManualPrimary(string id)=>primaryWeaponId!=null &&
            (id==primaryWeaponId||(build.Evolutions.TryGetValue(primaryWeaponId,out var result)&&id==result));

        private void Launch(WeaponDefinition definition, WeaponLevel stats, float hitRadius, ProjectileMotion motion, Vector2 direction, QuackTarget target)
        {
            if (active.Count >= capacity) return;
            var projectile = pools.Acquire<WeaponProjectile>(poolKey);
            if (projectile == null) return;
            projectile.Begin(definition, stats, motion, owner.position, direction, target, hitRadius);
            active.Add(projectile);
        }

        private bool Step(WeaponProjectile p, float seconds)
        {
            if (p.Definition == null) return true;
            float half = p.Definition.ProjectileLifetime * 0.5f;
            if (p.Motion == ProjectileMotion.Returning && p.Age < half && seconds > half - p.Age)
            {
                float outbound = half - p.Age;
                if (StepSegment(p, outbound)) return true;
                p.BeginInbound();
                return StepSegment(p, seconds - outbound);
            }
            return StepSegment(p, seconds);
        }

        private bool StepSegment(WeaponProjectile p, float seconds)
        {
            if (p.Definition == null) return true;
            float step = Mathf.Min(seconds, p.Definition.ProjectileLifetime - p.Age);
            if (p.Motion == ProjectileMotion.Returning)
            {
                // A zero-time refresh must not consume the inbound passage or deal damage.
                if (step <= 0) return p.Age >= p.Definition.ProjectileLifetime;
                if (p.Age >= p.Definition.ProjectileLifetime * 0.5f) p.BeginInbound();
            }
            Vector2 from = p.transform.position;
            if (p.Motion == ProjectileMotion.Returning && p.Passage == ProjectilePassage.Inbound)
                p.Direction = ((Vector2)owner.position - from).normalized;
            if (p.Motion == ProjectileMotion.Homing)
            {
                if (!ValidTarget(p.Target)) p.Target = Nearest(from, p.Stats.Range);
                if (p.Target != null)
                {
                    Vector2 desired = (Vector2)p.Target.transform.position - from;
                    float angle = Vector2.SignedAngle(p.Direction, desired);
                    float turn = Mathf.Clamp(angle, -p.Definition.TurnSpeed * step, p.Definition.TurnSpeed * step);
                    p.Direction = Quaternion.Euler(0, 0, turn) * p.Direction;
                }
            }
            Vector2 to = p.Motion == ProjectileMotion.Trap ? from :
                p.Motion == ProjectileMotion.Returning && p.Passage == ProjectilePassage.Inbound ?
                Vector2.MoveTowards(from, owner.position, p.Definition.ProjectileSpeed * step) :
                from + p.Direction * (p.Definition.ProjectileSpeed * step);
            p.Age += step;
            p.Present();
            if (p.Motion == ProjectileMotion.Trap)
            {
                var target = Nearest(from, Mathf.Max(p.Stats.AreaRadius, p.Definition.HitRadius));
                if (target != null) { AreaHit(p.Definition, p.Stats, from, p.Direction, false, p); return true; }
            }
            else
            {
                Vector2 delta = to - from;
                int count = Physics2D.CircleCast(from, p.HitRadius, delta.normalized, TravelFilter, contacts, delta.magnitude);
                // Stable nearest-first order, so an obstacle blocks targets behind it.
                for (int i = 1; i < count; i++)
                {
                    var value = contacts[i]; int j = i - 1;
                    while (j >= 0 && contacts[j].distance > value.distance) { contacts[j + 1] = contacts[j]; j--; }
                    contacts[j + 1] = value;
                }
                // Capture identity before damage callbacks can despawn/reuse an actor.
                if (p.Motion == ProjectileMotion.Returning)
                    for (int i = 0; i < count; i++)
                    {
                        var enemy = contacts[i].collider.GetComponentInParent<PooledEnemy>();
                        contactLeases[i] = enemy != null ? enemy.LeaseId : 0;
                    }
                for (int i = 0; i < count; i++)
                {
                    var contact = contacts[i];
                    if (contact.collider.gameObject.layer == 8) { p.transform.position = contact.centroid; return true; }
                    var target = contact.collider.GetComponentInParent<QuackTarget>();
                    if (!ValidTarget(target)) continue;
                    if (p.Motion == ProjectileMotion.Homing)
                    { AreaHit(p.Definition, p.Stats, contact.point, p.Direction, false, p); return true; }
                    var enemy = p.Motion == ProjectileMotion.Returning ? target.GetComponentInParent<PooledEnemy>() : null;
                    long targetLease = enemy != null ? enemy.LeaseId : 0;
                    if (p.Motion == ProjectileMotion.Returning && contactLeases[i] != targetLease) continue;
                    if (p.MarkHit(target.GetInstanceID(), targetLease)) Hit(p.Definition, p.Stats.Damage, target);
                    if (!pools.IsActive(p, PoolFamily.Projectile) || !run.IsSimulating) return true;
                }
            }
            p.transform.position = to;
            return p.Age >= p.Definition.ProjectileLifetime;
        }

        private QuackTarget Nearest(Vector2 position, float range)
        {
            int count = Physics2D.OverlapCircle(position, range, TargetFilter, overlaps);
            QuackTarget nearest = null; float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var target = overlaps[i].GetComponentInParent<QuackTarget>();
                if (!ValidTarget(target)) continue;
                float candidate = ((Vector2)target.transform.position - position).sqrMagnitude;
                if (candidate < distance || (candidate == distance && (nearest == null || target.GetInstanceID() < nearest.GetInstanceID())))
                { nearest = target; distance = candidate; }
            }
            return nearest;
        }

        private void AreaHit(WeaponDefinition definition, WeaponLevel stats, Vector2 position, Vector2 direction, bool cone, WeaponProjectile projectile)
        {
            float radius = cone ? stats.Range : Mathf.Max(stats.AreaRadius, definition.HitRadius);
            if ((definition.Behavior == WeaponBehavior.Eggs || definition.Behavior == WeaponBehavior.Rockets) && projectile != null)
                visuals.PulseEggArea(position, radius, clock, definition.Behavior==WeaponBehavior.Rockets);
            int count = Physics2D.OverlapCircle(position, radius, TargetFilter, overlaps);
            areaHitCount = 0;
            for (int i = 0; i < count; i++)
            {
                var target = overlaps[i].GetComponentInParent<QuackTarget>();
                if (!ValidTarget(target)) continue;
                Vector2 delta = (Vector2)target.transform.position - position;
                if (cone && Vector2.Angle(direction, delta) > definition.ConeAngle * 0.5f) continue;
                if (definition.Behavior != WeaponBehavior.EnergyAura &&
                    Physics2D.Linecast(position, target.transform.position, 1 << 8).collider != null) continue;
                int id = target.GetInstanceID(); bool seen = false;
                for (int j = 0; j < areaHitCount; j++) if (areaHits[j] == id) { seen = true; break; }
                if (seen || (projectile != null && !projectile.MarkHit(id))) continue;
                areaHits[areaHitCount++] = id;
                Hit(definition, stats.Damage, target);
                if (!isActiveAndEnabled || !run.IsSimulating) return;
            }
        }

        private void Hit(WeaponDefinition definition, float damage, QuackTarget target)
        {
            if (!ValidTarget(target)) return;
            if (target.HasCombatBinding)
            { target.ApplyBoundDamage(damage, definition.GetInstanceID(), tick, owner.position); return; }
            float applied = Mathf.Min(damage, target.Health);
            target.Health -= applied;
            bool defeated = target.Health <= 0;
            long id = ++correlation;
            int targetId = target.GetInstanceID();
            Vector2 position = target.transform.position;
            events.Publish(new CombatEvent(tick, id, definition.GetInstanceID(), targetId, position, applied, CombatEventType.DamageApplied));
            if (defeated)
                events.Publish(new CombatEvent(tick, id, definition.GetInstanceID(), targetId, position, 0, CombatEventType.EntityDefeated));
        }
        private static bool ValidTarget(QuackTarget target) => target != null && target.isActiveAndEnabled && !target.IsProjectile && target.Health > 0;
        private static bool Finite(Vector2 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.x) && !float.IsInfinity(v.y);
        private void ReleaseAll()
        {
            visuals?.HideAll();
            if (active == null) return;
            foreach (var projectile in active) pools.Release(projectile);
            active.Clear();
        }
        private void OnDisable() { ReleaseAll(); }
        private void OnRunChanged(RunPhase phase)
        {
            if (run.Outcome.HasValue || phase == RunPhase.Results) visuals?.HideAll();
        }
        private void OnDestroy()
        {
            if (run != null) run.Changed -= OnRunChanged;
            ReleaseAll();
        }
    }
}
