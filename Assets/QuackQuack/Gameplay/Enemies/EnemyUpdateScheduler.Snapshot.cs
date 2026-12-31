using System;
using System.Collections.Generic;
using System.Linq;
using QuackQuack.Content.Enemies;
using QuackQuack.Core.Run;
using UnityEngine;

namespace QuackQuack.Gameplay.Enemies
{
    public sealed partial class EnemyUpdateScheduler
    {
        private static float CanonicalHeading(float rotation)
        {rotation%=360;if(rotation>=180)rotation-=360;if(rotation< -180)rotation+=360;return rotation;}
        internal void ExportEffects(RunSessionSnapshot target,Func<int,long,long> identity)
        {
            if(!ready||advancing||pools.IsDisposed)throw new InvalidOperationException("Capture needs a stable live enemy scheduler.");
            if(player.CaptureCoordinator!=null&&!player.CaptureCoordinator.IsFrozen)
                throw new InvalidOperationException("Capture through the simulation boundary.");
            var actors=new List<SessionActor>();var savedSlots=new List<SessionEnemySlot>();
            for(int i=0;i<director.Capacity;i++)if(director.TryGetActive(i,out var enemy,out long lease))
            {
                var state=enemy.State;var body=enemy.Body;var position=enemy.SnapshotPosition;var velocity=enemy.SnapshotVelocity;
                long id=identity(enemy.GetInstanceID(),lease);
                actors.Add(new SessionActor{EntityId=id,ContentId=enemy.Definition.Id,TargetEntityId=target.Player.EntityId,
                    X=position.x,Y=position.y,Heading=CanonicalHeading(enemy.SnapshotHeading),VelocityX=velocity.x,VelocityY=velocity.y,
                    AngularVelocity=enemy.SnapshotAngular,ScaleX=enemy.transform.localScale.x,ScaleY=enemy.transform.localScale.y,
                    Health=state.Health,MaxHealth=state.MaxHealth,KnockbackX=state.Knockback.x,KnockbackY=state.Knockback.y,
                    EnemyRuntime=new SessionEnemyRuntime{DirectorSlot=i,Experience=state.ExperienceReward,Coins=state.CoinReward,
                        StateX=state.Position.x,StateY=state.Position.y,
                        DamageOrdinal=enemy.DamageOrdinal,BodyType=(int)body.bodyType,Constraints=(int)body.constraints,Layer=enemy.gameObject.layer,
                        Simulated=player.CaptureCoordinator?.ExportBodySimulated(body)??body.simulated,
                        Awake=player.CaptureCoordinator?.ExportBodyAwake(body)??enemy.SnapshotAwake,
                        EncounterScaled=state.EncounterScaled,DamageMultiplier=enemy.DamageMultiplier,ContactsSuppressed=enemy.ContactsSuppressed,
                        Enabled=enemy.enabled,InterruptionRemaining=state.InterruptionRemaining}});
                var slot=slots[i];
                // An actor may have spawned after the last scheduler tick; preserve an uninitialized slot.
                if(slot.Enemy!=enemy||slot.Lease!=lease)continue;
                savedSlots.Add(new SessionEnemySlot{Index=i,EntityId=id,HeadingX=slot.Heading.x,HeadingY=slot.Heading.y,
                    LockedX=slot.LockedPoint.x,LockedY=slot.LockedPoint.y,NextAttack=slot.NextAttack,NextContact=slot.NextContact,
                    WarningUntil=slot.WarningUntil,ChargeFrom=slot.ChargeFrom,ChargeUntil=slot.ChargeUntil,
                    WarningEntityId=slot.Warning!=null&&slot.Warning.LeaseId==slot.WarningLease?identity(slot.Warning.GetInstanceID(),slot.WarningLease):0});
            }
            var webs=new List<SessionWeb>();var areas=new List<SessionArea>();
            for(int i=0;i<effects.Length;i++)
            {
                var effect=effects[i];if(effect==null||effect.LeaseId==0)continue;
                var definition=effect.SourceDefinition;
                long author=effect.RestoredAuthorId>0?effect.RestoredAuthorId:identity(effect.Owner.GetInstanceID(),effect.OwnerLease);
                SessionAttack saved=definition.Role==EnemyRole.WebCaster?(SessionAttack)new SessionWeb():new SessionArea();
                saved.EntityId=identity(effect.GetInstanceID(),effect.LeaseId);saved.OwnerEntityId=author;
                saved.ContentId=definition.Id;
                saved.X=effect.transform.position.x;saved.Y=effect.transform.position.y;saved.Radius=effect.Radius;
                saved.EnemyField=new SessionEnemyField{Index=i,Warning=effect.Warning,Age=effect.Age,Duration=effect.Duration,
                    AudioPlaying=effect.AudioPlaying,AudioSample=effect.AudioSample,
                    SlowMultiplier=effect.SlowMultiplier,LaunchX=effect.LaunchPosition.x,LaunchY=effect.LaunchPosition.y,
                    OwnerCurrent=effect.Owner!=null&&effect.Owner.IsReady&&effect.Owner.LeaseId==effect.OwnerLease};
                if(saved is SessionWeb web)
                {web.Phase=effect.Warning?SessionActionPhase.Preparing:SessionActionPhase.Active;web.ElapsedTime=effect.Age;
                    web.RemainingTime=Math.Max(0,(double)effect.Duration-effect.Age);web.OwnerDead=!saved.EnemyField.OwnerCurrent;webs.Add(web);}
                else
                {var area=(SessionArea)saved;area.Phase=effect.Warning?SessionActionPhase.Preparing:SessionActionPhase.Active;
                    area.ElapsedTime=effect.Age;area.RemainingTime=Math.Max(0,(double)effect.Duration-effect.Age);areas.Add(area);}
            }
            target.Actors=target.Actors.Where(a=>a.EnemyRuntime==null).Concat(actors).ToArray();
            target.SpiderWebs=target.SpiderWebs.Where(a=>a.EnemyField==null).Concat(webs).ToArray();
            target.Areas=target.Areas.Where(a=>a.EnemyField==null).Concat(areas).ToArray();
            target.EnemyScheduler=new SessionEnemyScheduler{Enabled=enabled,Clock=clock,Tick=tick,Correlation=correlation,Cursor=cursor,
                Capacity=slots.Length,Slots=savedSlots.ToArray()};
        }

