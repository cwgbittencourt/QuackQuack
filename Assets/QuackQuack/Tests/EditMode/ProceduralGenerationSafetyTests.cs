using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using QuackQuack.Core.Run;
using QuackQuack.Content.World;
using UnityEditor;
using UnityEngine;

namespace QuackQuack.Tests.EditMode
{
    public class ProceduralGenerationSafetyTests
    {
        private static ProceduralRegionGenerator Generator(int seed=42)=>new ProceduralRegionGenerator(seed,1,32,32);
        private static RegionKey K(int x=0,int y=0)=>new RegionKey(x,y);
        private static byte[] Cells(ProceduralRegion r)=>Enumerable.Range(0,1024).Select(i=>(byte)r.GetCell(i%32,i/32)).ToArray();
        private static SessionWorldDelta Destroy(ProceduralRegion region,string id="clear")
        {
            int i=Array.IndexOf(Cells(region),(byte)RegionCellKind.Rock);Assert.That(i,Is.GreaterThanOrEqualTo(0));
            return new SessionWorldDelta{DeltaId=id,ContentId="rock",RegionX=region.Key.X,RegionY=region.Key.Y,X=i%32+.5,Y=i/32+.5,Destroyed=true};
        }
        [TestCase(int.MinValue,int.MaxValue)] [TestCase(int.MaxValue,int.MinValue)]
        [TestCase(-1000000,1000000)] [TestCase(-1,-1)]
        public void ExtremeSignedRegionsDoNotOverflowOrAliasTheOrigin(int x,int y)
        {
            var g=Generator();var r=g.Generate(K(x,y),Array.Empty<SessionWorldDelta>());
            Assert.That(r.Key,Is.EqualTo(K(x,y)));Assert.That(Cells(r),Is.EqualTo(Cells(Generator().Generate(K(x,y),Array.Empty<SessionWorldDelta>()))));
            Assert.That(Cells(r).SequenceEqual(Cells(g.Generate(K(),Array.Empty<SessionWorldDelta>()))),Is.False);
        }
        [Test] public void RepeatedSamplingDoesNotConsumeGlobalRandomOrMaintainMutableVisitState()
        {
            var original=UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(739);string expected=JsonUtility.ToJson(UnityEngine.Random.state);
                var g=Generator();for(int i=-3;i<=3;i++)g.Generate(K(i,-i),Array.Empty<SessionWorldDelta>());
                Assert.That(JsonUtility.ToJson(UnityEngine.Random.state),Is.EqualTo(expected));
                Assert.That(typeof(ProceduralRegionGenerator).GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)
                    .All(f=>f.IsInitOnly),Is.True,"Generator must not retain mutable RNG/cursor/cache state.");
            }
            finally{UnityEngine.Random.state=original;}
        }
        [Test] public void ApplyingDeltasDoesNotMutateInputsPristineRegionsOrLaterGenerations()
        {
            var g=Generator();var pristine=g.Generate(K(),Array.Empty<SessionWorldDelta>());var expected=Cells(pristine);
            var d=Destroy(pristine);string before=JsonUtility.ToJson(d);
            var changed=g.Generate(K(),new[]{d});Assert.That(Cells(changed).SequenceEqual(expected),Is.False);
            Assert.That(JsonUtility.ToJson(d),Is.EqualTo(before));Assert.That(Cells(pristine),Is.EqualTo(expected));
            Assert.That(Cells(g.Generate(K(),Array.Empty<SessionWorldDelta>())),Is.EqualTo(expected));
            d.Destroyed=false;Assert.That(Cells(changed).SequenceEqual(expected),Is.False);
            foreach(var key in new[]{K(),K(-3,2),K(int.MinValue,int.MaxValue)})
                TestContext.WriteLine("T035_V1_REFERENCE region="+key+" fingerprint="+Fingerprint(g.Generate(key,Array.Empty<SessionWorldDelta>())));
        }
        [Test] public void ReorderingDistinctDeltaIdsDoesNotAlterTheResult()
        {
            var g=Generator();var r=g.Generate(K(),Array.Empty<SessionWorldDelta>());
            var a=Destroy(r,"a");var b=Destroy(r,"b");
            int[] rocks=Enumerable.Range(0,1024).Where(i=>r.GetCell(i%32,i/32)==RegionCellKind.Rock).Take(2).ToArray();
            Assert.That(rocks.Length,Is.EqualTo(2));b.X=rocks[1]%32+.5;b.Y=rocks[1]/32+.5;
            Assert.That(Cells(g.Generate(K(),new[]{a,b})),Is.EqualTo(Cells(g.Generate(K(),new[]{b,a}))));
        }
        [TestCase(0,0,2581145955u)] [TestCase(-3,2,2703647211u)]
        [TestCase(int.MinValue,int.MaxValue,1897346797u)]
        public void VersionOneReferenceVectorsRemainStable(int x,int y,uint expected)
        {Assert.That(Fingerprint(Generator().Generate(K(x,y),Array.Empty<SessionWorldDelta>())),Is.EqualTo(expected));}
        [TestCase(0)] [TestCase(42)] [TestCase(-991)]
        public void FiveByFiveCorpusHasMatchingEdgesAcrossBothAxesAndNegativeCoordinates(int seed)
        {
            var g=Generator(seed);var regions=new Dictionary<RegionKey,ProceduralRegion>();
            for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++)regions.Add(K(x,y),g.Generate(K(x,y),Array.Empty<SessionWorldDelta>()));
            foreach(var pair in regions)
                for(int i=0;i<32;i++)
                {
                    if(regions.TryGetValue(K(pair.Key.X+1,pair.Key.Y),out var east))Assert.That(pair.Value.GetCell(31,i),Is.EqualTo(east.GetCell(0,i)));
                    if(regions.TryGetValue(K(pair.Key.X,pair.Key.Y+1),out var north))Assert.That(pair.Value.GetCell(i,31),Is.EqualTo(north.GetCell(i,0)));
                }
        }
        [TestCase("foreign")] [TestCase("nan")] [TestCase("outside")] [TestCase("negative")]
        [TestCase("duplicate")] [TestCase("missing-id")] [TestCase("null")]
        public void InvalidDeltaInputIsRejectedWithoutPoisoningTheGenerator(string failure)
        {
            var g=Generator();var pristine=g.Generate(K(),Array.Empty<SessionWorldDelta>());var d=Destroy(pristine);
            SessionWorldDelta[] changes={d};
            switch(failure)
            {
                case "foreign":d.RegionX=1;break;
                case "nan":d.Health=double.NaN;break;
                case "outside":d.X=32;break;
                case "negative":d.Y=-.1;break;
                case "duplicate":changes=new[]{d,d};break;
                case "missing-id":d.DeltaId="";break;
                default:changes=new SessionWorldDelta[]{null};break;
            }
            Assert.Throws<ArgumentException>(()=>g.Generate(K(),changes));
            Assert.That(Cells(g.Generate(K(),Array.Empty<SessionWorldDelta>())),Is.EqualTo(Cells(pristine)));
        }
        [Test] public void DestroyedRockCannotTurnUnrelatedWaterIntoLand()
        {
            var g=Generator();var r=g.Generate(K(),Array.Empty<SessionWorldDelta>());
            int i=Array.IndexOf(Cells(r),(byte)RegionCellKind.Water);
            Assert.That(i,Is.GreaterThanOrEqualTo(0));var d=Destroy(r);d.X=i%32+.5;d.Y=i/32+.5;
            Assert.Throws<ArgumentException>(()=>g.Generate(K(),new[]{d}));
        }
        [Test] public void NonTerrainDeltasRemainInWorldStateWithoutChangingBaseTerrain()
        {
            var g=Generator();var world=new WorldState(42,1);
            world.RecordDelta(new SessionWorldDelta{DeltaId="encounter",ContentId="refuge",X=1.5,Y=1.5,EncounterTriggered=true});
            string before=JsonUtility.ToJson(world.Export());var cells=Cells(g.Generate(K(),world.GetDeltas(K())));
            Assert.That(cells,Is.EqualTo(Cells(g.Generate(K(),Array.Empty<SessionWorldDelta>()))));
            Assert.That(JsonUtility.ToJson(world.Export()),Is.EqualTo(before));
        }
        [TestCase(0d,1d,.44d)] [TestCase(31.9d,16d,.44d)]
        public void SingleRegionQueryNeverAssumesUnknownNeighborIsFree(double x,double y,double radius)
        {Assert.That(Generator().Generate(K(),Array.Empty<SessionWorldDelta>()).CanOccupy(x,y,radius),Is.False);}
        [Test] public void InvalidQueriesAndUnsupportedLayoutsFailExplicitly()
        {
            var r=Generator().Generate(K(),Array.Empty<SessionWorldDelta>());
            Assert.Throws<ArgumentOutOfRangeException>(()=>r.GetCell(-1,0));Assert.Throws<ArgumentOutOfRangeException>(()=>r.GetCell(0,32));
            Assert.Throws<ArgumentOutOfRangeException>(()=>r.CanOccupy(double.NaN,1,.44));
            Assert.Throws<ArgumentOutOfRangeException>(()=>r.CanOccupy(1,1,0));
            Assert.Throws<ArgumentOutOfRangeException>(()=>new ProceduralRegionGenerator(42,1,64,32));
            Assert.Throws<ArgumentOutOfRangeException>(()=>new ProceduralRegionGenerator(42,1,32,double.NaN));
            Assert.Throws<ArgumentNullException>(()=>Generator().Generate(K(),null));
            Assert.Throws<ArgumentException>(()=>Generator().Generate(K(),new SessionWorldDelta[32769]));
        }
        [Test] public void AuthoredProfileBuildsTheSameVersionedGeneratorAsTheContractDefaults()
        {
            var definition=AssetDatabase.LoadAssetAtPath<WorldDefinition>("Assets/QuackQuack/Content/World/LakeWorld.asset");
            Assert.That(definition,Is.Not.Null);Assert.That(definition.IsValid(out var reason),Is.True,reason);
            Assert.That(Cells(definition.CreateGenerator().Generate(K(),Array.Empty<SessionWorldDelta>())),Is.EqualTo(Cells(Generator().Generate(K(),Array.Empty<SessionWorldDelta>()))));
        }
        [TestCase("waterThreshold",36)] [TestCase("rockCandidateChance",13)]
        [TestCase("featureStride",8)] [TestCase("spawnSafeRadius",3)]
        public void EditingTheVersionOneOutputProfileWithoutAVersionUpgradeIsRejected(string name,int value)
        {
            var source=AssetDatabase.LoadAssetAtPath<WorldDefinition>("Assets/QuackQuack/Content/World/LakeWorld.asset");
            var copy=UnityEngine.Object.Instantiate(source);
            try{var so=new SerializedObject(copy);so.FindProperty(name).intValue=value;so.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(copy.IsValid(out _),Is.False);Assert.Throws<InvalidOperationException>(()=>copy.CreateGenerator());}
            finally{UnityEngine.Object.DestroyImmediate(copy);}
        }
        private static uint Fingerprint(ProceduralRegion region)
        {unchecked{uint h=2166136261;foreach(byte cell in Cells(region)){h^=cell;h*=16777619;}return h;}}
    }
}
