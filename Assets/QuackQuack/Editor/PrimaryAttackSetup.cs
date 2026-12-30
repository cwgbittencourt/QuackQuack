using System;
using System.IO;
using System.Linq;
using QuackQuack.Content.Catalogs;
using QuackQuack.Content.Characters;
using QuackQuack.Content.Passives;
using QuackQuack.Content.Relics;
using QuackQuack.Content.Weapons;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;
using UnityEditor;
using UnityEngine;

namespace QuackQuack.Editor
{
    public static class PrimaryAttackSetup
    {
        public const string PolicyPath="Assets/QuackQuack/Content/Weapons/PrimaryAttackPolicy.asset";
        public const string CharacterPath="Assets/QuackQuack/Content/Characters/Pato.asset";
        public const string BuildCatalogPath="Assets/QuackQuack/Content/Catalogs/PrototypeBuildCatalog.asset";
        public const string RelicCatalogPath="Assets/QuackQuack/Content/Relics/PrototypeRelicCatalog.asset";
        public const float ReferenceStep=0.02f;

        // Creates a candidate only. Calling this does not bind it or change existing weapon/character assets.
        [MenuItem("QuackQuack/003/Create primary policy candidate")]
        public static void CreateCandidate()
        {
            var policy=CreateOrLoadCandidate(PolicyPath);
            var report=Analyze(policy,Load<PrototypeBuildCatalog>(BuildCatalogPath),Load<PrototypeRelicCatalog>(RelicCatalogPath));
            Directory.CreateDirectory("Logs/003/T016");
            File.WriteAllText("Logs/003/T016/candidate-balance.json",JsonUtility.ToJson(report,true));
            if(report.UnsafeCases!=0)throw new InvalidOperationException("Candidate neutralizes the sequence penalty in the current catalog.");
            if(!policy.SupportsPenaltyEnvelope(report.MaximumCapacity,report.MaximumRecovery,report.SlowestCooldown,ReferenceStep,out var reason))throw new InvalidOperationException(reason);
            Debug.Log("PRIMARY_CANDIDATE_READY cases="+report.Cases+" extraRecovery="+report.MinimumExtraRecoveryAfterCooldown);
        }
        public static PrimaryAttackPolicyDefinition CreateOrLoadCandidate(string path)
        {
            if(string.IsNullOrWhiteSpace(path)||!path.StartsWith("Assets/",StringComparison.Ordinal)||!path.EndsWith(".asset",StringComparison.Ordinal)||path.Contains(".."))
                throw new ArgumentException("An asset path below Assets is required.",nameof(path));
            var existing=AssetDatabase.LoadMainAssetAtPath(path);
            if(existing!=null)
            {
                if(!(existing is PrimaryAttackPolicyDefinition policy))throw new InvalidOperationException("Refusing to replace another asset type.");
                if(!policy.IsValid(out var reason))throw new InvalidOperationException(reason);
                return policy; // Preserve GUID and deliberate author edits; no silent reset to defaults.
            }
            if(!AssetDatabase.IsValidFolder(Path.GetDirectoryName(path).Replace('\\','/')))throw new ArgumentException("Create the asset folder with Unity first.",nameof(path));
            var created=ScriptableObject.CreateInstance<PrimaryAttackPolicyDefinition>();
            try
            {
                ConfigureCandidate(created);AssetDatabase.CreateAsset(created,path);AssetDatabase.SaveAssetIfDirty(created);return created;
            }
            catch {if(!AssetDatabase.Contains(created))UnityEngine.Object.DestroyImmediate(created);throw;}
        }
        public static void ConfigureCandidate(PrimaryAttackPolicyDefinition policy)
        {
            if(policy==null)throw new ArgumentNullException(nameof(policy));
            var catalog=Load<PrototypeBuildCatalog>(BuildCatalogPath);
            var source=catalog.Weapons.Single(w=>w.Id=="quack-frontal");
            var recipe=catalog.Evolutions.Single(e=>e.BaseWeapon==source);
            var data=new SerializedObject(policy);
            data.FindProperty("id").stringValue="primary-quack-policy";data.FindProperty("displayName").stringValue="Principal manual do Pato";
            data.FindProperty("weapon").objectReferenceValue=source;data.FindProperty("evolutionWeapon").objectReferenceValue=recipe.ResultWeapon;
            Set(data,"capacity",100);Set(data,"cost",40);Set(data,"cooldown",0.3f);Set(data,"landRecovery",12);Set(data,"waterRecovery",24);
            Set(data,"push",2);Set(data,"interruption",0.6f);Set(data,"fullMultiplier",2);Set(data,"reflectionSpeed",7);
            Set(data,"recoveryThreshold",0.75f);data.ApplyModifiedPropertiesWithoutUndo();
            if(!policy.IsValid(out var reason))throw new InvalidOperationException(reason);
        }

        // Invoke only after the product review required by T016. No runtime consumer is migrated here.
        [MenuItem("QuackQuack/003/Bind reviewed primary policy")]
        public static void BindReviewedPolicy()
        {
            var policy=Load<PrimaryAttackPolicyDefinition>(PolicyPath);
            var report=Analyze(policy,Load<PrototypeBuildCatalog>(BuildCatalogPath),Load<PrototypeRelicCatalog>(RelicCatalogPath));
            if(report.UnsafeCases!=0||!policy.SupportsPenaltyEnvelope(report.MaximumCapacity,report.MaximumRecovery,report.SlowestCooldown,ReferenceStep,out _))
                throw new InvalidOperationException("Reviewed policy does not pass the current balance envelope.");
            var character=Load<CharacterDefinition>(CharacterPath);BindToCharacter(character,policy);AssetDatabase.SaveAssetIfDirty(character);
            Debug.Log("PRIMARY_REVIEWED_POLICY_BOUND");
        }
        public static void BindToCharacter(CharacterDefinition character,PrimaryAttackPolicyDefinition policy)
        {
            if(character==null||policy==null)throw new ArgumentNullException();
            if(!policy.IsValid(out var reason))throw new InvalidOperationException(reason);
            var data=new SerializedObject(character);data.FindProperty("primaryAttackPolicy").objectReferenceValue=policy;data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(character);
        }

