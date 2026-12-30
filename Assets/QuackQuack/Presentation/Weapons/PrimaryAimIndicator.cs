using UnityEngine;

namespace QuackQuack.Presentation.Weapons
{
    // Collider-free view of the next accepted facing, never a second aiming state.
    public sealed class PrimaryAimIndicator : MonoBehaviour
    {
        private const float VisualScale = .75f;
        private readonly LineRenderer[] lines = new LineRenderer[3];
        private Mesh arrowMesh;
        private MeshRenderer arrow;
        private Material material;
        public float Radius { get; private set; }

        public void Initialize(float radius)
        {
            if (material != null) throw new System.InvalidOperationException("Aim indicator already initialized.");
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0)
                throw new System.ArgumentOutOfRangeException(nameof(radius));
            radius *= VisualScale;
            Radius = radius;
            material = new Material(Shader.Find("QuackQuack/FeedbackRing")) { name = "Primary aim (runtime)" };
            var ink = new Color(.14f,.075f,.025f,.9f);
            var cream = new Color(1,.94f,.71f,.95f);
            var points = new Vector3[33];
            WeaponVisuals.WriteFrontalArc(points,Vector2.zero,Vector2.right,radius,180);
            lines[0] = Line("Aim crescent outline",points,.09f*VisualScale,ink,11,false);
            lines[1] = Line("Aim crescent",points,.035f*VisualScale,cream,12,false);
            var triangle = new[] {new Vector3(radius-.025f*VisualScale,-.145f*VisualScale),new Vector3(radius+.29f*VisualScale,0),new Vector3(radius-.025f*VisualScale,.145f*VisualScale)};
            lines[2] = Line("Aim pointer outline",triangle,.055f*VisualScale,ink,14,true);
            arrow = new GameObject("Aim pointer").AddComponent<MeshRenderer>();
            arrow.transform.SetParent(transform,false);arrow.sharedMaterial=material;arrow.sortingOrder=13;
            arrowMesh=new Mesh {name="Primary aim triangle"};arrowMesh.vertices=triangle;arrowMesh.triangles=new[]{0,1,2};
            arrowMesh.colors=new[]{new Color(1,.77f,.2f),new Color(1,.98f,.8f),new Color(1,.77f,.2f)};
            arrowMesh.RecalculateBounds();arrow.gameObject.AddComponent<MeshFilter>().sharedMesh=arrowMesh;
            SetVisible(false);
        }
        private LineRenderer Line(string name,Vector3[] points,float width,Color color,int order,bool loop)
        {
            var line=new GameObject(name).AddComponent<LineRenderer>();line.transform.SetParent(transform,false);
            line.sharedMaterial=material;line.useWorldSpace=false;line.loop=loop;line.sortingOrder=order;
            line.numCapVertices=5;line.numCornerVertices=5;line.startWidth=line.endWidth=width;
            line.startColor=line.endColor=color;line.positionCount=points.Length;line.SetPositions(points);return line;
        }
        public void Render(Vector2 origin,Vector2 facing,bool visible)
        {
            transform.position=origin;
            transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(facing.y,facing.x)*Mathf.Rad2Deg);
            SetVisible(visible);
        }
        public void SetVisible(bool visible)
        {
            foreach(var line in lines)if(line!=null)line.enabled=visible;
            if(arrow!=null)arrow.enabled=visible;
        }
        private void OnDisable()=>SetVisible(false);
        private void OnDestroy()
        {
            if(arrowMesh!=null)Destroy(arrowMesh);
            if(material!=null)Destroy(material);
        }
    }
}
