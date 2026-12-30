using System;
using System.Collections.Generic;
using QuackQuack.Content.Passives;
using QuackQuack.Content.Characters;
using QuackQuack.Core.Combat;
using QuackQuack.Content.Weapons;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using System.Linq;

namespace QuackQuack.Systems.Upgrades
{
    public sealed class UpgradeOffer
    {
        public string OfferId { get; }
        public IReadOnlyList<string> Choices { get; }
        public bool IsClosed { get; }
        internal UpgradeOffer(string id, List<string> choices, bool closed = false)
        { OfferId = id; Choices = choices.AsReadOnly(); IsClosed = closed; }
        internal UpgradeOffer Close() => new UpgradeOffer(OfferId, new List<string>(Choices), true);
    }

    public sealed class UpgradeSystem : IDisposable
    {
        private readonly BuildState build;
        private readonly Dictionary<string, UpgradeOffer> offers = new Dictionary<string, UpgradeOffer>(StringComparer.Ordinal);
        private readonly HashSet<string> banished = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> confirmed = new List<string>();
        private readonly Dictionary<string, WeaponDefinition> weapons = new Dictionary<string, WeaponDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, PassiveDefinition> passives = new Dictionary<string, PassiveDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, EvolutionDefinition> evolutions = new Dictionary<string, EvolutionDefinition>(StringComparer.Ordinal);
        private readonly HashSet<string> evolutionResults = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> catalogIds = new List<string>();
        private string[] candidates = Array.Empty<string>();
        private readonly RandomStream random;
        public RandomStreamState ExportRandomState() => random.ExportState();
        private long sequence;
        private bool catalogBound, disposed;
        private RunState run;
        private ExperienceState experience;
        private string[] levelCandidates;
        private int pendingLevels;
        private readonly List<SessionChoice> resolutions=new List<SessionChoice>();
        private readonly float[] passiveBonuses = new float[6];
        private int attributeHistory = -1;
        public int Experience => experience == null ? 0 : experience.Experience;
        public int Level => experience == null ? 1 : experience.Level;
        public ProgressSnapshot Progress => experience == null ? default : experience.Progress;
        public int PendingLevels => pendingLevels;
        public bool CanCollectExperience => !disposed && experience != null && run != null && run.IsSimulating;
        public BuildState Build => build;
        public UpgradeOffer CurrentOffer { get; private set; }
        public IReadOnlyList<string> ConfirmedChoices { get; }
        public int RerollsRemaining => build.RerollsRemaining;
        public int BanishRemaining => build.BanishRemaining;
        public event Action<UpgradeOffer> OfferChanged;
        public event Action<string> OfferResolved;
        public event Action<UpgradeConfirmation> ChoiceConfirmed;

        private void RefreshPassiveBonuses()
        {
            if (disposed) throw new ObjectDisposedException(nameof(UpgradeSystem));
            if (attributeHistory == build.History.Count) return;
            Array.Clear(passiveBonuses, 0, passiveBonuses.Length);
            foreach (var entry in build.Passives)
            {
                if (!passives.TryGetValue(entry.Key, out var definition))
                    throw new InvalidOperationException("Build passive is absent from the bound catalog: " + entry.Key);
                passiveBonuses[(int)definition.Attribute] += definition.GetModifier(entry.Value);
            }
            attributeHistory = build.History.Count;
        }

        public EffectiveAttributes ResolveWeaponAttributes(WeaponDefinition definition, int level,
            TerrainType terrain, RelicLoadout relics)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            RefreshPassiveBonuses();
            return ResolveWeapon(definition, level, terrain, relics, passiveBonuses);
        }

        public float GetPassiveBonus(PassiveAttribute attribute)
        {
            if (!Enum.IsDefined(typeof(PassiveAttribute), attribute)) throw new ArgumentOutOfRangeException(nameof(attribute));
            RefreshPassiveBonuses();
            return passiveBonuses[(int)attribute];
        }

