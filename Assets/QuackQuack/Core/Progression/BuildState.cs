using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using QuackQuack.Core.Run;

namespace QuackQuack.Core.Progression
{
    public enum BuildChangeKind { WeaponAcquired, PassiveAcquired, WeaponUpgraded, PassiveUpgraded, WeaponEvolved }

    public readonly struct BuildChange
    {
        public BuildChangeKind Kind { get; }
        public string ItemId { get; }
        public string PreviousId { get; }
        public int Level { get; }
        public BuildChange(BuildChangeKind kind, string itemId, int level, string previousId = null)
        { Kind = kind; ItemId = itemId; Level = level; PreviousId = previousId; }
    }

    // Runtime state only. Callers resolve content IDs and evolution recipes before applying them.
    public sealed class BuildState
    {
        // Compatibility for the legacy, unreserved build and existing bounded buffers.
        // New rules must query the build's weapon capacity or the passive capacity.
        public const int SlotLimit = 6;
        public const int AdditionalWeaponCapacity = 3;
        public const int PassiveCapacity = 6;
        public const int WeaponMaxLevel = 5;
        private readonly Dictionary<string, int> weapons = new Dictionary<string, int>(SlotLimit, StringComparer.Ordinal);
        private readonly Dictionary<string, int> passives = new Dictionary<string, int>(PassiveCapacity, StringComparer.Ordinal);
        private readonly Dictionary<string, string> evolutions = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> evolvedResults = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<BuildChange> history = new List<BuildChange>();
        public IReadOnlyDictionary<string, int> Weapons { get; }
        public IReadOnlyDictionary<string, int> Passives { get; }
        public IReadOnlyDictionary<string, string> Evolutions { get; }
        public IReadOnlyList<BuildChange> History { get; }
        public string PrimaryWeaponId { get; private set; }
        public int WeaponCapacity { get; } = SlotLimit;
        public int RerollsRemaining { get; private set; } = 2;
        public int BanishRemaining { get; private set; } = 1;

        public BuildState()
        {
            Weapons = new ReadOnlyDictionary<string, int>(weapons);
            Passives = new ReadOnlyDictionary<string, int>(passives);
            Evolutions = new ReadOnlyDictionary<string, string>(evolutions);
            History = history.AsReadOnly();
        }

        // Explicit opt-in; production composition adopts this constructor in T019.
        public BuildState(string primaryWeaponId) : this()
        {
            if (!ValidId(primaryWeaponId)) throw new ArgumentException("A primary weapon ID is required.", nameof(primaryWeaponId));
            WeaponCapacity = 1 + AdditionalWeaponCapacity;
            PrimaryWeaponId = primaryWeaponId;
            TryAddWeapon(primaryWeaponId);
        }

        public bool CanAddWeapon(string id) => ValidId(id) && weapons.Count < WeaponCapacity &&
            !weapons.ContainsKey(id) && !evolutions.ContainsKey(id);

        public bool CanAddPassive(string id) => ValidId(id) && passives.Count < PassiveCapacity && !passives.ContainsKey(id);

        public bool TryAddWeapon(string id)
        {
            if (!CanAddWeapon(id)) return false;
            weapons.Add(id, 1);
            history.Add(new BuildChange(BuildChangeKind.WeaponAcquired, id, 1));
            return true;
        }

        public bool TryAddPassive(string id)
        {
            if (!CanAddPassive(id)) return false;
            passives.Add(id, 1);
            history.Add(new BuildChange(BuildChangeKind.PassiveAcquired, id, 1));
            return true;
        }

        public bool TryUpgradeWeapon(string id)
        {
            if (!ValidId(id) || !weapons.TryGetValue(id, out int level) || level >= WeaponMaxLevel || evolvedResults.Contains(id)) return false;
            weapons[id] = level + 1;
            history.Add(new BuildChange(BuildChangeKind.WeaponUpgraded, id, level + 1));
            return true;
        }

        // Passive maximum comes from its validated authored definition, not a weapon constant.
        public bool TryUpgradePassive(string id, int maxLevel)
        {
            if (!ValidId(id) || maxLevel <= 0 || !passives.TryGetValue(id, out int level) || level >= maxLevel) return false;
            passives[id] = level + 1;
            history.Add(new BuildChange(BuildChangeKind.PassiveUpgraded, id, level + 1));
            return true;
        }

        public bool TryUseReroll()
        {
            if (RerollsRemaining == 0) return false;
            RerollsRemaining--;
            return true;
        }

        public bool TryUseBanish()
        {
            if (BanishRemaining == 0) return false;
            BanishRemaining--;
            return true;
        }

