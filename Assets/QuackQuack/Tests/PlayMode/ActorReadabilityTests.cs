#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using QuackQuack.Content.Characters;
using QuackQuack.Content.Enemies;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Gameplay.Enemies;
using QuackQuack.Gameplay.Player;
using QuackQuack.Platform.Input;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Pickups;
using QuackQuack.Systems.Pooling;
using QuackQuack.Systems.Spawning;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    // FR-004/C3. Editor integration against authored assets, not physical/platform acceptance.
    // T026_PENDING failures intentionally expose the missing presentation contract.
    public class ActorReadabilityTests
    {
        private const string Enemies = "Assets/QuackQuack/Content/Enemies/Prototype/";
        private const string Prefabs = "Assets/QuackQuack/Prefabs/Prototype/";
        private static readonly string[] EnemyIds =
        { "formiga", "aranha", "vespa", "besouro", "caramujo-aquatico", "libelula-alfa", "sapo-cururu" };
        private sealed class NoInput : IPlayerInput { public PlayerCommand Read() => default; }
        private GameObject root;
        private PlayerController player;
        private RunState run;
        private PoolService pools;
        private GameplayEventBus events;
        private SpawnDirector director;
        private EnemyUpdateScheduler scheduler;
        private BatchedRewardPresentation batch;

        private static IEnumerable<TestCaseData> Directions()
        {
            foreach (string id in EnemyIds)
                for (int angle = 0; angle < 360; angle += 45)
                    yield return new TestCaseData(id, angle).SetName("{m}_" + id + "_" + angle);
        }
        private static IEnumerable<TestCaseData> EnemyCases() => EnemyIds.Select(id => new TestCaseData(id));
        private static IEnumerable<TestCaseData> SortingCases()
        {
            foreach (string id in EnemyIds.Concat(new[] { "sapo-rei" }))
                foreach (string pickup in new[] { "ExperiencePickup", "RareExperiencePickup", "HealingPickup" })
                    yield return new TestCaseData(id, pickup);
        }

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("T023 readability fixture");
            run = new RunState(23); run.TryTransition(RunPhase.Playing);
            pools = new PoolService(); events = new GameplayEventBus();
            var duck = new GameObject("Fixture player", typeof(PlayerController));
            duck.transform.SetParent(root.transform);
            player = duck.GetComponent<PlayerController>();
            player.Initialize(Load<CharacterDefinition>("Assets/QuackQuack/Content/Characters/Pato.asset"), new NoInput(), run, events);
            player.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        }
        [TearDown]
        public void TearDown()
        {
            if (scheduler != null) scheduler.enabled = false;
            batch?.Dispose(); director?.Dispose(); pools?.Dispose(); events?.Clear();
            Object.DestroyImmediate(root);
            batch = null; director = null; scheduler = null;
        }
        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, "T023_FIXTURE: missing authored asset " + path);
            return asset;
        }
        private PooledEnemy Chase(string id, int angle)
        {
            var definitions = EnemyIds.Select(value => Load<EnemyDefinition>(Enemies + value + ".asset")).ToArray();
            foreach (var definition in definitions) PooledEnemy.RegisterPool(pools, definition, root.transform);
            Vector2 heading = Quaternion.Euler(0, 0, angle) * Vector2.right;
            player.transform.position = heading * 8;
            player.GetComponent<Rigidbody2D>().position = heading * 8;
            director = new SpawnDirector(run, pools, events, player.transform, definitions, 8, 8, 8, 8, 0, 23, _ => { });
            scheduler = root.AddComponent<EnemyUpdateScheduler>(); scheduler.AutomaticTick = false;
            scheduler.Initialize(run, director, pools, events, player, Load<EnemyBehaviorSettings>(Enemies + "LakeBehaviorSettings.asset"), definitions);
            Assert.That(director.TryEnqueue(new SpawnRequest(1, "T023", id, 1, new Rect(-.1f, -.1f, .2f, .2f),
                1, EventPriority.Danger, 100)), Is.True, "T023_FIXTURE: enqueue");
            Assert.That(director.Process(1, new Rect(20, 20, 1, 1)), Is.EqualTo(1), "T023_FIXTURE: spawn");
            PooledEnemy enemy = null;
            for (int i = 0; i < director.Capacity; i++) if (director.TryGetActive(i, out var candidate, out _)) enemy = candidate;
            Assert.That(enemy, Is.Not.Null, "T023_FIXTURE: active enemy");
            enemy.Body.position = Vector2.zero; enemy.transform.position = Vector3.zero;
            Physics2D.SyncTransforms(); scheduler.Advance(.02f); Physics2D.SyncTransforms();
            Assert.That(Vector2.Angle(enemy.transform.right, heading), Is.LessThan(.01f), "T023_FIXTURE: real scheduler must establish the requested heading");
            return enemy;
        }
        private static CartoonActorVisual Visual(GameObject actor)
        {
            var visual = actor.GetComponentInChildren<CartoonActorVisual>(true);
            Assert.That(visual, Is.Not.Null, "T023_FIXTURE: authored cartoon visual");
            return visual;
        }
        private static void Present(CartoonActorVisual visual) => visual.SendMessage("LateUpdate", SendMessageOptions.RequireReceiver);

        [TestCaseSource(nameof(Directions))]
        public void ChasingSpriteStaysUprightInEightDirections(string id, int angle)
        {
            var enemy = Chase(id, angle); var visual = Visual(enemy.gameObject);
            Present(visual);
            Assert.That(Vector3.Angle(visual.transform.up, Vector3.up), Is.LessThan(.01f),
                "T026_PENDING: the sprite must stay upright while the physical actor follows its heading.");
            Assert.That(visual.GetComponent<SpriteRenderer>().flipY, Is.False, "T026_PENDING: no upside-down sprite");
        }

        [TestCaseSource(nameof(Directions))]
        public void PresentationPreservesColliderBodyAndSteeringHeading(string id, int angle)
        {
            var enemy = Chase(id, angle); var visual = Visual(enemy.gameObject);
            var pose = enemy.transform.localToWorldMatrix; var position = enemy.Body.position;
            float rotation = enemy.Body.rotation, radius = enemy.Shape.radius;
            var offset = enemy.Shape.offset; var bounds = enemy.Shape.bounds;
            string geometry = EditorJsonUtility.ToJson(enemy.Shape);
            var slots = (Array)typeof(EnemyUpdateScheduler).GetField("slots", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(scheduler);
            var headings = slots.Cast<object>().Select(slot => (Vector2)slot.GetType().GetField("Heading").GetValue(slot)).ToArray();
            Present(visual); Present(visual); Physics2D.SyncTransforms();
            Assert.That(enemy.transform.localToWorldMatrix, Is.EqualTo(pose));
            Assert.That(enemy.Body.position, Is.EqualTo(position)); Assert.That(enemy.Body.rotation, Is.EqualTo(rotation));
            Assert.That(enemy.Shape.radius, Is.EqualTo(radius)); Assert.That(enemy.Shape.offset, Is.EqualTo(offset));
            Assert.That(enemy.Shape.bounds, Is.EqualTo(bounds)); Assert.That(EditorJsonUtility.ToJson(enemy.Shape), Is.EqualTo(geometry));
            Assert.That(slots.Cast<object>().Select(slot => (Vector2)slot.GetType().GetField("Heading").GetValue(slot)), Is.EqualTo(headings));
            Assert.That(visual.GetComponentsInChildren<Collider2D>(true), Is.Empty, "Presentation must not introduce a second collision shape.");
        }

        [TestCase("formiga")][TestCase("besouro")][TestCase("sapo-cururu")]
        public void PausedPhysicalPoseStillHasUprightArtWithoutAdvancingTheAnimation(string id)
        {
            var enemy = Chase(id, 0); var visual = Visual(enemy.gameObject); Present(visual);
            Assert.That(run.TryTransition(RunPhase.Paused), Is.True);
            enemy.Body.rotation = 135; enemy.transform.rotation = Quaternion.Euler(0, 0, 135);
            var physicalPose = enemy.transform.localToWorldMatrix; var scale = visual.transform.localScale;
            var tint = visual.GetComponent<SpriteRenderer>().color;
            Present(visual); Present(visual);
            Assert.That(Vector3.Angle(visual.transform.up, Vector3.up), Is.LessThan(.01f));
            Assert.That(enemy.transform.localToWorldMatrix, Is.EqualTo(physicalPose));
            Assert.That(visual.transform.localScale, Is.EqualTo(scale));
            Assert.That(visual.GetComponent<SpriteRenderer>().color, Is.EqualTo(tint));
        }
        [Test] public void ReleasingAPooledVisualRestoresItsAuthoredLocalRotation()
        {
            var enemy = Chase("formiga", 135); var visual = Visual(enemy.gameObject); Present(visual);
            var authored = Visual(enemy.Definition.Prefab).transform.localRotation;
            Assert.That(enemy.Despawn(enemy.LeaseId), Is.True);
            Assert.That(Quaternion.Angle(visual.transform.localRotation, authored), Is.LessThan(.01f));
        }
        [TestCase("formiga", 0)][TestCase("formiga", 180)]
        [TestCase("aranha", 0)][TestCase("aranha", 180)]
        public void HorizontalFacingRespectsTheSpritesAuthoredFlip(string id, int angle)
        {
            var enemy = Chase(id, angle); var visual = Visual(enemy.gameObject); Present(visual);
            bool authored = Visual(enemy.Definition.Prefab).GetComponent<SpriteRenderer>().flipX;
            Assert.That(visual.GetComponent<SpriteRenderer>().flipX, Is.EqualTo(angle == 0 ? authored : !authored));
        }

        [TestCaseSource(nameof(EnemyCases))]
        public void PooledReuseDoesNotRetainTiltOrChangeTheNextHeading(string id)
        {
            var enemy = Chase(id, 225); long lease = enemy.LeaseId;
            Present(Visual(enemy.gameObject));
            Assert.That(enemy.Despawn(lease), Is.True);
            Assert.That(director.TryEnqueue(new SpawnRequest(2, "T023-reuse", id, 1, new Rect(-.1f, -.1f, .2f, .2f),
                1, EventPriority.Danger, 100)), Is.True);
            Assert.That(director.Process(2, new Rect(20, 20, 1, 1)), Is.EqualTo(1));
            PooledEnemy reused = null;
            for (int i = 0; i < director.Capacity; i++) if (director.TryGetActive(i, out var candidate, out _)) reused = candidate;
            Assert.That(reused, Is.SameAs(enemy), "T023_FIXTURE: exercise the same pooled object");
            Assert.That(reused.LeaseId, Is.Not.EqualTo(lease));
            player.transform.position = Vector3.up * 8; player.GetComponent<Rigidbody2D>().position = Vector2.up * 8;
            reused.Body.position = Vector2.zero; reused.transform.position = Vector3.zero;
            Physics2D.SyncTransforms(); scheduler.Advance(.02f); Present(Visual(reused.gameObject));
            Assert.That(Vector2.Angle(reused.transform.right, Vector2.up), Is.LessThan(.01f));
            Assert.That(Vector3.Angle(Visual(reused.gameObject).transform.up, Vector3.up), Is.LessThan(.01f),
                "T026_PENDING: upright presentation must also survive a new pool lease.");
        }

        private GameObject Clone(string path) => Object.Instantiate(Load<GameObject>(path), root.transform);
        private static SpriteRenderer[] VisibleSprites(GameObject actor) => actor.GetComponentsInChildren<SpriteRenderer>(true)
            .Where(image => image.enabled && image.gameObject.activeInHierarchy && image.sprite != null).ToArray();
        private static void ActorAbove(GameObject actor, Renderer[] rewards)
        {
            var images = VisibleSprites(actor);
            Assert.That(images, Is.Not.Empty, "T023_FIXTURE: an actual actor sprite must be visible");
            Assert.That(rewards, Is.Not.Empty, "T023_FIXTURE: an actual reward renderer must be visible");
            foreach (var image in images) foreach (var reward in rewards)
            {
                int actorLayer = SortingLayer.GetLayerValueFromID(image.sortingLayerID);
                int rewardLayer = SortingLayer.GetLayerValueFromID(reward.sortingLayerID);
                Assert.That(actorLayer > rewardLayer || actorLayer == rewardLayer && image.sortingOrder > reward.sortingOrder,
                    Is.True, "T026_PENDING: " + actor.name + "/" + image.name + " must draw strictly above " + reward.name +
                    " (actor order " + image.sortingOrder + ", reward order " + reward.sortingOrder + ").");
            }
        }
        [TestCaseSource(nameof(SortingCases))]
        public void AuthoredActorsDrawAboveEveryPhysicalRewardSprite(string id, string pickup)
        {
            var actor = Clone(Prefabs + "Enemies/" + id + ".prefab");
            var reward = Clone(Prefabs + pickup + ".prefab");
            ActorAbove(actor, VisibleSprites(reward).Cast<Renderer>().ToArray());
        }

        private MeshRenderer[] CreateOverflow()
        {
            const int count = 1025; // Cross the actual 1,024-quad chunk boundary, for XP and healing.
            var ledger = new RewardLedger(23, () => .5, .1, .15f, .5f, count);
            batch = new BatchedRewardPresentation(ledger, run, player, _ => true,
                Load<GameObject>(Prefabs + "ExperiencePickup.prefab"), Load<GameObject>(Prefabs + "HealingPickup.prefab"), root.transform);
            for (int i = 1; i <= count; i++) Assert.That(ledger.ProcessDefeat(i, i, RewardOrigin.MiniBoss, 2, 0, 0, true), Is.True);
            foreach (var entry in ledger.Entries) Assert.That(batch.TryAdd(entry), Is.True, "T023_FIXTURE: preserve each overflow obligation");
            batch.Flush();
            Assert.That(batch.ActiveCount, Is.EqualTo(count * 2));
            var renderers = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            Assert.That(renderers.Length, Is.EqualTo(4), "T023_FIXTURE: two real mesh chunks for each reward kind");
            foreach (var renderer in renderers)
                Assert.That(renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(0));
            return renderers;
        }
        [TestCaseSource(nameof(EnemyCases))]
        public void AuthoredActorsDrawAboveEveryOverflowChunk(string id)
        {
            var actor = Clone(Prefabs + "Enemies/" + id + ".prefab");
            ActorAbove(actor, CreateOverflow().Cast<Renderer>().ToArray());
        }
        [Test] public void BossDrawsAboveEveryOverflowChunk()
        { ActorAbove(Clone(Prefabs + "Enemies/sapo-rei.prefab"), CreateOverflow().Cast<Renderer>().ToArray()); }

        [Test]
        public void AuthoredLakePlayerDrawsAbovePhysicalAndOverflowRewards()
        {
            const string path = "Assets/QuackQuack/Scenes/LakeRun.unity";
            // Inspect the authored scene without starting a second run/save/input stack.
            var lake = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                Assert.That(lake.IsValid() && lake.isLoaded, Is.True, "T023_FIXTURE: authored LakeRun loaded");
                var duck = lake.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<PlayerController>(true)).Single();
                var rewards = new List<Renderer>();
                foreach (string id in new[] { "ExperiencePickup", "RareExperiencePickup", "HealingPickup" })
                    rewards.AddRange(VisibleSprites(Clone(Prefabs + id + ".prefab")));
                rewards.AddRange(CreateOverflow());
                ActorAbove(duck.gameObject, rewards.ToArray());
            }
            finally { EditorSceneManager.ClosePreviewScene(lake); }
        }

        [TestCase("formiga")][TestCase("aranha")][TestCase("vespa")]
        public void RequestedSpeciesHaveNoVisibleRedundantDirectionIndicator(string id)
        {
            var actor = Clone(Prefabs + "Enemies/" + id + ".prefab");
            var facing = actor.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Facing").ToArray();
            Assert.That(facing.SelectMany(t => t.GetComponentsInChildren<Renderer>(true))
                .Any(r => r.enabled && r.gameObject.activeInHierarchy), Is.False,
                "T026_PENDING: remove only the requested species' redundant directional decoration.");
        }
        [Test] public void BeetleKeepsItsPhysicalHeadingAndVisibleFrontalShield()
        {
            var enemy = Chase("besouro", 135); Present(Visual(enemy.gameObject));
            var shield = enemy.transform.Find("Frontal shield");
            Assert.That(shield, Is.Not.Null);
            var line = shield.GetComponent<LineRenderer>();
            Assert.That(line.enabled && shield.gameObject.activeInHierarchy, Is.True);
            Assert.That(line.positionCount, Is.GreaterThan(2)); Assert.That(line.useWorldSpace, Is.False);
            Assert.That(Vector3.Angle(shield.right, enemy.transform.right), Is.LessThan(.01f));
        }
        [TestCase("caramujo-aquatico")][TestCase("libelula-alfa")][TestCase("sapo-cururu")]
        public void UnrequestedSpeciesKeepTheirExistingDirectionDecoration(string id)
        {
            var actor = Clone(Prefabs + "Enemies/" + id + ".prefab");
            var facing = actor.transform.Find("Facing");
            Assert.That(facing, Is.Not.Null, "Do not extend removal to unrequested species.");
            var line = facing.GetComponent<LineRenderer>();
            Assert.That(line.enabled && facing.gameObject.activeInHierarchy, Is.True);
            Assert.That(line.positionCount, Is.GreaterThan(2));
        }
        [TestCase("aranha")][TestCase("vespa")][TestCase("caramujo-aquatico")]
        public void RemovingDecorativeDirectionsMustNotRemoveDangerTelegraphs(string id)
        {
            var definition = Load<EnemyDefinition>(Enemies + id + ".asset");
            Assert.That(definition.HasTelegraphedAttack, Is.True);
            Assert.That(definition.TelegraphSeconds, Is.GreaterThan(0));
            var cue = Clone(AssetDatabase.GetAssetPath(definition.TelegraphVisual));
            Assert.That(cue.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled), Is.True,
                "Danger cue renderers must remain available independently of Facing decoration.");
            Assert.That(definition.TelegraphAudio, Is.Not.Null); Assert.That(definition.TelegraphAudio.samples, Is.GreaterThan(0));
        }
    }
}
#endif
