using System;
using System.IO;
using QuackQuack.Content.World;
using QuackQuack.Core.Run;
using QuackQuack.Systems.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace QuackQuack.Editor
{
    public static class RegionGeometrySetup
    {
        public const string StylePath="Assets/QuackQuack/Content/World/LakeRegionGeometry.asset";
        public const string Folder="Assets/QuackQuack/Art/LakeCartoon/Environment/ProceduralRegions";
        public const string PrefabPath=Folder+"/RegionGeometry.prefab";
        [MenuItem("QuackQuack/003/Build T036 region geometry resources")]
        public static void BuildAssets()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Author region geometry outside Play mode.");
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/QuackQuack/Art/LakeCartoon/Environment","ProceduralRegions");
            var shader=Shader.Find("QuackQuack/RewardBatch");if(shader==null)throw new InvalidOperationException("Missing shared shader.");
            string materialPath=Folder+"/RegionSurface.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(material==null){material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);}
            var style=AssetDatabase.LoadAssetAtPath<RegionGeometryDefinition>(StylePath);
            if(style==null){style=ScriptableObject.CreateInstance<RegionGeometryDefinition>();AssetDatabase.CreateAsset(style,StylePath);}
            var serialized=new SerializedObject(style);serialized.FindProperty("material").objectReferenceValue=material;
            serialized.FindProperty("maxVertices").intValue=4608;serialized.FindProperty("maxIndices").intValue=6912;serialized.FindProperty("maxWaterShapes").intValue=256;
            serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(style);
            if(!style.IsValid(out var reason))throw new InvalidOperationException(reason);
            var root=new GameObject("Region geometry");root.SetActive(false);
            root.AddComponent<Rigidbody2D>().bodyType=RigidbodyType2D.Static;
            try
            {
                var builder=root.AddComponent<RegionGeometryBuilder>();var data=new SerializedObject(builder);
                data.FindProperty("definition").objectReferenceValue=style;data.ApplyModifiedPropertiesWithoutUndo();
                var surface=new GameObject("Surface",typeof(MeshFilter),typeof(MeshRenderer));surface.transform.SetParent(root.transform,false);
                surface.GetComponent<MeshRenderer>().sharedMaterial=material;surface.GetComponent<MeshRenderer>().sortingOrder=style.SortingOrder;
                foreach(string name in new[]{"Rocks","Water"})
                {
                    var child=new GameObject(name);child.transform.SetParent(root.transform,false);child.layer=name=="Rocks"?8:0;
                    Collider2D collider;
                    if(name=="Rocks"){var polygon=child.AddComponent<PolygonCollider2D>();polygon.pathCount=0;collider=polygon;}
                    else collider=child.AddComponent<CustomCollider2D>();
                    collider.enabled=false;collider.isTrigger=name=="Water";
                }
                PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
            }
            finally{Object.DestroyImmediate(root);}
            AssetDatabase.SaveAssets();Debug.Log("T036_GEOMETRY_RESOURCES_OK");
        }
        [MenuItem("QuackQuack/003/Capture T036 geometry samples")]
        public static void CaptureSamples()
        {
            BuildAssets();var originalScene=SceneManager.GetActiveScene();var previewScene=EditorSceneManager.NewPreviewScene();
            try
            {
                var world=AssetDatabase.LoadAssetAtPath<WorldDefinition>("Assets/QuackQuack/Content/World/LakeWorld.asset");
                var style=AssetDatabase.LoadAssetAtPath<RegionGeometryDefinition>(StylePath);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);var generator=world.CreateGenerator();
                int maximumVertices=0,maximumWater=0,maximumRocks=0;RegionGeometryBuilder audit=null;
                for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
                {
                    var root=(GameObject)PrefabUtility.InstantiatePrefab(prefab,previewScene);var view=root.GetComponent<RegionGeometryBuilder>();
                    audit=view;
                    view.Configure(style);view.Prepare(generator.Generate(new RegionKey(x,y),Array.Empty<SessionWorldDelta>()),new Vector2(x*32,y*32));view.Publish(true);
                    maximumVertices=Math.Max(maximumVertices,view.SurfaceMesh.vertexCount);maximumWater=Math.Max(maximumWater,view.WaterShapeCount);maximumRocks=Math.Max(maximumRocks,view.RockPathCount);
                }
                var camera=new GameObject("Geometry review camera",typeof(Camera)).GetComponent<Camera>();camera.orthographic=true;
                SceneManager.MoveGameObjectToScene(camera.gameObject,previewScene);camera.scene=previewScene;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.18f,.13f);
                camera.transform.position=new Vector3(16,16,-10);camera.orthographicSize=50;Capture(camera,"geometry-overview",1600,1000);
                camera.transform.position=new Vector3(7,7,-10);camera.orthographicSize=6;Capture(camera,"geometry-detail",1024,1024);
                Debug.Log("T036_GEOMETRY_SAMPLES_OK regions=9 maxVertices="+maximumVertices+" maxWaterShapes="+maximumWater+" maxRockPaths="+maximumRocks);
                audit.Retire();int audited=0;
                foreach(int seed in new[]{0,42,71,-991})
                {
                    var source=new ProceduralRegionGenerator(seed,1,32,32);
                    for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++)
                    {
                        audit.Prepare(source.Generate(new RegionKey(x,y),Array.Empty<SessionWorldDelta>()),Vector2.zero);audited++;
                        maximumVertices=Math.Max(maximumVertices,audit.SurfaceMesh.vertexCount);maximumWater=Math.Max(maximumWater,audit.WaterShapeCount);maximumRocks=Math.Max(maximumRocks,audit.RockPathCount);
                    }
                }
                Debug.Log("T036_GEOMETRY_CORPUS_OK regions="+audited+" maxVertices="+maximumVertices+" maxWaterShapes="+maximumWater+" maxRockPaths="+maximumRocks);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
                if(SceneManager.GetActiveScene()!=originalScene)throw new InvalidOperationException("Geometry preview must preserve the active scene.");
            }
        }
        private static void Capture(Camera camera,string name,int width,int height)
        {
            const string folder="Logs/003/T036";Directory.CreateDirectory(folder);
            var target=new RenderTexture(width,height,24);target.Create();var old=RenderTexture.active;
            var image=new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                camera.targetTexture=target;camera.aspect=(float)width/height;camera.Render();RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());
            }
            finally{RenderTexture.active=old;camera.targetTexture=null;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
    }
}
