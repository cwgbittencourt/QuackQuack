using System;
using System.Collections.Generic;
using System.Text;
using QuackQuack.Core.Shared;
using QuackQuack.Core.Progression;

namespace QuackQuack.Core.Run
{
    /// <summary>Read-only structural/domain preflight. No I/O, Unity, gameplay or restore side effects.</summary>
    public static class RunSessionSchema
    {
        public const int CurrentSchemaVersion = 1;
        public const long MaxSerializedBytes = 32L * 1024 * 1024;
        public const int MaxStructuralDepth = 32;

        public static void ValidateCollectionCount(string category, long count)
        {
            long maximum;
            switch (category)
            {
                case "Actors": maximum=400; break;
                case "Projectiles": case "Areas": maximum=128; break;
                case "HitIds": maximum=512; break;
                case "PendingSpawns": maximum=32; break;
                case "PendingSpecials": maximum=3; break;
                case "ResidentRegions": maximum=29; break;
                case "PhysicsRegions": maximum=16; break;
                case "StreamingQueue": maximum=64; break;
                case "Regions": maximum=4096; break;
                case "WorldDeltas": case "Defeats": maximum=32768; break;
                case "PendingCommands": case "RandomStateBytes": maximum=256; break;
                case "PendingLevels": case "ChoiceHistory": maximum=1024; break;
                case "RewardEntries": maximum=65536; break;
                case "RandomStreams": maximum=8; break;
                default: throw new ArgumentException("Unknown session count category.", nameof(category));
            }
            Require(count>=0 && count<=maximum, "Collection count is outside " + category + " policy.");
        }

        /// <param name="serializedBytes">Actual uncompressed length supplied by the bounded reader/writer.</param>
        /// <param name="structuralDepth">Actual nesting depth supplied by the parser, not an untrusted header.</param>
        public static void Validate(SaveEnvelope envelope, string expectedContentRevision,
            int expectedGeneratorVersion, long serializedBytes, int structuralDepth)
        {
            Require(envelope!=null,"Missing envelope.");
            Require(serializedBytes>0 && serializedBytes<=MaxSerializedBytes,"Invalid serialized length.");
            Require(structuralDepth>0 && structuralDepth<=MaxStructuralDepth,"Invalid structural depth.");
            ValidateDomain(envelope, expectedContentRevision, expectedGeneratorVersion);
        }

