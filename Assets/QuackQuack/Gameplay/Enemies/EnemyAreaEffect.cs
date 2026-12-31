using System.Threading;
using QuackQuack.Content.Enemies;
using QuackQuack.Systems.Pooling;
using UnityEngine;
namespace QuackQuack.Gameplay.Enemies
{
    [RequireComponent(typeof(LineRenderer),typeof(AudioSource))]
    public sealed class EnemyAreaEffect : MonoBehaviour,IPoolLifecycle
    {
        private static long nextLease;
        private LineRenderer line;
        private AudioSource audioSource;
        private bool spiderWeb;
        private MeshRenderer webMesh;
        private SpiderWebVisualDefinition webVisual;
        private bool renderersCached;
        public long LeaseId{get;private set;}
        public bool Warning{get;private set;}
        public float Age{get;internal set;}
        public float Duration{get;private set;}
        public float Radius{get;private set;}
        public float SlowMultiplier{get;private set;}
        public PooledEnemy Owner{get;private set;}
        public long OwnerLease{get;private set;}
        public Vector2 LaunchPosition{get;private set;}
        public float ActiveRadius => !Warning && webVisual!=null ? webVisual.RadiusAt(Age,Radius) : Radius;
        public SpiderWebState WebState => spiderWeb && LeaseId > 0
            ? new SpiderWebState(LeaseId,Owner,OwnerLease,transform.position,ActiveRadius,Age,Duration,Warning)
            : default;
        private void CacheRenderers()
        {
            if(renderersCached)return;
            line=GetComponent<LineRenderer>();audioSource=GetComponent<AudioSource>();
            var child=transform.Find("Spider web");if(child!=null)webMesh=child.GetComponent<MeshRenderer>();
            renderersCached=true;
        }
        private void Awake(){CacheRenderers();audioSource.playOnAwake=false;audioSource.spatialBlend=0;}
        internal void Configure(PooledEnemy owner,bool warning,Vector2 position,float radius,float duration,float slow,AudioClip clip,Color color)
        {
            CacheRenderers();
            Owner=owner;OwnerLease=owner.LeaseId;Warning=warning;Radius=radius;Duration=duration;SlowMultiplier=slow;Age=0;
            spiderWeb=owner.Definition.Role==EnemyRole.WebCaster;
            webVisual=spiderWeb?owner.Definition.SpiderWebVisual:null;LaunchPosition=owner.Body.position;
            transform.position=position;line.enabled=true;line.useWorldSpace=false;line.loop=true;line.positionCount=32;
            line.startWidth=line.endWidth=0.06f;line.startColor=line.endColor=color;line.sortingOrder=15;
            for(int i=0;i<32;i++){float angle=i*Mathf.PI*2/32;line.SetPosition(i,new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius));}
            if(webMesh!=null)
            {
                webMesh.enabled=webVisual!=null;
                if(webVisual!=null){line.enabled=false;RefreshVisual();}
            }
            audioSource.clip=clip;if(clip!=null) audioSource.Play();
        }
        internal void RefreshVisual()
        {
            if(webMesh==null||webVisual==null)return;
            Vector2 destination=transform.position;
            webMesh.transform.position=Warning?Vector2.Lerp(LaunchPosition,destination,Mathf.Clamp01(Age/Duration)):destination;
            webMesh.transform.localScale=Vector3.one*(Warning?Mathf.Min(webVisual.LaunchRadius,Radius):ActiveRadius);
        }
        internal void Pause(bool paused){if(paused)audioSource.Pause();else audioSource.UnPause();}
        public void OnAcquire(){LeaseId=Interlocked.Increment(ref nextLease);}
        public void OnRelease(){if(audioSource!=null)audioSource.Stop();}
        public void ResetState()
        {
            CacheRenderers();
            audioSource.Stop();audioSource.clip=null;line.positionCount=0;line.enabled=false;
            Owner=null;OwnerLease=LeaseId=0;Age=Duration=Radius=0;SlowMultiplier=1;Warning=false;spiderWeb=false;
            webVisual=null;LaunchPosition=Vector2.zero;
            if(webMesh!=null){webMesh.enabled=false;webMesh.transform.localPosition=Vector3.zero;webMesh.transform.localScale=Vector3.one;}
        }
    }
}