        [Serializable] public sealed class BalanceReport
        {
            public int Cases,UnsafeCases,Loadouts;
            public float MaximumCapacity,MaximumRecovery,SlowestCooldown;
            public double MinimumRecoveryAfterDepletion=double.PositiveInfinity,MinimumExtraRecoveryAfterCooldown=double.PositiveInfinity;
            public int DepletingRapidTriples,NonDepletingRapidTriples;
            public string WorstCase;
        }
        public static BalanceReport Analyze(PrimaryAttackPolicyDefinition policy,PrototypeBuildCatalog catalog,PrototypeRelicCatalog relicCatalog)
        {
            if(policy==null||catalog==null||relicCatalog==null)throw new ArgumentNullException();
            if(!policy.IsValid(out var reason)||!catalog.IsValid(out reason)||!relicCatalog.IsValid(out reason))throw new ArgumentException(reason);
            if(!catalog.Weapons.Contains(policy.Weapon)||!catalog.Evolutions.Any(e=>e.BaseWeapon==policy.Weapon&&e.ResultWeapon==policy.EvolutionWeapon))
                throw new ArgumentException("Policy references must belong to the current catalog.");
            var capacity=catalog.Passives.Single(p=>p.Attribute==PassiveAttribute.BreathCapacity);
            var recovery=catalog.Passives.Single(p=>p.Attribute==PassiveAttribute.BreathRecovery);
            var speed=catalog.Passives.Single(p=>p.Attribute==PassiveAttribute.AttackSpeed);
            var result=new BalanceReport();var relics=relicCatalog.Relics;
            for(int mask=0;mask<(1<<relics.Count);mask++)
            {
                int count=0;for(int bits=mask;bits!=0;bits>>=1)count+=bits&1;
                if(count>RelicLoadout.SlotLimit)continue;
                result.Loadouts++;var loadout=relicCatalog.CreateLoadout();
                for(int i=0;i<relics.Count;i++)if((mask&(1<<i))!=0){loadout.Unlock(relics[i].Id);loadout.Equip(relics[i].Id);}
                foreach(var terrain in new[]{TerrainType.Land,TerrainType.Water})
                for(int c=0;c<=capacity.MaxLevel;c++)for(int r=0;r<=recovery.MaxLevel;r++)for(int a=0;a<=speed.MaxLevel;a++)
                {
                    float cap=policy.Capacity*(1+capacity.GetModifier(c));
                    float rate=(terrain==TerrainType.Water?policy.WaterRecovery:policy.LandRecovery)*(1+recovery.GetModifier(r))*(1+loadout.GetBonus(RelicAttribute.BreathRecovery,terrain));
                    float interval=policy.Cooldown/(1+speed.GetModifier(a))/(1+loadout.GetBonus(RelicAttribute.AttackSpeed,terrain));
                    double reserve=cap;
                    for(int use=0;use<3;use++){if(use>0)reserve=Math.Min(cap,reserve+rate*interval);reserve-=policy.Cost;}
                    if(reserve<=0)result.DepletingRapidTriples++;else result.NonDepletingRapidTriples++;
                    double gap=(double)cap*policy.RecoveryThreshold;
                    double seconds=gap<=0?0:rate==0?double.PositiveInfinity:gap/rate;
                    double extra=seconds-interval;result.Cases++;
                    result.MaximumCapacity=Math.Max(result.MaximumCapacity,cap);result.MaximumRecovery=Math.Max(result.MaximumRecovery,rate);result.SlowestCooldown=Math.Max(result.SlowestCooldown,interval);
                    result.MinimumRecoveryAfterDepletion=Math.Min(result.MinimumRecoveryAfterDepletion,seconds);
                    if(extra<result.MinimumExtraRecoveryAfterCooldown){result.MinimumExtraRecoveryAfterCooldown=extra;result.WorstCase="capacity="+c+" recovery="+r+" speed="+a+" terrain="+terrain+" relicMask="+mask;}
                    if(extra<=ReferenceStep)result.UnsafeCases++;
                }
            }
            return result;
        }
        private static void Set(SerializedObject data,string name,float value)=>data.FindProperty(name).floatValue=value;
        // Migrate only the reviewed interval; preserve balance, artwork and identities.
        [MenuItem("QuackQuack/003/Migrate primary presentation data")]
        public static void MigratePresentationData()
        {
            var policy=Load<PrimaryAttackPolicyDefinition>(PolicyPath);
            foreach(var weapon in new[]{policy.Weapon,policy.EvolutionWeapon})
            {
                var data=new SerializedObject(weapon);var levels=data.FindProperty("levels");
                for(int i=0;i<levels.arraySize;i++)levels.GetArrayElementAtIndex(i).FindPropertyRelative("cooldown").floatValue=policy.Cooldown;
                data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(weapon);AssetDatabase.SaveAssetIfDirty(weapon);
            }
        }
        private static T Load<T>(string path) where T:UnityEngine.Object
        {var value=AssetDatabase.LoadAssetAtPath<T>(path);if(value==null)throw new InvalidOperationException("Missing asset: "+path);return value;}
    }
}
