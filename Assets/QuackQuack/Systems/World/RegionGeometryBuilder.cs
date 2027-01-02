using System;
using System.Collections.Generic;
using QuackQuack.Content.World;
using QuackQuack.Core.Run;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuackQuack.Systems.World
{
    // One reusable presentation/physics resource. Does not own world history or implement streaming.
    public sealed class RegionGeometryBuilder : MonoBehaviour
    {
        [SerializeField] private RegionGeometryDefinition definition;
        private Mesh mesh;
        private MeshFilter filter;
        private MeshRenderer surface;
        private Rigidbody2D regionBody;
        private PolygonCollider2D rocks;
        private CustomCollider2D water;
        // T032 admits one main-thread construction at a time; scratch is shared, never world state.
        private static readonly PhysicsShapeGroup2D waterShapes=new PhysicsShapeGroup2D();
        private static bool preparing;
        private int committedWaterShapes;
        private static readonly List<Vector3> vertices=new List<Vector3>(256);
        private static readonly List<Color32> colors=new List<Color32>(256);
        private static readonly List<int> indices=new List<int>(384);
        private static readonly List<Rect> waterRects=new List<Rect>(32),rockRects=new List<Rect>(16);
        private static readonly Vector2[] path=new Vector2[4];
        public ProceduralRegion Region { get; private set; }
        public bool Prepared=>Region!=null;
        public Mesh SurfaceMesh=>mesh;
        public PolygonCollider2D RockCollider=>rocks;
        public CustomCollider2D WaterCollider=>water;
        public int WaterShapeCount=>committedWaterShapes;
        public int RockPathCount=>rocks==null?0:rocks.pathCount;
        public void Configure(RegionGeometryDefinition value)
        {
            RequireInactive();if(value==null)throw new ArgumentNullException(nameof(value));
            if(!value.IsValid(out var reason))throw new ArgumentException(reason,nameof(value));
            definition=value;EnsureResources();
        }
        public void Prepare(ProceduralRegion region,Vector2 renderOrigin)
        {
            if(preparing)throw new InvalidOperationException("Only one main-thread geometry preparation may use the staging workspace.");
            preparing=true;
            try{PrepareCore(region,renderOrigin);}finally{preparing=false;}
        }
        private void PrepareCore(ProceduralRegion region,Vector2 renderOrigin)
        {
            RequireInactive();if(region==null)throw new ArgumentNullException(nameof(region));
            if(definition==null||!definition.IsValid(out var reason))throw new InvalidOperationException("A valid geometry definition is required.");
            float extent=(float)(region.Width*region.CellSize);
            if(region.GeneratorVersion!=1||region.Width!=32||region.Height!=32||region.CellSize!=1)throw new ArgumentException("Unsupported geometry layout/version.",nameof(region));
            if(!Finite(renderOrigin.x)||!Finite(renderOrigin.y)||Mathf.Abs(renderOrigin.x)+extent>definition.MaxRenderCoordinate||
                Mathf.Abs(renderOrigin.y)+extent>definition.MaxRenderCoordinate)throw new ArgumentOutOfRangeException(nameof(renderOrigin),"Rebase coordinates before preparing geometry.");
            if(transform.lossyScale!=Vector3.one||Quaternion.Angle(transform.rotation,Quaternion.identity)>.001f)throw new InvalidOperationException("Region roots require unit world scale and rotation.");
            EnsureResources();vertices.Clear();colors.Clear();indices.Clear();waterRects.Clear();rockRects.Clear();
            // Build and validate all staging data before changing the retained mesh/colliders/model.
            Quad(new Rect(0,0,extent,extent),definition.Land);
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {
                if(region.GetCell(x,y)==RegionCellKind.Rock)rockRects.Add(new Rect(x,y,1,1));
                if(region.GetCell(x,y)!=RegionCellKind.Water)continue;
                int w=1;while(x+w<32&&region.GetCell(x+w,y)==RegionCellKind.Water)w++;
                // Horizontal runs have a finite v1 bound; vertical greedy extension can fragment later rows.
                var rect=new Rect(x,y,w,1);waterRects.Add(rect);Quad(rect,definition.Water);x+=w-1;
            }
            if(waterRects.Count>definition.MaxWaterShapes||rockRects.Count>definition.MaxRockPaths)throw new InvalidOperationException("Region collider-path budget exceeded; no geometry was published.");
            float bank=definition.BankWidth;
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {
                if(region.GetCell(x,y)!=RegionCellKind.Land)continue;
                if(x>0&&region.GetCell(x-1,y)==RegionCellKind.Water)Quad(new Rect(x,y,bank,1),definition.Sand);
                if(x<31&&region.GetCell(x+1,y)==RegionCellKind.Water)Quad(new Rect(x+1-bank,y,bank,1),definition.Sand);
                if(y>0&&region.GetCell(x,y-1)==RegionCellKind.Water)Quad(new Rect(x,y,1,bank),definition.Sand);
                if(y<31&&region.GetCell(x,y+1)==RegionCellKind.Water)Quad(new Rect(x,y+1-bank,1,bank),definition.Sand);
            }
            foreach(var rect in rockRects)
            {
                // The visible opaque base is exactly the same square as the logical/physical footprint.
                Quad(rect,definition.Outline);float inset=definition.StoneInset;
                Quad(new Rect(rect.x+inset,rect.y+inset,1-2*inset,1-2*inset),definition.Stone);
                colors[colors.Count-2]=definition.Highlight;colors[colors.Count-1]=definition.Highlight;
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(indices,0,true);mesh.RecalculateBounds();
            transform.position=new Vector3(renderOrigin.x,renderOrigin.y,0);regionBody.position=renderOrigin;
            waterShapes.Clear();foreach(var rect in waterRects)waterShapes.AddBox(rect.center,rect.size);
            water.SetCustomShapes(waterShapes);committedWaterShapes=waterShapes.shapeCount;SetPaths(rocks,rockRects);
            transform.position=new Vector3(renderOrigin.x,renderOrigin.y,0);surface.sharedMaterial=definition.Material;surface.sortingOrder=definition.SortingOrder;
            rocks.enabled=water.enabled=false;Region=region;
        }
        public void Publish(bool enablePhysics)
        {
            if(!Prepared)throw new InvalidOperationException("Geometry is not prepared.");
            rocks.enabled=enablePhysics&&rocks.pathCount>0;water.enabled=enablePhysics&&committedWaterShapes>0;gameObject.SetActive(true);
        }
        public void Retire()
        {if(rocks!=null)rocks.enabled=false;if(water!=null)water.enabled=false;gameObject.SetActive(false);}
        public bool TryResolveTerrain(Vector2 worldPosition,out TerrainType terrain)
        {
            terrain=TerrainType.Land;if(!Prepared||!Finite(worldPosition.x)||!Finite(worldPosition.y))return false;
            Vector3 local=transform.InverseTransformPoint(worldPosition);
            if(local.x<0||local.y<0||local.x>=32||local.y>=32)return false;
            terrain=Region.GetCell((int)Math.Floor(local.x),(int)Math.Floor(local.y))==RegionCellKind.Water?TerrainType.Water:TerrainType.Land;return true;
        }
        private void EnsureResources()
        {
            if(mesh!=null)return;
            regionBody=GetComponent<Rigidbody2D>();if(regionBody==null)regionBody=gameObject.AddComponent<Rigidbody2D>();regionBody.bodyType=RigidbodyType2D.Static;
            var visual=Child("Surface");filter=visual.GetComponent<MeshFilter>();if(filter==null)filter=visual.gameObject.AddComponent<MeshFilter>();
            surface=visual.GetComponent<MeshRenderer>();if(surface==null)surface=visual.gameObject.AddComponent<MeshRenderer>();
            mesh=new Mesh{name="Reusable region geometry",indexFormat=IndexFormat.UInt16};mesh.MarkDynamic();filter.sharedMesh=mesh;
            var rockNode=Child("Rocks");rockNode.gameObject.layer=8;
            rocks=rockNode.GetComponent<PolygonCollider2D>();if(rocks==null)rocks=rockNode.gameObject.AddComponent<PolygonCollider2D>();rocks.isTrigger=false;
            var waterNode=Child("Water");waterNode.gameObject.layer=0;
            water=waterNode.GetComponent<CustomCollider2D>();if(water==null)water=waterNode.gameObject.AddComponent<CustomCollider2D>();water.isTrigger=true;
            rocks.enabled=water.enabled=false;
        }
        private Transform Child(string name)
        {var child=transform.Find(name);if(child!=null)return child;var go=new GameObject(name);go.transform.SetParent(transform,false);return go.transform;}
        private void SetPaths(PolygonCollider2D collider,List<Rect> rects)
        {
            collider.pathCount=rects.Count;
            for(int i=0;i<rects.Count;i++)
            {var r=rects[i];path[0]=new Vector2(r.xMin,r.yMin);path[1]=new Vector2(r.xMax,r.yMin);path[2]=new Vector2(r.xMax,r.yMax);path[3]=new Vector2(r.xMin,r.yMax);collider.SetPath(i,path);}
        }
        private void Quad(Rect r,Color32 color)
        {
            if(vertices.Count+4>definition.MaxVertices||indices.Count+6>definition.MaxIndices)throw new InvalidOperationException("Region mesh budget exceeded; no geometry was published.");
            int start=vertices.Count;vertices.Add(new Vector3(r.xMin,r.yMin));vertices.Add(new Vector3(r.xMax,r.yMin));
            vertices.Add(new Vector3(r.xMax,r.yMax));vertices.Add(new Vector3(r.xMin,r.yMax));
            for(int i=0;i<4;i++)colors.Add(color);
            indices.Add(start);indices.Add(start+1);indices.Add(start+2);indices.Add(start);indices.Add(start+2);indices.Add(start+3);
        }
        private void RequireInactive(){if(gameObject.activeInHierarchy)throw new InvalidOperationException("Prepare/configure a retired or staging region, never a live collider.");}
        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        private void OnDestroy()
        {if(mesh==null)return;if(Application.isPlaying)Destroy(mesh);else DestroyImmediate(mesh);mesh=null;}
    }
}
