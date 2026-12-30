using System;
using System.Linq;
using QuackQuack.Content.Catalogs;
using QuackQuack.Content.Characters;
using QuackQuack.Content.Relics;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Gameplay.Player;
using QuackQuack.Gameplay.Weapons;
using QuackQuack.Platform.Input;
using QuackQuack.Systems.Upgrades;
using UnityEngine;

namespace QuackQuack.Systems.Save
{
    /// <summary>Producer adapter, not a whole-world save/load service. The caller supplies durable
    /// identities for capture and an owned, inactive actor factory for restore (including authored physics).
    /// Other actor/projectile participants bind their identities in the same restore context.</summary>
    public sealed class PrimaryBuildSnapshotAdapter : ISessionSnapshotParticipant, IDisposable
    {
        public string ParticipantId => "primary-build";
        public SessionRestoreStage RestoreStage => SessionRestoreStage.Actors;
        private readonly CharacterDefinition character;
        private readonly PrototypeBuildCatalog catalog;
        private readonly PrototypeRelicCatalog relicCatalog;
        private readonly PlayerController capture;
        private readonly WeaponRunner scheduler;
        private readonly Func<int,long> durableId;
        private readonly Func<GameObject> createPlayer;
        private readonly IPlayerInput restoreInput;
        private SessionRestoreContext owner;
        public GameObject RestoredRoot { get; private set; }
        public PlayerController RestoredPlayer { get; private set; }
        public UpgradeSystem RestoredUpgrades { get; private set; }
        public WeaponRunner RestoredRunner { get; private set; }

