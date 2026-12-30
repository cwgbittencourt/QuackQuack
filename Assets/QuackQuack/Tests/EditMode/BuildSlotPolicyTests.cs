using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using QuackQuack.Content.Passives;
using QuackQuack.Content.Weapons;
using QuackQuack.Core.Progression;
using QuackQuack.Core.Run;
using QuackQuack.Systems.Upgrades;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace QuackQuack.Tests.EditMode
{
    // T014 contracts only. The reserved-primary constructor belongs to T018;
    // offer integration belongs to T019. No replacement build/eligibility rules.
    public class BuildSlotPolicyTests
    {
        private const string Primary="quack-frontal";
        [SetUp] public void RequireReservedBuildContract(){Constructor();}

        [Test] public void SeparateCapacitiesAreThreeAdditionalWeaponsAndSixPassives()
        {Assert.That(Constant("AdditionalWeaponCapacity"),Is.EqualTo(3));Assert.That(Constant("PassiveCapacity"),Is.EqualTo(6));}

        [Test] public void ReservedBuildStartsWithOnlyTheExplicitPrimaryAtLevelOne()
        {
            var build=New();Assert.That(build.Weapons.Keys,Is.EquivalentTo(new[]{Primary}));
            Assert.That(build.Weapons[Primary],Is.EqualTo(1));Assert.That(PrimaryId(build),Is.EqualTo(Primary));
            Assert.That(build.Passives,Is.Empty);Assert.That(build.Evolutions,Is.Empty);
            Assert.That(build.RerollsRemaining,Is.EqualTo(2));Assert.That(build.BanishRemaining,Is.EqualTo(1));
        }
        [TestCase(null)] [TestCase("")] [TestCase(" ")]
        public void InvalidPrimaryCannotCreateAReservedBuild(string id)
        {Assert.That(()=>New(id),Throws.InstanceOf<ArgumentException>());}

        [Test] public void PrimaryIsExplicitAndDoesNotDependOnACatalogPosition()
        {var build=New("explicit-primary");Assert.That(PrimaryId(build),Is.EqualTo("explicit-primary"));Assert.That(build.Weapons.Keys,Is.EquivalentTo(new[]{"explicit-primary"}));}

        [Test] public void ThreeAdditionalWeaponsFillTheFourTotalSlotsAndRejectAFifthAtomically()
        {
            var build=New();FillWeapons(build);int history=build.History.Count;
            Assert.That(build.Weapons.Count,Is.EqualTo(4));Assert.That(build.TryAddWeapon("foguetes"),Is.False);
            Assert.That(build.Weapons.Count,Is.EqualTo(4));Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(PrimaryId(build),Is.EqualTo(Primary));
        }
        [Test] public void FullWeaponsStillAllowAllSixPassivesButNeverASeventh()
        {
            var build=New();FillWeapons(build);FillPassives(build);
            Assert.That(build.Passives.Count,Is.EqualTo(6));int history=build.History.Count;
            Assert.That(build.TryAddPassive("p6"),Is.False);Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(build.Weapons.Count,Is.EqualTo(4));
        }
        [Test] public void FullPassivesDoNotConsumeTheAdditionalWeaponSlots()
        {var build=New();FillPassives(build);FillWeapons(build);Assert.That(build.Weapons.Count,Is.EqualTo(4));Assert.That(build.Passives.Count,Is.EqualTo(6));}

        [TestCase(true)] [TestCase(false)]
        public void DuplicateAcquisitionDoesNotSpendCapacityOrChangeThePrimary(bool weapon)
        {
            var build=New();if(!weapon)Assert.That(build.TryAddPassive("p0"),Is.True);int history=build.History.Count;
            Assert.That(weapon?build.TryAddWeapon(Primary):build.TryAddPassive("p0"),Is.False);
            Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(PrimaryId(build),Is.EqualTo(Primary));
        }
        [TestCase(true)] [TestCase(false)]
        public void OwnedItemsRemainUpgradableAtBothCapacities(bool weapon)
        {
            var build=New();FillWeapons(build);FillPassives(build);
            Assert.That(weapon?build.TryUpgradeWeapon(Primary):build.TryUpgradePassive("p0",5),Is.True);
            Assert.That(weapon?build.Weapons[Primary]:build.Passives["p0"],Is.EqualTo(2));
            Assert.That(build.Weapons.Count,Is.EqualTo(4));Assert.That(build.Passives.Count,Is.EqualTo(6));
        }

        [TestCase(true)] [TestCase(false)]
        public void EvolutionReplacesItsSourceAtCapacityWithoutOpeningAFifthSlot(bool primary)
        {
            var build=New();FillWeapons(build);FillPassives(build);string source=primary?Primary:"bumerangue";MaxWeapon(build,source);
            Assert.That(build.TryEvolveWeapon(source,"p0","evolved"),Is.True);
            Assert.That(build.Weapons.Count,Is.EqualTo(4));Assert.That(build.Weapons.ContainsKey(source),Is.False);
            Assert.That(build.Weapons["evolved"],Is.EqualTo(5));Assert.That(build.Evolutions[source],Is.EqualTo("evolved"));
            Assert.That(PrimaryId(build),Is.EqualTo(primary?"evolved":Primary));
            Assert.That(build.TryAddWeapon(source),Is.False);Assert.That(build.TryAddWeapon("fifth"),Is.False);
            Assert.That(build.Passives.Count,Is.EqualTo(6));
        }
        [TestCase(1,false)] [TestCase(4,true)] [TestCase(5,false)]
        public void IneligibleEvolutionPreservesPrimaryInventoryAndHistory(int level,bool passive)
        {
            var build=New();for(int i=1;i<level;i++)Assert.That(build.TryUpgradeWeapon(Primary),Is.True);
            if(passive)build.TryAddPassive("p0");int history=build.History.Count;
            Assert.That(build.TryEvolveWeapon(Primary,"p0","evolved"),Is.False);
            Assert.That(build.Weapons.Keys,Is.EquivalentTo(new[]{Primary}));Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(PrimaryId(build),Is.EqualTo(Primary));
        }
        [Test] public void EvolutionCannotBeAppliedTwiceOrReacquiredAsItsOriginalForm()
        {
            var build=New();build.TryAddPassive("p0");MaxWeapon(build,Primary);
            Assert.That(build.TryEvolveWeapon(Primary,"p0","evolved"),Is.True);int history=build.History.Count;
            Assert.That(build.TryEvolveWeapon(Primary,"p0","evolved"),Is.False);
            Assert.That(build.TryAddWeapon(Primary),Is.False);Assert.That(build.TryAddWeapon("evolved"),Is.False);
            Assert.That(build.TryUpgradeWeapon("evolved"),Is.False);Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(PrimaryId(build),Is.EqualTo("evolved"));
        }
        [Test] public void SeparateBuildsDoNotSharePrimaryInventoryOrResources()
        {
            var first=New();var second=New("other-primary");FillWeapons(first);first.TryUseReroll();first.TryUseBanish();
            Assert.That(second.Weapons.Keys,Is.EquivalentTo(new[]{"other-primary"}));Assert.That(second.RerollsRemaining,Is.EqualTo(2));Assert.That(second.BanishRemaining,Is.EqualTo(1));
        }

        [Test] public void CapacityQueriesDoNotMutateInventoryHistoryOrResources()
        {
            var build=New();int history=build.History.Count;
            Assert.That(build.WeaponCapacity,Is.EqualTo(4));
            Assert.That(build.CanAddWeapon(Primary),Is.False);Assert.That(build.CanAddWeapon(null),Is.False);
            Assert.That(build.CanAddWeapon("bumerangue"),Is.True);Assert.That(build.CanAddPassive("p0"),Is.True);
            Assert.That(build.Weapons.Count,Is.EqualTo(1));Assert.That(build.Passives,Is.Empty);Assert.That(build.History.Count,Is.EqualTo(history));
            FillWeapons(build);FillPassives(build);history=build.History.Count;
            for(int i=0;i<10;i++){Assert.That(build.CanAddWeapon("fifth"),Is.False);Assert.That(build.CanAddPassive("p6"),Is.False);}
            Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(build.RerollsRemaining,Is.EqualTo(2));Assert.That(build.BanishRemaining,Is.EqualTo(1));
        }

        [Test] public void AdditionalEvolutionCannotStealTheCurrentOrFormerPrimaryIdentity()
        {
            var build=New();build.TryAddWeapon("bumerangue");build.TryAddPassive("p0");MaxWeapon(build,Primary);MaxWeapon(build,"bumerangue");
            int history=build.History.Count;
            Assert.That(build.TryEvolveWeapon("bumerangue","p0",Primary),Is.False);
            Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(PrimaryId(build),Is.EqualTo(Primary));
            Assert.That(build.TryEvolveWeapon(Primary,"p0","primary-evolved"),Is.True);history=build.History.Count;
            Assert.That(build.TryEvolveWeapon("bumerangue","p0",Primary),Is.False);
            Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(PrimaryId(build),Is.EqualTo("primary-evolved"));
            Assert.That(build.TryEvolveWeapon("bumerangue","p0","additional-evolved"),Is.True);
            Assert.That(build.Weapons.Count,Is.EqualTo(2));Assert.That(PrimaryId(build),Is.EqualTo("primary-evolved"));
            Assert.That(build.TryAddWeapon("ovos"),Is.True);Assert.That(build.TryAddWeapon("aura"),Is.True);
            Assert.That(build.TryAddWeapon("fifth"),Is.False);Assert.That(build.Passives.Keys,Is.EquivalentTo(new[]{"p0"}));
        }

        [Test] public void BoomerangIsOfferedAndAcquiredOnceRatherThanGrantedInitially()
        {
            var build=New();using(var catalog=new SlotTestCatalog(false))using(var system=catalog.Bind(build))
            {
                Assert.That(build.Weapons.ContainsKey("bumerangue"),Is.False);
                var offer=system.GenerateOffer("boomerang",new[]{"bumerangue"});Assert.That(offer.Choices,Is.EqualTo(new[]{"bumerangue"}));
                Assert.That(system.TryConfirm(offer.OfferId,"bumerangue"),Is.True);int history=build.History.Count;
                Assert.That(system.TryConfirm(offer.OfferId,"bumerangue"),Is.False);Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(build.Weapons.Count,Is.EqualTo(2));
            }
        }
        [Test] public void FullWeaponSlotsFilterNewWeaponsButKeepOwnedUpgradesAndANewPassive()
        {
            var build=New();FillWeapons(build);using(var catalog=new SlotTestCatalog(false))using(var system=catalog.Bind(build))
            {
                var offer=system.GenerateOffer("full",new[]{"foguetes",Primary,"p0"});
                Assert.That(offer.Choices,Is.EquivalentTo(new[]{Primary,"p0"}));Assert.That(system.TryConfirm("full","p0"),Is.True);
                Assert.That(build.Weapons.Count,Is.EqualTo(4));Assert.That(build.Passives["p0"],Is.EqualTo(1));
            }
        }
        [Test] public void FullPassiveSlotsStillPermitNewWeaponsAndOwnedPassiveUpgrades()
        {
            var build=New();FillPassives(build);using(var catalog=new SlotTestCatalog(false))using(var system=catalog.Bind(build))
                Assert.That(system.GenerateOffer("passives",new[]{"p6","p0","bumerangue"}).Choices,Is.EquivalentTo(new[]{"p0","bumerangue"}));
        }
        [Test] public void EvolutionRemainsEligibleWhenWeaponsAndPassivesAreFull()
        {
            var build=New();FillWeapons(build);FillPassives(build);MaxWeapon(build,Primary);
            using(var catalog=new SlotTestCatalog(true))using(var system=catalog.Bind(build))
            {
                var offer=system.GenerateOffer("evolve",new[]{SlotTestCatalog.Recipe,"foguetes","p6"});Assert.That(offer.Choices,Is.EqualTo(new[]{SlotTestCatalog.Recipe}));
                Assert.That(system.TryConfirm("evolve",SlotTestCatalog.Recipe),Is.True);Assert.That(PrimaryId(build),Is.EqualTo(SlotTestCatalog.Result));
                Assert.That(build.Weapons.Count,Is.EqualTo(4));Assert.That(build.Passives.Count,Is.EqualTo(6));
            }
        }
        [Test] public void EvolvedSourceAndResultAreNotOfferedAgainEvenWithFreeSlots()
        {
            var build=New();build.TryAddPassive("p0");MaxWeapon(build,Primary);build.TryEvolveWeapon(Primary,"p0",SlotTestCatalog.Result);
            using(var catalog=new SlotTestCatalog(true))using(var system=catalog.Bind(build))
                Assert.That(system.GenerateOffer("after",new[]{Primary,SlotTestCatalog.Result,SlotTestCatalog.Recipe,"bumerangue"}).Choices,Is.EqualTo(new[]{"bumerangue"}));
        }
        [Test] public void ConfirmationRechecksCapacityAfterAnOfferWasOpened()
        {
            var build=New();build.TryAddWeapon("bumerangue");build.TryAddWeapon("ovos");
            using(var catalog=new SlotTestCatalog(false))using(var system=catalog.Bind(build))
            {
                system.GenerateOffer("stale",new[]{"foguetes"});Assert.That(build.TryAddWeapon("aura"),Is.True);int history=build.History.Count;
                Assert.That(system.TryConfirm("stale","foguetes"),Is.False);Assert.That(build.History.Count,Is.EqualTo(history));
                Assert.That(system.TrySkip("stale"),Is.True);Assert.That(build.Weapons.Count,Is.EqualTo(4));
            }
        }
        [Test] public void MaxedOutBuildHasAnExplicitSkipWithoutInventedRewardsOrAnUnclosableModal()
        {
            var build=New();FillWeapons(build);FillPassives(build);
            foreach(string id in build.Weapons.Keys.ToArray())MaxWeapon(build,id);
            foreach(string id in build.Passives.Keys.ToArray())for(int i=1;i<5;i++)Assert.That(build.TryUpgradePassive(id,5),Is.True);
            using(var catalog=new SlotTestCatalog(false))using(var system=catalog.Bind(build))
            {
                var run=new RunState(42);run.TryTransition(RunPhase.Playing);system.BindRun(run);int history=build.History.Count;
                var offer=system.GenerateOffer("maxed");Assert.That(offer,Is.Not.Null,"T019: an open skip-only offer must remain resolvable.");
                Assert.That(offer.Choices,Is.Empty);Assert.That(run.Phase,Is.EqualTo(RunPhase.ChoosingUpgrade));
                Assert.That(system.TrySkip(offer.OfferId),Is.True);Assert.That(system.TrySkip(offer.OfferId),Is.False);
                Assert.That(run.Phase,Is.EqualTo(RunPhase.Playing));Assert.That(system.ConfirmedChoices,Is.Empty);
                Assert.That(build.History.Count,Is.EqualTo(history));Assert.That(system.Experience,Is.Zero);
                Assert.That(build.RerollsRemaining,Is.EqualTo(2));Assert.That(build.BanishRemaining,Is.EqualTo(1));
            }
        }
        [Test] public void BanishedAndMaxLevelItemsDoNotReturnOnRerollOrLaterOffers()
        {
            var build=New();MaxWeapon(build,Primary);using(var catalog=new SlotTestCatalog(false))using(var system=catalog.Bind(build))
            {
                var offer=system.GenerateOffer("banish",new[]{Primary,"bumerangue","ovos"});
                Assert.That(offer.Choices,Is.EquivalentTo(new[]{"bumerangue","ovos"}));
                Assert.That(system.TryBanish("banish","bumerangue"),Is.True);
                var next=system.CurrentOffer;Assert.That(next.Choices,Is.EqualTo(new[]{"ovos"}));
                Assert.That(system.TryReroll(next.OfferId),Is.True);Assert.That(system.CurrentOffer.Choices,Is.EqualTo(new[]{"ovos"}));
                Assert.That(system.TrySkip(system.CurrentOffer.OfferId),Is.True);
                var exhausted=system.GenerateOffer("only-banned",new[]{Primary,"bumerangue"});
                Assert.That(exhausted,Is.Not.Null);Assert.That(exhausted.Choices,Is.Empty);Assert.That(system.TrySkip(exhausted.OfferId),Is.True);
                Assert.That(build.BanishRemaining,Is.Zero);Assert.That(build.RerollsRemaining,Is.EqualTo(1));
            }
        }
        [Test] public void RerollAtFullCapacityNeverReintroducesANewWeapon()
        {
            var build=New();FillWeapons(build);using(var catalog=new SlotTestCatalog(false))using(var system=catalog.Bind(build))
            {
                var offer=system.GenerateOffer("reroll",new[]{"foguetes","bolhas",Primary,"p0"});
                Assert.That(offer.Choices,Is.EquivalentTo(new[]{Primary,"p0"}));
                for(int i=0;i<2;i++){Assert.That(system.TryReroll(system.CurrentOffer.OfferId),Is.True);Assert.That(system.CurrentOffer.Choices,Is.EquivalentTo(new[]{Primary,"p0"}));}
                Assert.That(system.TryReroll(system.CurrentOffer.OfferId),Is.False);Assert.That(build.RerollsRemaining,Is.Zero);
            }
        }

        private static void FillWeapons(BuildState build)
        {foreach(string id in new[]{"bumerangue","ovos","aura"})Assert.That(build.TryAddWeapon(id),Is.True);}
        private static void FillPassives(BuildState build)
        {for(int i=0;i<6;i++)Assert.That(build.TryAddPassive("p"+i),Is.True);}
        private static void MaxWeapon(BuildState build,string id)
        {while(build.Weapons[id]<5)Assert.That(build.TryUpgradeWeapon(id),Is.True);}
        private static ConstructorInfo Constructor()
        {
            var value=typeof(BuildState).GetConstructor(new[]{typeof(string)});
            Assert.That(value,Is.Not.Null,"T018_PENDING: reserved-primary BuildState(string primaryWeaponId) is not implemented. T014 defines contracts only.");return value;
        }
        private static BuildState New(string primary=Primary)
        {
            try{return (BuildState)Constructor().Invoke(new object[]{primary});}
            catch(TargetInvocationException error) when(error.InnerException!=null){ExceptionDispatchInfo.Capture(error.InnerException).Throw();throw;}
        }
        private static int Constant(string name)
        {var field=typeof(BuildState).GetField(name,BindingFlags.Public|BindingFlags.Static);Assert.That(field,Is.Not.Null,"T018_CONTRACT: "+name);return (int)field.GetValue(null);}
        private static string PrimaryId(BuildState build)
        {var property=typeof(BuildState).GetProperty("PrimaryWeaponId");Assert.That(property,Is.Not.Null,"T018_CONTRACT: PrimaryWeaponId");return (string)property.GetValue(build);}
    }

    // Independent green checks exercise catalog fixtures even while T018 is absent.
    public class BuildSlotCatalogFixtureTests
    {
        [TestCase(false)] [TestCase(true)]
        public void TransientCatalogIsValidAndBindsToTheRealUpgradeSystem(bool evolution)
        {
            using(var catalog=new SlotTestCatalog(evolution))
            {
                Assert.That(WeaponDefinition.IsValidCatalog(catalog.Weapons,catalog.Passives,out var reason),Is.True,reason);
                if(evolution)Assert.That(EvolutionDefinition.IsValidCatalog(catalog.Evolutions,catalog.Weapons,catalog.Passives,out reason),Is.True,reason);
                using(var system=catalog.Bind(new BuildState()))Assert.That(system.GenerateOffer("probe",new[]{"bumerangue"}).Choices,Is.EqualTo(new[]{"bumerangue"}));
            }
        }
        [Test] public void InvalidCatalogFailsPreparationInsteadOfFabricatingAnUpgrade()
        {
            using(var catalog=new SlotTestCatalog(false))
            {
                SlotTestCatalog.Set(catalog.Passives[0],"compatibleWeaponId",p=>p.stringValue="missing");
                Assert.Throws<ArgumentException>(()=>catalog.Bind(new BuildState()));
            }
        }
    }

    internal sealed class SlotTestCatalog : IDisposable
    {
        public const string Result="quack-supersonico",Recipe="evolucao-frontal";
        private readonly List<Object> assets=new List<Object>();
        public readonly List<WeaponDefinition> Weapons=new List<WeaponDefinition>();
        public readonly List<PassiveDefinition> Passives=new List<PassiveDefinition>();
        public readonly List<EvolutionDefinition> Evolutions=new List<EvolutionDefinition>();
        public SlotTestCatalog(bool evolution)
        {
            foreach(string id in new[]{"quack-frontal","bumerangue","ovos","aura","foguetes","bolhas",Result})
            {
                var weapon=Make<WeaponDefinition>(id);
                Set(weapon,"levels",p=>{p.arraySize=5;for(int i=0;i<5;i++){var level=p.GetArrayElementAtIndex(i);level.FindPropertyRelative("damage").floatValue=1;level.FindPropertyRelative("cooldown").floatValue=1;level.FindPropertyRelative("range").floatValue=1;level.FindPropertyRelative("projectileCount").intValue=1;}});
                if(id=="quack-frontal"||id==Result){Set(weapon,"behavior",p=>p.intValue=(int)WeaponBehavior.FrontalQuack);Set(weapon,"targetMode",p=>p.intValue=(int)WeaponTargetMode.Forward);}
                Weapons.Add(weapon);
            }
            for(int i=0;i<7;i++){var passive=Make<PassiveDefinition>("p"+i);string compatible=i==0?"quack-frontal":"bumerangue";Set(passive,"compatibleWeaponId",p=>p.stringValue=compatible);Passives.Add(passive);}
            if(evolution)
            {
                Set(Weapons[0],"compatiblePassiveId",p=>p.stringValue="p0");Set(Weapons[0],"evolutionWeaponId",p=>p.stringValue=Result);
                var recipe=Make<EvolutionDefinition>(Recipe);Set(recipe,"baseWeapon",p=>p.objectReferenceValue=Weapons[0]);Set(recipe,"requiredPassive",p=>p.objectReferenceValue=Passives[0]);Set(recipe,"resultWeapon",p=>p.objectReferenceValue=Weapons[6]);Evolutions.Add(recipe);
            }
        }
        private T Make<T>(string id) where T:ScriptableObject
        {var value=ScriptableObject.CreateInstance<T>();assets.Add(value);Set(value,"id",p=>p.stringValue=id);return value;}
        public UpgradeSystem Bind(BuildState build)=>new UpgradeSystem(42,build,Weapons,Passives,Evolutions);
        internal static void Set(Object target,string field,Action<SerializedProperty> change)
        {var data=new SerializedObject(target);var property=data.FindProperty(field);Assert.That(property,Is.Not.Null,field);change(property);data.ApplyModifiedPropertiesWithoutUndo();}
        public void Dispose(){foreach(var asset in assets)Object.DestroyImmediate(asset);assets.Clear();}
    }
}