        /// <summary>Semantic preflight for an owned in-memory capture, before serialization.</summary>
        public static void ValidateDomain(SaveEnvelope envelope, string expectedContentRevision, int expectedGeneratorVersion)
        {
            Require(envelope!=null,"Missing envelope.");
            Id(expectedContentRevision); Positive(expectedGeneratorVersion);
            Require(envelope.SchemaVersion==CurrentSchemaVersion,"Unsupported session schema.");
            Id(envelope.ContentRevision); Id(envelope.BuildVersion);
            Require(envelope.ContentRevision==expectedContentRevision,"Incompatible content revision.");
            Require(envelope.GeneratorVersion==expectedGeneratorVersion,"Incompatible generator version.");
            CanonicalGuid(envelope.SessionId); Positive(envelope.SaveRevision); Positive(envelope.Generation); NonNegative(envelope.SimulationTick);
            OptionalId(envelope.IntegrityAlgorithm); Required(envelope.IntegrityBytes);
            // Checksum verification belongs to the wire-format service, before this
            // semantic preflight. An unencoded in-memory DTO may have no checksum.
            Require((envelope.IntegrityAlgorithm.Length==0)==(envelope.IntegrityBytes.Length==0),"Incomplete integrity metadata.");
            Require(envelope.IntegrityBytes.Length<=256,"Excessive integrity payload.");
            var state=envelope.Payload; Require(state!=null,"Missing session payload.");
            Defined(state.SourcePhase); Defined(state.ResumePhase);
            Require(state.SourcePhase!=RunPhase.Preparing,"Unprepared session.");
            Require(state.ResumePhase==RunPhase.Playing || state.ResumePhase==RunPhase.Boss,"Invalid resume phase.");
            NonNegative(state.ElapsedSeconds); NonNegative(state.PhysicsAccumulator);
            Positive(state.NextEntityId); Positive(state.NextAttackOrdinal); Positive(state.NextEventOrdinal);
            var graph=new Graph(state,new Guid(envelope.SessionId));
            ValidateRandom(state.RandomStreams);
            ValidateWorld(state.World,envelope.GeneratorVersion,graph);
            ValidatePlayer(state.Player,graph);
            ValidateBuild(state.Build,state.Progression,graph);
            ValidateActors(state.Actors,graph);
            if(state.EnemyScheduler!=null)
            {
                var scheduler=state.EnemyScheduler;NonNegative(scheduler.Clock);NonNegative(scheduler.Tick);NonNegative(scheduler.Correlation);
                Require(scheduler.Capacity>0&&scheduler.Capacity<=400&&scheduler.Cursor>=0&&scheduler.Cursor<scheduler.Capacity,"Invalid enemy scheduler capacity/cursor.");
                foreach(var slot in Items(scheduler.Slots,"Actors"))
                {graph.Reference(slot.EntityId,true);graph.Reference(slot.WarningEntityId);Finite(slot.HeadingX,slot.HeadingY,slot.LockedX,slot.LockedY);
                    NonNegative(slot.NextContact);NonNegative(slot.NextAttack);NonNegative(slot.WarningUntil);NonNegative(slot.ChargeFrom);NonNegative(slot.ChargeUntil);}
            }
            foreach(var projectile in Items(state.Projectiles,"Projectiles"))
            {
                Attack(projectile,graph); Defined(projectile.Phase); OptionalId(projectile.TrajectoryId);
                Finite(projectile.VelocityX,projectile.VelocityY,projectile.OriginX,projectile.OriginY,projectile.DestinationX,projectile.DestinationY);
                NonNegative(projectile.Age); NonNegative(projectile.RemainingLife);
                graph.Hits(projectile.OutboundHitIds); graph.Hits(projectile.InboundHitIds);
            }
            long areas=Required(state.Areas).LongLength + Required(state.SpiderWebs).LongLength + state.Player.PrimaryAttack.Waves.LongLength;
            ValidateCollectionCount("Areas",areas);
            foreach(var area in Items(state.Areas,"Areas")) Area(area,graph);
            foreach(var web in Items(state.SpiderWebs,"Areas"))
            { Attack(web,graph); Defined(web.Phase); NonNegative(web.RemainingTime); NonNegative(web.ElapsedTime); }
            ValidateRewards(state.Rewards,graph);
            ValidateTimeline(state.Timeline,graph);
            ValidateDuel(state.Duel,graph);
            ValidateBoss(state.Boss,graph);
            var producerIds=new HashSet<string>(StringComparer.Ordinal);
            foreach(var clock in Items(state.ProducerClocks))
            { Id(clock.ProducerId); Require(producerIds.Add(clock.ProducerId),"Duplicate producer clock."); NonNegative(clock.Tick); graph.Event(clock.EventOrdinal); NonNegative(clock.Accumulator); NonNegative(clock.NextEventTime); }
            long previous=0;
            foreach(var command in Items(state.PendingCommands,"PendingCommands"))
            {
                Positive(command.Ordinal); Require(command.Ordinal>previous,"Commands must retain ordinal order."); previous=command.Ordinal;
                graph.Event(command.Ordinal); NonNegative(command.Tick); graph.Reference(command.SourceEntityId); graph.Reference(command.TargetEntityId);
                Defined(command.Kind); Finite(command.MoveX,command.MoveY); Require(command.MoveX*command.MoveX+command.MoveY*command.MoveY<=1.000001,"Invalid normalized movement.");
                OptionalId(command.OfferId); OptionalId(command.ContentId);
            }
            ValidateResult(state.Result,state.SourcePhase);
            Require(state.Context!=null && state.Music!=null,"Missing presentation context.");
            Strings(state.Context.PauseOwners,true); OptionalId(state.Context.OpenModal); OptionalId(state.Context.FocusId);
            Defined(state.Music.Context); OptionalId(state.Music.ClipId); NonNegative(state.Music.SamplePosition);
            Require(state.Music.ClipId.Length>0 || state.Music.SamplePosition==0,"Sample position requires a clip.");
            if(state.SourcePhase==RunPhase.ChoosingUpgrade)
                Require(state.Progression.OpenOffer!=null && !state.Progression.OpenOffer.IsClosed,"Missing paused upgrade offer.");
            foreach(var feedback in Items(state.PresentationEffects))
            { Id(feedback.ContentId); graph.Reference(feedback.OwnerEntityId); graph.Event(feedback.EventOrdinal); NonNegative(feedback.Age); NonNegative(feedback.Duration); Require(feedback.Age<=feedback.Duration,"Expired feedback state."); NonNegative(feedback.Radius); }
        }

        private static void ValidateRandom(RandomStreamState[] states)
        {
            ValidateCollectionCount("RandomStreams",Required(states).LongLength);
            var domains=new HashSet<string>(StringComparer.Ordinal);
            foreach(var state in Items(states))
            {
                Require(domains.Add(state.StreamId),"Duplicate random domain.");
                ValidateCollectionCount("RandomStateBytes",state.StateBytes.LongLength);
                RandomStream.FromState(state); // detached import does not draw or touch live streams
            }
            foreach(string domain in new[]{"terrain","spawn","drops","offers","auto-choice"})
                Require(domains.Contains(domain),"Missing random domain: "+domain);
        }

