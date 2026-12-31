using System.Linq;
using NUnit.Framework;
using QuackQuack.Editor;
using QuackQuack.Content.Enemies;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace QuackQuack.Tests.EditMode
{
    public class SpiderWebVisualAssetsTests
    {
        [Test] public void AuthoredSpiderBindsReviewedVisualAndClampedExpansionPolicy()
        {
            var spider = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/QuackQuack/Content/Enemies/Prototype/aranha.asset");
            var policy = AssetDatabase.LoadAssetAtPath<SpiderWebVisualDefinition>(SpiderWebVisualSetup.PolicyPath);
            Assert.That(spider.SpiderWebVisual, Is.SameAs(policy));
            Assert.That(spider.TelegraphVisual, Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>(SpiderWebVisualSetup.PrefabPath)));
            Assert.That(spider.IsValid(out string reason), Is.True, reason);
            Assert.That(policy.RadiusAt(-1, 1.5f), Is.EqualTo(.18f));
            Assert.That(policy.RadiusAt(.075f, 1.5f), Is.EqualTo(.84f).Within(.0001f));
            Assert.That(policy.RadiusAt(10, 1.5f), Is.EqualTo(1.5f));
            Assert.That(policy.RadiusAt(0, .1f), Is.EqualTo(.1f));
        }
        [TestCase(0f)][TestCase(-1f)][TestCase(float.NaN)][TestCase(float.PositiveInfinity)]
        public void PolicyRejectsInvalidLaunchRadiusAndExpansionTime(float invalid)
        {
            var policy = ScriptableObject.CreateInstance<SpiderWebVisualDefinition>();
            try
            {
                var serialized = new SerializedObject(policy);
                foreach (string field in new[] { "launchRadius", "expansionSeconds" })
                {
                    serialized.FindProperty(field).floatValue = invalid; serialized.ApplyModifiedPropertiesWithoutUndo();
                    Assert.That(policy.IsValid, Is.False, field);
                    serialized.FindProperty(field).floatValue = .18f; serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            finally { Object.DestroyImmediate(policy); }
        }
        [Test] public void GeneratedThreadsStayInsideTheUnitGameplayRadius()
        {
            var mesh = SpiderWebVisualSetup.CreateMesh();
            try
            {
                Assert.That(mesh.vertexCount, Is.GreaterThan(100));
                Assert.That(mesh.triangles.Length % 3, Is.Zero);
                foreach (var vertex in mesh.vertices)
                {
                    Assert.That(vertex.z, Is.Zero); Assert.That(vertex.magnitude, Is.LessThanOrEqualTo(1.00001f));
                    Assert.That(float.IsNaN(vertex.x) || float.IsNaN(vertex.y), Is.False);
                }
                Assert.That(mesh.vertices.Max(v => v.magnitude), Is.GreaterThan(.97f));
                Assert.That(mesh.uv.Length, Is.EqualTo(mesh.vertexCount));
                Assert.That(mesh.colors.Length, Is.EqualTo(mesh.vertexCount));
                Assert.That(mesh.colors.Any(c => c.a > .9f), Is.True, "Silk threads need a clear silhouette.");
                var vertices = mesh.vertices; var triangles = mesh.triangles;
                float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector2 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                    float ab = Cross(a,b), bc = Cross(b,c), ca = Cross(c,a);
                    bool coversCenter = ab >= 0 && bc >= 0 && ca >= 0 || ab <= 0 && bc <= 0 && ca <= 0;
                    Assert.That(coversCenter, Is.False, "No opaque disc may fill the center of the web.");
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }
        [Test] public void ProceduralSourceIsDeterministic()
        {
            var a = SpiderWebVisualSetup.CreateMesh(); var b = SpiderWebVisualSetup.CreateMesh();
            try { Assert.That(a.vertices, Is.EqualTo(b.vertices)); Assert.That(a.triangles, Is.EqualTo(b.triangles)); Assert.That(a.colors, Is.EqualTo(b.colors)); }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }
        [Test] public void CandidatePrefabSharesItsMeshAndMaterialWithoutAddingPhysics()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpiderWebVisualSetup.PrefabPath);
            Assert.That(prefab, Is.Not.Null);
            var mesh = prefab.GetComponentInChildren<MeshFilter>(true);
            var renderer = prefab.GetComponentInChildren<MeshRenderer>(true);
            Assert.That(mesh.sharedMesh, Is.SameAs(AssetDatabase.LoadAssetAtPath<Mesh>(SpiderWebVisualSetup.MeshPath)));
            Assert.That(renderer.sharedMaterial, Is.SameAs(AssetDatabase.LoadAssetAtPath<Material>(SpiderWebVisualSetup.MaterialPath)));
            Assert.That(renderer.enabled, Is.False, "A pooled field starts hidden until configured.");
            Assert.That(prefab.GetComponentsInChildren<Collider2D>(true), Is.Empty);
            Assert.That(prefab.GetComponentsInChildren<Rigidbody2D>(true), Is.Empty);
            Assert.That(prefab.GetComponent<AudioSource>().playOnAwake, Is.False);
            Assert.That(prefab.GetComponent<QuackQuack.Gameplay.Enemies.EnemyAreaEffect>(), Is.Not.Null);
        }
        [Test] public void CandidateDrawsBelowActorsWithoutOccludingThem()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpiderWebVisualSetup.PrefabPath);
            Assert.That(prefab, Is.Not.Null);
            var renderer = prefab.GetComponentInChildren<MeshRenderer>(true);
            Assert.That(renderer.sortingOrder, Is.EqualTo(SpiderWebVisualSetup.SortingOrder));
            var spider = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/QuackQuack/Prefabs/Prototype/Enemies/aranha.prefab");
            foreach (var actor in spider.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.enabled && r.sprite != null))
            {
                Assert.That(renderer.sortingLayerID, Is.EqualTo(actor.sortingLayerID));
                Assert.That(renderer.sortingOrder, Is.LessThan(actor.sortingOrder));
            }
            Assert.That(renderer.sortingOrder, Is.LessThan(5), "Pato's authored order remains above the web.");
        }
    }
}
