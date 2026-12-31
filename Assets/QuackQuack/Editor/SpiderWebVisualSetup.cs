using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuackQuack.Content.Enemies;
using QuackQuack.Gameplay.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace QuackQuack.Editor
{
    // Original procedural artwork. Candidate generation never binds a production definition.
    public static class SpiderWebVisualSetup
    {
        public const string Root = "Assets/QuackQuack/Art/LakeCartoon/Combat";
        public const string MeshPath = Root + "/spider-web.asset";
        public const string MaterialPath = Root + "/spider-web.mat";
        public const string PrefabPath = Root + "/SpiderWebTelegraph.prefab";
        public const string PolicyPath = Root + "/SpiderWebVisual.asset";
        public const int SortingOrder = 3;
        private static readonly Color Ink = new Color(.10f, .19f, .22f, .82f);
        private static readonly Color Silk = new Color(1, .96f, .82f, .96f);

        [MenuItem("QuackQuack/003/Build T029 spider web candidate")]
        public static void BuildCandidate()
        {
            var generated = CreateMesh();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh == null) { mesh = generated; AssetDatabase.CreateAsset(mesh, MeshPath); }
            else
            {
                mesh.Clear(); mesh.vertices = generated.vertices; mesh.colors = generated.colors;
                mesh.uv = generated.uv; mesh.triangles = generated.triangles; mesh.RecalculateBounds();
                Object.DestroyImmediate(generated); EditorUtility.SetDirty(mesh);
            }
            var shader = Resources.Load<Shader>("RewardBatch");
            if (shader == null) throw new InvalidOperationException("The existing transparent URP 2D shader is required.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, MaterialPath); }
            material.shader = shader; material.mainTexture = null; EditorUtility.SetDirty(material);
            var root = new GameObject("Spider web telegraph", typeof(LineRenderer), typeof(AudioSource), typeof(EnemyAreaEffect));
            try
            {
                var definition=AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/QuackQuack/Content/Enemies/Prototype/aranha.asset");
                var line = root.GetComponent<LineRenderer>(); line.enabled = true; line.positionCount=0;
                line.sharedMaterial = definition.TelegraphVisual.GetComponent<LineRenderer>().sharedMaterial;
                var audio = root.GetComponent<AudioSource>(); audio.playOnAwake = false; audio.spatialBlend = 0;
                var child = new GameObject("Spider web", typeof(MeshFilter), typeof(MeshRenderer)); child.transform.SetParent(root.transform, false);
                child.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = child.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                renderer.sortingOrder = SortingOrder; renderer.enabled = false;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
            if(AssetDatabase.LoadAssetAtPath<SpiderWebVisualDefinition>(PolicyPath)==null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SpiderWebVisualDefinition>(),PolicyPath);
            AssetDatabase.SaveAssets();
            CaptureSample();
            Debug.Log("T029_CANDIDATE_OK radius_unit=1 original_procedural_art=true");
        }

        [MenuItem("QuackQuack/003/Integrate reviewed T029 spider web")]
        public static void IntegrateReviewed()
        {
            BuildCandidate();
            var definition=AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/QuackQuack/Content/Enemies/Prototype/aranha.asset");
            var serialized=new SerializedObject(definition);
            serialized.FindProperty("telegraphVisual").objectReferenceValue=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            serialized.FindProperty("spiderWebVisual").objectReferenceValue=AssetDatabase.LoadAssetAtPath<SpiderWebVisualDefinition>(PolicyPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if(!definition.IsValid(out string reason))throw new InvalidOperationException(reason);
            AssetDatabase.SaveAssets();Debug.Log("T029_INTEGRATED locked_target=true area_indicator=false final_radius=authored");
        }

        public static Mesh CreateMesh()
        {
            var vertices = new List<Vector3>(); var colors = new List<Color>(); var indices = new List<int>();
            void Vertex(Vector2 p, Color color) { vertices.Add(Vector2.ClampMagnitude(p, 1)); colors.Add(color); }
            void Segment(Vector2 a, Vector2 b, float width, Color color)
            {
                Vector2 normal = Vector2.Perpendicular((b - a).normalized) * width * .5f; int first = vertices.Count;
                Vertex(a - normal, color); Vertex(a + normal, color); Vertex(b + normal, color); Vertex(b - normal, color);
                indices.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            Vector2 Point(float angle, float radius) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            void Weave(float width, Color color)
            {
                for (int spoke = 0; spoke < 8; spoke++)
                {
                    float angle = spoke * Mathf.PI / 4;
                    Segment(Point(angle, .055f), Point(angle, .975f), width, color);
                }
                foreach (float radius in new[] { .25f, .48f, .71f, .975f })
                    for (int spoke = 0; spoke < 8; spoke++)
                        for (int step = 0; step < 10; step++)
                        {
                            float a = step / 10f, b = (step + 1) / 10f;
                            Vector2 Start(float t) => Point((spoke + t) * Mathf.PI / 4, radius * (1 - .07f * Mathf.Sin(t * Mathf.PI)));
                            Segment(Start(a), Start(b), width, color);
                        }
            }
            // Silk only: no filled disc or separate area indicator.
            Weave(.043f, Ink); Weave(.019f, Silk);
            var mesh = new Mesh { name = "Original spider web — unit radius" };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.uv = new Vector2[vertices.Count];
            mesh.SetTriangles(indices, 0); mesh.RecalculateBounds(); return mesh;
        }

        private static void CaptureSample()
        {
            var scene = EditorSceneManager.NewPreviewScene(); var owned = new List<Object>();
            var oldActive = RenderTexture.active;
            try
            {
                GameObject Node(string name)
                { var go = new GameObject(name); go.layer = 31; SceneManager.MoveGameObjectToScene(go, scene); return go; }
                void Isolate(GameObject go) { foreach (var child in go.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 31; }
                void Label(string value, Vector2 position, float size, Color color)
                {
                    var go = Node(value); go.transform.position = position;
                    var text = go.AddComponent<TextMesh>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    text.text = value; text.fontSize = 64; text.characterSize = size; text.anchor = TextAnchor.MiddleCenter;
                    text.color = color; go.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
                    go.GetComponent<MeshRenderer>().sortingOrder = 30;
                }
                var boardMaterial = new Material(Resources.Load<Shader>("RewardBatch")); owned.Add(boardMaterial);
                var fontColor = new Color(1, .94f, .80f);
                Label("T029 — LANÇAMENTO E EXPANSÃO", new Vector2(0, 4.6f), .09f, fontColor);
                var pato = AssetDatabase.LoadAllAssetsAtPath("Assets/QuackQuack/Art/LakeCartoon/Sources/sample-atlas.png").OfType<Sprite>().Single(s => s.name == "pato");
                var spider = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/QuackQuack/Content/Enemies/Prototype/aranha.asset");
                string[] stages = { "1. SAI PEQUENA DA ARANHA", "2. VIAJA ATÉ O ALVO", "3. CHEGA E COMEÇA A ABRIR", "4. EXPANDE ATÉ RAIO 1,5" };
                for (int stage = 0; stage < 4; stage++)
                {
                    Vector2 center = new Vector2(stage % 2 == 0 ? -4.35f : 4.35f, stage < 2 ? 2.05f : -2.05f);
                    // Four compact panels, all at the same world scale.
                    var panelMesh = new Mesh(); owned.Add(panelMesh);
                    panelMesh.vertices = new[] { new Vector3(-4.05f,-1.9f),new Vector3(-4.05f,1.9f),new Vector3(4.05f,1.9f),new Vector3(4.05f,-1.9f) };
                    panelMesh.colors = Enumerable.Repeat(new Color(.13f,.48f,.54f),4).ToArray(); panelMesh.uv = new Vector2[4]; panelMesh.triangles = new[] {0,1,2,0,2,3};
                    var panel = Node("Water panel"); panel.transform.position = center; panel.AddComponent<MeshFilter>().sharedMesh = panelMesh;
                    var panelRenderer = panel.AddComponent<MeshRenderer>(); panelRenderer.sharedMaterial = boardMaterial; panelRenderer.sortingOrder = -1;
                    Label(stages[stage], center + Vector2.up * 1.6f, .052f, fontColor);
                    Vector2 origin = center + new Vector2(-2.2f,-.3f), destination = center + new Vector2(1.6f,-.3f);
                    Vector2 webPosition = stage == 0 ? origin + Vector2.right * .8f : stage == 1 ? Vector2.Lerp(origin,destination,.5f) : destination;
                    var candidate = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                    Isolate(candidate);
                    candidate.transform.position = webPosition; candidate.transform.localScale = Vector3.one * (stage == 3 ? 1.5f : stage == 2 ? .65f : .18f);
                    candidate.GetComponentInChildren<MeshRenderer>(true).enabled = true;
                    var duck = Node("Pato — scale reference"); duck.transform.position = destination;
                    var image = duck.AddComponent<SpriteRenderer>(); image.sprite = pato; image.color = Color.white;
                    image.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/QuackQuack/Art/LakeCartoon/Characters/sample-atlas.mat");
                    image.sortingOrder = 5; duck.transform.localScale = Vector3.one * (1.5f / pato.bounds.size.y);
                    var enemy = (GameObject)PrefabUtility.InstantiatePrefab(spider.Prefab, scene);
                    Isolate(enemy);
                    enemy.transform.position = origin;
                }
                Label("Sem anel de previsão. A área acompanha a abertura dos fios.", new Vector2(0, -4.35f), .052f, fontColor);
                Label("Sequência proposta — ainda não integrada à partida", new Vector2(0, -4.75f), .05f, new Color(.72f, .80f, .83f));
                var camera = Node("Review camera").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 5f;
                camera.transform.position = new Vector3(0, 0, -10); camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.055f, .10f, .13f); camera.aspect = 16f / 9;
                camera.cullingMask = 1 << 31;
                camera.scene = scene; camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                var target = new RenderTexture(1600, 900, 24); target.Create(); owned.Add(target); camera.targetTexture = target;
                camera.Render(); RenderTexture.active = target;
                var imageOut = new Texture2D(1600, 900, TextureFormat.RGB24, false); owned.Add(imageOut);
                imageOut.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); imageOut.Apply();
                Directory.CreateDirectory("Logs/003/T029"); File.WriteAllBytes("Logs/003/T029/spider-web-sample.png", imageOut.EncodeToPNG());
                camera.targetTexture = null; target.Release();
            }
            finally
            {
                RenderTexture.active = oldActive;
                EditorSceneManager.ClosePreviewScene(scene);
                foreach (var item in owned) Object.DestroyImmediate(item);
            }
        }
    }
}