        private static void ValidatePlayer(SessionPlayer player,Graph graph)
        {
            Require(player!=null && player.PrimaryAttack!=null,"Missing player state.");
            Body(player,graph); graph.PlayerId=player.EntityId;
            Finite(player.Breath);Positive(player.MaxBreath);
            Require(player.Breath<=player.MaxBreath && (player.Breath>=0 || player.PrimaryAttack.RecoveryLocked),"Invalid saved breath or unlocked overdraft.");
            NonNegative(player.InvulnerabilityRemaining); Finite(player.LastFacingX,player.LastFacingY); Defined(player.Terrain);
            NonNegative(player.EnemySlowMultiplier);
            NonNegative(player.SimulationTick); graph.AttackOrdinal(player.LastWaveOrdinal); graph.Event(player.LastDamageEventOrdinal);
            var attack=player.PrimaryAttack;
            Require(attack.UsesInSequence>=0,"Invalid primary use counter.");
            NonNegative(attack.RemainingCooldown); Finite(attack.LastFacingX,attack.LastFacingY);
            NonNegative(attack.SimulationTick); NonNegative(attack.RecoveryLockedTick); graph.AttackOrdinal(attack.AttackOrdinal);
            var primaryIds=new HashSet<long>();
            foreach(var hit in Items(attack.Hits,"HitIds"))
            {
                Positive(hit.TargetEntityId);Require(hit.TargetEntityId!=player.EntityId&&primaryIds.Add(hit.TargetEntityId),"Invalid/duplicate primary hit identity.");graph.Reference(hit.TargetEntityId);
                NonNegative(hit.Damage);NonNegative(hit.Knockback);NonNegative(hit.InterruptSeconds);
                Require((!hit.CollisionEmitted||hit.Collided)&&(!hit.Collided||!hit.Projectile),"Invalid primary hit flags.");
            }
            foreach(var wave in Items(attack.Waves,"Areas")){Require(wave.EnemyField==null,"A primary wave cannot impersonate an enemy field.");Area(wave,graph);}
        }

        private static void ValidateActors(SessionActor[] actors,Graph graph)
        {
            foreach(var actor in Items(actors,"Actors"))
            {
                Body(actor,graph); Defined(actor.Role); graph.ActorRoles.Add(actor.EntityId,actor.Role); graph.Reference(actor.OwnerEntityId); graph.Reference(actor.TargetEntityId);
                graph.Relationships(actor.EntityId,actor.OwnerEntityId,actor.TargetEntityId);
                Defined(actor.Phase); NonNegative(actor.RemainingTime); NonNegative(actor.PhaseElapsed); NonNegative(actor.NextContactTime); NonNegative(actor.NextAttackTime);
                Finite(actor.LockedDirectionX,actor.LockedDirectionY,actor.TargetX,actor.TargetY); NonNegative(actor.TacticalCounter); NonNegative(actor.AbilityIndex);
                graph.Event(actor.EventOrdinal); graph.AttackOrdinal(actor.AttackOrdinal); Abilities(actor.Abilities,graph);
            }
        }

        private static void Body(SessionBody body,Graph graph)
        {
            graph.Live(body.EntityId); Id(body.ContentId); graph.Region(body.RegionX,body.RegionY);
            Finite(body.X,body.Y,body.VelocityX,body.VelocityY,body.Heading,body.KnockbackX,body.KnockbackY); Resource(body.Health,body.MaxHealth);
            Finite(body.AngularVelocity,body.ScaleX,body.ScaleY); Require(body.ScaleX!=0 && body.ScaleY!=0,"Degenerate body scale.");
            Attributes(body.BaseAttributes); Attributes(body.EffectiveAttributes);
            foreach(var modifier in Items(body.Modifiers))
            { Id(modifier.SourceId); Defined(modifier.Attribute); Defined(modifier.Mode); NonNegative(modifier.SourceLevel); Finite(modifier.Value); }
            foreach(var effect in Items(body.Effects))
            { Id(effect.ContentId); graph.Reference(effect.SourceEntityId); graph.AttackOrdinal(effect.AttackOrdinal); graph.Event(effect.EventOrdinal); NonNegative(effect.RemainingTime); NonNegative(effect.NextTickTime); Finite(effect.Magnitude); NonNegative(effect.StackCount); }
            if(body is SessionActor actor&&actor.EnemyRuntime!=null)
            {var enemy=actor.EnemyRuntime;Finite(enemy.StateX,enemy.StateY);NonNegative(enemy.DirectorSlot);NonNegative(enemy.Experience);NonNegative(enemy.Coins);NonNegative(enemy.DamageOrdinal);Positive(enemy.DamageMultiplier);NonNegative(enemy.InterruptionRemaining);}
        }

        private static void Attributes(SessionAttributes attributes)
        {
            Require(attributes!=null,"Missing attribute source."); OptionalId(attributes.DefinitionId);
            foreach(double value in new[]{attributes.Damage,attributes.AttackInterval,attributes.MovementSpeed,attributes.MaxHealth,attributes.BreathCapacity,attributes.BreathRecovery,attributes.Range,attributes.AreaRadius,attributes.HitRadius,attributes.ProjectileSpeed,attributes.Knockback,attributes.Resistance})
                NonNegative(value);
        }

