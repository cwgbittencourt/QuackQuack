using System.Threading;
using QuackQuack.Content.Enemies;
using QuackQuack.Core.Run;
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
        private bool audioPaused,audioBeforePause,restoredAudioPending,restoredAudioPlaying;
        private int restoredAudioSample;
        internal bool AudioPlaying=>restoredAudioPending?restoredAudioPlaying:audioPaused?audioBeforePause:audioSource.isPlaying;
        internal int AudioSample=>restoredAudioPending?restoredAudioSample:audioSource.clip==null?0:audioSource.timeSamples;
        internal EnemyDefinition SourceDefinition {get;private set;}
        internal long RestoredAuthorId {get;private set;}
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
            SourceDefinition=owner.Definition;RestoredAuthorId=0;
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
        internal void RestoreField(EnemyDefinition definition,PooledEnemy owner,SessionAttack saved,Color color)
        {
            CacheRenderers();var field=saved.EnemyField;
            SourceDefinition=definition;RestoredAuthorId=saved.OwnerEntityId;
            Owner=owner;OwnerLease=field.OwnerCurrent&&owner!=null?owner.LeaseId:0;
            Warning=field.Warning;Radius=SnapshotValue.Single(saved.Radius);Duration=SnapshotValue.Single(field.Duration);
            Age=SnapshotValue.Single(field.Age);SlowMultiplier=SnapshotValue.Single(field.SlowMultiplier);
            LaunchPosition=new Vector2(SnapshotValue.Single(field.LaunchX),SnapshotValue.Single(field.LaunchY));
            transform.position=new Vector2(SnapshotValue.Single(saved.X),SnapshotValue.Single(saved.Y));
            spiderWeb=definition.Role==EnemyRole.WebCaster;webVisual=spiderWeb?definition.SpiderWebVisual:null;
            line.enabled=webMesh==null||webVisual==null;line.useWorldSpace=false;line.loop=true;line.positionCount=32;
            line.startWidth=line.endWidth=.06f;line.startColor=line.endColor=color;line.sortingOrder=15;
            for(int i=0;i<32;i++){float angle=i*Mathf.PI*2/32;line.SetPosition(i,new Vector3(Mathf.Cos(angle)*Radius,Mathf.Sin(angle)*Radius));}
            if(webMesh!=null)webMesh.enabled=webVisual!=null;
            // Reconstruct the pose without replaying the launch sound or any domain event.
            RefreshVisual();
            audioSource.clip=Warning?definition.TelegraphAudio:null;
            restoredAudioPending=true;restoredAudioPlaying=field.AudioPlaying;restoredAudioSample=field.AudioSample;
        }
        internal void ActivatePresentation()
        {
            if(!restoredAudioPending)return;restoredAudioPending=false;
            if(restoredAudioPlaying&&audioSource.clip!=null){audioSource.Play();audioSource.timeSamples=restoredAudioSample;}
        }
        internal void Pause(bool paused)
        {
            if(paused){if(!audioPaused)audioBeforePause=audioSource.isPlaying;audioPaused=true;audioSource.Pause();}
            else{audioPaused=false;if(!restoredAudioPending)audioSource.UnPause();}
        }
        public void OnAcquire(){LeaseId=Interlocked.Increment(ref nextLease);}
        public void OnRelease(){if(audioSource!=null)audioSource.Stop();}
        public void ResetState()
        {
            CacheRenderers();
            audioSource.Stop();audioSource.clip=null;line.positionCount=0;line.enabled=false;
            Owner=null;OwnerLease=LeaseId=0;Age=Duration=Radius=0;SlowMultiplier=1;Warning=false;spiderWeb=false;
            webVisual=null;LaunchPosition=Vector2.zero;
            SourceDefinition=null;RestoredAuthorId=0;
            audioPaused=audioBeforePause=restoredAudioPending=restoredAudioPlaying=false;restoredAudioSample=0;
            if(webMesh!=null){webMesh.enabled=false;webMesh.transform.localPosition=Vector3.zero;webMesh.transform.localScale=Vector3.one;}
        }
    }
}
