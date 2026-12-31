#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QuackQuack.Content.Enemies;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Gameplay.Enemies;
using QuackQuack.Gameplay.Player;
using QuackQuack.Platform.Input;
using QuackQuack.Systems.Combat;
using QuackQuack.Systems.Save;
using QuackQuack.Systems.Spawning;
using UnityEngine;
using Object=UnityEngine.Object;

namespace QuackQuack.Tests.PlayMode
{
    // Shared by the original T024/T025 fixtures: real producer, concrete leases, no replacement resolver.
    internal sealed class EnemySnapshotRoundTrip : IDisposable
    {
        private readonly PlayerLink link;
        private readonly EnemyDefinition[] definitions;
        private readonly EnemyBehaviorSettings settings;
        public readonly EnemyEffectsSnapshotAdapter Adapter;
        public readonly SessionRestoreContext Context;
        public readonly SaveEnvelope Envelope;
        public PlayerController Player=>link.Player;
        public int Publications,Rewards;
        public EnemySnapshotRoundTrip(PlayerController source,RunState run,SpawnDirector director,EnemyUpdateScheduler scheduler,
            EnemyDefinition[] definitions,EnemyBehaviorSettings settings,Action<SaveEnvelope> alter=null,bool failAfterRestore=false,SaveEnvelope captured=null,bool foreignDirector=false)
        {
            this.definitions=definitions;this.settings=settings;
            Envelope=captured??Capture(source,run,director,scheduler,definitions,settings);alter?.Invoke(Envelope);
            link=new PlayerLink(source);
            Adapter=new EnemyEffectsSnapshotAdapter(definitions,settings,player:_=>link.Player,
                createDirector:(c,p)=>foreignDirector?director:new SpawnDirector(c.Run,c.Pools,c.Events,p.transform,definitions,
                    Envelope.Payload.EnemyScheduler.Capacity,1,1,1,0,c.RandomStreams.Spawn,_=>Rewards++),rewards:_=>Rewards++);
            var events=new GameplayEventBus();events.Combat+=_=>Publications++;events.Presentation+=_=>Publications++;
            var registry=new SessionSnapshotRegistry(events);registry.Register(link);registry.Register(Adapter);
            if(failAfterRestore){registry.Register(new Failure());registry.Seal(link.ParticipantId,Adapter.ParticipantId,"zz-failure");}
            else registry.Seal(link.ParticipantId,Adapter.ParticipantId);
            try {Context=registry.Restore(Envelope,"T012-fixture",1,1024,16);}
            catch {Adapter.Dispose();link.Dispose();throw;}
        }
        internal static SaveEnvelope Capture(PlayerController player,RunState run,SpawnDirector director,EnemyUpdateScheduler scheduler,
            EnemyDefinition[] definitions,EnemyBehaviorSettings settings)
        {
            var envelope=SessionSnapshotRegistryTests.Envelope();var s=envelope.Payload;
            var ids=new Dictionary<(int,long),long>();var descriptors=new List<SessionIdentityRecord>{new SessionIdentityRecord{EntityId=1}};
            long next=2;
            long Add(int instance,long lease,long owner=0)
            {
                if(ids.TryGetValue((instance,lease),out long id))return id;
                id=next++;ids.Add((instance,lease),id);descriptors.Add(new SessionIdentityRecord{EntityId=id,OwnerEntityId=owner});return id;
            }
            for(int i=0;i<director.Capacity;i++)if(director.TryGetActive(i,out var actor,out long lease))
            {long id=Add(actor.GetInstanceID(),lease);var target=actor.GetComponent<QuackTarget>();if(target!=null)ids.Add((target.GetInstanceID(),lease),id);descriptors.Single(d=>d.EntityId==id).TargetEntityId=1;}
            foreach(var effect in Object.FindObjectsByType<EnemyAreaEffect>(FindObjectsSortMode.None).Where(e=>e.LeaseId>0))
            {long author=Add(effect.Owner.GetInstanceID(),effect.OwnerLease);Add(effect.GetInstanceID(),effect.LeaseId,author);}
            s.Player=player.ExportPrimarySnapshot(id=>id==player.GetInstanceID()?1:ids.First(pair=>pair.Key.Item1==id).Value);
            s.ElapsedSeconds=run.ElapsedSeconds;s.SourcePhase=run.Phase;s.ResumePhase=run.ResumePhase;
            s.Entities=descriptors.ToArray();s.NextEntityId=next;s.NextAttackOrdinal=1000000;s.NextEventOrdinal=1000000;
            using(var adapter=new EnemyEffectsSnapshotAdapter(definitions,settings,scheduler,(id,lease)=>ids[(id,lease)]))adapter.Export(s);
            s.ProducerClocks=new[]{player.ExportSimulationClock()};
            RunSessionSchema.ValidateDomain(envelope,"T012-fixture",1);return envelope;
        }
        public RunSessionSnapshot ExportRestored()
        {
            var s=new RunSessionSnapshot{Player=Envelope.Payload.Player};var ids=new Dictionary<(int,long),long>();
            foreach(var pair in Adapter.RestoredActors)ids.Add((pair.Value.GetInstanceID(),pair.Value.LeaseId),pair.Key);
            foreach(var id in Envelope.Payload.SpiderWebs.Cast<SessionAttack>().Concat(Envelope.Payload.Areas).Where(a=>a.EnemyField!=null))
            {
                int runtime=Context.ResolveRuntimeEntity(id.EntityId);
                var effect=Object.FindObjectsByType<EnemyAreaEffect>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(e=>e.GetInstanceID()==runtime);
                ids.Add((runtime,effect.LeaseId),id.EntityId);
            }
            using(var adapter=new EnemyEffectsSnapshotAdapter(definitions,settings,Adapter.RestoredScheduler,(id,lease)=>ids[(id,lease)]))adapter.Export(s);
            return s;
        }
        public void EqualToCaptured()
        {
            var actual=ExportRestored();var expected=Envelope.Payload;
            Assert.That(JsonUtility.ToJson(actual.EnemyScheduler),Is.EqualTo(JsonUtility.ToJson(expected.EnemyScheduler)));
            Assert.That(actual.Actors.Select(JsonUtility.ToJson),Is.EqualTo(expected.Actors.Select(JsonUtility.ToJson)));
            Assert.That(actual.SpiderWebs.Select(JsonUtility.ToJson),Is.EqualTo(expected.SpiderWebs.Select(JsonUtility.ToJson)));
            Assert.That(actual.Areas.Select(JsonUtility.ToJson),Is.EqualTo(expected.Areas.Select(JsonUtility.ToJson)));
        }
        public void Resume(){Assert.That(Context.Run.TryResume(),Is.True);link.Root.SetActive(true);Adapter.Activate();}
        public void Tick(float seconds){Context.Run.Advance(seconds);Adapter.RestoredScheduler.Advance(seconds);Physics2D.SyncTransforms();}
        public void Dispose(){var root=Adapter.RestoredRoot;var duck=link.Root;Context?.Dispose();Adapter.Dispose();link.Dispose();if(root!=null)Object.DestroyImmediate(root);if(duck!=null)Object.DestroyImmediate(duck);}
        private sealed class PlayerLink : ISessionSnapshotParticipant,IDisposable
        {
            private readonly PlayerController source;
            public GameObject Root;public PlayerController Player;
            public string ParticipantId=>"player-link";public SessionRestoreStage RestoreStage=>SessionRestoreStage.Actors;
            public PlayerLink(PlayerController source){this.source=source;}
            public void Export(RunSessionSnapshot target){}public void Validate(RunSessionSnapshot source){}
            public void Restore(SessionRestoreContext context)
            {
                Root=new GameObject("T030 private player");Root.SetActive(false);context.Own(this);Player=Root.AddComponent<PlayerController>();
                Root.layer=source.gameObject.layer;
                var s=context.Snapshot.Payload;
                Player.RestorePrimarySnapshot(source.Definition,s.Player,s.ProducerClocks.Single(c=>c.ProducerId=="player-fixed"),
                    context.Run,context.Events,new NoInput(),null,null);
                var shape=source.GetComponent<CircleCollider2D>();var restored=Player.GetComponent<CircleCollider2D>();restored.radius=shape.radius;restored.offset=shape.offset;
                Player.GetComponent<Rigidbody2D>().bodyType=RigidbodyType2D.Kinematic;
                context.BindRuntimeEntity(s.Player.EntityId,Player.GetInstanceID());
                context.DeferRelationships(()=>Player.RestorePrimaryHitBindings(s.Player.PrimaryAttack,context.ResolveRuntimeEntity));
            }
            public void ValidateRestored(SessionRestoreContext context){}public void Rollback(SessionRestoreContext context)=>Dispose();
            public void Dispose(){if(Root!=null){Object.Destroy(Root);Root=null;Player=null;}}
        }
        private sealed class NoInput:IPlayerInput{public PlayerCommand Read()=>default;}
        private sealed class Failure:ISessionSnapshotParticipant
        {
            public string ParticipantId=>"zz-failure";public SessionRestoreStage RestoreStage=>SessionRestoreStage.TimelineAndUI;
            public void Export(RunSessionSnapshot t){}public void Validate(RunSessionSnapshot s){}
            public void Restore(SessionRestoreContext c)=>throw new InvalidOperationException("T030 injected failure");
            public void ValidateRestored(SessionRestoreContext c){}public void Rollback(SessionRestoreContext c){}
        }
    }
}
#endif