        private static void Attack(SessionAttack attack,Graph graph)
        {
            graph.Live(attack.EntityId); Id(attack.ContentId); graph.Reference(attack.OwnerEntityId,true); graph.AttackOrdinal(attack.AttackOrdinal,attack.EnemyField==null); graph.Event(attack.EventOrdinal);
            graph.Owner(attack.EntityId,attack.OwnerEntityId);
            Require((attack.Traits & ~(SessionAttackTraits.Reflected|SessionAttackTraits.Light|SessionAttackTraits.Reflectable|SessionAttackTraits.Interruptible))==0,"Unknown attack flags.");
            NonNegative(attack.InterruptedRemaining);
            graph.Region(attack.RegionX,attack.RegionY); Finite(attack.X,attack.Y,attack.DirectionX,attack.DirectionY);
            NonNegative(attack.Radius); NonNegative(attack.ArcDegrees); Require(attack.ArcDegrees<=360,"Invalid attack sector."); Attributes(attack.EffectiveAttributes);
            if(attack.EnemyField!=null)
            {Require(attack is SessionArea||attack is SessionWeb,"Invalid enemy field carrier.");var field=attack.EnemyField;NonNegative(field.AudioSample);NonNegative(field.Index);NonNegative(field.Age);Positive(field.Duration);Require(field.Age<=field.Duration,"Invalid enemy field lifetime.");
                Finite(field.LaunchX,field.LaunchY);Positive(field.SlowMultiplier);Require(field.SlowMultiplier<=1,"Invalid enemy slow.");}
        }
        private static void Area(SessionArea area,Graph graph)
        {
            Attack(area,graph); Defined(area.Phase); NonNegative(area.RemainingTime); NonNegative(area.ElapsedTime); NonNegative(area.NextDamageTime);
            Finite(area.LockedTargetX,area.LockedTargetY); graph.Reference(area.TargetEntityId); graph.Hits(area.HitIds);
            graph.Hits(area.CollisionIds); var events=new HashSet<long>();
            foreach(long ordinal in Required(area.EmittedHitEventOrdinals)){Positive(ordinal);graph.Event(ordinal);Require(events.Add(ordinal),"Duplicate emitted hit event.");}
        }

        private static void ValidateBuild(SessionBuild build,SessionProgression progression,Graph graph)
        {
            Require(build!=null && progression!=null,"Missing build/progression.");
            Id(build.PrimaryWeaponId); var weapons=Items(build.Weapons); var passives=Items(build.Passives);
            foreach(var change in Items(build.Changes,"ChoiceHistory"))
            {Defined(change.Kind);Id(change.ItemId);OptionalId(change.PreviousId);Require(change.Level>=1&&change.Level<=5,"Invalid build history level.");}
            if(build.Scheduler!=null)
            {
                var schedule=build.Scheduler;NonNegative(schedule.Clock);NonNegative(schedule.Tick);graph.AttackOrdinal(schedule.Correlation);
                Finite(schedule.FacingX,schedule.FacingY);Require(schedule.Capacity>0&&schedule.Capacity<=128&&schedule.ActiveProjectiles>=0&&schedule.ActiveProjectiles<=schedule.Capacity,"Invalid scheduler budget.");
                var indices=new HashSet<int>();var scheduledIds=new HashSet<string>();
                foreach(var slot in Items(schedule.Slots))
                {Id(slot.ContentId);Require(indices.Add(slot.Index)&&slot.Index>=0&&slot.Index<6&&scheduledIds.Add(slot.ContentId)&&slot.Level>=1&&slot.Level<=5,"Invalid schedule slot.");NonNegative(slot.Next);}
            }
            Require(weapons.Length>0 && weapons.Length<=4 && passives.Length<=6,"Invalid build capacity.");
            var equipped=new HashSet<string>(StringComparer.Ordinal);
            foreach(var item in weapons) { Item(item); Require(equipped.Add(item.ContentId),"Duplicate weapon."); }
            Require(equipped.Contains(build.PrimaryWeaponId),"Primary weapon must occupy a reserved slot.");
            foreach(var item in passives) { Item(item); Require(equipped.Add(item.ContentId),"Duplicate passive/content."); }
            var sources=new HashSet<string>(StringComparer.Ordinal); var results=new HashSet<string>(StringComparer.Ordinal);
            foreach(var evolution in Items(build.Evolutions))
            {
                Id(evolution.EvolutionId); Id(evolution.SourceWeaponId); Id(evolution.ResultWeaponId);
                Require(sources.Add(evolution.SourceWeaponId) && results.Add(evolution.ResultWeaponId),"Duplicate evolution relation.");
                Require(!equipped.Contains(evolution.SourceWeaponId) && equipped.Contains(evolution.ResultWeaponId),"Evolution must replace its source.");
                if(evolution.IsPrimary) Require(build.PrimaryWeaponId==evolution.ResultWeaponId,"Primary evolution lost its slot.");
            }
            Strings(build.RelicIds,true); NonNegative(build.RerollsRemaining); NonNegative(build.BanishesRemaining); NonNegative(build.SkipsUsed);
            Strings(build.UnlockedRelicIds,true); NonNegative(build.RelicLoadoutVersion);
            var unlocked=new HashSet<string>(build.UnlockedRelicIds,StringComparer.Ordinal);
            foreach(string relic in build.RelicIds)Require(unlocked.Contains(relic),"Equipped relic is not unlocked in this session.");
            var offers=new HashSet<string>(StringComparer.Ordinal); long previous=0;
            foreach(var choice in Items(build.ChoiceHistory,"ChoiceHistory"))
            { Id(choice.OfferId); Require(offers.Add(choice.OfferId),"Choice resolved more than once."); OptionalId(choice.ContentId); Require(choice.Skipped== (choice.ContentId.Length==0)&&(!choice.BanishedOut||choice.Skipped),"Invalid skipped choice."); Require(choice.Ordinal>previous,"Choice history out of order."); previous=choice.Ordinal; }
            foreach(var clock in Items(build.WeaponClocks)) { Id(clock.ContentId); Require(equipped.Contains(clock.ContentId),"Clock of unequipped weapon."); NonNegative(clock.RemainingCooldown); graph.AttackOrdinal(clock.AttackOrdinal); }
            NonNegative(progression.Experience); Positive(progression.Level); Positive(progression.NextOfferOrdinal); Defined(progression.UpgradeMode);
            OptionalId(progression.CurrentOfferId);Strings(progression.LevelCandidateIds,true);
            long threshold=0;
            foreach(long value in Required(progression.ExperienceThresholds)) { Require(value>threshold,"Invalid XP curve."); threshold=value; }
            ValidateCollectionCount("PendingLevels",Required(progression.PendingLevels).LongLength);
            foreach(long level in progression.PendingLevels) Positive(level);
            Strings(progression.BanishedIds,true); Strings(progression.ConfirmedOfferIds,true); Strings(progression.CandidateIds,true);
            var open=progression.OpenOffer;
            var closedIds=new HashSet<string>(StringComparer.Ordinal);
            foreach(var closed in Items(progression.ClosedOffers))
            {Id(closed.OfferId);Strings(closed.Candidates,true);Require(closed.IsClosed && closedIds.Add(closed.OfferId),"Invalid closed offer history.");}
            if(open!=null)
            {
                Id(open.OfferId); Strings(open.Candidates,true);
                Require(open.Candidates.Length<=3,"Invalid offer candidates."); // Empty and open is a pending PULAR, not a resolved choice.
                var banished=new HashSet<string>(progression.BanishedIds,StringComparer.Ordinal);
                foreach(string candidate in open.Candidates) Require(!banished.Contains(candidate),"Offered a banished candidate.");
                if(!open.IsClosed) Require(!offers.Contains(open.OfferId) && Array.IndexOf(progression.ConfirmedOfferIds,open.OfferId)<0,"Resolved offer still open.");
                Require(!closedIds.Contains(open.OfferId),"Current offer duplicated in closed history.");
            }
        }
        private static void Item(SessionItem item) { Id(item.ContentId); Require(item.Level>=1 && item.Level<=5,"Invalid item level."); }

