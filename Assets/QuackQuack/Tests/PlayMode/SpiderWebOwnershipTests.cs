#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QuackQuack.Content.Characters;
using QuackQuack.Content.Enemies;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Gameplay.Enemies;
using QuackQuack.Gameplay.Player;
using QuackQuack.Platform.Input;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Pooling;
using QuackQuack.Systems.Spawning;
using QuackQuack.Systems.Save;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    // FR-006/C3. Exercise real casts, effects, leases and movement, without a replacement web resolver.
    // T028 ownership and T029 launch/expansion; save/restore remains T030.
    public class SpiderWebOwnershipTests
    {
        private sealed class NoInput : IPlayerInput { public PlayerCommand Read() => default; }
        private GameObject root;
        private PlayerController player;
        private RunState run;
        private PoolService pools;
        private GameplayEventBus events;
        private SpawnDirector director;
        private EnemyUpdateScheduler scheduler;
        private EnemyDefinition spider, ant, cururu;
        private EnemyBehaviorSettings settings;
        private long request;
        private readonly List<PooledEnemy> actors = new List<PooledEnemy>();

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("T025 web ownership fixture"); actors.Clear(); request = 0;
            run = new RunState(25); run.TryTransition(RunPhase.Playing);
            pools = new PoolService(); events = new GameplayEventBus();
            var duck = new GameObject("Player", typeof(PlayerController)); duck.transform.SetParent(root.transform);
            player = duck.GetComponent<PlayerController>();
            player.Initialize(Load<CharacterDefinition>("Assets/QuackQuack/Content/Characters/Pato.asset"), new NoInput(), run, events);
            player.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            spider = Definition("aranha"); ant = Definition("formiga"); cururu=Definition("sapo-cururu");
            settings = Load<EnemyBehaviorSettings>("Assets/QuackQuack/Content/Enemies/Prototype/LakeBehaviorSettings.asset");
            foreach (var definition in new[] { spider, ant, cururu }) PooledEnemy.RegisterPool(pools, definition, root.transform);
            director = new SpawnDirector(run, pools, events, player.transform, new[] { spider, ant, cururu }, 6, 6, 6, 8, 0, 25, _ => { });
            scheduler = root.AddComponent<EnemyUpdateScheduler>(); scheduler.AutomaticTick = false;
            scheduler.Initialize(run, director, pools, events, player, settings, new[] { spider, ant, cururu });
        }
        [TearDown]
        public void TearDown()
        {
            if (scheduler != null) scheduler.enabled = false;
            director?.Dispose(); pools?.Dispose(); events?.Clear();
            Object.DestroyImmediate(root); Object.DestroyImmediate(spider); Object.DestroyImmediate(ant);Object.DestroyImmediate(cururu);
        }
        private static T Load<T>(string path) where T : Object
        {
            var value = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(value, Is.Not.Null, "T025_FIXTURE: missing authored asset " + path); return value;
        }
        private static void SetFloat(Object target, string name, float value)
        { var serialized = new SerializedObject(target); serialized.FindProperty(name).floatValue = value; serialized.ApplyModifiedPropertiesWithoutUndo(); }
        private static EnemyDefinition Definition(string id)
        {
            var definition = Object.Instantiate(Load<EnemyDefinition>("Assets/QuackQuack/Content/Enemies/Prototype/" + id + ".asset"));
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("poolInitialSize").intValue = 3; serialized.FindProperty("poolMaxSize").intValue = 3;
            serialized.ApplyModifiedPropertiesWithoutUndo(); return definition;
        }
        private void Tick(float seconds = .02f)
        { run.Advance(seconds); scheduler.Advance(seconds); Physics2D.SyncTransforms(); }
        private void PlacePlayer(Vector2 position)
        {
            player.transform.position = position; player.GetComponent<Rigidbody2D>().position = position;
            player.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero; Physics2D.SyncTransforms();
        }
        private static void Place(PooledEnemy actor, Vector2 position)
        { actor.transform.position = position; actor.Body.position = position; actor.State.TrySetPosition(actor.LeaseId, position); Physics2D.SyncTransforms(); }
        private void ParkActors()
        { for (int i = 0; i < actors.Count; i++) if (actors[i].IsReady) Place(actors[i], new Vector2(40 + i * 4, 0)); }
        private PooledEnemy Spawn(EnemyDefinition definition = null,bool configure=true)
        {
            definition ??= spider;
            var leases = new HashSet<long>();
            for (int i = 0; i < director.Capacity; i++) if (director.TryGetActive(i, out _, out long lease)) leases.Add(lease);
            long id = ++request; Vector2 position = new Vector2(12 + id * 2, 0);
            Assert.That(director.TryEnqueue(new SpawnRequest(id, "T025", definition.Id, 1,
                new Rect(position.x, position.y, .001f, .001f), 0, EventPriority.Danger, long.MaxValue)), Is.True, "T025_FIXTURE: enqueue");
            Assert.That(director.Process(id, new Rect(100, 100, 1, 1)), Is.EqualTo(1), "T025_FIXTURE: spawn");
            for (int i = 0; i < director.Capacity; i++)
                if (director.TryGetActive(i, out var actor, out long lease) && !leases.Contains(lease))
                {
                    if(configure)actor.GetComponent<CombatTargetBinding>().Configure(scheduler, 1, 1);
                    actors.Add(actor); return actor;
                }
            throw new InvalidOperationException("T025_FIXTURE: missing live actor lease");
        }
        private EnemyAreaEffect[] Effects() => Object.FindObjectsByType<EnemyAreaEffect>(FindObjectsSortMode.None)
            .Where(effect => effect.LeaseId > 0 && pools.IsActive(effect, PoolFamily.Vfx)).ToArray();
        private EnemyAreaEffect[] Webs(PooledEnemy owner) => Effects()
            .Where(effect => !effect.Warning && effect.Owner == owner && effect.OwnerLease == owner.LeaseId).ToArray();
        private EnemyAreaEffect Cast(PooledEnemy owner)
        {
            ParkActors();
            var previous = new HashSet<long>(Webs(owner).Select(web => web.LeaseId));
            float distance = owner.Definition.AttackRange * (1 + settings.PreferredRangeFraction) * .5f;
            Place(owner, (Vector2)player.transform.position + Vector2.right * distance);
            EnemyAreaEffect result = null;
            int limit = (int)Math.Ceiling((owner.Definition.AttackInterval + owner.Definition.TelegraphSeconds + .2f) / .02f);
            for (int i = 0; i < limit; i++)
            {
                Tick(); result = Webs(owner).FirstOrDefault(web => !previous.Contains(web.LeaseId));
                if (result != null) break;
            }
            Assert.That(result, Is.Not.Null, "T025_FIXTURE: the real telegraph must produce an active web");
            Tick(0); // Apply field membership without consuming lifetime or moving the actors.
            return result;
        }
        private float SpeedFactor(PooledEnemy actor)
        {
            Assert.That(actor.IsReady, Is.True, "T025_FIXTURE: measure a valid actor");
            // Beyond attack/preferred range: otherwise the WebCaster intentionally holds still.
            Vector2 start = (Vector2)player.transform.position + Vector2.right * (spider.AttackRange + 2);
            Place(actor, start); Tick();
            float factor = Vector2.Distance(start, actor.Body.position) / (.02f * actor.Definition.MoveSpeed);
            Debug.Log("T025_SPEED owner=" + actor.Definition.Id + " lease=" + actor.LeaseId + " factor=" + factor + " webs=" + Webs(actor).Length);
            return factor;
        }
        private static void Factor(float observed, float expected, string context)
        { Assert.That(observed, Is.EqualTo(expected).Within(.002f), "T028_PENDING: " + context); }
        private static void Factors(float[] observed, float[] expected, string context)
        { Assert.That(observed, Is.EqualTo(expected).Within(.002f), "T028_PENDING: " + context); }
        private void LongLivedWebs() => SetFloat(spider, "effectDuration", 12);

        [Test] public void ActiveWebCapturesItsAuthorLeasePositionRadiusAndLifetime()
        {
            var owner = Spawn(); var web = Cast(owner);
            Assert.That(web.Owner, Is.SameAs(owner)); Assert.That(web.OwnerLease, Is.EqualTo(owner.LeaseId));
            Assert.That(web.Warning, Is.False); Assert.That(web.Radius, Is.EqualTo(settings.FieldRadius));
            Assert.That(web.Duration, Is.EqualTo(spider.EffectDuration)); Assert.That(web.SlowMultiplier, Is.EqualTo(spider.SlowMultiplier));
            Assert.That(Vector2.Distance(web.transform.position, player.transform.position), Is.LessThan(.001f));
            Assert.That(web.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.gameObject.activeInHierarchy), Is.True);
        }
        [Test] public void WebStateReadsTheExistingAreaClockAndClearsWithThePoolLease()
        {
            var owner = Spawn(); var web = Cast(owner); var state = web.WebState;
            Assert.That(state.IsActive, Is.True); Assert.That(state.Owner, Is.SameAs(owner));
            Assert.That(state.OwnerLease, Is.EqualTo(owner.LeaseId)); Assert.That(state.LeaseId, Is.EqualTo(web.LeaseId));
            Assert.That(state.Position, Is.EqualTo((Vector2)web.transform.position)); Assert.That(state.Radius, Is.EqualTo(web.ActiveRadius));
            Assert.That(state.Age, Is.EqualTo(web.Age)); Assert.That(state.Remaining, Is.EqualTo(web.Duration - web.Age));
            ParkActors(); Tick(.1f);
            Assert.That(web.WebState.Age, Is.EqualTo(web.Age)); Assert.That(web.WebState.Remaining, Is.LessThan(state.Remaining));
            Tick(web.Duration + .01f);
            Assert.That(web.WebState.IsActive, Is.False); Assert.That(web.WebState.LeaseId, Is.Zero);
            Assert.That(web.WebState.Owner, Is.Null); Assert.That(web.WebState.Remaining, Is.Zero);
        }
        [Test] public void WarningStateCannotGrantSpeedEvenThoughItsRadiusContainsThePlayer()
        {
            var owner = Spawn(); Place(owner, Vector2.right * 3.8f); Tick(0);
            var warning = Effects().Single(effect => effect.Warning && effect.Owner == owner);
            var state = warning.WebState;
            Assert.That(state.Warning, Is.True); Assert.That(state.Contains(player.transform.position), Is.True);
            Assert.That(state.IsActive, Is.False); Assert.That(state.GrantsSpeedTo(owner, player.transform.position), Is.False);
        }
        [Test] public void DisablingTheOwnerRemovesItsEligibilityWithoutLeavingACachedBuff()
        {
            var owner = Spawn(); var web = Cast(owner); float active = SpeedFactor(owner);
            owner.enabled = false;
            Assert.That(web.WebState.IsActive, Is.True);
            float disabled = SpeedFactor(owner); owner.enabled = true;
            float resumed = SpeedFactor(owner);
            Factors(new[] { active, disabled, resumed }, new[] { 2f, 1f, 2f }, "current owner liveness, no stored multiplier");
        }
        [Test] public void OwnWebDoesNotMultiplyTheQuackKnockbackPath()
        {
            var owner = Spawn(); var web = Cast(owner);
            Assert.That(web.WebState.GrantsSpeedTo(owner, player.transform.position), Is.True);
            Place(owner, Vector2.right * 6); Vector2 start = owner.Body.position;
            Assert.That(scheduler.ApplyControl(owner, owner.LeaseId, Vector2.left * 4, .2f), Is.True);
            Tick();
            Assert.That(Vector2.Distance(start, owner.Body.position), Is.EqualTo(4 * .02f).Within(.001f));
            Assert.That(owner.State.InterruptionRemaining, Is.GreaterThan(0));
        }
        [Test] public void TelegraphDoesNotSlowPlayerAndCanceledWarningLeavesNoWebBonus()
        {
            var owner = Spawn(); Place(owner, Vector2.right * 3.8f); Tick(0);
            Assert.That(Effects().Count(effect => effect.Warning && effect.Owner == owner), Is.EqualTo(1));
            Assert.That(Webs(owner), Is.Empty); Assert.That(player.EnemySlowMultiplier, Is.EqualTo(1));
            Assert.That(scheduler.ApplyControl(owner, owner.LeaseId, Vector2.zero, .1f), Is.True);
            Tick(.12f); Assert.That(Webs(owner), Is.Empty); Factor(SpeedFactor(owner), 1, "a canceled warning is not an active web");
        }
        [TestCase(-.001f, 2)][TestCase(0, 2)][TestCase(.001f, 1)]
        public void MembershipUsesTheRealRadiusIncludingItsBoundary(float offset, float expected)
        {
            var owner = Spawn(); var web = Cast(owner);
            ParkActors(); Tick(spider.SpiderWebVisual.ExpansionSeconds);
            PlacePlayer((Vector2)web.transform.position + Vector2.up * (web.Radius + offset));
            Factor(SpeedFactor(owner), expected, "center membership at radius offset " + offset);
        }
        [Test] public void EnterExitAndReentryRecomputeSpeedWithoutStacking()
        {
            var owner = Spawn(); var web = Cast(owner); Vector2 center = web.transform.position;
            var observed = new List<float>();
            foreach (bool inside in new[] { false, true, false, true })
            { PlacePlayer(center + Vector2.up * (inside ? 0 : web.Radius + .01f)); observed.Add(SpeedFactor(owner)); }
            Factors(observed.ToArray(), new[] { 1f, 2f, 1f, 2f }, "entry/exit/reentry");
        }
        [Test] public void EverySpiderReceivesTheContainingWebBonusRegardlessOfAuthorship()
        {
            var owner = Spawn(); var other = Spawn(); Cast(owner);
            float ownerFactor = SpeedFactor(owner), otherFactor = SpeedFactor(other);
            Factors(new[] { ownerFactor, otherFactor }, new[] { 2f, 2f }, "T031: species-wide spider bonus");
        }
        [Test] public void NonSpiderEnemyDoesNotReceiveASpiderWebBonus()
        {
            var owner = Spawn(); var swarm = Spawn(ant); Cast(owner);
            Factor(SpeedFactor(swarm), 1, "other enemy species keeps its authored movement speed");
        }
        [TestCase(1)][TestCase(2)][TestCase(3)]
        public void OverlappingOwnWebsGrantExactlyTwoTimesNeverFourOrEight(int count)
        {
            LongLivedWebs(); var owner = Spawn();
            for (int i = 0; i < count; i++) Cast(owner);
            Assert.That(Webs(owner).Length, Is.EqualTo(count), "T025_FIXTURE: independently owned active effects must really overlap");
            Factor(SpeedFactor(owner), 2, "any positive own-web count grants exactly 2x");
        }
        [Test] public void TwoSpidersInOverlappingWebsBothReceiveTwoTimesWithoutStacking()
        {
            var first = Spawn(); var second = Spawn(); Cast(first); Cast(second);
            Assert.That(Webs(first).Length, Is.EqualTo(1)); Assert.That(Webs(second).Length, Is.EqualTo(1));
            float a = SpeedFactor(first), b = SpeedFactor(second);
            Factors(new[] { a, b }, new[] { 2f, 2f }, "two distinct authors, neither 4x");
        }
        [Test] public void BeingInAnySpiderWebSpeedsUpAllSpidersIncludingDistantAuthors()
        {
            LongLivedWebs(); var first = Spawn(); var second = Spawn(); Cast(first);
            PlacePlayer(Vector2.up * (settings.FieldRadius * 3)); Cast(second);
            float a = SpeedFactor(first), b = SpeedFactor(second);
            Factors(new[] { a, b }, new[] { 2f, 2f }, "any active spider web grants the species-wide bonus");
        }
        [Test] public void ExpirationOfOneOverlappingWebKeepsTwoTimesUntilTheLastExpires()
        {
            LongLivedWebs(); var owner = Spawn(); var first = Cast(owner); var second = Cast(owner);
            long firstLease = first.LeaseId, secondLease = second.LeaseId;
            float before = SpeedFactor(owner); ParkActors(); Tick(first.Duration - first.Age + .01f);
            Assert.That(first.LeaseId, Is.Not.EqualTo(firstLease), "T025_FIXTURE: oldest web expired");
            Assert.That(second.LeaseId, Is.EqualTo(secondLease), "T025_FIXTURE: newer web remains active");
            float one = SpeedFactor(owner); ParkActors(); Tick(second.Duration - second.Age + .01f);
            float none = SpeedFactor(owner);
            Factors(new[] { before, one, none }, new[] { 2f, 2f, 1f }, "two webs, one remaining, last expired");
        }
        [Test] public void ExpiredWebReturnsItsOwnershipAndTimersToThePool()
        {
            var owner = Spawn(); var web = Cast(owner); ParkActors(); Tick(web.Duration + .01f);
            Assert.That(Webs(owner), Is.Empty); Assert.That(web.Owner, Is.Null); Assert.That(web.OwnerLease, Is.Zero);
            Assert.That(web.LeaseId, Is.Zero); Assert.That(web.Age, Is.Zero); Assert.That(web.Duration, Is.Zero);
            Assert.That(web.Radius, Is.Zero); Assert.That(web.SlowMultiplier, Is.EqualTo(1));
            Assert.That(web.GetComponent<LineRenderer>().enabled, Is.False);
            Factor(SpeedFactor(owner), 1, "expired web cannot grant a bonus");
        }
        [Test] public void ReusedEffectHasOnlyItsNewOwnerLeaseAndLifetime()
        {
            var first = Spawn(); var oldWeb = Cast(first); long oldLease = oldWeb.LeaseId;
            ParkActors(); Tick(oldWeb.Duration + .01f); ParkActors();
            var second = Spawn(); var newWeb = Cast(second);
            Assert.That(newWeb, Is.SameAs(oldWeb), "T025_FIXTURE: exercise the same effect object");
            Assert.That(newWeb.LeaseId, Is.Not.EqualTo(oldLease)); Assert.That(newWeb.Owner, Is.SameAs(second));
            Assert.That(newWeb.OwnerLease, Is.EqualTo(second.LeaseId)); Assert.That(newWeb.Age, Is.LessThan(.03f));
            float a = SpeedFactor(first), b = SpeedFactor(second);
            Factors(new[] { a, b }, new[] { 2f, 2f }, "new effect author is distinct from species-wide eligibility");
        }
        [TestCase(false)][TestCase(true)]
        public void OwnerDeathOrDespawnKeepsTheWebActiveAndTheReusedSpiderCanBenefit(bool defeat)
        {
            var owner = Spawn(); var web = Cast(owner); long oldLease = owner.LeaseId;
            if (defeat) Assert.That(owner.TakeDamage(oldLease, owner.State.Health, 25, 1), Is.True);
            else Assert.That(owner.Despawn(oldLease), Is.True);
            var reused = Spawn();
            Assert.That(reused, Is.SameAs(owner), "T025_FIXTURE: same pooled spider, different logical lifetime");
            Assert.That(reused.LeaseId, Is.Not.EqualTo(oldLease));
            Assert.That(web.OwnerLease, Is.Not.EqualTo(reused.LeaseId));
            Factor(SpeedFactor(reused), 2, "T031: surviving web grants haste to any current spider, without changing author lease");
        }
        [Test] public void NewSpiderLeaseCanBenefitFromBothSurvivingOldAndNewWebs()
        {
            LongLivedWebs(); var owner = Spawn(); var oldWeb = Cast(owner); Vector2 oldCenter = oldWeb.transform.position;
            long oldLease = owner.LeaseId; Assert.That(owner.Despawn(oldLease), Is.True);
            var reused = Spawn(); Assert.That(reused, Is.SameAs(owner));
            PlacePlayer(Vector2.up * settings.FieldRadius * 3); var newWeb = Cast(reused); Vector2 newCenter = newWeb.transform.position;
            PlacePlayer(oldCenter); float old = SpeedFactor(reused);
            PlacePlayer(newCenter); float current = SpeedFactor(reused);
            Assert.That(oldWeb.OwnerLease,Is.Not.EqualTo(reused.LeaseId));
            Factors(new[] { old, current }, new[] { 2f, 2f }, "authorship stays historical while eligibility is species-wide");
        }
        [Test] public void DeathOfOneAuthorDoesNotCancelAnotherAuthorsBonus()
        {
            var first = Spawn(); var second = Spawn(); Cast(first); Cast(second);
            Assert.That(first.TakeDamage(first.LeaseId, first.State.Health, 25, 1), Is.True);
            Tick(0); Assert.That(Webs(second).Length, Is.EqualTo(1));
            Factor(SpeedFactor(second), 2, "surviving author still has its own active web");
        }
        [Test] public void PauseFreezesAgeMovementAndSlowAndResumeRetainsTheSameOwnership()
        {
            var owner = Spawn(); var web = Cast(owner); ParkActors();
            Assert.That(run.TryTransition(RunPhase.Paused), Is.True);
            float age = web.Age, slow = player.EnemySlowMultiplier; double clock = run.ElapsedSeconds;
            var position = owner.Body.position; long lease = web.LeaseId; Tick(web.Duration + 1);
            Assert.That(web.Age, Is.EqualTo(age)); Assert.That(run.ElapsedSeconds, Is.EqualTo(clock));
            Assert.That(owner.Body.position, Is.EqualTo(position)); Assert.That(player.EnemySlowMultiplier, Is.EqualTo(slow));
            Assert.That(web.LeaseId, Is.EqualTo(lease)); Assert.That(web.OwnerLease, Is.EqualTo(owner.LeaseId));
            Assert.That(run.TryResume(), Is.True); Factor(SpeedFactor(owner), 2, "resume the same valid web, without new stacking");
        }
        [TestCase(1)][TestCase(2)]
        public void ExistingPlayerSlowRemainsSingleAndRestoresOutsideTheWeb(int count)
        {
            LongLivedWebs(); var owner = Spawn();
            for (int i = 0; i < count; i++) Cast(owner);
            ParkActors(); Tick(0); Assert.That(player.EnemySlowMultiplier, Is.EqualTo(spider.SlowMultiplier));
            player.ApplyCommand(new PlayerCommand(Vector2.right));
            player.SendMessage("FixedUpdate", SendMessageOptions.RequireReceiver);
            Assert.That(player.GetComponent<Rigidbody2D>().linearVelocity.magnitude,
                Is.EqualTo(player.Definition.LandSpeed * spider.SlowMultiplier).Within(.001f));
            PlacePlayer(Vector2.up * (settings.FieldRadius + .01f)); Tick(0);
            Assert.That(player.EnemySlowMultiplier, Is.EqualTo(1));
        }
        [Test] public void SchedulerDisableClearsEffectsAndSlowWithoutLeavingABonus()
        {
            var owner = Spawn(); Cast(owner); scheduler.enabled = false;
            Assert.That(scheduler.ActiveEffectCount, Is.Zero); Assert.That(player.EnemySlowMultiplier, Is.EqualTo(1));
            scheduler.enabled = true; Factor(SpeedFactor(owner), 1, "cleared scheduler has no active web");
        }
        [Test] public void TerminalRunReleasesFieldsAndPlayerSlow()
        {
            var owner = Spawn(); Cast(owner); Assert.That(run.TryTransition(RunPhase.Lost), Is.True);
            Assert.That(scheduler.ActiveEffectCount, Is.Zero); Assert.That(player.EnemySlowMultiplier, Is.EqualTo(1));
        }

        private EnemyAreaEffect Launch(PooledEnemy owner)
        {
            Place(owner, Vector2.right * 3.8f); Tick(0);
            return Effects().Single(e => e.Warning && e.Owner == owner);
        }
        private static Transform Silk(EnemyAreaEffect effect) => effect.transform.Find("Spider web");
        [Test] public void NonSpiderWebCasterNeverReceivesTheSpiderWebHaste()
        {
            var owner=Spawn(cururu);var web=Cast(owner);
            Assert.That(web.WebState.GrantsSpeedTo(owner,player.transform.position),Is.False,"T031: a shared tactical role must not grant the spider-only bonus.");
            Factor(SpeedFactor(owner),1,"Cururu has no spider haste, even in its own area");
        }

        [Test] public void SpiderWebOnlySlowsAndNeverDealsImpactDamage()
        {
            var owner=Spawn();float health=player.State.Health;Cast(owner);ParkActors();Tick(.1f);
            Assert.That(player.State.Health,Is.EqualTo(health),"T031 revision: web impact must not deal damage.");
            Assert.That(player.EnemySlowMultiplier,Is.EqualTo(spider.SlowMultiplier));
        }
        [Test] public void SpiderContinuesFromCastingRangeIntoContactAndDealsEightDamage()
        {
            var owner=Spawn();Cast(owner);float health=player.State.Health;
            for(int i=0;i<300&&player.State.Health==health;i++)Tick();
            Assert.That(player.State.Health,Is.EqualTo(health-8),"T031 revision: spider pursues and deals twice the ant's contact damage.");
            Assert.That(Vector2.Distance(owner.Body.position,player.transform.position),Is.LessThanOrEqualTo(settings.ContactRadius+owner.Shape.radius*owner.transform.lossyScale.x+.03f));
        }

        private EnemySnapshotRoundTrip RoundTrip(Action<SaveEnvelope> alter=null,bool failure=false)=>
            new EnemySnapshotRoundTrip(player,run,director,scheduler,new[]{spider,ant,cururu},settings,alter,failure);

        [TestCase(0)][TestCase(1)][TestCase(2)]
        public void SnapshotRoundTripRetainsFlightExpansionAndActiveWebExactly(int phase)
        {
            var owner=Spawn();EnemyAreaEffect effect;
            if(phase==0){effect=Launch(owner);Tick(.21f);}
            else {effect=Cast(owner);ParkActors();Tick(phase==1?.04f:.3f);}
            long lease=effect.LeaseId;var position=Silk(effect).position;var scale=Silk(effect).localScale;
            using(var restored=RoundTrip())
            {
                restored.EqualToCaptured();Assert.That(restored.Publications,Is.Zero);Assert.That(restored.Rewards,Is.Zero);
                Assert.That(restored.Context.Run.IsSimulating,Is.False);Assert.That(restored.Adapter.RestoredRoot.activeInHierarchy,Is.False);
                long id=restored.Envelope.Payload.SpiderWebs.Single().EntityId;
                var copy=Object.FindObjectsByType<EnemyAreaEffect>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                    .Single(e=>e.GetInstanceID()==restored.Context.ResolveRuntimeEntity(id));
                Assert.That(copy.LeaseId,Is.Not.EqualTo(lease));Assert.That(Silk(copy).position,Is.EqualTo(position));
                Assert.That(Silk(copy).localScale,Is.EqualTo(scale));
                restored.Tick(2);restored.EqualToCaptured(); // staged paused graph cannot advance
                restored.Resume();Tick(.02f);restored.Tick(.02f);
                Assert.That(copy.Age,Is.EqualTo(effect.Age));Assert.That(Silk(copy).position,Is.EqualTo(Silk(effect).position));
                Assert.That(Silk(copy).localScale,Is.EqualTo(Silk(effect).localScale));
            }
        }
        [TestCase(false)][TestCase(true)]
        public void SnapshotKeepsTheDeadAuthorsWebActiveForOtherSpiders(bool reuse)
        {
            var owner=Spawn();var effect=Cast(owner);ParkActors();
            Assert.That(owner.Despawn(owner.LeaseId),Is.True);if(reuse)Spawn();
            using(var restored=RoundTrip())
            {
                restored.EqualToCaptured();Assert.That(restored.Envelope.Payload.SpiderWebs.Single().OwnerDead,Is.True);
                restored.Resume();restored.Tick(0);
                Assert.That(restored.Player.EnemySlowMultiplier,Is.EqualTo(spider.SlowMultiplier));
                var runtimeId=restored.Context.ResolveRuntimeEntity(restored.Envelope.Payload.SpiderWebs.Single().EntityId);
                var copy=Object.FindObjectsByType<EnemyAreaEffect>(FindObjectsSortMode.None).Single(e=>e.GetInstanceID()==runtimeId);
                Assert.That(copy.WebState.IsActive,Is.True);Assert.That(copy.Owner,Is.Null);
                if(reuse)Assert.That(copy.WebState.GrantsSpeedTo(restored.Adapter.RestoredActors.Values.Single(),restored.Player.transform.position),Is.True);
                Assert.That(restored.Rewards,Is.Zero);
            }
        }
        [Test] public void SnapshotRetainsOverlappingOwnersAndExpiresWithoutReemittingRewards()
        {
            LongLivedWebs();var first=Spawn();var second=Spawn();Cast(first);Cast(first);Cast(second);ParkActors();Tick(.2f);
            using(var restored=RoundTrip())
            {
                restored.EqualToCaptured();restored.Resume();
                foreach(var pair in restored.Adapter.RestoredActors)
                {Place(pair.Value,(Vector2)restored.Player.transform.position+Vector2.right*6);}
                restored.Tick(.02f);
                foreach(var pair in restored.Adapter.RestoredActors)
                    Assert.That(pair.Value.Body.position.x,Is.EqualTo(6-spider.MoveSpeed*.02f*2).Within(.002f));
                restored.Tick(13);Assert.That(restored.Adapter.RestoredScheduler.ActiveEffectCount,Is.Zero);
                Assert.That(restored.Rewards,Is.Zero);
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)]
        public void SnapshotRejectsBrokenEnemyRelationshipsBeforeCreatingActors(int mutation)
        {
            var owner=Spawn();Launch(owner);
            Assert.Throws<ArgumentException>(()=>{using var r=RoundTrip(e=>
            {
                var s=e.Payload;
                if(mutation==0)s.EnemyScheduler.Slots[0].WarningEntityId=99999;
                if(mutation==1)s.SpiderWebs[0].EnemyField.LaunchX=double.NaN;
                if(mutation==2)s.EnemyScheduler.Slots[0].NextContact=double.PositiveInfinity;
                if(mutation==3)s.Actors[0].EnemyRuntime.DirectorSlot=s.EnemyScheduler.Capacity;
                if(mutation==4)s.SpiderWebs[0].EnemyField=null;
                if(mutation==5)s.SpiderWebs[0].EnemyField.AudioSample=int.MaxValue;
                if(mutation==6)s.EnemyScheduler.Slots[0].WarningUntil+=1;
                if(mutation==7)s.Actors[0].EnemyRuntime.Constraints=64;
            });});
        }
        [Test] public void SnapshotRollbackReleasesThePrivateGraphWithoutTouchingTheSource()
        {
            var owner=Spawn();var web=Cast(owner);long lease=web.LeaseId;
            Assert.Throws<InvalidOperationException>(()=>{using var r=RoundTrip(failure:true);});
            Assert.That(web.LeaseId,Is.EqualTo(lease));Assert.That(web.WebState.IsActive,Is.True);
            Assert.That(owner.IsReady,Is.True);
        }
        [Test] public void SnapshotRetainsScaledDamagedEnemyAndInterruptedKnockback()
        {
            var owner=Spawn(configure:false);Assert.That(owner.ConfigureEncounter(1.75f,1.5f),Is.True);
            Assert.That(owner.TakeDamage(owner.LeaseId,2,1,1),Is.True);
            Tick(0);
            Assert.That(scheduler.ApplyControl(owner,owner.LeaseId,Vector2.left*3,.3f),Is.True);Tick(.02f);
            using(var restored=RoundTrip())
            {
                restored.EqualToCaptured();var copy=restored.Adapter.RestoredActors.Values.Single();
                Assert.That(copy.DamageMultiplier,Is.EqualTo(1.5f));Assert.That(copy.State.Health,Is.EqualTo(owner.State.Health));
                Assert.That(copy.ConfigureEncounter(2,2),Is.False,"already scaled encounter must stay idempotent");
                restored.Resume();Tick(.02f);restored.Tick(.02f);
                Assert.That(copy.State.Knockback,Is.EqualTo(owner.State.Knockback));
                Assert.That(copy.State.InterruptionRemaining,Is.EqualTo(owner.State.InterruptionRemaining));
            }
        }
        [Test] public void SnapshotRelinksThePrimaryHitLedgerToTheRestoredCombatTarget()
        {
            var actor=Spawn();Place(actor,Vector2.right);Tick(0);Assert.That(player.ActivateQuack(),Is.True);
            using(var restored=RoundTrip())
            {
                var hits=restored.Envelope.Payload.Player.PrimaryAttack.Hits;Assert.That(hits.Length,Is.EqualTo(1));
                var copy=restored.Adapter.RestoredActors[hits[0].TargetEntityId];
                Assert.That(restored.Context.ResolveRuntimeEntity(hits[0].TargetEntityId),Is.EqualTo(copy.GetComponent<QuackTarget>().GetInstanceID()));
                var saved=restored.Player.ExportPrimarySnapshot(id=>id==restored.Player.GetInstanceID()?1:hits[0].TargetEntityId);
                Assert.That(JsonUtility.ToJson(saved.PrimaryAttack),Is.EqualTo(JsonUtility.ToJson(restored.Envelope.Payload.Player.PrimaryAttack)));
                restored.EqualToCaptured();
            }
        }
        [Test] public void SnapshotReusedSpiderUsesSharedWebUntilExpiryAndRewardsOnlyOnce()
        {
            var actor=Spawn();actor.TakeDamage(actor.LeaseId,1,1,1);Cast(actor);ParkActors();
            using(var restored=RoundTrip())
            {
                restored.Resume();var old=restored.Adapter.RestoredActors.Values.Single();long lease=old.LeaseId;
                Assert.That(old.Despawn(lease),Is.True);
                Assert.That(restored.Adapter.RestoredDirector.TryEnqueue(new SpawnRequest(1,"T030",spider.Id,1,new Rect(6,0,.001f,.001f),0,EventPriority.Danger,long.MaxValue)),Is.True);
                Assert.That(restored.Adapter.RestoredDirector.Process(1,new Rect(100,100,1,1)),Is.EqualTo(1));
                PooledEnemy reused=null;
                for(int i=0;i<restored.Adapter.RestoredDirector.Capacity;i++)if(restored.Adapter.RestoredDirector.TryGetActive(i,out var enemy,out _))reused=enemy;
                Assert.That(reused,Is.SameAs(old));Assert.That(reused.LeaseId,Is.Not.EqualTo(lease));
                Assert.That(reused.State.Health,Is.EqualTo(spider.Health));Assert.That(reused.DamageMultiplier,Is.EqualTo(1));
                var start=reused.Body.position;restored.Tick(.02f);
                Assert.That(Vector2.Distance(start,reused.Body.position),Is.EqualTo(spider.MoveSpeed*.02f*2).Within(.002f),"a surviving web grants 2x to the new spider too");
                Place(reused,Vector2.right*40);restored.Tick(spider.EffectDuration+.1f);
                Place(reused,Vector2.right*6);start=reused.Body.position;restored.Tick(.02f);
                Assert.That(Vector2.Distance(start,reused.Body.position),Is.EqualTo(spider.MoveSpeed*.02f).Within(.002f),"haste is recomputed and disappears after expiry");
                Assert.That(reused.TakeDamage(reused.LeaseId,reused.State.Health,1,1),Is.True);
                Assert.That(reused.TakeDamage(reused.LeaseId,100,1,1),Is.False);Assert.That(restored.Rewards,Is.EqualTo(1));
            }
        }
        [Test] public void SnapshotPreservesNativeMotionWithoutAdvancingThePausedGraph()
        {
            var actor=Spawn();Tick(0);actor.Body.linearVelocity=new Vector2(1.25f,-.5f);actor.Body.angularVelocity=0;
            actor.Body.rotation=30;actor.Body.constraints=RigidbodyConstraints2D.FreezePositionY;
            using(var restored=RoundTrip())
            {
                restored.EqualToCaptured();var copy=restored.Adapter.RestoredActors.Values.Single();var before=copy.transform.position;
                restored.Tick(1);Assert.That(copy.transform.position,Is.EqualTo(before));
                restored.Resume();Assert.That(copy.Body.linearVelocity,Is.EqualTo(actor.Body.linearVelocity));
                Assert.That(copy.Body.constraints,Is.EqualTo(actor.Body.constraints));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(copy.Body.rotation,actor.Body.rotation)),Is.LessThan(.0001f));
            }
        }
        [Test] public void SnapshotRejectsAForeignDirectorWithoutDisposingTheOriginalSession()
        {
            var actor=Spawn();Assert.That(actor.Despawn(actor.LeaseId),Is.True);
            Assert.Throws<ArgumentException>(()=>
            {using var restored=new EnemySnapshotRoundTrip(player,run,director,scheduler,new[]{spider,ant,cururu},settings,foreignDirector:true);});
            Assert.That(director.TryEnqueue(new SpawnRequest(++request,"T030",ant.Id,1,new Rect(10,0,.01f,.01f),0,EventPriority.Danger,long.MaxValue)),Is.True);
        }
        [Test] public void SnapshotKeepsADisabledEnemyProducerDisabledAfterResume()
        {
            Spawn();Tick(0);scheduler.enabled=false;
            using(var restored=RoundTrip())
            {
                restored.EqualToCaptured();restored.Resume();restored.Tick(.3f);
                Assert.That(restored.Adapter.RestoredScheduler.enabled,Is.False);restored.EqualToCaptured();
            }
        }

        [Test] public void WebTravelsFromSpiderToLockedTargetWithoutGroundIndicatorOrHoming()
        {
            var owner = Spawn(); var warning = Launch(owner); Vector2 origin = owner.Body.position;
            Vector2 target = player.transform.position;
            Assert.That(warning.LaunchPosition, Is.EqualTo(origin));
            Assert.That((Vector2)Silk(warning).position, Is.EqualTo(origin));
            Assert.That(Silk(warning).localScale.x, Is.EqualTo(spider.SpiderWebVisual.LaunchRadius));
            Assert.That(warning.GetComponent<LineRenderer>().enabled, Is.False);
            Assert.That(Silk(warning).GetComponent<MeshRenderer>().enabled, Is.True);
            PlacePlayer(Vector2.up * 3); Tick(spider.TelegraphSeconds * .5f);
            Assert.That(Vector2.Distance(Silk(warning).position, (origin + target) * .5f), Is.LessThan(.001f));
            Assert.That((Vector2)warning.transform.position, Is.EqualTo(target));
            Assert.That(player.EnemySlowMultiplier, Is.EqualTo(1));
            Assert.That(warning.WebState.IsActive, Is.False);
            float health = player.State.Health;
            Tick(spider.TelegraphSeconds * .5f + .001f);
            var field = Webs(owner).Single();
            Assert.That((Vector2)field.transform.position, Is.EqualTo(target));
            Assert.That(player.State.Health, Is.EqualTo(health), "Dodging the locked destination avoids impact.");
        }

        [Test] public void ExpansionUsesOneRadiusForVisibleSilkSlowAndOwnersBonus()
        {
            var owner = Spawn(); var field = Cast(owner); ParkActors();
            Assert.That(field.ActiveRadius, Is.EqualTo(spider.SpiderWebVisual.LaunchRadius));
            PlacePlayer((Vector2)field.transform.position + Vector2.up * .8f); Tick(0);
            Assert.That(player.EnemySlowMultiplier, Is.EqualTo(1));
            Assert.That(field.WebState.GrantsSpeedTo(owner, player.transform.position), Is.False);
            Tick(spider.SpiderWebVisual.ExpansionSeconds * .5f);
            Assert.That(field.ActiveRadius, Is.EqualTo((spider.SpiderWebVisual.LaunchRadius + field.Radius) * .5f).Within(.001f));
            Assert.That(Silk(field).localScale.x, Is.EqualTo(field.ActiveRadius));
            Assert.That(field.WebState.Radius, Is.EqualTo(field.ActiveRadius));
            Assert.That(player.EnemySlowMultiplier, Is.EqualTo(spider.SlowMultiplier));
            Assert.That(field.WebState.GrantsSpeedTo(owner, player.transform.position), Is.True);
            Tick(spider.SpiderWebVisual.ExpansionSeconds);
            Assert.That(field.ActiveRadius, Is.EqualTo(1.5f));
            Assert.That(Silk(field).localScale.x, Is.EqualTo(1.5f));
        }

        [Test] public void DodgingOutsideTheSmallArrivalWebAvoidsInvisibleFullRadiusDamage()
        {
            var owner = Spawn(); Launch(owner); PlacePlayer(Vector2.up * .8f);
            float health = player.State.Health; Tick(spider.TelegraphSeconds + .001f);
            Assert.That(Webs(owner).Length, Is.EqualTo(1));
            Assert.That(player.State.Health, Is.EqualTo(health));
            Assert.That(player.EnemySlowMultiplier, Is.EqualTo(1));
            ParkActors(); Tick(spider.SpiderWebVisual.ExpansionSeconds);
            Assert.That(player.EnemySlowMultiplier, Is.EqualTo(spider.SlowMultiplier));
            Assert.That(player.State.Health, Is.EqualTo(health), "Expansion adds slow, not a second impact.");
        }

        [TestCase(true)][TestCase(false)]
        public void PauseFreezesFlightAndExpansionPresentation(bool inFlight)
        {
            var owner = Spawn(); var effect = inFlight ? Launch(owner) : Cast(owner); ParkActors();
            Tick(inFlight ? spider.TelegraphSeconds * .3f : spider.SpiderWebVisual.ExpansionSeconds * .3f);
            var position = Silk(effect).position; var scale = Silk(effect).localScale; float age = effect.Age;
            Assert.That(run.TryTransition(RunPhase.Paused), Is.True); Tick(3);
            Assert.That(Silk(effect).position, Is.EqualTo(position)); Assert.That(Silk(effect).localScale, Is.EqualTo(scale));
            Assert.That(effect.Age, Is.EqualTo(age));
            Assert.That(run.TryResume(), Is.True); Tick(.02f);
            Assert.That(effect.Age, Is.GreaterThan(age));
            if(inFlight) Assert.That(Silk(effect).position, Is.Not.EqualTo(position));
            else Assert.That(Silk(effect).localScale.x, Is.GreaterThan(scale.x));
        }

        [Test] public void ReturningToPoolHidesSilkAndClearsItsLaunchTransform()
        {
            var owner = Spawn(); var field = Cast(owner); ParkActors(); Tick(field.Duration + .01f);
            Assert.That(Silk(field).GetComponent<MeshRenderer>().enabled, Is.False);
            Assert.That(Silk(field).localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(Silk(field).localScale, Is.EqualTo(Vector3.one));
            Assert.That(field.LaunchPosition, Is.EqualTo(Vector2.zero));
            PlacePlayer(Vector2.up * 5); var next = Cast(owner);
            Assert.That(next, Is.SameAs(field));
            Assert.That((Vector2)Silk(next).position, Is.EqualTo((Vector2)player.transform.position));
            Assert.That(Silk(next).localScale.x, Is.EqualTo(spider.SpiderWebVisual.LaunchRadius));
        }
    }
}
#endif