        public bool TryEvolveWeapon(string baseId, string requiredPassiveId, string resultId)
        {
            if (!ValidId(baseId) || !ValidId(requiredPassiveId) || !ValidId(resultId) ||
                !weapons.TryGetValue(baseId, out int level) || level != WeaponMaxLevel ||
                !passives.ContainsKey(requiredPassiveId) || weapons.ContainsKey(resultId) ||
                evolutions.ContainsKey(baseId) || evolutions.ContainsKey(resultId) || evolvedResults.Contains(baseId)) return false;
            weapons.Remove(baseId);
            // An evolved weapon is the completed form, retaining the max-level slot.
            weapons.Add(resultId, WeaponMaxLevel);
            evolutions.Add(baseId, resultId);
            evolvedResults.Add(resultId);
            if (PrimaryWeaponId == baseId) PrimaryWeaponId = resultId;
            history.Add(new BuildChange(BuildChangeKind.WeaponEvolved, resultId, WeaponMaxLevel, baseId));
            return true;
        }

        private static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id);
        public SessionBuild Export()
        {
            return new SessionBuild {PrimaryWeaponId=PrimaryWeaponId??"",RerollsRemaining=RerollsRemaining,BanishesRemaining=BanishRemaining,
                Weapons=weapons.Select(p=>new SessionItem{ContentId=p.Key,Level=p.Value}).ToArray(),
                Passives=passives.Select(p=>new SessionItem{ContentId=p.Key,Level=p.Value}).ToArray(),
                Evolutions=evolutions.Select(p=>new SessionEvolution{SourceWeaponId=p.Key,ResultWeaponId=p.Value,IsPrimary=p.Value==PrimaryWeaponId}).ToArray(),
                Changes=history.Select(c=>new SessionBuildChange{Kind=c.Kind,ItemId=c.ItemId,PreviousId=c.PreviousId??"",Level=c.Level}).ToArray()};
        }
        public static BuildState Restore(SessionBuild saved)
        {
            SnapshotValue.Require(saved!=null&&saved.Weapons!=null&&saved.Passives!=null&&saved.Evolutions!=null&&saved.Changes!=null,"Missing build.");
            SnapshotValue.Require(saved.Weapons.Length>0&&saved.Weapons.Length<=4&&saved.Passives.Length<=PassiveCapacity&&saved.Changes.Length<=1024,"Invalid build size.");
            var result=new BuildState(saved.PrimaryWeaponId);result.weapons.Clear();result.history.Clear();
            foreach(var item in saved.Weapons){SnapshotValue.Require(item!=null&&ValidId(item.ContentId)&&item.Level>=1&&item.Level<=5,"Invalid weapon.");result.weapons.Add(item.ContentId,item.Level);}
            foreach(var item in saved.Passives){SnapshotValue.Require(item!=null&&ValidId(item.ContentId)&&item.Level>=1&&item.Level<=5&&!result.weapons.ContainsKey(item.ContentId),"Invalid passive.");result.passives.Add(item.ContentId,item.Level);}
            SnapshotValue.Require(result.weapons.ContainsKey(saved.PrimaryWeaponId),"Missing reserved primary.");
            foreach(var e in saved.Evolutions)
            {
                SnapshotValue.Require(e!=null&&ValidId(e.SourceWeaponId)&&!result.weapons.ContainsKey(e.SourceWeaponId)&&result.weapons.TryGetValue(e.ResultWeaponId,out int level)&&level==5,"Invalid evolution.");
                result.evolutions.Add(e.SourceWeaponId,e.ResultWeaponId);SnapshotValue.Require(result.evolvedResults.Add(e.ResultWeaponId),"Duplicate evolution result.");
                SnapshotValue.Require(e.IsPrimary==(e.ResultWeaponId==saved.PrimaryWeaponId),"Invalid primary evolution flag.");
            }
            foreach(var c in saved.Changes)
            {
                SnapshotValue.Require(c!=null&&Enum.IsDefined(typeof(BuildChangeKind),c.Kind)&&ValidId(c.ItemId)&&c.Level>=1&&c.Level<=5,"Invalid build history.");
                result.history.Add(new BuildChange(c.Kind,c.ItemId,c.Level,string.IsNullOrEmpty(c.PreviousId)?null:c.PreviousId));
            }
            result.RerollsRemaining=SnapshotValue.Int(saved.RerollsRemaining);result.BanishRemaining=SnapshotValue.Int(saved.BanishesRemaining);
            SnapshotValue.Require(result.RerollsRemaining<=2&&result.BanishRemaining<=1,"Invalid upgrade resources.");return result;
        }
    }
}
