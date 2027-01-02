using UnityEngine;

namespace QuackQuack.Content.World
{
    [CreateAssetMenu(menuName="QuackQuack/Region geometry definition")]
    public sealed class RegionGeometryDefinition : ScriptableObject
    {
        // V1 horizontal runs <=246 and quads <=1103, including all destroyed-rock deltas.
        public const int MinimumVersionOneVertices=4412,MinimumVersionOneIndices=6618,MaximumVersionOneWaterRuns=246;
        [SerializeField] private Material material;
        [SerializeField] private Color land=new Color(.59f,.69f,.29f),water=new Color(.15f,.53f,.56f),sand=new Color(.96f,.78f,.43f);
        [SerializeField] private Color stone=new Color(.43f,.45f,.38f),outline=new Color(.18f,.20f,.15f),highlight=new Color(.65f,.67f,.56f);
        [SerializeField] private float bankWidth=.08f,stoneInset=.045f,maxRenderCoordinate=4096;
        [SerializeField] private int maxVertices=4608,maxIndices=6912,maxWaterShapes=256,maxRockPaths=64,sortingOrder=-6;
        public Material Material=>material;
        public Color32 Land=>land;
        public Color32 Water=>water;
        public Color32 Sand=>sand;
        public Color32 Stone=>stone;
        public Color32 Outline=>outline;
        public Color32 Highlight=>highlight;
        public float BankWidth=>bankWidth;
        public float StoneInset=>stoneInset;
        public float MaxRenderCoordinate=>maxRenderCoordinate;
        public int MaxVertices=>maxVertices;
        public int MaxIndices=>maxIndices;
        public int MaxWaterShapes=>maxWaterShapes;
        public int MaxRockPaths=>maxRockPaths;
        public int SortingOrder=>sortingOrder;
        public bool IsValid(out string reason)
        {
            reason=null;
            if(material==null||material.shader==null||material.shader.name!="QuackQuack/RewardBatch")reason="Region geometry requires the shared vertex-color material.";
            else if(!Opaque(land)||!Opaque(water)||!Opaque(sand)||!Opaque(stone)||!Opaque(outline)||!Opaque(highlight))reason="Terrain and solid footprints must be finite and opaque.";
            else if(!Positive(bankWidth)||bankWidth>.2f||!Positive(stoneInset)||stoneInset>.1f||!Positive(maxRenderCoordinate)||maxRenderCoordinate>4096)reason="Invalid footprint/render precision parameters.";
            else if(maxVertices<MinimumVersionOneVertices||maxVertices>4608||maxIndices<MinimumVersionOneIndices||maxIndices>6912||maxWaterShapes<MaximumVersionOneWaterRuns||maxWaterShapes>256||maxRockPaths!=64||sortingOrder< -32768||sortingOrder>=2)reason="Geometry limits must admit the complete version-one footprint bound and valid sorting.";
            return reason==null;
        }
        private static bool Positive(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value)&&value>0;
        private static bool Opaque(Color c)=>Channel(c.r)&&Channel(c.g)&&Channel(c.b)&&c.a==1;
        private static bool Channel(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v)&&v>=0&&v<=1;
    }
}