        private static void ValidateWorld(SessionWorld world,int generator,Graph graph)
        {
            Require(world!=null,"Missing world."); Require(world.GeneratorVersion==generator,"World generator mismatch.");
            OptionalId(world.DefinitionId); Finite(world.OriginX,world.OriginY); Positive(world.NextRequestOrdinal); Positive(world.NextCommitOrdinal);
            long resident=0,physics=0;
            foreach(var region in Items(world.Regions,"Regions"))
            {
                Require(graph.Regions.Add(Key(region.X,region.Y)),"Duplicate region coordinate."); NonNegative(region.LastSimulationTick);
                if(region.Resident)resident++; if(region.PhysicsEnabled){Require(region.Resident,"Physics requires a resident region.");physics++;}
            }
            ValidateCollectionCount("ResidentRegions",resident); ValidateCollectionCount("PhysicsRegions",physics); graph.Region(world.PlayerRegionX,world.PlayerRegionY);
            var deltas=new HashSet<string>(StringComparer.Ordinal);
            foreach(var delta in Items(world.Deltas,"WorldDeltas"))
            { Id(delta.DeltaId); Require(deltas.Add(delta.DeltaId),"Duplicate world delta."); Id(delta.ContentId); graph.Region(delta.RegionX,delta.RegionY); graph.Reference(delta.EntityId); Finite(delta.X,delta.Y); NonNegative(delta.Health); }
            var queueKeys=new HashSet<long>(); var ordinals=new HashSet<long>();
            foreach(var request in Items(world.StreamingQueue,"StreamingQueue")) RegionRequest(request,world,queueKeys,ordinals);
            if(world.InProgress!=null) RegionRequest(world.InProgress,world,queueKeys,ordinals);
            foreach(var pin in Items(world.Pins)) { graph.Region(pin.X,pin.Y); graph.Reference(pin.OwnerEntityId); Id(pin.ReasonId); }
        }
        private static void RegionRequest(SessionRegionRequest request,SessionWorld world,HashSet<long> keys,HashSet<long> ordinals)
        { Require(keys.Add(Key(request.X,request.Y)),"Duplicate streaming region."); Positive(request.Ordinal); Require(request.Ordinal<world.NextRequestOrdinal && ordinals.Add(request.Ordinal),"Invalid streaming ordinal."); NonNegative(request.RequestedTick); NonNegative(request.GenerationStage); }

