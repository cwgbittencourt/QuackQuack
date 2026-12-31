using QuackQuack.Content.Characters;
using QuackQuack.Content.Weapons;
using QuackQuack.Content.Passives;
using System.Collections.Generic;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Gameplay.Terrain;
using QuackQuack.Platform.Input;
using QuackQuack.Systems.Run;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Upgrades;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QuackQuack.Gameplay.Player
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private CharacterDefinition definition;
        // Keep the serialized name; this list now accepts both land and water volumes.
        [SerializeField] private TerrainZone[] water;
        private IPlayerInput input;
        private bool awaitingRestoredNeutral;
        private UnifiedPlayerInput ContextInput => ownedInput ?? input as UnifiedPlayerInput;
        private InputSource lastInputSource;
        public InputSource HintInputSource
        {
            get
            {
                if (input is UnifiedPlayerInput unified)
                {
                    if (Application.isMobilePlatform) return unified.ControllerAvailable ? InputSource.Gamepad : InputSource.Touch;
                    return unified.Source == InputSource.Gamepad && !unified.ControllerAvailable ? InputSource.Keyboard : unified.Source;
                }
                return lastInputSource;
            }
        }
        private UnifiedPlayerInput ownedInput;
        private RunState run;
        private GameplayEventBus events;
        private Rigidbody2D body;
        private Vector2 move;
        private Vector2 physicsStart, checkedPosition;
        private CircleCollider2D shape;
        private readonly RaycastHit2D[] terrainHits = new RaycastHit2D[32];
        private bool requestedQuack;
        private double nextQuack, simulationSeconds;
        private RunPhase previousPhase;
        private float statusUntil;
        private long wave, tick;
        private readonly Collider2D[] overlaps = new Collider2D[128];
        private readonly Collider2D[] primaryOverlaps = new Collider2D[2048];
        private readonly QuackTarget[] primaryTargets = new QuackTarget[512];
        private readonly long[] primaryTargetLeases = new long[512];
        private readonly HashSet<int> primaryTargetIds = new HashSet<int>(512);
        private Vector2 lastFacing=Vector2.right;
        private bool restoredMotionPending;
        private Vector2 restoredVelocity;
        private float restoredAngularVelocity;
        public Vector2 QuackFacing => lastFacing;
        private QuackSystem quack = new QuackSystem();
        public SessionPlayer ExportPrimarySnapshot(System.Func<int,long> durableId)
        {
            if(PrimaryAttack==null||State==null)throw new System.InvalidOperationException("No manual primary to capture.");
            var primary=PrimaryAttack.Export();primary.LastFacingX=lastFacing.x;primary.LastFacingY=lastFacing.y;
            primary.AttackOrdinal=wave;primary.Hits=quack.ExportHits(durableId);
            var p=body!=null?body:GetComponent<Rigidbody2D>();var velocity=restoredMotionPending?restoredVelocity:p.linearVelocity;
            return new SessionPlayer{EntityId=durableId(GetInstanceID()),ContentId=definition.Id,X=p.position.x,Y=p.position.y,
                VelocityX=velocity.x,VelocityY=velocity.y,AngularVelocity=restoredMotionPending?restoredAngularVelocity:p.angularVelocity,Heading=p.rotation,ScaleX=transform.localScale.x,ScaleY=transform.localScale.y,
                Health=State.Health,MaxHealth=State.MaxHealth,Breath=State.Breath.Current,MaxBreath=State.Breath.Capacity,
                InvulnerabilityRemaining=System.Math.Max(0,State.InvulnerableUntil-run.ElapsedSeconds),Terrain=State.Terrain,
                EnemySlowMultiplier=EnemySlowMultiplier,LastFacingX=lastFacing.x,LastFacingY=lastFacing.y,
                SimulationTick=tick,LastWaveOrdinal=wave,PrimaryAttack=primary};
        }
        public void RestorePrimarySnapshot(CharacterDefinition character,SessionPlayer saved,SessionClock clock,RunState restoredRun,
            GameplayEventBus bus,IPlayerInput restoredInput,UpgradeSystem upgrades,RelicLoadout relics)
        {
            if(gameObject.activeInHierarchy||State!=null)throw new System.InvalidOperationException("Restore requires a private inactive player.");
            var policy=character.PrimaryAttackPolicy;if(policy==null)throw new System.ArgumentException("Missing primary policy.");
            var primary=PrimaryAttackState.Restore(saved.PrimaryAttack,policy.RecoveryThreshold);
            var state=PlayerState.Restore(saved,policy.LandRecovery,policy.WaterRecovery,restoredRun.ElapsedSeconds);
            SnapshotValue.Require(clock!=null&&clock.ProducerId=="player-fixed"&&clock.Tick==saved.SimulationTick&&clock.Accumulator>=0&&
                !double.IsInfinity(clock.Accumulator)&&clock.NextEventTime>=0&&!double.IsInfinity(clock.NextEventTime),"Invalid player clock.");
            SnapshotValue.Require(saved.LastWaveOrdinal==saved.PrimaryAttack.AttackOrdinal&&primary.SimulationTick<=clock.Tick,"Inconsistent primary ordinals.");
            var facing=new Vector2(SnapshotValue.Single(saved.LastFacingX),SnapshotValue.Single(saved.LastFacingY));
            SnapshotValue.Require(System.Math.Abs(facing.sqrMagnitude-1)<.0001f&&saved.LastFacingX==saved.PrimaryAttack.LastFacingX&&saved.LastFacingY==saved.PrimaryAttack.LastFacingY,"Invalid saved facing.");
            Initialize(character,restoredInput,restoredRun,bus);State=state;PrimaryAttack=primary;Upgrades=upgrades;Relics=relics;
            lastFacing=facing;tick=clock.Tick;simulationSeconds=clock.Accumulator;nextQuack=clock.NextEventTime;wave=saved.LastWaveOrdinal;
            EnemySlowMultiplier=SnapshotValue.Single(saved.EnemySlowMultiplier);SetEnemySlow(EnemySlowMultiplier);
            var position=new Vector2(SnapshotValue.Single(saved.X),SnapshotValue.Single(saved.Y));
            float rotation=SnapshotValue.Single(saved.Heading);
            // Inactive Rigidbody2D objects derive their pose from Transform on activation.
            // Restore that pose too; setting only body.position loses it during reconstruction.
            transform.SetPositionAndRotation(position,Quaternion.Euler(0,0,rotation));
            transform.localScale=new Vector3(SnapshotValue.Single(saved.ScaleX),SnapshotValue.Single(saved.ScaleY),transform.localScale.z);
            body=GetComponent<Rigidbody2D>();body.position=position;body.rotation=rotation;
            restoredVelocity=new Vector2(SnapshotValue.Single(saved.VelocityX),SnapshotValue.Single(saved.VelocityY));
            restoredAngularVelocity=SnapshotValue.Single(saved.AngularVelocity);restoredMotionPending=true;
            body.linearVelocity=Vector2.zero;body.angularVelocity=0;
            move=Vector2.zero;requestedQuack=false;
            awaitingRestoredNeutral=true;
        }
        public void RestorePrimaryHitBindings(SessionPrimaryAttack saved,System.Func<long,int> resolve)
        {
            if(gameObject.activeInHierarchy||State==null)throw new System.InvalidOperationException("Hit binding requires the staged player.");
            var restored=QuackSystem.Restore(saved.AttackOrdinal,saved.Hits,resolve);
            quack.Resolved-=ForwardCombat;quack=restored;quack.Resolved+=ForwardCombat;
        }
        public PlayerState State { get; private set; }
        public PrimaryAttackState PrimaryAttack { get; private set; }
        public float PrimaryAttackCost => definition?.PrimaryAttackPolicy?.Cost??definition?.Quack?.Cost??0;
        public SimulationCaptureCoordinator CaptureCoordinator { get; private set; }
        internal bool UsesRun(RunState candidate)=>ReferenceEquals(run,candidate);
        public SessionClock ExportSimulationClock() => new SessionClock { ProducerId="player-fixed",Tick=tick,Accumulator=simulationSeconds,NextEventTime=nextQuack };
        internal void BindCaptureCoordinator(SimulationCaptureCoordinator coordinator)
        {
            if(CaptureCoordinator!=null && CaptureCoordinator!=coordinator)throw new System.InvalidOperationException("Player already has a capture owner.");
            CaptureCoordinator=coordinator;
        }
        internal void UnbindCaptureCoordinator(SimulationCaptureCoordinator coordinator) { if(CaptureCoordinator==coordinator)CaptureCoordinator=null; }
        internal void DiscardCaptureInput() { input?.Read();move=Vector2.zero;requestedQuack=false;RefreshInputContext(); }
        private bool CaptureBlocked => CaptureCoordinator?.BlocksNewSteps??false;
        public event System.Action RelicsRequested;
        public event System.Action QuackRecoveryDenied;
        private bool menuInputBlocked;
        public void SetMenuInputBlocked(bool blocked) { menuInputBlocked = blocked; RefreshInputContext(); ClearCommands(); }
        public RelicLoadout Relics { get; set; }
        public UpgradeSystem Upgrades { get; set; }
        public float EnemySlowMultiplier {get;private set;}=1;
        public void SetEnemySlow(float multiplier)
        {
            if(float.IsNaN(multiplier)||float.IsInfinity(multiplier)||multiplier<=0||multiplier>1)throw new System.ArgumentOutOfRangeException(nameof(multiplier));
            EnemySlowMultiplier=multiplier;
        }
        public string Status { get; private set; } = string.Empty;
        public CharacterDefinition Definition => definition;
        public bool VisualSimulationActive => CanSimulate;
        public void SetExternalPauseButton(bool available)
        { ContextInput?.SetExternalPauseButton(available); }
        public bool QuackReady => !CaptureBlocked && !menuInputBlocked && CanSimulate && State.Breath.Current>0 &&
            (PrimaryAttack!=null?PrimaryAttack.CanUse:simulationSeconds>=nextQuack);

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            shape = GetComponent<CircleCollider2D>();
            body.gravityScale = 0;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void Start()
        {
            if (State != null) return;
            var bootstrap = GameBootstrap.Instance;
            if(bootstrap!=null && bootstrap.Mode==BootstrapMode.Restore)return;
            if (bootstrap == null) { Debug.LogError("PlayerController requires run services.", this); enabled = false; return; }
            ownedInput = new UnifiedPlayerInput();
            Initialize(definition, ownedInput, bootstrap.Run, bootstrap.Events);
        }

        // Injected input remains owned by the caller; only the default input composition is disposed here.
        public void Initialize(CharacterDefinition character, IPlayerInput playerInput, RunState runState, GameplayEventBus eventBus)
        {
            if (State != null) throw new System.InvalidOperationException("Player is already initialized.");
            if (character == null) throw new System.ArgumentNullException(nameof(character));
            if (!character.IsValid(out var reason) || !character.Quack.IsValid(out reason))
                throw new System.ArgumentException(reason, nameof(character));
            input = playerInput ?? throw new System.ArgumentNullException(nameof(playerInput));
            run = runState ?? throw new System.ArgumentNullException(nameof(runState));
            previousPhase = run.Phase;
            events = eventBus ?? throw new System.ArgumentNullException(nameof(eventBus));
            definition = character;
            var q = character.Quack;
            var policy=character.PrimaryAttackPolicy;
            State = new PlayerState(character.Health,policy!=null?policy.Capacity:q.Capacity,
                policy!=null?policy.LandRecovery:q.LandRecovery,policy!=null?policy.WaterRecovery:q.WaterRecovery);
            if(policy!=null)PrimaryAttack=new PrimaryAttackState(policy.RecoveryThreshold);
            quack.Resolved += ForwardCombat;
            run.Changed += OnRunChanged;
            RefreshInputContext();
        }

        private void Update()
        {
            if (State == null) return;
            ApplyCommand(input.Read());
        }

        public void ApplyCommand(PlayerCommand command)
        {
            lastInputSource = command.Source;
            if (State == null || !isActiveAndEnabled) return;
            if(awaitingRestoredNeutral)
            {
                awaitingRestoredNeutral=command.Move!=Vector2.zero||command.QuackPressed||command.PausePressed||command.RelicsPressed;
                ClearCommands();return;
            }
            if(CaptureBlocked){ClearCommands();return;}
            if (menuInputBlocked) { ClearCommands(); return; }
            if (command.RelicsPressed && !command.PausePressed) { RelicsRequested?.Invoke(); ClearCommands(); return; }
            if (command.PausePressed)
            {
                if (run.IsSimulating) run.TryTransition(RunPhase.Paused);
                else if (run.Phase == RunPhase.Paused) run.TryResume();
                ClearCommands();
                return;
            }
            if (!CanSimulate) { ClearCommands(); return; }
            move = command.Move;
            requestedQuack |= command.QuackPressed;
        }

        private void FixedUpdate()
        {
            if (CaptureBlocked || !CanSimulate) { ClearCommands(); return; }
            using(var mutation=CaptureCoordinator!=null?CaptureCoordinator.BeginStep():default)
                AdvancePhysicalStep();
        }
        private void AdvancePhysicalStep()
        {
            physicsStart = checkedPosition = body.position;
            simulationSeconds += Time.fixedDeltaTime;
            tick++;
            var terrain = TerrainZone.Resolve(water, body.position, State.Terrain);
            if (terrain != State.Terrain)
            {
                State.Terrain = terrain;
                events.Publish(new PresentationEvent(tick, wave, PresentationEventType.TerrainChanged, EventPriority.Essential, 1, body.position));
            }
            float speed = TerrainAffinity.Select(definition.LandSpeed, definition.WaterSpeed, terrain);
            var policy=definition.PrimaryAttackPolicy;
            float recovery = terrain==TerrainType.Water?(policy!=null?policy.WaterRecovery:definition.Quack.WaterRecovery):
                (policy!=null?policy.LandRecovery:definition.Quack.LandRecovery);
            if (Upgrades != null)
            {
                var effective = Upgrades.ResolvePlayerAttributes(definition, terrain, Relics);
                State.Breath.SetCapacity(effective.BreathCapacity);
                speed = effective.MovementSpeed; recovery = effective.BreathRecovery;
            }
            else
            {
                State.Breath.SetCapacity(policy!=null?policy.Capacity:definition.Quack.Capacity);
                speed *= 1 + (Relics?.GetBonus(RelicAttribute.MovementSpeed, terrain) ?? 0);
                recovery *= 1 + (Relics?.GetBonus(RelicAttribute.BreathRecovery, terrain) ?? 0);
            }
            body.linearVelocity = move * speed;
            if(move.sqrMagnitude>0.0001f)lastFacing=move.normalized;
            body.linearVelocity*=EnemySlowMultiplier;
            bool wasFull = State.Breath.IsFull;
            State.Breath.RecoverAtRate(Time.fixedDeltaTime, recovery);
            if(PrimaryAttack!=null){PrimaryAttack.Advance(State.Breath,Time.fixedDeltaTime,tick,true);nextQuack=simulationSeconds+PrimaryAttack.RemainingCooldown;}
            if (!wasFull && State.Breath.IsFull)
                events.Publish(new PresentationEvent(tick, wave, PresentationEventType.BreathReady, EventPriority.Essential, 1, body.position));
            if (requestedQuack) { ActivateQuack(); requestedQuack = false; }
        }

        // Kinematic actors (including the boss landing) can depenetrate a dynamic body
        // through a wall despite CCD. Sweep the actual solver displacement from this
        // step's starting point, retaining pressure only along walkable space.
        private void OnCollisionEnter2D(Collision2D collision) => ConstrainPhysicsDisplacement();
        private void OnCollisionStay2D(Collision2D collision) => ConstrainPhysicsDisplacement();
        private void ConstrainPhysicsDisplacement()
        {
            if (!CanSimulate) return;
            if (body.position == checkedPosition) return; // One query for the same solver result, regardless of contact count.
            checkedPosition = body.position;
            Vector2 delta = body.position - physicsStart;
            float distance = delta.magnitude;
            if (distance <= 0.00001f) return;
            Vector2 direction = delta / distance;
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = 1 << 8 };
            // Match the circular player's authored shape, including scale and offset.
            float radius = shape.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            Vector2 offset = transform.TransformVector(shape.offset);
            int count = gameObject.scene.GetPhysicsScene2D().CircleCast(physicsStart + offset, radius, direction, distance, filter, terrainHits);
            float allowed = count == terrainHits.Length ? 0 : distance;
            for (int i = 0; i < count; i++) {
                var hit = terrainHits[i];
                if (Vector2.Dot(direction, hit.normal) >= -0.0001f) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0, hit.distance - 0.001f));
            }
            if (allowed >= distance) return;
            body.position = physicsStart + direction * allowed;
            checkedPosition = body.position;
            transform.position = new Vector3(body.position.x, body.position.y, transform.position.z);
        }
        public bool ActivateQuack()
        {
            if (!CanSimulate || CaptureBlocked || menuInputBlocked) return false;
            if(PrimaryAttack!=null)return ActivatePrimary();
            var q = definition.Quack;
            if (simulationSeconds < nextQuack)
            { SetStatus("Quack recarregando."); return false; }
            if (!State.Breath.TryConsume(q.Cost, out var full))
            { SetStatus("Sem Fôlego para usar o Quack."); return false; }
            nextQuack = simulationSeconds + q.Cooldown;
            quack.BeginWave(++wave);
            SetStatus(full ? "QUACK APRIMORADO!" : "Quack!");
            int source = GetInstanceID();
            events.Publish(new CombatEvent(tick, wave, source, source, body.position, q.Range, CombatEventType.QuackActivated));
            events.Publish(new PresentationEvent(tick, wave, PresentationEventType.BreathConsumed, EventPriority.Essential, 0.5f, body.position));
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = 1 << 9 };
            int count = Physics2D.OverlapCircle(body.position, q.Range, filter, overlaps);
            for (int i = 0; i < count; i++)
            {
                var target = overlaps[i].GetComponentInParent<QuackTarget>();
                if (target == null || target.Health <= 0) continue;
                if (target.IsProjectile && !q.CanReflect(target.Light, target.Reflectable)) continue;
                int id = target.GetInstanceID();
                if (!quack.TryHit(id, target.Interruptible, target.IsProjectile, full, q.Damage, q.Push, q.Interruption, q.FullMultiplier, out var hit)) continue;
                if (target.IsProjectile)
                {
                    target.Velocity = QuackSystem.ReflectedVelocity(target.transform.position, body.position, q.ReflectionSpeed);
                    target.Reflected = true;
                }
                else
                {
                    if (target.HasCombatBinding)
                    {
                        Vector2 position = target.transform.position;
                        var push = (position - body.position).normalized * hit.Knockback;
                        target.ApplyBoundControl(push, hit.InterruptSeconds);
                        if (target.ApplyBoundDamage(hit.Damage, source, tick, body.position) && full)
                            events.Publish(new CombatEvent(tick, wave, source, id, position, 0, CombatEventType.CriticalHit));
                        if (!CanSimulate) break;
                        continue; // Bound actors publish only the accepted damage; no duplicate Quack damage event.
                    }
                    target.Health = Mathf.Max(0, target.Health - hit.Damage);
                    if (hit.InterruptSeconds > 0)
                        target.InterruptedUntil = Mathf.Max(target.InterruptedUntil, (float)run.ElapsedSeconds + hit.InterruptSeconds);
                    var delta = (Vector2)target.transform.position - body.position;
                    if (target.ApplyKnockback(delta.normalized * hit.Knockback) && quack.TryCollision(id))
                        quack.TryEmitCollisionEvent(id, tick, source, target.transform.position);
                }
                quack.TryEmitHitEvents(id, tick, source, target.transform.position);
            }
            return true;
        }

        private bool ActivatePrimary()
        {
            if(PrimaryAttack.RecoveryLocked){QuackRecoveryDenied?.Invoke();return false;}
            if(!PrimaryAttack.CanUse||State.Breath.Current<=0)return false;
            var policy=definition.PrimaryAttackPolicy;var weapon=policy.Weapon;int level=1;
            if(Upgrades!=null)
            {
                if(Upgrades.Build.Evolutions.TryGetValue(weapon.Id,out var evolved))
                {
                    if(evolved!=policy.EvolutionWeapon.Id)throw new System.InvalidOperationException("Unexpected primary evolution.");
                    weapon=policy.EvolutionWeapon;
                }
                if(Upgrades.Build.Weapons.TryGetValue(weapon.Id,out var owned))level=owned;
            }
            var stats=weapon.GetLevel(level,State.Terrain);float damage=stats.Damage,range=stats.Range;
            double cooldown=policy.Cooldown;
            if(Upgrades!=null)
            {
                var effective=Upgrades.ResolveWeaponAttributes(weapon,level,State.Terrain,Relics);
                damage=effective.Damage;range=effective.Range;cooldown/=1+Upgrades.GetPassiveBonus(PassiveAttribute.AttackSpeed);
            }
            else if(Relics!=null){damage=Relics.ApplyEffects(damage,RelicAttribute.Damage,State.Terrain);range=Relics.ApplyEffects(range,RelicAttribute.Range,State.Terrain);}
            cooldown/=1+(Relics?.GetBonus(RelicAttribute.AttackSpeed,State.Terrain)??0);
            long nextWave=checked(wave+1);Vector2 origin=body.position;int count=0;primaryTargetIds.Clear();
            try
            {
                var filter=new ContactFilter2D{useTriggers=true,useLayerMask=true,layerMask=1<<9};
                int contacts=Physics2D.OverlapCircle(origin,range,filter,primaryOverlaps);
                if(contacts==primaryOverlaps.Length)throw new System.InvalidOperationException("Primary combat query saturated; refusing a partial wave.");
                for(int i=0;i<contacts;i++)
                {
                    var target=primaryOverlaps[i].GetComponentInParent<QuackTarget>();
                    if(target==null||!target.isActiveAndEnabled||target.Health<=0)continue;
                    if(target.IsProjectile&&!QuackSystem.CanReflect(target.Light,target.Reflectable))continue;
                    Vector2 delta=(Vector2)target.transform.position-origin;
                    if(delta.sqrMagnitude>range*range||Vector2.Angle(lastFacing,delta)>weapon.ConeAngle*0.5f)continue;
                    if(Physics2D.Linecast(origin,target.transform.position,1<<8).collider!=null)continue;
                    if(!primaryTargetIds.Add(target.GetInstanceID()))continue;
                    if(count==primaryTargets.Length)throw new System.InvalidOperationException("Primary hit identity budget exceeded; refusing a partial wave.");
                    primaryTargetLeases[count]=target.GetComponentInParent<QuackQuack.Gameplay.Enemies.PooledEnemy>()?.LeaseId??0;
                    primaryTargets[count++]=target;
                }
                bool full=State.Breath.IsFull;
                if(!PrimaryAttack.TryUse(State.Breath,policy.Cost,cooldown,tick))return false;
                nextQuack=simulationSeconds+PrimaryAttack.RemainingCooldown;wave=nextWave;quack.BeginWave(wave);
                int source=GetInstanceID();SetStatus(full?"QUACK APRIMORADO!":"Quack!");
                events.Publish(new CombatEvent(tick,wave,source,source,origin,range,CombatEventType.QuackActivated,
                    direction:lastFacing,coneAngle:weapon.ConeAngle,enhanced:full));
                events.Publish(new PresentationEvent(tick,wave,PresentationEventType.BreathConsumed,EventPriority.Essential,0.5f,origin));
                for(int i=0;i<count;i++)
                {
                    var target=primaryTargets[i];if(target==null||!target.isActiveAndEnabled||target.Health<=0)continue;
                    // Notifications may release/reacquire a pooled actor after the query.
                    if((target.GetComponentInParent<QuackQuack.Gameplay.Enemies.PooledEnemy>()?.LeaseId??0)!=primaryTargetLeases[i])continue;
                    int id=target.GetInstanceID();
                    if(!quack.TryHit(id,target.Interruptible,target.IsProjectile,full,damage,policy.Push,policy.Interruption,policy.FullMultiplier,out var hit))continue;
                    if(target.IsProjectile)
                    {
                        target.Velocity=QuackSystem.ReflectedVelocity(target.transform.position,origin,policy.ReflectionSpeed);target.Reflected=true;
                        quack.TryEmitHitEvents(id,tick,source,target.transform.position);
                    }
                    else if(target.HasCombatBinding)
                    {
                        Vector2 position=target.transform.position;target.ApplyBoundControl((position-origin).normalized*hit.Knockback,hit.InterruptSeconds);
                        bool accepted=target.ApplyBoundDamage(hit.Damage,source,tick,origin);
                        quack.MarkHitEventsHandled(id);
                        if(accepted&&full)
                            events.Publish(new CombatEvent(tick,wave,source,id,position,0,CombatEventType.CriticalHit));
                    }
                    else
                    {
                        target.Health=Mathf.Max(0,target.Health-hit.Damage);
                        if(hit.InterruptSeconds>0)target.InterruptedUntil=Mathf.Max(target.InterruptedUntil,(float)run.ElapsedSeconds+hit.InterruptSeconds);
                        if(target.ApplyKnockback(((Vector2)target.transform.position-origin).normalized*hit.Knockback)&&quack.TryCollision(id))
                            quack.TryEmitCollisionEvent(id,tick,source,target.transform.position);
                        quack.TryEmitHitEvents(id,tick,source,target.transform.position);
                    }
                    if(!CanSimulate)break;
                }
                return true;
            }
            finally{for(int i=0;i<count;i++)primaryTargets[i]=null;System.Array.Clear(primaryOverlaps,0,primaryOverlaps.Length);primaryTargetIds.Clear();}
        }

        public void SetStatus(string value) { Status = value; statusUntil = Time.time + 2; }
        public HudSnapshot Snapshot()
        {
            string status = run.Phase == RunPhase.Paused ? "PAUSADO" : run.Outcome.HasValue ?
                (run.Outcome == RunPhase.Won ? "VITÓRIA • Sapo-Rei derrotado" : run.Outcome == RunPhase.Lost ? "DERROTA • Vida esgotada" : "PARTIDA ABANDONADA") : Time.time < statusUntil ? Status : string.Empty;
            string quackState = !CanSimulate ? "QUACK INDISPONÍVEL" : PrimaryAttack?.RecoveryLocked==true ? "RECUPERANDO FÔLEGO" : simulationSeconds < nextQuack ? "RECARREGANDO" :
                State.Breath.Current <= 0 ? "SEM FÔLEGO" : State.Breath.IsFull ? "PRONTO • APRIMORADO" : "PRONTO • QUACK";
            return new HudSnapshot(State.Health, State.MaxHealth, State.Breath.Current, State.Breath.Capacity,
                string.Empty, status, run.ElapsedSeconds, QuackReady, quackState, Upgrades?.Progress ?? default,
                PrimaryAttack?.RecoveryLocked==true,definition.PrimaryAttackPolicy?.RecoveryThreshold??0);
        }
        private bool CanSimulate => State != null && isActiveAndEnabled && run.IsSimulating && State.Health > 0;
        private void ForwardCombat(CombatEvent value) => events.Publish(value);
        private void OnRunChanged(RunPhase phase)
        {
            RefreshInputContext();
            if (!run.IsSimulating) ClearCommands();
            if (previousPhase == RunPhase.ChoosingUpgrade && run.IsSimulating)
            { input?.Read(); ClearCommands(); }
            if(run.IsSimulating&&isActiveAndEnabled)ApplyRestoredMotion();
            previousPhase = phase;
        }
        private void ApplyRestoredMotion()
        {
            if(!restoredMotionPending)return;
            body=GetComponent<Rigidbody2D>();body.linearVelocity=restoredVelocity;body.angularVelocity=restoredAngularVelocity;restoredMotionPending=false;
        }
        private void ClearCommands()
        {
            move = Vector2.zero; requestedQuack = false;
            if (body != null && !CaptureBlocked) body.linearVelocity = Vector2.zero;
        }
        private void RefreshInputContext() => ContextInput?.SetContext(!CaptureBlocked && !menuInputBlocked && isActiveAndEnabled && run != null && run.IsSimulating,
            !CaptureBlocked && !menuInputBlocked && isActiveAndEnabled && run != null && run.Phase == RunPhase.Paused);
        private void OnDisable() { ClearCommands(); ContextInput?.SetContext(false, false); }
        private void OnEnable()
        {
            // Discard edges accumulated by an adapter while gameplay was disabled.
            input?.Read();
            RefreshInputContext();
            if(run!=null&&run.IsSimulating)ApplyRestoredMotion();
        }
        private void OnApplicationFocus(bool focused) => ContextInput?.SetFocused(focused);
        private void OnApplicationPause(bool paused) => ContextInput?.SetApplicationPaused(paused);
        private void OnDestroy()
        {
            if (run != null) run.Changed -= OnRunChanged;
            quack.Resolved -= ForwardCombat;
            ownedInput?.Dispose();
        }
    }
}
