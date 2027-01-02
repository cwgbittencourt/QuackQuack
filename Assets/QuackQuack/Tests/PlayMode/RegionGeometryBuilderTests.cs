#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using QuackQuack.Content.World;
using QuackQuack.Core.Run;
using QuackQuack.Systems.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    public class RegionGeometryBuilderTests
    {
        private GameObject root,otherRoot;
        private RegionGeometryBuilder view;
        private RegionGeometryDefinition style,copy;
        private readonly Vector2 origin=new Vector2(300,300);
        private static ProceduralRegion Region(int seed=42,int x=0)=>new ProceduralRegionGenerator(seed,1,32,32).Generate(new RegionKey(x,0),Array.Empty<SessionWorldDelta>());
        [SetUp] public void Setup()
        {
            style=AssetDatabase.LoadAssetAtPath<RegionGeometryDefinition>("Assets/QuackQuack/Content/World/LakeRegionGeometry.asset");
            Assert.That(style,Is.Not.Null);Assert.That(style.IsValid(out var reason),Is.True,reason);
            root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/QuackQuack/Art/LakeCartoon/Environment/ProceduralRegions/RegionGeometry.prefab"));
            root.SetActive(false);view=root.GetComponent<RegionGeometryBuilder>();view.Configure(style);
        }
        [UnityTearDown] public IEnumerator Cleanup(){if(root!=null)Object.Destroy(root);if(otherRoot!=null)Object.Destroy(otherRoot);if(copy!=null)Object.Destroy(copy);yield return null;}
        [TestCase(0)] [TestCase(42)] [TestCase(-991)]
        public void EveryCellMatchesNativeWaterAndRockGeometryAndTerrainClassification(int seed)
        {
            var region=Region(seed);view.Prepare(region,origin);view.Publish(true);Physics2D.SyncTransforms();
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {
                var point=origin+new Vector2(x+.5f,y+.5f);var kind=region.GetCell(x,y);
                Assert.That(view.RockCollider.OverlapPoint(point),Is.EqualTo(kind==RegionCellKind.Rock),"Rock at "+x+","+y);
                Assert.That(view.WaterCollider.OverlapPoint(point),Is.EqualTo(kind==RegionCellKind.Water),"Water at "+x+","+y+" bounds="+view.WaterCollider.bounds);
                Assert.That(view.TryResolveTerrain(point,out var terrain),Is.True);
                Assert.That(terrain,Is.EqualTo(kind==RegionCellKind.Water?TerrainType.Water:TerrainType.Land));
            }
            Assert.That(view.RockCollider.gameObject.layer,Is.EqualTo(8));Assert.That(view.RockCollider.isTrigger,Is.False);
            Assert.That(view.WaterCollider.gameObject.layer,Is.Not.EqualTo(8));Assert.That(view.WaterCollider.isTrigger,Is.True);
            Assert.That(view.WaterCollider.attachedRigidbody,Is.SameAs(root.GetComponent<Rigidbody2D>()));
        }
        [Test] public void BodyRadiusAndVisibleRockFootprintAgreeIncludingOffCenterOverlap()
        {
            var region=Region();view.Prepare(region,origin);view.Publish(true);Physics2D.SyncTransforms();
            int i=Enumerable.Range(0,1024).First(c=>region.GetCell(c%32,c/32)==RegionCellKind.Rock);int x=i%32,y=i/32;
            var path=view.RockCollider.GetPath(0);Assert.That(path.Length,Is.EqualTo(4));
            var point=origin+new Vector2(x-.22f,y+.5f);
            Assert.That(view.RockCollider.OverlapPoint(point),Is.False);Assert.That(region.CanOccupy(x-.22,y+.5,.44),Is.False);
            Assert.That(Physics2D.OverlapCircle(point,.44f,1<<8),Is.EqualTo(view.RockCollider));
            Assert.That(view.SurfaceMesh.bounds.min.x,Is.EqualTo(0));Assert.That(view.SurfaceMesh.bounds.max.x,Is.EqualTo(32));
        }
        [Test] public void RepeatedRetirePreparePublishReusesObjectsMeshAndSharedMaterial()
        {
            view.Prepare(Region(),origin);var mesh=view.SurfaceMesh;int objects=root.GetComponentsInChildren<Transform>(true).Length;
            for(int i=0;i<10;i++){view.Publish(true);view.Retire();view.Prepare(Region(42,i%3),origin);Assert.That(view.SurfaceMesh,Is.SameAs(mesh));}
            Assert.That(objects,Is.EqualTo(4));Assert.That(root.GetComponentsInChildren<Transform>(true).Length,Is.EqualTo(4));
            Assert.That(root.GetComponentsInChildren<Collider2D>(true).Length,Is.EqualTo(2));
            Assert.That(root.GetComponentInChildren<MeshRenderer>(true).sharedMaterial,Is.SameAs(style.Material));
        }
        [Test] public void LivePreparationIsRejectedAndPrefetchHasNoEnabledPhysics()
        {
            view.Prepare(Region(),origin);view.Publish(false);Assert.That(view.RockCollider.enabled,Is.False);Assert.That(view.WaterCollider.enabled,Is.False);
            Assert.Throws<InvalidOperationException>(()=>view.Prepare(Region(),origin));view.Retire();Assert.That(view.Prepared,Is.True);
        }
        [Test] public void RepreparingAtANewOriginMovesAllNativeShapesWithoutLeavingOldWater()
        {
            var region=Region();int waterCell=Enumerable.Range(0,1024).First(c=>region.GetCell(c%32,c/32)==RegionCellKind.Water);
            var local=new Vector2(waterCell%32+.5f,waterCell/32+.5f);
            view.Prepare(region,origin);view.Publish(true);Physics2D.SyncTransforms();Assert.That(view.WaterCollider.OverlapPoint(origin+local),Is.True);
            view.Retire();var next=origin+new Vector2(40,40);view.Prepare(region,next);view.Publish(true);Physics2D.SyncTransforms();
            Assert.That(view.WaterCollider.OverlapPoint(next+local),Is.True);Assert.That(view.WaterCollider.OverlapPoint(origin+local),Is.False);
        }
        [Test] public void SharedStagingDoesNotMutatePreviouslyPublishedMeshesOrWaterShapes()
        {
            var region=Region();view.Prepare(region,origin);view.Publish(true);Physics2D.SyncTransforms();var before=view.SurfaceMesh.vertices;
            otherRoot=new GameObject("Other geometry view");otherRoot.SetActive(false);var other=otherRoot.AddComponent<RegionGeometryBuilder>();other.Configure(style);
            other.Prepare(Region(71),origin+new Vector2(40,40));other.Publish(true);Physics2D.SyncTransforms();
            Assert.That(view.SurfaceMesh.vertices,Is.EqualTo(before));
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
                Assert.That(view.WaterCollider.OverlapPoint(origin+new Vector2(x+.5f,y+.5f)),Is.EqualTo(region.GetCell(x,y)==RegionCellKind.Water));
        }
        [Test] public void InvalidBudgetProfileIsRejectedBeforeReplacingPreparedGeometryOrConfiguration()
        {
            var old=Region();view.Prepare(old,origin);var vertices=view.SurfaceMesh.vertices;int paths=view.WaterShapeCount;
            copy=Object.Instantiate(style);var serialized=new SerializedObject(copy);serialized.FindProperty("maxVertices").intValue=4;serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.Throws<ArgumentException>(()=>view.Configure(copy));
            Assert.That(view.Region,Is.SameAs(old));Assert.That(view.SurfaceMesh.vertices,Is.EqualTo(vertices));Assert.That(view.WaterShapeCount,Is.EqualTo(paths));
        }
        [Test] public void DestroyedRockUpdatesBothMeshAndColliderWithoutChangingTheBaseRegion()
        {
            var g=new ProceduralRegionGenerator(42,1,32,32);var old=Region();int i=Enumerable.Range(0,1024).First(c=>old.GetCell(c%32,c/32)==RegionCellKind.Rock);
            var changed=g.Generate(new RegionKey(0,0),new[]{new SessionWorldDelta{DeltaId="destroyed",ContentId="rock",X=i%32+.5,Y=i/32+.5,Destroyed=true}});
            view.Prepare(old,origin);int count=view.RockPathCount;view.Prepare(changed,origin);view.Publish(true);Physics2D.SyncTransforms();
            Assert.That(view.RockPathCount,Is.EqualTo(count-1));Assert.That(view.RockCollider.OverlapPoint(origin+new Vector2(i%32+.5f,i/32+.5f)),Is.False);
            Assert.That(old.GetCell(i%32,i/32),Is.EqualTo(RegionCellKind.Rock));
        }
        [TestCase(0)] [TestCase(42)] [TestCase(-991)]
        public void DestroyingEveryRockPreservesAllWaterAndAdmitsTheVersionOneResourceBound(int seed)
        {
            var generator=new ProceduralRegionGenerator(seed,1,32,32);var original=generator.Generate(new RegionKey(0,0),Array.Empty<SessionWorldDelta>());
            var deltas=Enumerable.Range(0,1024).Where(i=>original.GetCell(i%32,i/32)==RegionCellKind.Rock)
                .Select(i=>new SessionWorldDelta{DeltaId="clear-"+i,ContentId="rock",X=i%32+.5,Y=i/32+.5,Destroyed=true}).ToArray();
            var region=generator.Generate(new RegionKey(0,0),deltas);view.Prepare(region,origin);view.Publish(true);Physics2D.SyncTransforms();
            Assert.That(view.RockPathCount,Is.Zero);Assert.That(view.RockCollider.enabled,Is.False);
            Assert.That(view.SurfaceMesh.vertexCount,Is.LessThanOrEqualTo(RegionGeometryDefinition.MinimumVersionOneVertices));
            Assert.That(view.WaterShapeCount,Is.LessThanOrEqualTo(RegionGeometryDefinition.MaximumVersionOneWaterRuns));
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
                Assert.That(view.WaterCollider.OverlapPoint(origin+new Vector2(x+.5f,y+.5f)),Is.EqualTo(original.GetCell(x,y)==RegionCellKind.Water));
        }
        [Test] public void NeighboringRegionsHaveNoSolidSeamAndQueriesDoNotClaimOutsideTerrain()
        {
            view.Prepare(Region(),origin);view.Publish(true);Physics2D.SyncTransforms();
            for(int i=0;i<32;i++)Assert.That(view.RockCollider.OverlapPoint(origin+new Vector2(31.99f,i+.5f)),Is.False);
            Assert.That(view.TryResolveTerrain(origin+new Vector2(32,.5f),out _),Is.False);
            view.Retire();Assert.Throws<ArgumentOutOfRangeException>(()=>view.Prepare(Region(),new Vector2(100000,0)));
            root.transform.localScale=new Vector3(2,1,1);Assert.Throws<InvalidOperationException>(()=>view.Prepare(Region(),origin));
        }
    }
}
#endif