        private static void ValidateRewards(SessionRewards rewards,Graph graph)
        {
            Require(rewards!=null && rewards.Closure!=null,"Missing ledger."); Positive(rewards.NextDefeatOrdinal); Positive(rewards.NextRewardOrdinal);
            var defeats=new Dictionary<long,SessionDefeat>();
            foreach(var defeat in Items(rewards.Defeats,"Defeats"))
            { Positive(defeat.DefeatOrdinal); Require(defeat.DefeatOrdinal<rewards.NextDefeatOrdinal && !defeats.ContainsKey(defeat.DefeatOrdinal),"Invalid defeat ordinal."); graph.Reference(defeat.SourceEntityId,true); Id(defeat.ContentId); Defined(defeat.Origin); defeats.Add(defeat.DefeatOrdinal,defeat); }
            var entries=new Dictionary<string,SessionReward>(StringComparer.Ordinal); var ordinals=new HashSet<long>();
            long claimed=0,discarded=0,cancelled=0,cancelledXp=0;
            foreach(var reward in Items(rewards.Entries,"RewardEntries"))
            {
                Id(reward.RewardId); Require(!entries.ContainsKey(reward.RewardId),"Duplicate reward."); entries.Add(reward.RewardId,reward);
                Require(defeats.TryGetValue(reward.DefeatOrdinal,out var defeat) && defeat.SourceEntityId==reward.SourceEntityId,"Reward origin does not match defeat.");
                Positive(reward.Ordinal); Require(reward.Ordinal<rewards.NextRewardOrdinal && ordinals.Add(reward.Ordinal),"Invalid reward ordinal.");
                Defined(reward.Kind); Defined(reward.State); NonNegative(reward.Value); Finite(reward.X,reward.Y); NonNegative(reward.AttractionSpeed); graph.Reference(reward.AttractionTargetEntityId);
                if(reward.Kind==RewardKind.Experience)Require(reward.Value==Math.Truncate(reward.Value) && reward.Value<long.MaxValue,"XP must be a representable integer.");
                else Require(reward.Value>0 && reward.Value<=1,"Invalid healing fraction.");
                Require(reward.Claimed==(reward.State==RewardState.Claimed),"Inconsistent claim flag.");
                if(reward.State==RewardState.Attracted)Require(reward.AttractionTargetEntityId==graph.PlayerId,"Attracted reward must follow this session's player.");
                if(reward.State==RewardState.Claimed)claimed++; if(reward.State==RewardState.Discarded)discarded++;
                if(reward.State==RewardState.Cancelled){cancelled++; if(reward.Kind==RewardKind.Experience){Require(reward.Value==Math.Truncate(reward.Value) && reward.Value<long.MaxValue,"Invalid XP reward.");try{cancelledXp=checked(cancelledXp+(long)reward.Value);}catch(OverflowException){throw new ArgumentException("Reward total overflow.");}}}
            }
            Strings(rewards.PendingOrder,true);
            foreach(string id in rewards.PendingOrder) Require(entries.TryGetValue(id,out var reward) && (reward.State==RewardState.Due || reward.State==RewardState.WaitingForView || reward.State==RewardState.Released),"Invalid pending reward order.");
            var closure=rewards.Closure;
            NonNegative(closure.Registered); NonNegative(closure.Claimed); NonNegative(closure.Discarded); NonNegative(closure.Cancelled); NonNegative(closure.CancelledExperience);
            Require(closure.InFlight==0,"Cannot capture an in-flight reward claim.");
            Require(closure.Registered==entries.Count && closure.Claimed==claimed && closure.Discarded==discarded && closure.Cancelled==cancelled && closure.CancelledExperience==cancelledXp,"Inconsistent ledger totals.");
            if(rewards.IsClosed)Require(claimed+discarded+cancelled==entries.Count && rewards.PendingOrder.Length==0,"Closed ledger has unresolved rewards.");
        }

        private static void ValidateTimeline(SessionTimeline timeline,Graph graph)
        {
            Require(timeline!=null,"Missing timeline."); NonNegative(timeline.Tick); NonNegative(timeline.ElapsedSeconds); Positive(timeline.NextRequestOrdinal); Defined(timeline.Phase); OptionalId(timeline.ActiveEncounterId);
            Strings(timeline.EmittedSpecialIds,true); ValidateCollectionCount("PendingSpecials",timeline.EmittedSpecialIds.LongLength);
            var ordinals=new HashSet<long>();
            foreach(var request in Items(timeline.PendingSpawns,"PendingSpawns"))
            {
                Id(request.EncounterId); Id(request.ContentId); Positive(request.Ordinal); Require(request.Ordinal<timeline.NextRequestOrdinal && ordinals.Add(request.Ordinal),"Duplicate/out-of-range spawn request.");
                NonNegative(request.RequestedTick); Require(request.DeadlineTick>=request.RequestedTick,"Invalid spawn deadline.");
                Positive(request.Quantity); Require(request.Remaining>0 && request.Remaining<=request.Quantity,"Invalid spawn remainder.");
                Finite(request.X,request.Y); Positive(request.Width); Positive(request.Height); NonNegative(request.MinimumDistance);
            }
            var specials=new HashSet<string>(StringComparer.Ordinal);
            foreach(var special in Items(timeline.PendingSpecials,"PendingSpecials"))
            { Id(special.EncounterId); Require(specials.Add(special.EncounterId) && Array.IndexOf(timeline.EmittedSpecialIds,special.EncounterId)>=0,"Special request not emitted or duplicated."); OptionalId(special.DelayReasonId); NonNegative(special.RequestedTime); NonNegative(special.StartedTime); Positive(special.Ordinal); Require(special.Ordinal<timeline.NextRequestOrdinal && ordinals.Add(special.Ordinal),"Invalid special ordinal."); }
            foreach(var wave in Items(timeline.WaveClocks)) { Id(wave.ContentId); NonNegative(wave.NextEmissionTime); NonNegative(wave.EmissionOrdinal); }
        }