        public PrimaryBuildSnapshotAdapter(CharacterDefinition character,PrototypeBuildCatalog catalog,
            PlayerController capture=null,WeaponRunner scheduler=null,Func<int,long> durableId=null,
            PrototypeRelicCatalog relicCatalog=null,Func<GameObject> createPlayer=null,IPlayerInput restoreInput=null)
        {
            if(character==null||catalog==null||!character.IsValid(out _)||!catalog.IsValid(out _)||character.PrimaryAttackPolicy==null)
                throw new ArgumentException("Valid character, primary policy and catalog are required.");
            var policy=character.PrimaryAttackPolicy;
            if(!catalog.Weapons.Contains(policy.Weapon)||!catalog.Evolutions.Any(e=>e.BaseWeapon==policy.Weapon&&e.ResultWeapon==policy.EvolutionWeapon))
                throw new ArgumentException("Primary policy is outside the catalog.");
            this.character=character;this.catalog=catalog;this.capture=capture;this.scheduler=scheduler;this.durableId=durableId;
            this.relicCatalog=relicCatalog;this.createPlayer=createPlayer;this.restoreInput=restoreInput;
        }
        public void Export(RunSessionSnapshot target)
        {
            if(target==null||capture==null||capture.Upgrades==null||durableId==null)throw new InvalidOperationException("Capture needs a live player, build and durable identity map.");
            if(capture.CaptureCoordinator!=null&&!capture.CaptureCoordinator.IsFrozen)
                throw new InvalidOperationException("Capture the live producer through its stable boundary.");
            capture.Upgrades.ExportSnapshot(target);
            var previous=target.Player;var player=capture.ExportPrimarySnapshot(durableId);
            if(previous!=null)
            {
                // Terrain/effect participants may have exported before the actor stage.
                player.RegionX=previous.RegionX;player.RegionY=previous.RegionY;
                player.BaseAttributes=previous.BaseAttributes;player.EffectiveAttributes=previous.EffectiveAttributes;
                player.Modifiers=previous.Modifiers;player.Effects=previous.Effects;player.LastDamageEventOrdinal=previous.LastDamageEventOrdinal;
                player.KnockbackX=previous.KnockbackX;player.KnockbackY=previous.KnockbackY;
            }
            target.Player=player;
            SnapshotValue.Require(target.Player.EntityId>0,"Missing player identity.");
            var clock=capture.ExportSimulationClock();
            target.ProducerClocks=target.ProducerClocks.Where(c=>c.ProducerId!="player-fixed").Concat(new[]{clock}).ToArray();
            var random=capture.Upgrades.ExportRandomState();
            target.RandomStreams=target.RandomStreams.Where(s=>s.StreamId!="offers").Concat(new[]{random}).ToArray();
            var relics=capture.Relics;target.Build.HasRelicLoadout=relics!=null;
            if(relics!=null)
            {target.Build.RelicIds=relics.EquippedIds.ToArray();target.Build.UnlockedRelicIds=relics.UnlockedIds.ToArray();target.Build.RelicLoadoutVersion=relics.Version;}
            if(scheduler!=null)
            {
                SnapshotValue.Require(scheduler.PrimaryWeaponId==character.PrimaryAttackPolicy.Weapon.Id,"Manual primary role is missing from scheduler.");
                target.Build.Scheduler=scheduler.ExportSchedule();
            }
        }
        private RelicLoadout Relics(SessionBuild build)
        {
            if(!build.HasRelicLoadout)
            {SnapshotValue.Require(build.RelicIds.Length==0&&build.UnlockedRelicIds.Length==0&&build.RelicLoadoutVersion==0,"Unexpected relic state.");return null;}
            SnapshotValue.Require(relicCatalog!=null,"A relic catalog is required.");
            var result=relicCatalog.CreateLoadout();result.Restore(build);return result;
        }
        private SessionClock Clock(RunSessionSnapshot source)
        {
            var clocks=source.ProducerClocks.Where(c=>c.ProducerId=="player-fixed").ToArray();
            SnapshotValue.Require(clocks.Length==1,"Exactly one player clock is required.");return clocks[0];
        }
        public void Validate(RunSessionSnapshot source)
        {
            SnapshotValue.Require(source!=null&&source.Player!=null&&source.Build!=null&&source.Progression!=null,"Missing principal/build snapshot.");
            var p=source.Player;var policy=character.PrimaryAttackPolicy;
            SnapshotValue.Require(source.Build.WeaponClocks.Length==0,"Legacy clock-only data requires its own migration; use the concrete scheduler state.");
            SnapshotValue.Require(p.ContentId==character.Id&&p.MaxHealth==character.Health&&p.EnemySlowMultiplier>0&&p.EnemySlowMultiplier<=1,"Incompatible player state.");
            var run=RunState.CreateRestorePaused(source);
            var random=RandomStream.FromState(source.RandomStreams.Single(s=>s.StreamId=="offers"));
            using(run.PreventMutation())using(random.PreventConsumption())
            using(var upgrades=UpgradeSystem.RestoreSnapshot(source,random,run,
                catalog.GetAllWeapons(),catalog.Passives,catalog.Evolutions))
            {
                var id=upgrades.Build.PrimaryWeaponId;
                SnapshotValue.Require(id==policy.Weapon.Id||id==policy.EvolutionWeapon.Id&&upgrades.Build.Evolutions.TryGetValue(policy.Weapon.Id,out var evolved)&&evolved==id,"Wrong reserved primary.");
                Relics(source.Build);PlayerState.Restore(p,policy.LandRecovery,policy.WaterRecovery,source.ElapsedSeconds);
                PrimaryAttackState.Restore(p.PrimaryAttack,policy.RecoveryThreshold);
                SnapshotValue.Require(p.PrimaryAttack.Waves.Length==0,"This synchronous primary cannot import an unsupported gameplay wave.");
                // Verify stable IDs and payload without treating saved IDs as Unity instance IDs.
                QuackSystem.Restore(p.LastWaveOrdinal,p.PrimaryAttack.Hits,idValue=>
                {
                    int index=Array.FindIndex(source.Entities,e=>e.EntityId==idValue);
                    SnapshotValue.Require(index>=0,"Unknown durable hit target.");return index+1;
                });
                var clock=Clock(source);
                SnapshotValue.Require(clock.Tick==p.SimulationTick&&clock.Accumulator>=0&&clock.NextEventTime>=0&&
                    !double.IsInfinity(clock.Accumulator)&&!double.IsInfinity(clock.NextEventTime)&&p.PrimaryAttack.SimulationTick<=clock.Tick&&
                    p.LastWaveOrdinal==p.PrimaryAttack.AttackOrdinal&&p.LastFacingX==p.PrimaryAttack.LastFacingX&&p.LastFacingY==p.PrimaryAttack.LastFacingY&&
                    Math.Abs(p.LastFacingX*p.LastFacingX+p.LastFacingY*p.LastFacingY-1)<.0001,"Inconsistent player clocks/facing.");
                SnapshotValue.Require(Math.Abs(Math.Max(0,clock.NextEventTime-clock.Accumulator)-p.PrimaryAttack.RemainingCooldown)<.0000001,"Primary cooldown clocks disagree.");
            }
            if(source.Build.Scheduler!=null)
            {
                var s=source.Build.Scheduler;
                SnapshotValue.Require(s.Capacity>0&&s.Capacity<=128&&s.ActiveProjectiles>=0&&s.ActiveProjectiles<=s.Capacity&&s.Slots!=null&&s.Slots.Length<=BuildState.SlotLimit&&
                    s.Clock>=0&&!double.IsInfinity(s.Clock)&&s.Tick>=0&&s.Correlation>=0&&s.HistoryVersion>=-1&&s.HistoryVersion<=source.Build.Changes.Length,"Invalid saved scheduler.");
                var indices=new System.Collections.Generic.HashSet<int>();var ids=new System.Collections.Generic.HashSet<string>();
                foreach(var slot in s.Slots)
                    SnapshotValue.Require(slot!=null&&slot.Index>=0&&slot.Index<BuildState.SlotLimit&&indices.Add(slot.Index)&&ids.Add(slot.ContentId)&&
                        catalog.GetAllWeapons().Any(w=>w.Id==slot.ContentId)&&slot.ContentId!=policy.Weapon.Id&&slot.ContentId!=policy.EvolutionWeapon.Id&&
                        slot.Level>=1&&slot.Level<=5&&slot.Next>=0&&!double.IsInfinity(slot.Next),"Invalid saved schedule slot.");
                SnapshotValue.Single(s.FacingX);SnapshotValue.Single(s.FacingY);
                if(s.HistoryVersion==source.Build.Changes.Length)
                {
                    var equipped=source.Build.Weapons.Where(w=>w.ContentId!=policy.Weapon.Id&&w.ContentId!=policy.EvolutionWeapon.Id).ToDictionary(w=>w.ContentId,w=>w.Level);
                    SnapshotValue.Require(ids.SetEquals(equipped.Keys)&&s.Slots.All(slot=>equipped[slot.ContentId]==slot.Level),"Current scheduler cache differs from the build.");
                }
            }
        }
        public void Restore(SessionRestoreContext context)
        {
            if(RestoredRoot!=null||createPlayer==null)throw new InvalidOperationException("Restore needs an unused adapter and an inactive actor factory.");
            var root=createPlayer();
            if(root==null||!root.scene.IsValid()||!root.scene.isLoaded||root.activeInHierarchy||
                root.GetComponentsInChildren<PlayerController>(true).Any(p=>p.State!=null)||
                capture!=null&&(capture.transform.IsChildOf(root.transform)||root.transform.IsChildOf(capture.transform)))
                throw new InvalidOperationException("Factory must return a fresh, private inactive scene actor; existing actors/assets are never adopted.");
            owner=context;RestoredRoot=root;context.Own(this);
            RestoredPlayer=root.GetComponent<PlayerController>()??root.AddComponent<PlayerController>();
            var source=context.Snapshot.Payload;
            RestoredUpgrades=UpgradeSystem.RestoreSnapshot(source,context.RandomStreams.Offers,context.Run,catalog.GetAllWeapons(),catalog.Passives,catalog.Evolutions);
            RestoredPlayer.RestorePrimarySnapshot(character,source.Player,Clock(source),context.Run,context.Events,
                restoreInput??NoPlayerInput.Instance,RestoredUpgrades,Relics(source.Build));
            context.BindRuntimeEntity(source.Player.EntityId,RestoredPlayer.GetInstanceID());
            context.DeferRelationships(()=>RestoredPlayer.RestorePrimaryHitBindings(source.Player.PrimaryAttack,context.ResolveRuntimeEntity));
            if(source.Build.Scheduler!=null)
            {
                var node=new GameObject("Restored weapon scheduler");node.transform.SetParent(root.transform,false);
                RestoredRunner=node.AddComponent<WeaponRunner>();RestoredRunner.PrimaryWeaponId=character.PrimaryAttackPolicy.Weapon.Id;
                RestoredRunner.Upgrades=RestoredUpgrades;RestoredRunner.Relics=RestoredPlayer.Relics;
                WeaponRunner.RegisterProjectilePool(context.Pools,"primary-build-projectiles",source.Build.Scheduler.Capacity,node.transform);
                RestoredRunner.Initialize(context.Run,RestoredUpgrades.Build,context.Pools,context.Events,root.transform,()=>RestoredPlayer.State.Terrain,
                    catalog.GetAllWeapons(),"primary-build-projectiles",source.Build.Scheduler.Capacity);
                RestoredRunner.RestoreSchedule(source.Build.Scheduler);
            }
        }
        public void ValidateRestored(SessionRestoreContext context)
        {
            SnapshotValue.Require(owner==context&&RestoredRoot!=null&&!RestoredRoot.activeInHierarchy&&RestoredPlayer.Upgrades==RestoredUpgrades,"Missing private principal graph.");
            var source=context.Snapshot.Payload;
            SnapshotValue.Require(RestoredPlayer.State.Breath.Current==(float)source.Player.Breath&&RestoredPlayer.PrimaryAttack.RemainingCooldown==source.Player.PrimaryAttack.RemainingCooldown,"Restored primary differs.");
            if(source.Build.Scheduler!=null)SnapshotValue.Require(RestoredRunner.ActiveProjectileCount==source.Build.Scheduler.ActiveProjectiles,
                "Active weapon projectiles require their concrete projectile participant; refusing to lose them.");
        }
        public void Rollback(SessionRestoreContext context){if(owner==context)Dispose();}
        public void Dispose()
        {
            if(RestoredRoot!=null)RestoredRoot.SetActive(false);
            RestoredUpgrades?.Dispose();RestoredUpgrades=null;RestoredPlayer=null;RestoredRunner=null;owner=null;
            if(RestoredRoot!=null){UnityEngine.Object.Destroy(RestoredRoot);RestoredRoot=null;}
        }
        private sealed class NoPlayerInput : IPlayerInput
        {
            public static readonly NoPlayerInput Instance=new NoPlayerInput();
            public PlayerCommand Read()=>new PlayerCommand(Vector2.zero);
        }
    }
}
