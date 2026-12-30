using System;
using System.IO;
using NUnit.Framework;
using QuackQuack.Content.Catalogs;
using QuackQuack.Content.Characters;
using QuackQuack.Content.Relics;
using QuackQuack.Content.Weapons;
using QuackQuack.Editor;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace QuackQuack.Tests.EditMode
{
    public class PrimaryAttackPolicyTests
    {
        private PrimaryAttackPolicyDefinition policy;
        [SetUp] public void SetUp(){policy=ScriptableObject.CreateInstance<PrimaryAttackPolicyDefinition>();PrimaryAttackSetup.ConfigureCandidate(policy);}
        [TearDown] public void TearDown(){if(policy!=null)Object.DestroyImmediate(policy);}
        private void Set(string name,float value)
        {var data=new SerializedObject(policy);data.FindProperty(name).floatValue=value;data.ApplyModifiedPropertiesWithoutUndo();}

        [Test] public void CandidatePreservesTheApprovedSequenceAndExplicitWeaponLineage()
        {
            Assert.That(policy.IsValid(out var reason),Is.True,reason);
            Assert.That(policy.Weapon.Id,Is.EqualTo("quack-frontal"));Assert.That(policy.EvolutionWeapon.Id,Is.EqualTo("quack-supersonico"));
            Assert.That(policy.RecoveryThreshold,Is.EqualTo(0.75f));
            Assert.That(policy.Capacity,Is.EqualTo(100));Assert.That(policy.Cost,Is.EqualTo(40));Assert.That(policy.Cooldown,Is.EqualTo(0.3f));
            Assert.That(policy.LandRecovery,Is.EqualTo(12));Assert.That(policy.WaterRecovery,Is.EqualTo(24));
        }
        [TestCase("cost",0f)] [TestCase("cost",-1f)] [TestCase("cost",101f)]
        [TestCase("cost",float.NaN)] [TestCase("cost",float.PositiveInfinity)]
        [TestCase("capacity",0f)] [TestCase("capacity",float.NegativeInfinity)]
        [TestCase("cooldown",0f)] [TestCase("cooldown",float.NaN)]
        [TestCase("landRecovery",-1f)] [TestCase("landRecovery",float.PositiveInfinity)]
        [TestCase("waterRecovery",12f)] [TestCase("waterRecovery",0f)]
        [TestCase("push",-1f)] [TestCase("interruption",float.NaN)]
        [TestCase("fullMultiplier",1f)] [TestCase("reflectionSpeed",0f)]
        public void InvalidAuthoredNumbersAreRejectedWithoutRewritingTheAsset(string name,float value)
        {
            Set(name,value);Assert.That(policy.IsValid(out var reason),Is.False);Assert.That(reason,Is.Not.Empty);
            var saved=new SerializedObject(policy).FindProperty(name).floatValue;
            if(float.IsNaN(value))Assert.That(float.IsNaN(saved),Is.True);else Assert.That(saved,Is.EqualTo(value));
        }
        [TestCase(1f)] [TestCase(40f)] [TestCase(100f)]
        public void PositiveCostIsAuthoredWithoutAnArtificialUseLimit(float cost)
        {Set("cost",cost);Assert.That(policy.IsValid(out _),Is.True);}
        [TestCase(0f)] [TestCase(0.7499f)] [TestCase(0.8f)] [TestCase(float.NaN)]
        public void AuthorshipCannotSilentlyChangeTheSeventyFivePercentRule(float threshold)
        {Set("recoveryThreshold",threshold);Assert.That(policy.IsValid(out _),Is.False);}
        [TestCase("weapon")] [TestCase("evolutionWeapon")]
        public void MissingWeaponReferencesAreRejected(string name)
        {var data=new SerializedObject(policy);data.FindProperty(name).objectReferenceValue=null;data.ApplyModifiedPropertiesWithoutUndo();Assert.That(policy.IsValid(out _),Is.False);}
        [Test] public void IncorrectEvolutionReferenceIsRejected()
        {
            var data=new SerializedObject(policy);data.FindProperty("evolutionWeapon").objectReferenceValue=policy.Weapon;data.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(policy.IsValid(out _),Is.False);
        }
        [Test] public void TheCatalogDistinguishesExhaustionFromNondepletingTriples()
        {
            var report=Analyze();Assert.That(report.Loadouts,Is.EqualTo(176));Assert.That(report.Cases,Is.EqualTo(76032));Assert.That(report.UnsafeCases,Is.Zero);
            Assert.That(report.MaximumCapacity,Is.EqualTo(140).Within(0.0001f));Assert.That(report.MaximumRecovery,Is.EqualTo(35.28f).Within(0.0001f));
            Assert.That(report.SlowestCooldown,Is.EqualTo(0.3f));Assert.That(report.MinimumRecoveryAfterDepletion,Is.GreaterThan(2));
            Assert.That(report.DepletingRapidTriples,Is.GreaterThan(0));Assert.That(report.NonDepletingRapidTriples,Is.GreaterThan(0));
            Assert.That(report.DepletingRapidTriples+report.NonDepletingRapidTriples,Is.EqualTo(report.Cases));
            Assert.That(policy.SupportsPenaltyEnvelope(report.MaximumCapacity,report.MaximumRecovery,report.SlowestCooldown,PrimaryAttackSetup.ReferenceStep,out var reason),Is.True,reason);
        }
        [TestCase(10f)] [TestCase(35f)] [TestCase(40f)]
        public void NondepletingTriplesAreNotRejectedAsPenaltyBypasses(float cost)
        {
            Set("cost",cost);Assert.That(policy.IsValid(out _),Is.True,"Local content validity is distinct from balance-envelope validity.");
            var report=Analyze();Assert.That(report.UnsafeCases,Is.Zero);Assert.That(report.NonDepletingRapidTriples,Is.GreaterThan(0));
            Assert.That(policy.SupportsPenaltyEnvelope(report.MaximumCapacity,report.MaximumRecovery,report.SlowestCooldown,PrimaryAttackSetup.ReferenceStep,out _),Is.True);
        }
        [TestCase(0f,35.28f,0.3f,0.02f)] [TestCase(140f,float.NaN,0.3f,0.02f)]
        [TestCase(140f,35.28f,0f,0.02f)] [TestCase(140f,35.28f,0.3f,0f)]
        public void InvalidReferenceEnvelopeIsRejected(float capacity,float recovery,float cooldown,float step)
        {Assert.That(policy.SupportsPenaltyEnvelope(capacity,recovery,cooldown,step,out _),Is.False);}
        [Test] public void BindingACopyDoesNotChangeLegacyQuackDataOrTheSourceCharacter()
        {
            var source=AssetDatabase.LoadAssetAtPath<CharacterDefinition>(PrimaryAttackSetup.CharacterPath);var copy=Object.Instantiate(source);
            var original=source.PrimaryAttackPolicy;float oldCost=source.Quack.Cost;
            try
            {
                PrimaryAttackSetup.BindToCharacter(copy,policy);Assert.That(copy.PrimaryAttackPolicy,Is.SameAs(policy));
                Assert.That(copy.Quack,Is.SameAs(source.Quack));Assert.That(copy.Quack.Cost,Is.EqualTo(oldCost));
                Assert.That(source.PrimaryAttackPolicy,Is.SameAs(original));Assert.That(copy.IsValid(out var reason),Is.True,reason);
            }
            finally{Object.DestroyImmediate(copy);}
        }
        [Test] public void SavedReviewedAssetIsBoundToPatoWithoutReplacingLegacyQuack()
        {
            var saved=AssetDatabase.LoadAssetAtPath<PrimaryAttackPolicyDefinition>(PrimaryAttackSetup.PolicyPath);
            var character=AssetDatabase.LoadAssetAtPath<CharacterDefinition>(PrimaryAttackSetup.CharacterPath);
            Assert.That(saved,Is.Not.Null);Assert.That(character.PrimaryAttackPolicy,Is.SameAs(saved));
            Assert.That(saved.Cost,Is.EqualTo(40));Assert.That(saved.Cooldown,Is.EqualTo(0.3f));Assert.That(saved.IsValid(out var reason),Is.True,reason);
            Assert.That(character.Quack.Cost,Is.EqualTo(35),"T016 must not retune the still-active legacy resolver.");
            Assert.That(character.IsValid(out reason),Is.True,reason);
        }
        [Test] public void InvalidOptionalPolicyCannotSilentlyFallBackToTheLegacyQuack()
        {
            var copy=Object.Instantiate(AssetDatabase.LoadAssetAtPath<CharacterDefinition>(PrimaryAttackSetup.CharacterPath));
            try
            {
                PrimaryAttackSetup.BindToCharacter(copy,policy);Set("cost",0);
                Assert.That(copy.IsValid(out _),Is.False);Assert.That(copy.Quack.IsValid(out _),Is.True);
            }
            finally{Object.DestroyImmediate(copy);}
        }
        [Test] public void GeneratorIsIdempotentAndPreservesGuidAndDeliberateAuthorEdits()
        {
            string folder=CreateFolder(),path=folder+"/Policy.asset";
            try
            {
                var first=PrimaryAttackSetup.CreateOrLoadCandidate(path);string guid=AssetDatabase.AssetPathToGUID(path);
                var data=new SerializedObject(first);data.FindProperty("cost").floatValue=55;data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(first);AssetDatabase.SaveAssetIfDirty(first);
                var second=PrimaryAttackSetup.CreateOrLoadCandidate(path);Assert.That(second,Is.SameAs(first));Assert.That(second.Cost,Is.EqualTo(55));
                Assert.That(AssetDatabase.AssetPathToGUID(path),Is.EqualTo(guid));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }
        [Test] public void GeneratorRefusesToReplaceAnotherAssetType()
        {
            string folder=CreateFolder(),path=folder+"/Other.asset";var other=ScriptableObject.CreateInstance<QuackDefinition>();
            try
            {
                AssetDatabase.CreateAsset(other,path);string guid=AssetDatabase.AssetPathToGUID(path);
                Assert.Throws<InvalidOperationException>(()=>PrimaryAttackSetup.CreateOrLoadCandidate(path));
                Assert.That(AssetDatabase.LoadMainAssetAtPath(path),Is.SameAs(other));Assert.That(AssetDatabase.AssetPathToGUID(path),Is.EqualTo(guid));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }
        [TestCase("../Policy.asset")] [TestCase("Assets/../Policy.asset")] [TestCase("Assets/Policy.txt")]
        public void GeneratorRejectsInvalidPaths(string path)
        {Assert.Throws<ArgumentException>(()=>PrimaryAttackSetup.CreateOrLoadCandidate(path));}
        private PrimaryAttackSetup.BalanceReport Analyze()=>PrimaryAttackSetup.Analyze(policy,
            AssetDatabase.LoadAssetAtPath<PrototypeBuildCatalog>(PrimaryAttackSetup.BuildCatalogPath),AssetDatabase.LoadAssetAtPath<PrototypeRelicCatalog>(PrimaryAttackSetup.RelicCatalogPath));
        private static string CreateFolder()
        {string name="T016-tests-"+Guid.NewGuid().ToString("N");Assert.That(AssetDatabase.CreateFolder("Assets",name),Is.Not.Empty);return "Assets/"+name;}
    }
}