        private static void ValidateDuel(SessionDuel duel,Graph graph)
        {
            Require(duel!=null,"Missing duel."); Defined(duel.Phase); OptionalId(duel.EncounterId);
            if(duel.Phase!=SessionDuelPhase.None && duel.Phase!=SessionDuelPhase.Released) Id(duel.EncounterId);
            var coordinates=new HashSet<long>();
            foreach(var key in Items(duel.RegionKeys,"Regions")){graph.Region(key.X,key.Y);Require(coordinates.Add(Key(key.X,key.Y)),"Duplicate duel region.");}
            graph.References(duel.ParticipantIds,401); graph.References(duel.SuspendedCommonIds,400); graph.References(duel.ExternalQueue,400);
            foreach(long id in duel.ParticipantIds)Require(id==graph.PlayerId || graph.ActorRoles.ContainsKey(id),"Duel participant is not an actor.");
            foreach(var collection in new[]{duel.SuspendedCommonIds,duel.ExternalQueue})
                foreach(long id in collection)Require(graph.ActorRoles.TryGetValue(id,out var role) && role==SessionActorRole.Common,"Common queue requires a present common actor.");
            var memberships=new HashSet<long>(duel.ParticipantIds);
            foreach(long id in duel.SuspendedCommonIds)Require(memberships.Add(id),"Conflicting duel membership.");
            foreach(long id in duel.ExternalQueue)Require(memberships.Add(id),"Conflicting external queue membership.");
            var segments=new HashSet<string>(StringComparer.Ordinal);
            foreach(var barrier in Items(duel.BarrierState)){Id(barrier.SegmentId);Require(segments.Add(barrier.SegmentId),"Duplicate barrier segment.");Finite(barrier.X,barrier.Y);Positive(barrier.Width);Positive(barrier.Height);}
            foreach(var displaced in Items(duel.DisplacedActors)) { graph.Reference(displaced.EntityId,true); Require(Array.IndexOf(duel.SuspendedCommonIds,displaced.EntityId)>=0,"Displaced actor not suspended."); Finite(displaced.OriginalX,displaced.OriginalY,displaced.OriginalVelocityX,displaced.OriginalVelocityY); }
        }

        private static void ValidateBoss(SessionBoss boss,Graph graph)
        {
            Require(boss!=null,"Missing boss."); graph.Reference(boss.EntityId); Defined(boss.Phase); NonNegative(boss.AbilityIndex); NonNegative(boss.Cycle); NonNegative(boss.RemainingTime); NonNegative(boss.PhaseElapsed); Abilities(boss.Abilities,graph);
            if(boss.EntityId!=0)Require(graph.ActorRoles.TryGetValue(boss.EntityId,out var role) && role==SessionActorRole.Boss,"Boss state does not reference a boss actor.");
            var ids=new HashSet<long>();
            foreach(var refuge in Items(boss.RefugeStates)) { graph.Reference(refuge.EntityId,true);Require(ids.Add(refuge.EntityId),"Duplicate refuge.");Id(refuge.ContentId);Finite(refuge.X,refuge.Y);NonNegative(refuge.Radius);Resource(refuge.Health,refuge.MaxHealth); }
        }
        private static void Abilities(SessionAbility[] abilities,Graph graph)
        {
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var ability in Items(abilities))
            { Id(ability.AbilityId);Require(ids.Add(ability.AbilityId),"Duplicate ability state.");Defined(ability.Phase);graph.AttackOrdinal(ability.AttackOrdinal);graph.Event(ability.NextEventOrdinal);NonNegative(ability.ElapsedTime);NonNegative(ability.RemainingTime);NonNegative(ability.NextEventTime);Finite(ability.TargetX,ability.TargetY,ability.LockedDirectionX,ability.LockedDirectionY);graph.Hits(ability.HitIds); }
        }
        private static void ValidateResult(SessionResult result,RunPhase source)
        {
            Require(result!=null && result.Statistics!=null,"Missing result/statistics."); Defined(result.TransactionPhase); OptionalId(result.TransactionId);
            if(result.TransactionId.Length>0) CanonicalGuid(result.TransactionId);
            if(result.TransactionPhase!=SessionTransactionPhase.None) Require(result.TransactionId.Length>0,"Missing result transaction identity.");
            if(result.Outcome.HasValue) Require(result.Outcome==RunPhase.Won || result.Outcome==RunPhase.Lost || result.Outcome==RunPhase.Abandoned,"Invalid terminal outcome.");
            if(source==RunPhase.Won || source==RunPhase.Lost || source==RunPhase.Abandoned)Require(result.Outcome==source,"Missing/mismatched terminal result.");
            if(source==RunPhase.Results)Require(result.Outcome.HasValue,"Missing results outcome.");
            var stats=result.Statistics; NonNegative(stats.Defeats);NonNegative(stats.ExperienceEarned);NonNegative(stats.QuacksUsed);NonNegative(stats.DamageEvents);NonNegative(stats.ResultReward);NonNegative(stats.DamageDealt);NonNegative(stats.DamageTaken);NonNegative(stats.Duration);
        }