        // Occasional UI projection; never edits the owned build or authored definitions.
        public EffectiveAttributes PreviewWeaponAttributes(WeaponDefinition definition, int level, TerrainType terrain,
            RelicLoadout relics, string passiveId, int proposedLevel)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            RefreshPassiveBonuses();
            if (!passives.TryGetValue(passiveId, out var passive)) throw new ArgumentException("Unknown passive.", nameof(passiveId));
            build.Passives.TryGetValue(passiveId, out int current);
            var proposed = (float[])passiveBonuses.Clone();
            proposed[(int)passive.Attribute] += passive.GetModifier(proposedLevel) - passive.GetModifier(current);
            return ResolveWeapon(definition, level, terrain, relics, proposed);
        }

        private static EffectiveAttributes ResolveWeapon(WeaponDefinition definition, int level, TerrainType terrain,
            RelicLoadout relics, float[] bonuses)
        {
            var stats = definition.GetLevel(level, terrain);
            // Neutral player bases are unused by this weapon-only consumer.
            return EffectiveAttributes.Resolve(stats.Damage, stats.Cooldown, 1, 1, 0,
                stats.Range, stats.AreaRadius, definition.HitRadius, definition.ProjectileSpeed,
                definition.Behavior == WeaponBehavior.Bubbles, bonuses, relics, terrain);
        }

        public EffectiveAttributes ResolvePlayerAttributes(CharacterDefinition definition,
            TerrainType terrain, RelicLoadout relics)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            RefreshPassiveBonuses();
            var quack = definition.Quack;
            var policy=definition.PrimaryAttackPolicy;
            return EffectiveAttributes.ResolvePlayer(terrain == TerrainType.Water ? definition.WaterSpeed : definition.LandSpeed,
                policy!=null?policy.Capacity:quack.Capacity,
                terrain==TerrainType.Water?(policy!=null?policy.WaterRecovery:quack.WaterRecovery):(policy!=null?policy.LandRecovery:quack.LandRecovery),
                passiveBonuses, relics, terrain);
        }

        // Prefiltered-ID boundary, also usable before authored catalogs exist.
        public UpgradeSystem(int seed) : this(seed, new BuildState()) { }
        public UpgradeSystem(int seed, BuildState build) : this(new RandomStream(seed, "offers"), build) { }
        public UpgradeSystem(RandomStream random, BuildState build)
        {
            this.build = build ?? throw new ArgumentNullException(nameof(build));
            if (random == null || random.StreamId != "offers") throw new ArgumentException("An offers random stream is required.", nameof(random));
            this.random = random;
            ConfirmedChoices = confirmed.AsReadOnly();
        }

        public UpgradeSystem(int seed, BuildState build, IEnumerable<WeaponDefinition> weapons,
            IEnumerable<PassiveDefinition> passives, IEnumerable<EvolutionDefinition> evolutions)
            : this(new RandomStream(seed, "offers"), build, weapons, passives, evolutions) { }

        public UpgradeSystem(RandomStream random, BuildState build, IEnumerable<WeaponDefinition> weapons,
            IEnumerable<PassiveDefinition> passives, IEnumerable<EvolutionDefinition> evolutions) : this(random, build)
        {
            if (weapons == null || passives == null || evolutions == null) throw new ArgumentNullException("catalog");
            var weaponList = new List<WeaponDefinition>(weapons);
            var passiveList = new List<PassiveDefinition>(passives);
            var evolutionList = new List<EvolutionDefinition>(evolutions);
            if (!WeaponDefinition.IsValidCatalog(weaponList, passiveList, out var reason) ||
                (evolutionList.Count > 0 && !EvolutionDefinition.IsValidCatalog(evolutionList, weaponList, passiveList, out reason)))
                throw new ArgumentException(reason);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var weapon in weaponList) { AddCatalogId(weapon.Id, ids); this.weapons.Add(weapon.Id, weapon); }
            foreach (var passive in passiveList) { AddCatalogId(passive.Id, ids); this.passives.Add(passive.Id, passive); }
            foreach (var evolution in evolutionList)
            {
                AddCatalogId(evolution.Id, ids);
                this.evolutions.Add(evolution.Id, evolution);
                evolutionResults.Add(evolution.ResultWeapon.Id);
            }
            // Also exclude result weapons declared by links if recipes are supplied separately later.
            foreach (var weapon in weaponList)
                if (!string.IsNullOrEmpty(weapon.EvolutionWeaponId)) evolutionResults.Add(weapon.EvolutionWeaponId);
            catalogBound = true;
        }

        private void AddCatalogId(string id, HashSet<string> ids)
        {
            if (!ids.Add(id)) throw new ArgumentException("Choice IDs must be unique across all content categories: " + id);
            catalogIds.Add(id);
        }

        public void BindRun(RunState state)
        {
            if (disposed || run != null || CurrentOffer != null) throw new InvalidOperationException("Bind the run once before opening offers.");
            run = state ?? throw new ArgumentNullException(nameof(state));
        }

        public void InitializeProgression(RunState state, int[] cumulativeThresholds, string[] eligibleIds)
        {
            if (disposed || experience != null || offers.Count != 0) throw new InvalidOperationException("Initialize XP once before opening offers.");
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (eligibleIds == null) throw new ArgumentNullException(nameof(eligibleIds));
            if (run != null && !ReferenceEquals(run, state)) throw new InvalidOperationException("Progression must share the bound run.");
            var validated = new ExperienceState(cumulativeThresholds);
            if (run == null) BindRun(state);
            levelCandidates = (string[])eligibleIds.Clone();
            experience = validated;
        }

        public bool TryCollectExperience(int amount)
        {
            if (!CanCollectExperience || !experience.TryAdd(amount, out int gained)) return false;
            pendingLevels += gained;
            OpenPendingLevels();
            return true;
        }

        private void OpenPendingLevels()
        {
            while (!disposed && CanSelect() && pendingLevels > 0 && (CurrentOffer == null || CurrentOffer.IsClosed))
            {
                pendingLevels--;
                if (GenerateOffer(NextId(), levelCandidates) != null) break;
            }
        }

        public UpgradeOffer GenerateOffer(string offerId) => GenerateOffer(offerId, catalogIds.ToArray());

        public UpgradeOffer GenerateOffer(string offerId, string[] eligibleIds)
        {
            if (disposed || string.IsNullOrWhiteSpace(offerId)) return null;
            if (offers.TryGetValue(offerId, out var previous)) return previous;
            if (!CanSelect()) return null;
            if (CurrentOffer != null && !CurrentOffer.IsClosed) return CurrentOffer;
            candidates = eligibleIds == null ? Array.Empty<string>() : (string[])eligibleIds.Clone();
            var choices = SelectChoices();
            if (run != null && run.IsSimulating) run.TryTransition(RunPhase.ChoosingUpgrade);
            return Publish(offerId, choices);
        }

        public bool TryConfirm(string offerId, string choiceId)
        {
            if (!IsOpen(offerId) || !IsOffered(choiceId) || !Eligible(choiceId)) return false;
            if (catalogBound && !Apply(choiceId)) return false;
            confirmed.Add(choiceId);
            Resolve(new UpgradeConfirmation(offerId, choiceId, evolutions.ContainsKey(choiceId)));
            return true;
        }

        public bool TrySkip(string offerId)
        {
            if (!IsOpen(offerId)) return false;
            Resolve();
            return true;
        }

        public bool TryReroll(string offerId)
        {
            if (!IsOpen(offerId) || RerollsRemaining == 0) return false;
            var choices = SelectChoices();
            if (choices.Count == 0 || !build.TryUseReroll()) return false;
            CloseCurrent();
            Publish(NextId(), choices);
            return true;
        }

        public bool TryBanish(string offerId, string choiceId)
        {
            if (!IsOpen(offerId) || !IsOffered(choiceId) || BanishRemaining == 0 || !build.TryUseBanish()) return false;
            banished.Add(choiceId);
            var choices = SelectChoices();
            if (choices.Count == 0) Resolve(banishedOut:true);
            else { CloseCurrent(); Publish(NextId(), choices); }
            return true;
        }

        private bool CanSelect() => run == null || run.IsSimulating || run.Phase == RunPhase.ChoosingUpgrade;
        private bool IsOpen(string id) => !disposed && CanSelect() && id != null && CurrentOffer != null && !CurrentOffer.IsClosed && CurrentOffer.OfferId == id;
        private bool IsOffered(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            foreach (string choice in CurrentOffer.Choices) if (choice == id) return true;
            return false;
        }

        private bool Eligible(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || banished.Contains(id)) return false;
            if (!catalogBound) return true;
            if (weapons.ContainsKey(id))
            {
                if (evolutionResults.Contains(id) || build.Evolutions.ContainsKey(id)) return false;
                return build.Weapons.TryGetValue(id, out int level) ? level < BuildState.WeaponMaxLevel : build.CanAddWeapon(id);
            }
            if (passives.TryGetValue(id, out var passive))
                return build.Passives.TryGetValue(id, out int level) ? level < passive.MaxLevel : build.CanAddPassive(id);
            if (evolutions.TryGetValue(id, out var evolution))
                return build.Weapons.TryGetValue(evolution.BaseWeapon.Id, out int level) &&
                    evolution.CanEvolve(evolution.BaseWeapon.Id, level, build.Passives.Keys) && !build.Weapons.ContainsKey(evolution.ResultWeapon.Id);
            return false;
        }

        private bool Apply(string id)
        {
            if (weapons.ContainsKey(id)) return build.Weapons.ContainsKey(id) ? build.TryUpgradeWeapon(id) : build.TryAddWeapon(id);
            if (passives.TryGetValue(id, out var passive))
                return build.Passives.ContainsKey(id) ? build.TryUpgradePassive(id, passive.MaxLevel) : build.TryAddPassive(id);
            var evolution = evolutions[id];
            return build.TryEvolveWeapon(evolution.BaseWeapon.Id, evolution.RequiredPassive.Id, evolution.ResultWeapon.Id);
        }

        private List<string> SelectChoices()
        {
            var eligible = new List<string>();
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in candidates) if (Eligible(id) && unique.Add(id)) eligible.Add(id);
            for (int i = eligible.Count - 1; i > 0; i--)
            {
                int other = random.NextInt(i + 1);
                string value = eligible[i]; eligible[i] = eligible[other]; eligible[other] = value;
            }
            if (eligible.Count > 3) eligible.RemoveRange(3, eligible.Count - 3);
            return eligible;
        }

        private string NextId()
        {
            string id;
            do { id = "upgrade-" + (++sequence); } while (offers.ContainsKey(id));
            return id;
        }
        private UpgradeOffer Publish(string id, List<string> choices)
        {
            CurrentOffer = new UpgradeOffer(id, choices);
            offers.Add(id, CurrentOffer);
            OfferChanged?.Invoke(CurrentOffer);
            return CurrentOffer;
        }
        private void CloseCurrent()
        {
            CurrentOffer = CurrentOffer.Close();
            offers[CurrentOffer.OfferId] = CurrentOffer;
        }
        private void Resolve(UpgradeConfirmation? confirmation = null,bool banishedOut=false)
        {
            resolutions.Add(new SessionChoice{OfferId=CurrentOffer.OfferId,ContentId=confirmation.HasValue?confirmation.Value.ChoiceId:"",
                Skipped=!confirmation.HasValue,BanishedOut=banishedOut,Ordinal=resolutions.Count==0?1:checked(resolutions[resolutions.Count-1].Ordinal+1)});
            CloseCurrent();
            string resolvedId = CurrentOffer.OfferId;
            try
            {
                if (confirmation.HasValue) ChoiceConfirmed?.Invoke(confirmation.Value);
                OfferResolved?.Invoke(resolvedId);
            }
            finally
            {
                OpenPendingLevels();
                if (run != null && run.Phase == RunPhase.ChoosingUpgrade && (CurrentOffer == null || CurrentOffer.IsClosed))
                    run.TryResume();
            }
        }
        public void Dispose() { disposed = true; OfferChanged = null; OfferResolved = null; ChoiceConfirmed = null; }

        private string[] SnapshotCandidates(IEnumerable<string> source) => (source??Array.Empty<string>()).Where(id=>id!=null&&
            (weapons.ContainsKey(id)||passives.ContainsKey(id)||evolutions.ContainsKey(id))).Distinct(StringComparer.Ordinal).ToArray();
        private static SessionOffer SaveOffer(UpgradeOffer o)=>o==null?null:new SessionOffer{OfferId=o.OfferId,Candidates=o.Choices.ToArray(),IsClosed=o.IsClosed};
        public void ExportSnapshot(RunSessionSnapshot target)
        {
            if(disposed||!catalogBound)throw new InvalidOperationException("A live catalog-bound upgrade system is required.");
            var saved=build.Export();
            foreach(var e in saved.Evolutions)e.EvolutionId=evolutions.Values.Single(r=>r.BaseWeapon.Id==e.SourceWeaponId&&r.ResultWeapon.Id==e.ResultWeaponId).Id;
            saved.ChoiceHistory=resolutions.Select(c=>new SessionChoice{OfferId=c.OfferId,ContentId=c.ContentId,Skipped=c.Skipped,Automatic=c.Automatic,BanishedOut=c.BanishedOut,Ordinal=c.Ordinal}).ToArray();
            saved.SkipsUsed=resolutions.Count(c=>c.Skipped&&!c.BanishedOut);target.Build=saved;
            target.Progression=new SessionProgression{HasExperienceState=experience!=null,Experience=Experience,Level=Level,
                ExperienceThresholds=experience==null?Array.Empty<long>():experience.ExportThresholds().Select(x=>(long)x).ToArray(),
                NextOfferOrdinal=checked(sequence+1),CurrentOfferId=CurrentOffer?.OfferId??"",OpenOffer=CurrentOffer!=null&&!CurrentOffer.IsClosed?SaveOffer(CurrentOffer):null,
                ClosedOffers=offers.Values.Where(o=>o.IsClosed).Select(SaveOffer).ToArray(),
                PendingLevels=Enumerable.Range(Level-pendingLevels+1,pendingLevels).Select(x=>(long)x).ToArray(),
                CandidateIds=SnapshotCandidates(candidates),LevelCandidateIds=SnapshotCandidates(levelCandidates),
                BanishedIds=banished.ToArray(),ConfirmedOfferIds=resolutions.Where(c=>!c.Skipped).Select(c=>c.OfferId).ToArray()};
        }
        public static UpgradeSystem RestoreSnapshot(RunSessionSnapshot source,RandomStream random,RunState run,
            IEnumerable<WeaponDefinition> weapons,IEnumerable<PassiveDefinition> passives,IEnumerable<EvolutionDefinition> evolutions)
        {
            if(source==null||random==null||run==null)throw new ArgumentNullException();
            var b=BuildState.Restore(source.Build);var p=source.Progression;
            SnapshotValue.Require(p!=null&&p.UpgradeMode==SessionUpgradeMode.Manual&&p.NextOfferOrdinal>0&&p.PendingLevels!=null&&p.PendingLevels.Length<=1024,"Invalid saved progression.");
            var result=new UpgradeSystem(random,b,weapons,passives,evolutions);
            bool Known(string id)=>id!=null&&(result.weapons.ContainsKey(id)||result.passives.ContainsKey(id)||result.evolutions.ContainsKey(id));
            foreach(var w in b.Weapons)SnapshotValue.Require(result.weapons.TryGetValue(w.Key,out var d)&&w.Value<=d.LevelCount,"Unknown saved weapon.");
            foreach(var v in b.Passives)SnapshotValue.Require(result.passives.TryGetValue(v.Key,out var d)&&v.Value<=d.MaxLevel,"Unknown saved passive.");
            foreach(var e in source.Build.Evolutions)SnapshotValue.Require(result.evolutions.TryGetValue(e.EvolutionId,out var d)&&d.BaseWeapon.Id==e.SourceWeaponId&&d.ResultWeapon.Id==e.ResultWeaponId&&b.Passives.ContainsKey(d.RequiredPassive.Id),"Incompatible saved evolution.");
            foreach(var recipe in result.evolutions.Values)
                if(b.Weapons.ContainsKey(recipe.ResultWeapon.Id))SnapshotValue.Require(b.Evolutions.TryGetValue(recipe.BaseWeapon.Id,out var evolved)&&evolved==recipe.ResultWeapon.Id,"Missing evolution origin.");
            foreach(var c in source.Build.Changes)SnapshotValue.Require(Known(c.ItemId)&&(c.Kind!=BuildChangeKind.WeaponEvolved||Known(c.PreviousId)),"Unknown build history item.");
            result.BindRun(run);
            if(p.HasExperienceState)result.experience=ExperienceState.Restore(p.ExperienceThresholds.Select(SnapshotValue.Int).ToArray(),SnapshotValue.Int(p.Experience),SnapshotValue.Int(p.Level));
            else SnapshotValue.Require(p.Experience==0&&p.Level==1&&p.ExperienceThresholds.Length==0&&p.PendingLevels.Length==0,"Uninitialized XP contains state.");
            result.pendingLevels=p.PendingLevels.Length;
            for(int i=0;i<p.PendingLevels.Length;i++)SnapshotValue.Require(p.PendingLevels[i]==p.Level-p.PendingLevels.Length+i+1,"Invalid pending level order.");
            result.sequence=p.NextOfferOrdinal-1;result.levelCandidates=(string[])p.LevelCandidateIds.Clone();result.candidates=(string[])p.CandidateIds.Clone();
            foreach(var id in result.levelCandidates.Concat(result.candidates).Concat(p.BanishedIds))SnapshotValue.Require(Known(id),"Unknown progression candidate.");
            foreach(var id in p.BanishedIds)SnapshotValue.Require(result.banished.Add(id),"Duplicate banished item.");
            void AddOffer(SessionOffer o,bool closed)
            {
                SnapshotValue.Require(o!=null&&!string.IsNullOrWhiteSpace(o.OfferId)&&o.IsClosed==closed&&o.Candidates!=null&&o.Candidates.Length<=3&&o.Candidates.Distinct().Count()==o.Candidates.Length&&o.Candidates.All(Known),"Invalid saved offer.");
                if(!closed)SnapshotValue.Require(o.Candidates.All(result.Eligible),"Ineligible open offer.");
                result.offers.Add(o.OfferId,new UpgradeOffer(o.OfferId,o.Candidates.ToList(),closed));
            }
            foreach(var o in p.ClosedOffers)AddOffer(o,true);if(p.OpenOffer!=null)AddOffer(p.OpenOffer,false);
            if(p.CurrentOfferId.Length>0){SnapshotValue.Require(result.offers.TryGetValue(p.CurrentOfferId,out var current),"Missing current offer.");result.CurrentOffer=current;}
            SnapshotValue.Require((p.OpenOffer==null)==(result.CurrentOffer==null||result.CurrentOffer.IsClosed),"Current/open offer mismatch.");
            var resolved=new HashSet<string>();long ordinal=0;
            foreach(var c in source.Build.ChoiceHistory)
            {
                SnapshotValue.Require(c!=null&&c.Ordinal>ordinal&&resolved.Add(c.OfferId)&&result.offers.TryGetValue(c.OfferId,out var o)&&o.IsClosed&&
                    !c.Automatic&&c.Skipped==string.IsNullOrEmpty(c.ContentId)&&(!c.BanishedOut||c.Skipped)&&(c.Skipped||o.Choices.Contains(c.ContentId)),"Invalid resolution history.");
                ordinal=c.Ordinal;result.resolutions.Add(new SessionChoice{OfferId=c.OfferId,ContentId=c.ContentId,Skipped=c.Skipped,BanishedOut=c.BanishedOut,Ordinal=c.Ordinal});
                if(!c.Skipped)result.confirmed.Add(c.ContentId);
            }
            SnapshotValue.Require(p.ConfirmedOfferIds.SequenceEqual(result.resolutions.Where(c=>!c.Skipped).Select(c=>c.OfferId))&&source.Build.SkipsUsed==result.resolutions.Count(c=>c.Skipped&&!c.BanishedOut),"Resolution counters disagree.");
            return result;
        }
    }
}