        internal void RestoreEffects(RunSessionSnapshot source,IReadOnlyDictionary<long,PooledEnemy> actors,
            IReadOnlyDictionary<string,EnemyDefinition> definitions,Action<long,EnemyAreaEffect> bind)
        {
            if(!ready||!run.IsRestorePreparing||ActiveEffectCount!=0)throw new InvalidOperationException("Restore needs a private empty scheduler.");
            var saved=source.EnemyScheduler;enabled=saved.Enabled;clock=saved.Clock;tick=saved.Tick;correlation=saved.Correlation;cursor=saved.Cursor;
            var fields=new Dictionary<long,EnemyAreaEffect>();
            foreach(var data in source.SpiderWebs.Cast<SessionAttack>().Concat(source.Areas).Where(a=>a.EnemyField!=null))
            {
                var definition=definitions[data.ContentId];
                var effect=pools.Acquire<EnemyAreaEffect>(effectKeys[definition.Id]);
                if(effect==null)throw new InvalidOperationException("Restored effects exceed their authored pool.");
                effects[data.EnemyField.Index]=effect;
                actors.TryGetValue(data.OwnerEntityId,out var author);
                effect.RestoreField(definition,author,data,data.EnemyField.Warning?settings.WarningColor:settings.FieldColor);
                fields.Add(data.EntityId,effect);bind(data.EntityId,effect);
            }
            foreach(var item in saved.Slots)
            {
                var actor=actors[item.EntityId];fields.TryGetValue(item.WarningEntityId,out var warning);
                slots[item.Index]=new Slot{Enemy=actor,Lease=actor.LeaseId,Heading=new Vector2((float)item.HeadingX,(float)item.HeadingY),
                    LockedPoint=new Vector2((float)item.LockedX,(float)item.LockedY),NextAttack=item.NextAttack,NextContact=item.NextContact,
                    WarningUntil=item.WarningUntil,ChargeFrom=item.ChargeFrom,ChargeUntil=item.ChargeUntil,
                    Warning=warning,WarningLease=warning==null?0:warning.LeaseId};
            }
        }
    }
}