        private sealed class Graph
        {
            private readonly RunSessionSnapshot state;
            private readonly SimulationIdentity identity;
            private readonly HashSet<long> entities=new HashSet<long>(), live=new HashSet<long>();
            public readonly HashSet<long> Regions=new HashSet<long>();
            public readonly Dictionary<long,SessionActorRole> ActorRoles=new Dictionary<long,SessionActorRole>();
            public long PlayerId;
            public Graph(RunSessionSnapshot state,Guid sessionId)
            {
                this.state=state; var records=Items(state.Entities); var ids=new long[records.Length];var owners=new long[records.Length];var targets=new long[records.Length];
                for(int i=0;i<records.Length;i++){var r=records[i];Require(entities.Add(r.EntityId),"Duplicate descriptor.");ids[i]=r.EntityId;owners[i]=r.OwnerEntityId;targets[i]=r.TargetEntityId;}
                // Reuse the identity contract, including ownership-cycle rejection.
                identity=new SimulationIdentity(sessionId,state.NextEntityId,state.NextAttackOrdinal,state.NextEventOrdinal,ids,owners,targets);
            }
            public void Reference(long id,bool required=false) { Require((id==0&&!required)||(id>0&&entities.Contains(id)),"Unresolved logical identity."); }
            public void Live(long id) { Reference(id,true); Require(live.Add(id),"Duplicate live entity."); }
            public void Owner(long id,long owner) { Require(identity.GetOwnerEntityId(id)==owner,"Entity owner differs from descriptor."); }
            public void Relationships(long id,long owner,long target) { Owner(id,owner);Require(identity.GetTargetEntityId(id)==target,"Entity target differs from descriptor."); }
            public void Region(int x,int y) { Require(Regions.Contains(Key(x,y)),"Unrecorded region."); }
            public void AttackOrdinal(long ordinal,bool required=false) { Require(ordinal>=0&&ordinal<state.NextAttackOrdinal&&(!required||ordinal>0),"Invalid attack ordinal."); }
            public void Event(long ordinal) { Require(ordinal>=0&&ordinal<state.NextEventOrdinal,"Invalid event ordinal."); }
            public void Hits(long[] ids) { ValidateCollectionCount("HitIds",Required(ids).LongLength); References(ids,512); }
            public void References(long[] ids,long maximum)
            { Require(Required(ids).LongLength<=maximum,"Excessive identity collection.");var unique=new HashSet<long>();foreach(long id in ids){Reference(id,true);Require(unique.Add(id),"Duplicate identity reference.");} }
        }

        private static long Key(int x,int y) => unchecked(((long)x<<32)|(uint)y);
        private static void Require(bool condition,string message) { if(!condition)throw new ArgumentException(message); }
        private static T[] Required<T>(T[] values) { if(values==null)throw new ArgumentException("Missing collection.");return values; }
        private static T[] Items<T>(T[] values,string category=null) where T:class
        { Required(values);if(category!=null)ValidateCollectionCount(category,values.LongLength);foreach(var item in values)Require(item!=null,"Null collection member.");return values; }
        private static void Strings(string[] values,bool unique)
        { Required(values);var ids=unique?new HashSet<string>(StringComparer.Ordinal):null;foreach(string value in values){Id(value);if(ids!=null)Require(ids.Add(value),"Duplicate identifier.");} }
        private static void Id(string value) { Require(!string.IsNullOrWhiteSpace(value) && Encoding.UTF8.GetByteCount(value)<=128,"Invalid UTF-8 identifier."); }
        private static void OptionalId(string value) { Require(value!=null,"Missing identifier field.");if(value.Length>0)Id(value); }
        private static void CanonicalGuid(string value) { Require(value!=null && Guid.TryParseExact(value,"D",out var id) && id!=Guid.Empty,"Invalid canonical identity."); }
        private static void Defined<T>(T value) where T:struct { Require(Enum.IsDefined(typeof(T),value),"Unknown enum value."); }
        private static void Finite(params double[] values) { foreach(double value in values)Require(!double.IsNaN(value)&&!double.IsInfinity(value),"Non-finite saved value."); }
        private static void NonNegative(double value) { Finite(value);Require(value>=0,"Negative saved value."); }
        private static void NonNegative(long value) { Require(value>=0,"Negative saved integer."); }
        private static void Positive(double value) { Finite(value);Require(value>0,"Non-positive saved value."); }
        private static void Positive(long value) { Require(value>0,"Non-positive saved integer."); }
        private static void Resource(double value,double maximum) { NonNegative(value);Positive(maximum);Require(value<=maximum,"Saved resource exceeds its maximum."); }
    }
}
