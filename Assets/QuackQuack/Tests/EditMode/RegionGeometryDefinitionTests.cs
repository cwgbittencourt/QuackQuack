using System;
using NUnit.Framework;
using QuackQuack.Content.World;
using UnityEditor;
using UnityEngine;

namespace QuackQuack.Tests.EditMode
{
    public class RegionGeometryDefinitionTests
    {
        private RegionGeometryDefinition style;
        [SetUp] public void Setup()
        {
            var asset=AssetDatabase.LoadAssetAtPath<RegionGeometryDefinition>("Assets/QuackQuack/Content/World/LakeRegionGeometry.asset");
            Assert.That(asset,Is.Not.Null);style=UnityEngine.Object.Instantiate(asset);
        }
        [TearDown] public void Cleanup(){if(style!=null)UnityEngine.Object.DestroyImmediate(style);}
        [Test] public void AuthoredStyleIsValidOpaqueAndBounded()
        {Assert.That(style.IsValid(out var reason),Is.True,reason);Assert.That(style.Land.a,Is.EqualTo(255));Assert.That(style.Water.a,Is.EqualTo(255));Assert.That(style.SortingOrder,Is.LessThan(2));}
        [TestCase("maxVertices",4609)] [TestCase("maxIndices",6913)] [TestCase("maxWaterShapes",257)]
        [TestCase("maxRockPaths",65)] [TestCase("maxVertices",0)] [TestCase("sortingOrder",2)] [TestCase("sortingOrder",-40000)]
        public void InvalidResourceLimitsAreRejected(string field,int value)
        {Set(field,p=>p.intValue=value);Assert.That(style.IsValid(out _),Is.False);}
        [TestCase("bankWidth",float.NaN)] [TestCase("bankWidth",-.1f)] [TestCase("bankWidth",.21f)]
        [TestCase("stoneInset",.2f)] [TestCase("maxRenderCoordinate",100000f)]
        public void InvalidFootprintOrPrecisionParametersAreRejected(string field,float value)
        {Set(field,p=>p.floatValue=value);Assert.That(style.IsValid(out _),Is.False);}
        [Test] public void MissingMaterialOrTransparentSolidFootprintIsRejected()
        {Set("stone",p=>p.colorValue=new Color(1,1,1,.5f));Assert.That(style.IsValid(out _),Is.False);Set("material",p=>p.objectReferenceValue=null);Assert.That(style.IsValid(out _),Is.False);}
        private void Set(string field,Action<SerializedProperty> update)
        {var so=new SerializedObject(style);var p=so.FindProperty(field);Assert.That(p,Is.Not.Null);update(p);so.ApplyModifiedPropertiesWithoutUndo();}
    }
}
