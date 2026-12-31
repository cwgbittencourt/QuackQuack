using System;
using System.Collections.Generic;
using System.Linq;
using QuackQuack.Content.Enemies;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Run;
using QuackQuack.Gameplay.Enemies;
using QuackQuack.Gameplay.Player;
using QuackQuack.Systems.Spawning;
using UnityEngine;

namespace QuackQuack.Systems.Save
{
    /// <summary>Contact/steering/area producer, not a world/timeline loader. Durable IDs are supplied
    /// by the composition for (instance, lease), including historical authors. Never resolve by instance alone.</summary>
    public sealed class EnemyEffectsSnapshotAdapter : ISessionSnapshotParticipant,IDisposable
    {
        public string ParticipantId=>"enemy-effects";
        public SessionRestoreStage RestoreStage=>SessionRestoreStage.EffectsAndRewards;
        private readonly Dictionary<string,EnemyDefinition> definitions;
        private readonly EnemyBehaviorSettings settings;
        private readonly Func<int,long,long> identity;
        private readonly Func<SessionRestoreContext,PlayerController> player;
        private readonly Func<SessionRestoreContext,PlayerController,SpawnDirector> createDirector;
        private readonly Action<EnemyReward> rewards;
        private readonly EnemyUpdateScheduler capture;
        private SessionRestoreContext owner;
        public GameObject RestoredRoot{get;private set;}
        public SpawnDirector RestoredDirector{get;private set;}
        public EnemyUpdateScheduler RestoredScheduler{get;private set;}
        public IReadOnlyDictionary<long,PooledEnemy> RestoredActors=>actors;
        private readonly Dictionary<long,PooledEnemy> actors=new Dictionary<long,PooledEnemy>();
        public EnemyEffectsSnapshotAdapter(IEnumerable<EnemyDefinition> definitions,EnemyBehaviorSettings settings,
            EnemyUpdateScheduler capture=null,Func<int,long,long> identity=null,
            Func<SessionRestoreContext,PlayerController> player=null,
            Func<SessionRestoreContext,PlayerController,SpawnDirector> createDirector=null,Action<EnemyReward> rewards=null)
        {
            if(definitions==null||settings==null||!settings.IsValid)throw new ArgumentException("Valid enemy content required.");
            this.definitions=definitions.ToDictionary(d=>d.Id,StringComparer.Ordinal);
            if(this.definitions.Count==0||this.definitions.Values.Any(d=>!d.IsValid(out _)))throw new ArgumentException("Invalid enemy catalog.");
            this.settings=settings;this.capture=capture;this.identity=identity;this.player=player;
            this.createDirector=createDirector;this.rewards=rewards;
        }
        public void Export(RunSessionSnapshot target)
        {
            if(target==null||capture==null||identity==null)throw new InvalidOperationException("Capture requires a producer and lease-aware durable IDs.");
            capture.ExportEffects(target,identity);
        }
        private static IEnumerable<SessionAttack> Fields(RunSessionSnapshot source)=>
            source.SpiderWebs.Cast<SessionAttack>().Concat(source.Areas).Where(a=>a.EnemyField!=null);
        private static void Require(bool value,string message)=>SnapshotValue.Require(value,message);
        private static void Nonnegative(double number)=>Require(SnapshotValue.Single(number)>=0,"Negative enemy time.");
        public void Validate(RunSessionSnapshot source)
        {
            Require(source?.EnemyScheduler!=null,"Missing enemy producer state.");var s=source.EnemyScheduler;
            Require(source.SpiderWebs.All(w=>w.EnemyField!=null)&&
                source.Areas.Where(a=>definitions.ContainsKey(a.ContentId)).All(a=>a.EnemyField!=null)&&
                source.Actors.Where(a=>definitions.ContainsKey(a.ContentId)).All(a=>a.EnemyRuntime!=null),"Missing concrete enemy payload.");
            Require(s.Capacity>0&&s.Capacity<=400&&s.Cursor>=0&&s.Cursor<s.Capacity&&s.Tick>=0&&s.Correlation>=0&&s.Slots!=null,"Invalid enemy scheduler.");
            Require(!double.IsNaN(s.Clock)&&!double.IsInfinity(s.Clock)&&s.Clock>=0,"Invalid scheduler clock.");
            var savedActors=source.Actors.Where(a=>a.EnemyRuntime!=null).ToDictionary(a=>a.EntityId);
            Require(savedActors.Count<=s.Capacity,"Too many active enemies.");var indices=new HashSet<int>();
            foreach(var actor in savedActors.Values)
            {
                Require(definitions.TryGetValue(actor.ContentId,out var definition),"Unknown enemy definition.");var r=actor.EnemyRuntime;
                Require(r.DirectorSlot>=0&&r.DirectorSlot<s.Capacity&&indices.Add(r.DirectorSlot),"Aliased enemy director slot.");
                Require(actor.TargetEntityId==source.Player.EntityId&&actor.Health>0&&actor.Health<=actor.MaxHealth,"Invalid live enemy target/health.");
                Require(r.Experience==definition.ExperienceReward&&r.Coins==definition.CoinReward,"Enemy rewards differ from content.");
                Require(r.DamageOrdinal>=0&&r.BodyType>=0&&r.BodyType<=2&&(r.Constraints&~7)==0&&r.Layer>=0&&r.Layer<=31,"Invalid enemy native state/ordinal.");
                Require(SnapshotValue.Single(r.DamageMultiplier)>0,"Invalid enemy damage scale.");Nonnegative(r.InterruptionRemaining);
                SnapshotValue.Single(r.StateX);SnapshotValue.Single(r.StateY);
                Require(r.EncounterScaled||actor.MaxHealth==definition.Health&&r.DamageMultiplier==1,"Inconsistent encounter scaling.");
                foreach(double value in new[]{actor.X,actor.Y,actor.Health,actor.MaxHealth,actor.VelocityX,actor.VelocityY,actor.AngularVelocity,
                    actor.Heading,actor.ScaleX,actor.ScaleY,actor.KnockbackX,actor.KnockbackY})SnapshotValue.Single(value);
            }
            foreach(var group in savedActors.Values.GroupBy(a=>a.ContentId))Require(group.Count()<=definitions[group.Key].PoolMaxSize,"Enemy actor pool exhausted by snapshot.");
            var fields=Fields(source).ToDictionary(f=>f.EntityId);indices.Clear();
            Require(fields.Count<=definitions.Values.Count(d=>d.HasTelegraphedAttack)*settings.EffectCapacityPerType,"Too many enemy fields.");
            foreach(var field in fields.Values)
            {
                Require(definitions.TryGetValue(field.ContentId,out var d)&&d.HasTelegraphedAttack,"Unknown enemy effect.");var f=field.EnemyField;
                Require((field is SessionWeb)==(d.Role==EnemyRole.WebCaster),"Wrong enemy field kind.");
                Require(f.Index>=0&&f.Index<definitions.Values.Count(v=>v.HasTelegraphedAttack)*settings.EffectCapacityPerType&&indices.Add(f.Index),"Aliased enemy effect slot.");
                Nonnegative(f.Age);Require(SnapshotValue.Single(f.Duration)>0&&f.Age<=f.Duration,"Invalid enemy field age.");
                Require(f.Warning||f.Age<f.Duration,"Expired active field.");
                Require(field.Radius==settings.FieldRadius&&f.Duration==(f.Warning?d.TelegraphSeconds:d.EffectDuration)&&
                    f.SlowMultiplier==(f.Warning?1:d.SlowMultiplier),"Incompatible enemy field policy.");
                Require(f.AudioSample>=0&&(!f.Warning?!f.AudioPlaying&&f.AudioSample==0:f.AudioSample<d.TelegraphAudio.samples),"Invalid field audio position.");
                SnapshotValue.Single(f.LaunchX);SnapshotValue.Single(f.LaunchY);SnapshotValue.Single(field.X);SnapshotValue.Single(field.Y);
                Require(source.Entities.Any(e=>e.EntityId==field.OwnerEntityId)&&source.Entities.Any(e=>e.EntityId==field.EntityId&&e.OwnerEntityId==field.OwnerEntityId),"Missing durable field author.");
                if(f.OwnerCurrent)Require(savedActors.TryGetValue(field.OwnerEntityId,out var a)&&a.ContentId==field.ContentId,"Current author is missing.");
                var phase=f.Warning?SessionActionPhase.Preparing:SessionActionPhase.Active;
                if(field is SessionWeb web)Require(web.Phase==phase&&web.ElapsedTime==f.Age&&web.RemainingTime==Math.Max(0,f.Duration-f.Age)&&web.OwnerDead==!f.OwnerCurrent,"Inconsistent web clock.");
                if(field is SessionArea area)Require(area.Phase==phase&&area.ElapsedTime==f.Age&&area.RemainingTime==Math.Max(0,f.Duration-f.Age),"Inconsistent area clock.");
            }
            foreach(var group in fields.Values.GroupBy(f=>f.ContentId))Require(group.Count()<=settings.EffectCapacityPerType,"Enemy field pool exhausted by snapshot.");
            indices.Clear();var actorIds=new HashSet<long>();var warnings=new HashSet<long>();
            foreach(var slot in s.Slots)
            {
                Require(slot!=null&&indices.Add(slot.Index)&&savedActors.TryGetValue(slot.EntityId,out var actor)&&
                    actor.EnemyRuntime.DirectorSlot==slot.Index&&actorIds.Add(slot.EntityId),"Invalid enemy scheduler slot.");
                foreach(double value in new[]{slot.HeadingX,slot.HeadingY,slot.LockedX,slot.LockedY})SnapshotValue.Single(value);
                foreach(double value in new[]{slot.NextAttack,slot.NextContact,slot.WarningUntil,slot.ChargeFrom,slot.ChargeUntil})
                    Require(!double.IsNaN(value)&&!double.IsInfinity(value)&&value>=0,"Invalid enemy deadline.");
                Require((slot.WarningEntityId>0)==(slot.WarningUntil>0),"Warning deadline/link mismatch.");
                if(slot.WarningEntityId>0)
                    Require(warnings.Add(slot.WarningEntityId)&&fields.TryGetValue(slot.WarningEntityId,out var field)&&field.EnemyField.Warning&&
                        field.EnemyField.OwnerCurrent&&field.OwnerEntityId==slot.EntityId&&field.X==slot.LockedX&&field.Y==slot.LockedY&&
                        Math.Abs(slot.WarningUntil-s.Clock-(field.EnemyField.Duration-field.EnemyField.Age))<.0001,"Invalid warning relationship.");
            }
            Require(fields.Values.Where(f=>f.EnemyField.Warning&&f.EnemyField.OwnerCurrent).All(f=>warnings.Contains(f.EntityId)),"Orphan live warning.");
        }
        public void Restore(SessionRestoreContext context)
        {
            if(owner!=null||player==null||createDirector==null||rewards==null)throw new InvalidOperationException("Restore requires private actor/director composition and a reward sink.");
            var duck=player(context);Require(duck!=null&&duck.State!=null&&!duck.gameObject.activeInHierarchy&&duck.UsesRun(context.Run)&&
                context.ResolveRuntimeEntity(context.Snapshot.Payload.Player.EntityId)==duck.GetInstanceID(),"Restore requires a private inactive player of this context.");
            owner=context;RestoredRoot=new GameObject("Restored enemy producer");RestoredRoot.SetActive(false);context.Own(this);
            foreach(var d in definitions.Values)PooledEnemy.RegisterPool(context.Pools,d,RestoredRoot.transform);
            var created=createDirector(context,duck);
            Require(created!=null&&created.Capacity==context.Snapshot.Payload.EnemyScheduler.Capacity&&
                created.IsRestoreComposition(context.Run,context.Pools,duck.transform),"Director must be fresh, private and correctly sized.");
            RestoredDirector=created; // Adopt only after verifying ownership; never Dispose a rejected foreign director.
            foreach(var data in context.Snapshot.Payload.Actors.Where(a=>a.EnemyRuntime!=null))
            {
                var d=definitions[data.ContentId];var actor=context.Pools.Acquire<PooledEnemy>(d.PoolKey);
                Require(actor!=null,"Enemy snapshot exceeds authored pool.");
                actor.RestoreActive(context.Pools,d,context.Run,context.Events,duck.transform,data,rewards);
                RestoredDirector.AttachRestored(data.EnemyRuntime.DirectorSlot,actor);actors.Add(data.EntityId,actor);
                // The canonical combat ID is QuackTarget's ID, also used by PrimaryBuild's saved hit ledger.
                var target=actor.GetComponent<QuackTarget>();context.BindRuntimeEntity(data.EntityId,target==null?actor.GetInstanceID():target.GetInstanceID());
            }
            RestoredScheduler=RestoredRoot.AddComponent<EnemyUpdateScheduler>();RestoredScheduler.AutomaticTick=false;
            RestoredScheduler.Initialize(context.Run,RestoredDirector,context.Pools,context.Events,duck,settings,definitions.Values,RestoredRoot.transform);
            RestoredScheduler.RestoreEffects(context.Snapshot.Payload,actors,definitions,(id,field)=>context.BindRuntimeEntity(id,field.GetInstanceID()));
            foreach(var actor in actors.Values){var binding=actor.GetComponent<CombatTargetBinding>();if(binding!=null)binding.Configure(RestoredScheduler,1,1);}
        }
        public void ValidateRestored(SessionRestoreContext context)
        {
            Require(owner==context&&RestoredRoot!=null&&!RestoredRoot.activeInHierarchy&&RestoredDirector.ActiveCount==actors.Count,"Missing private enemy graph.");
            Require(RestoredScheduler.ActiveEffectCount==Fields(context.Snapshot.Payload).Count(),"Incomplete restored enemy effects.");
        }
        public void Activate()
        {
            if(owner==null||!owner.IsReady||!owner.Run.IsSimulating)throw new InvalidOperationException("Activate the private graph only when the restored run resumes.");
            RestoredRoot.SetActive(true);
            foreach(var saved in owner.Snapshot.Payload.Actors.Where(a=>a.EnemyRuntime!=null))
                actors[saved.EntityId].CompleteRestoreMotion(saved);
            foreach(var field in RestoredRoot.GetComponentsInChildren<EnemyAreaEffect>(true))if(field.LeaseId>0)field.ActivatePresentation();
        }
        public void Rollback(SessionRestoreContext context){if(owner==context)Dispose();}
        public void Dispose()
        {
            if(RestoredRoot!=null)RestoredRoot.SetActive(false);
            RestoredDirector?.Dispose();RestoredDirector=null;RestoredScheduler=null;actors.Clear();owner=null;
            if(RestoredRoot!=null){UnityEngine.Object.Destroy(RestoredRoot);RestoredRoot=null;}
        }
    }
}
