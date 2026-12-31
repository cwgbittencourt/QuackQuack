#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using QuackQuack.Content.Enemies;
using QuackQuack.Content.Catalogs;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Gameplay.Enemies;
using QuackQuack.Gameplay.Player;
using QuackQuack.Gameplay.Upgrades;
using QuackQuack.Platform.Input;
using QuackQuack.Systems.Run;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    // FR-005/C3: real production scene and scheduler, controlled reproduction, no balance patch.
    public class AntSustainedContactTests
    {
        private sealed class NoInput : IPlayerInput { public PlayerCommand Read() => default; }
        private readonly struct Hit
        {
            public readonly double Time;
            public readonly CombatEvent Event;
            public Hit(double time, CombatEvent value) { Time = time; Event = value; }
        }
        private static readonly int[] Angles = { 0, 45, 90, 135, 180, 225, 270, 315 };
        private static readonly float[] Steps = { .01f, .02f, 1f / 30 };
        private readonly List<Hit> hits = new List<Hit>();
        private RunDirector director;
        private PlayerController player;
        private GameBootstrap bootstrap;
        private RunState run;
        private EnemyDefinition ant;
        private Func<string> previousSave;
        private SimulationMode2D previousPhysics;
        private float previousStep;
        private bool prepared, loaded;
        private long request;
        private double began;
        private Rigidbody2D Body => player.GetComponent<Rigidbody2D>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousSave = RunDirector.SavePathProvider; previousPhysics = Physics2D.simulationMode;
            previousStep = Time.fixedDeltaTime; prepared = true; hits.Clear(); request = 100000;
            if (GameBootstrap.Instance != null) Object.Destroy(GameBootstrap.Instance.gameObject);
            yield return null;
            string directory = Path.GetFullPath(Path.Combine("Logs/003/T024", "session-" + Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(directory); RunDirector.SavePathProvider = () => Path.Combine(directory, "progress.json");
            loaded = true; yield return SceneManager.LoadSceneAsync("RunBootstrap");
            for (int i = 0; i < 300; i++)
            {
                director = Object.FindAnyObjectByType<RunDirector>();
                if (director != null && director.Ready) break;
                yield return null;
            }
            Assert.That(director != null && director.Ready, Is.True, "T024_FIXTURE: production LakeRun startup");
            bootstrap = GameBootstrap.Instance; run = bootstrap.Run;
            player = Object.FindAnyObjectByType<PlayerController>();
            Assert.That(player != null && player.State != null, Is.True, "T024_FIXTURE: live authored player");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("LakeRun"));
            var progression = Object.FindAnyObjectByType<LakeBuildProgression>();
            Assert.That(progression != null && progression.Ready, Is.True, "T024_FIXTURE: real build composition");
            director.AutomaticTick = false; director.Scheduler.AutomaticTick = false;
            progression.Runner.AutomaticTick = false; progression.Runner.enabled = false;
            foreach (var enemy in Object.FindObjectsByType<PooledEnemy>(FindObjectsSortMode.None))
                if (enemy.IsReady) enemy.Despawn(enemy.LeaseId);
            // Only input is injected. The scene's player, body, shapes and damage path remain real.
            typeof(PlayerController).GetField("input", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(player, new NoInput());
            player.ApplyCommand(default); PlacePlayer(Vector2.zero); player.State.Heal(1);
            Physics2D.simulationMode = SimulationMode2D.Script; Time.fixedDeltaTime = .02f;
            ant = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/QuackQuack/Content/Enemies/Prototype/formiga.asset");
            Assert.That(ant != null && ant.IsValid(out _), Is.True, "T024_FIXTURE: valid authored Formiga");
            Assert.That(ant.AttackInterval, Is.GreaterThan(player.Definition.Invulnerability), "T024_FIXTURE: isolated pulses must outlast authored immunity");
            bootstrap.Events.Combat += Observe;
            began = run.ElapsedSeconds;
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!prepared) yield break;
            if (bootstrap != null) bootstrap.Events.Combat -= Observe;
            Physics2D.simulationMode = previousPhysics; Time.fixedDeltaTime = previousStep;
            if (director != null && director.Ready) director.TryAbandon();
            if (GameBootstrap.Instance != null) Object.Destroy(GameBootstrap.Instance.gameObject);
            yield return null;
            if (loaded)
            {
                var scene = SceneManager.GetActiveScene();
                SceneManager.SetActiveScene(SceneManager.CreateScene("After T024 " + Guid.NewGuid().ToString("N")));
                if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            RunDirector.SavePathProvider = previousSave;
            prepared = loaded = false;
        }
        private void Observe(CombatEvent value)
        {
            if (value.Type == CombatEventType.DamageApplied && value.Target == player.GetInstanceID())
                hits.Add(new Hit(run.ElapsedSeconds, value));
        }
        private void PlacePlayer(Vector2 at)
        { Body.position = at; Body.linearVelocity = Vector2.zero; player.transform.position = at; Physics2D.SyncTransforms(); }
        private static void Place(PooledEnemy enemy, Vector2 at)
        { enemy.Body.position = at; enemy.transform.position = at; enemy.State.TrySetPosition(enemy.LeaseId, at); Physics2D.SyncTransforms(); }
        private PooledEnemy Spawn(Vector2 at)
        {
            var previous = new HashSet<long>();
            for (int i = 0; i < director.Spawns.Capacity; i++)
                if (director.Spawns.TryGetActive(i, out _, out long lease)) previous.Add(lease);
            long id = ++request;
            Assert.That(director.Spawns.TryEnqueue(new SpawnRequest(id, "T024", ant.Id, 1,
                new Rect(at.x, at.y, .001f, .001f), 0, EventPriority.Danger, long.MaxValue)), Is.True, "T024_FIXTURE: enqueue");
            Assert.That(director.Spawns.Process(id, new Rect(30, 30, 1, 1)), Is.EqualTo(1), "T024_FIXTURE: spawn outside terrain/player");
            for (int i = 0; i < director.Spawns.Capacity; i++)
                if (director.Spawns.TryGetActive(i, out var enemy, out long lease) && !previous.Contains(lease))
                {
                    enemy.GetComponent<CombatTargetBinding>().Configure(director.Scheduler, 1, 1);
                    Place(enemy, at);
                    Assert.That(enemy.Definition, Is.SameAs(ant)); Assert.That(enemy.DamageMultiplier, Is.EqualTo(1));
                    Assert.That(Body.bodyType, Is.EqualTo(RigidbodyType2D.Dynamic));
                    Assert.That(enemy.Shape.isTrigger, Is.False);
                    Assert.That(enemy.Shape.excludeLayers.value & (1 << player.gameObject.layer), Is.Zero);
                    return enemy;
                }
            throw new InvalidOperationException("T024_FIXTURE: missing spawned Formiga lease");
        }
        private void Step(float seconds = .02f)
        {
            Time.fixedDeltaTime = seconds;
            run.Advance(seconds); player.SendMessage("FixedUpdate", SendMessageOptions.RequireReceiver);
            director.Scheduler.Advance(seconds); Physics2D.Simulate(seconds); Physics2D.SyncTransforms();
        }
        private void Advance(double seconds, float step = .02f)
        { for (int i = 0, count = (int)Math.Ceiling(seconds / step); i < count; i++) Step(step); }
        private void UntilHit(int count)
        {
            for (int i = 0; i < 600 && hits.Count < count; i++) Step();
            Assert.That(hits.Count, Is.EqualTo(count), "T027_PENDING: eligible sustained contact must apply damage within the bounded window");
        }
        private void AssertPulses(int minimum, float initialHealth, float tolerance = .041f)
        {
            Assert.That(hits.Count, Is.GreaterThanOrEqualTo(minimum), "T027_PENDING: do not stop after the initial contact");
            foreach (var hit in hits) Assert.That(hit.Event.Amount, Is.EqualTo(ant.ContactDamage));
            Assert.That(initialHealth - player.State.Health, Is.EqualTo(hits.Count * ant.ContactDamage));
            for (int i = 1; i < hits.Count; i++)
                Assert.That(hits[i].Time - hits[i - 1].Time, Is.InRange(ant.AttackInterval - 1e-6, ant.AttackInterval + tolerance),
                    "T027_PENDING: isolated contact follows the authored interval, not collision-enter count");
            Trace("pulses");
        }
        private void Trace(string context)
        {
            Debug.Log("T024_CONTACT " + context + " interval=" + ant.AttackInterval + " invulnerability=" + player.Definition.Invulnerability +
                " elapsed=" + (run.ElapsedSeconds - began).ToString("F3", CultureInfo.InvariantCulture) +
                " hp=" + player.State.Health + " hits=" + string.Join(",", hits.Select(h =>
                    (h.Time - began).ToString("F3", CultureInfo.InvariantCulture) + ":" + h.Event.Amount + ":source" + h.Event.Source)));
        }

        [UnityTest]
        public IEnumerator SustainedPhysicalContactAcrossEightDirections([ValueSource(nameof(Angles))] int angle)
        {
            var enemy = Spawn((Vector2)(Quaternion.Euler(0, 0, angle) * Vector3.right) * 3);
            float health = player.State.Health; long lease = enemy.LeaseId; float minimumGap = float.PositiveInfinity;
            for (int i = 0; i < 500; i++)
            {
                Step(); var gap = enemy.Shape.Distance(player.GetComponent<CircleCollider2D>());
                Assert.That(gap.isValid, Is.True, "T024_FIXTURE: real shape distance"); minimumGap = Mathf.Min(minimumGap, gap.distance);
            }
            Assert.That(minimumGap, Is.LessThanOrEqualTo(Physics2D.defaultContactOffset), "T024_FIXTURE: physical contact actually occurred");
            Assert.That(enemy.LeaseId, Is.EqualTo(lease)); Assert.That(enemy.State.Health, Is.EqualTo(ant.Health));
            AssertPulses(3, health); Trace("angle=" + angle + " minGap=" + minimumGap);
            yield return null;
        }
        [UnityTest]
        public IEnumerator RepeatedContactAcrossSixIntervalsDoesNotRequireReentry()
        {
            Spawn(Vector2.right * .9f); float health = player.State.Health;
            Advance(ant.AttackInterval * 5 + .5); AssertPulses(6, health);
            yield return null;
        }
        [UnityTest]
        public IEnumerator SnapshotRestoresContactDeadlineImmunityAndSubsequentPulsesWithoutRestarting()
        {
            var actor=Spawn(Vector2.right*.9f);UntilHit(1);Advance(.2);
            var catalog=AssetDatabase.LoadAssetAtPath<LakeEncounterCatalog>("Assets/QuackQuack/Content/Catalogs/LakeEncounterCatalog.asset");
            var boundary=director.CaptureCoordinator;Physics2D.simulationMode=SimulationMode2D.FixedUpdate;
            Assert.That(boundary.TryRequestCapture(()=>EnemySnapshotRoundTrip.Capture(player,run,director.Spawns,director.Scheduler,catalog.GetAllEnemies(),catalog.BehaviorSettings)),Is.True);
            for(int i=0;i<120&&!boundary.IsFrozen;i++)yield return null;
            Assert.That(boundary.LastFailure,Is.Null);Assert.That(boundary.LastSnapshot,Is.Not.Null);
            Physics2D.simulationMode=SimulationMode2D.Script;
            using(var restored=new EnemySnapshotRoundTrip(player,run,director.Spawns,director.Scheduler,catalog.GetAllEnemies(),catalog.BehaviorSettings,captured:boundary.LastSnapshot))
            {
                Assert.That(boundary.TryReleaseCapture(),Is.True);
                restored.EqualToCaptured();Assert.That(restored.Publications,Is.Zero);Assert.That(restored.Rewards,Is.Zero);
                var enemy=restored.Adapter.RestoredActors.Values.Single();Assert.That(enemy.LeaseId,Is.Not.EqualTo(actor.LeaseId));
                float before=restored.Player.State.Health;
                restored.Tick(2);Assert.That(restored.Player.State.Health,Is.EqualTo(before));
                restored.Resume();
                int originalHits=hits.Count;
                for(int i=0;i<(int)Math.Ceiling(ant.AttackInterval*3/.02f);i++)
                {
                    Place(actor,(Vector2)player.transform.position+Vector2.right*.3f);
                    Place(enemy,(Vector2)restored.Player.transform.position+Vector2.right*.3f);
                    run.Advance(.02f);director.Scheduler.Advance(.02f);restored.Tick(.02f);
                    Assert.That(restored.Player.State.Health,Is.EqualTo(player.State.Health),"same damage eligibility at tick "+i);
                }
                Assert.That(hits.Count-originalHits,Is.GreaterThanOrEqualTo(2));Assert.That(restored.Rewards,Is.Zero);
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator ContactIntervalsRemainEligibleWithDifferentPhysicsSteps([ValueSource(nameof(Steps))] float step)
        {
            Spawn(Vector2.right * .9f); float health = player.State.Health;
            Advance(ant.AttackInterval * 3 + .2, step); AssertPulses(4, health, step * 2 + .001f);
            yield return null;
        }
        [UnityTest]
        public IEnumerator AuthoredInvulnerabilityRejectsContactButDoesNotDisableLaterPulses()
        {
            Assert.That(player.State.TakeDamage(1, run.ElapsedSeconds, player.Definition.Invulnerability), Is.True);
            Spawn(Vector2.right * .9f); float health = player.State.Health;
            Advance(player.Definition.Invulnerability * .8); Assert.That(hits, Is.Empty);
            Assert.That(player.State.Health, Is.EqualTo(health), "Valid immunity is not a missing-contact defect.");
            Advance(ant.AttackInterval * 2 + .2);
            AssertPulses(2, health); yield return null;
        }
        [UnityTest]
        public IEnumerator InvulnerabilityCoveringALaterPulseDoesNotPermanentlyStopContact()
        {
            Spawn(Vector2.right * .9f); UntilHit(1);
            Advance(ant.AttackInterval - player.Definition.Invulnerability * .5);
            Assert.That(player.State.TakeDamage(1, run.ElapsedSeconds, player.Definition.Invulnerability), Is.True);
            Advance(player.Definition.Invulnerability * .6); Assert.That(hits.Count, Is.EqualTo(1));
            Advance(ant.AttackInterval + .2);
            Assert.That(hits.Count, Is.GreaterThanOrEqualTo(2), "T027_PENDING: later eligible contact must resume after immunity");
            Trace("immunity-covered-pulse"); yield return null;
        }
        [UnityTest]
        public IEnumerator TwoSimultaneousAntsShareImmunityWithoutDamagePerColliderOrFrame()
        {
            Spawn(Vector2.right * .9f); Spawn(Vector2.left * .9f); float health = player.State.Health;
            Advance(ant.AttackInterval * 3 + .3);
            Assert.That(hits.Count, Is.InRange(3, 4), "T027_PENDING: one accepted pulse per eligible shared immunity window");
            for (int i = 1; i < hits.Count; i++) Assert.That(hits[i].Time - hits[i - 1].Time, Is.GreaterThanOrEqualTo(player.Definition.Invulnerability - 1e-6));
            Assert.That(hits.Select(h => h.Event.Tick).Distinct().Count(), Is.EqualTo(hits.Count));
            Assert.That(health - player.State.Health, Is.EqualTo(hits.Count * ant.ContactDamage));
            Trace("two-ants-shared-immunity"); yield return null;
        }
        [UnityTest]
        public IEnumerator AntDeniedByAnotherAntCanDamageAfterTheOtherLeaseLeaves()
        {
            var first = Spawn(Vector2.right * .9f); UntilHit(1); Advance(.2);
            var second = Spawn(Vector2.left * .9f); Step(); Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(first.Despawn(first.LeaseId), Is.True);
            Advance(ant.AttackInterval + .2);
            Assert.That(hits.Count, Is.GreaterThanOrEqualTo(2), "T027_PENDING: denied contact must not remain disabled");
            Assert.That(hits.Skip(1).All(h => h.Event.Source == second.GetInstanceID()), Is.True);
            Trace("second-ant-recovers"); yield return null;
        }
        [UnityTest]
        public IEnumerator LeavingAndReturningDoesNotApplyAnEarlyPulseOrRequireAnotherCollisionEnter()
        {
            var enemy = Spawn(Vector2.right * .9f); UntilHit(1);
            Place(enemy, Vector2.right * 3); Advance(.5);
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(Vector2.Distance(enemy.Body.position, Body.position), Is.GreaterThan(1), "T024_FIXTURE: actual separation");
            Place(enemy, (Vector2)Body.position + Vector2.right * .9f); Advance(.3);
            Assert.That(hits.Count, Is.EqualTo(1), "T027_PENDING: reentry must preserve the contact cooldown");
            Advance(ant.AttackInterval * 2); Assert.That(hits.Count, Is.GreaterThanOrEqualTo(3));
            for (int i = 1; i < hits.Count; i++) Assert.That(hits[i].Time - hits[i - 1].Time, Is.GreaterThanOrEqualTo(ant.AttackInterval - 1e-6));
            Trace("leave-return"); yield return null;
        }
        [UnityTest]
        public IEnumerator NewLeaseDoesNotInheritThePreviousAntContactCooldown()
        {
            var enemy = Spawn(Vector2.right * .9f); UntilHit(1); long oldLease = enemy.LeaseId;
            Advance(player.Definition.Invulnerability + .1);
            // Reacquire before any scheduler step can prune the old slot.
            Assert.That(enemy.Despawn(oldLease), Is.True);
            var reused = Spawn((Vector2)Body.position + Vector2.right * .9f);
            Assert.That(reused, Is.SameAs(enemy), "T024_FIXTURE: exercise pooled reuse, not a different instance");
            Assert.That(reused.LeaseId, Is.Not.EqualTo(oldLease));
            Assert.That(reused.TakeDamage(oldLease, 1, 23, 1), Is.False, "Old lease cannot damage the new ant.");
            Step(); Assert.That(hits.Count, Is.EqualTo(2), "T027_PENDING: a new ant lease must not inherit the old NextContact");
            Advance(ant.AttackInterval + .1); Assert.That(hits.Count, Is.GreaterThanOrEqualTo(3));
            Trace("pool-reuse"); yield return null;
        }
        [UnityTest]
        public IEnumerator RemainingAwayPastTheDeadlineCausesNoDamageAndReturnBecomesEligible()
        {
            var enemy = Spawn(Vector2.right * .9f); UntilHit(1);
            PlacePlayer(Vector2.left * 4); Place(enemy, Vector2.right * 4);
            float health = player.State.Health;
            Advance(ant.AttackInterval + .2);
            float reach = director.RunSettings.Catalog.BehaviorSettings.ContactRadius + enemy.Shape.radius;
            Assert.That(Vector2.Distance(enemy.Body.position, Body.position), Is.GreaterThan(reach), "T024_FIXTURE: remain genuinely out of range past the next deadline");
            Assert.That(hits.Count, Is.EqualTo(1), "T027_PENDING: contact cannot damage an out-of-range player");
            Assert.That(player.State.Health, Is.EqualTo(health));
            PlacePlayer(Vector2.zero); Place(enemy, Vector2.right * .9f); Step();
            Assert.That(hits.Count, Is.EqualTo(2), "T027_PENDING: returning after the deadline must allow the next contact pulse");
            Trace("away-past-deadline-return"); yield return null;
        }
        [UnityTest]
        public IEnumerator PausedContactFreezesItsClockAndResumesWithoutAnExtraPulse()
        {
            var enemy = Spawn(Vector2.right * .9f); UntilHit(1); Advance(.5);
            Assert.That(run.TryTransition(RunPhase.Paused), Is.True);
            double clock = run.ElapsedSeconds; float health = player.State.Health; var position = enemy.Body.position;
            Advance(ant.AttackInterval * 2);
            Assert.That(run.ElapsedSeconds, Is.EqualTo(clock)); Assert.That(player.State.Health, Is.EqualTo(health));
            Assert.That(enemy.Body.position, Is.EqualTo(position)); Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(run.TryResume(), Is.True); Advance(.3); Assert.That(hits.Count, Is.EqualTo(1));
            Advance(ant.AttackInterval + .1); Assert.That(hits.Count, Is.GreaterThanOrEqualTo(2));
            Trace("pause-resume"); yield return null;
        }
        [UnityTest]
        public IEnumerator AdditionalAntColliderDoesNotMultiplyTheDamagePulses()
        {
            var enemy = Spawn(Vector2.right * .9f);
            var child = new GameObject("Additional collider"); child.layer = enemy.gameObject.layer; child.transform.SetParent(enemy.transform, false);
            child.AddComponent<CircleCollider2D>().radius = .1f;
            try { float health = player.State.Health; Advance(ant.AttackInterval * 3 + .2); AssertPulses(4, health); }
            finally { Object.DestroyImmediate(child); }
            yield return null;
        }
        [UnityTest]
        public IEnumerator QuackInterruptionAndKnockbackDoNotPermanentlyDisableContact()
        {
            var enemy = Spawn(Vector2.right * .9f); UntilHit(1);
            Assert.That(player.ActivateQuack(), Is.True, "T024_FIXTURE: real manual primary");
            Assert.That(enemy.IsReady, Is.True, "T024_FIXTURE: ant must survive the controlled Quack");
            Assert.That(enemy.State.InterruptionRemaining, Is.GreaterThan(0));
            int before = hits.Count; Advance(.3); Assert.That(hits.Count, Is.EqualTo(before));
            Advance(ant.AttackInterval * 3);
            Assert.That(hits.Count, Is.GreaterThan(before), "T027_PENDING: contact resumes after push/interruption");
            Trace("quack-return"); yield return null;
        }
        [UnityTest]
        public IEnumerator NativePlayerLoopAlsoProducesSustainedContact()
        {
            Spawn(Vector2.right * .9f); float health = player.State.Health;
            Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
            bootstrap.ExternalClock = false; director.Scheduler.AutomaticTick = true;
            double deadline = Time.realtimeSinceStartupAsDouble + ant.AttackInterval * 3 + 8;
            while (hits.Count < 3 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(hits.Count, Is.GreaterThanOrEqualTo(3), "T027_PENDING: native FixedUpdate must not stop after the first contact");
            for (int i = 1; i < hits.Count; i++)
                Assert.That(hits[i].Event.Tick - hits[i - 1].Event.Tick, Is.GreaterThanOrEqualTo((long)Math.Floor(ant.AttackInterval / Time.fixedDeltaTime)),
                    "T027_PENDING: native scheduler must respect its contact interval");
            Assert.That(health - player.State.Health, Is.EqualTo(hits.Count * ant.ContactDamage));
            Trace("native-player-loop");
        }
    }
}
#endif
