using System;
using System.Linq;
using NUnit.Framework;
using QuackQuack.Core.Run;
using QuackQuack.Content.World;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace QuackQuack.Tests.EditMode
{
    public class WorldStateTests
    {
        private static RegionKey K(int x,int y=0)=>new RegionKey(x,y);
        private static WorldLimits Small(int regions=8,int deltas=2,int resident=3,int physics=2,int requests=2,int pins=2)=>
            new WorldLimits(regions,deltas,resident,physics,requests,pins,8);
        private static WorldState New(WorldLimits limits=null)=>new WorldState(42,1,limits??Small(),"lake-world");
        private static SessionWorldDelta Delta(string id,int region=0)=>new SessionWorldDelta
        {DeltaId=id,ContentId="rock",RegionX=region,X=.5,Y=.5,Destroyed=true};

        [Test] public void FreshWorldContainsOnlyLogicalVisitedOriginAndNoUnityReferences()
        {
            var state=New();var saved=state.Export();
            Assert.That(state.Seed,Is.EqualTo(42));Assert.That(state.GeneratorVersion,Is.EqualTo(1));
            Assert.That(state.PlayerRegion,Is.EqualTo(K(0)));Assert.That(state.RegionCount,Is.EqualTo(1));
            Assert.That(saved.Regions.Single().Visited,Is.True);Assert.That(state.ResidentCount,Is.Zero);Assert.That(state.PhysicsCount,Is.Zero);
            Assert.That(state.RequestCount,Is.Zero);Assert.That(state.PinCount,Is.Zero);Assert.That(state.DeltaCount,Is.Zero);
            Assert.That(saved.NextRequestOrdinal,Is.EqualTo(1));Assert.That(saved.NextCommitOrdinal,Is.EqualTo(1));
            Assert.That(ContainsUnityObject(typeof(WorldState),new System.Collections.Generic.HashSet<Type>()),Is.False);
        }
        [Test] public void ResidencyRetirementPreservesVisitDeltaAndRegionClock()
        {
            var s=New();s.TryVisit(K(1));s.RecordDelta(Delta("destroyed",1));
            Assert.That(s.TrySetResidency(K(1),true,true,7),Is.True);
            Assert.That(s.TrySetResidency(K(1),false,false,9),Is.True);
            var region=s.GetRegion(K(1));Assert.That(region.Visited,Is.True);Assert.That(region.LastSimulationTick,Is.EqualTo(9));
            Assert.That(s.RegionCount,Is.EqualTo(2));Assert.That(s.GetDeltas(K(1)).Single().Destroyed,Is.True);
            Assert.That(s.TrySetResidency(K(1),true,true,10),Is.True);Assert.That(s.GetDeltas(K(1)).Length,Is.EqualTo(1));
        }
        [Test] public void PlayerCannotMoveIntoUnreadyRegionOrLoseItsOwnPhysics()
        {
            var s=New();Assert.That(s.TryMovePlayer(K(1)),Is.False);
            Assert.That(s.TrySetResidency(K(0),true,true,0),Is.True);
            Assert.That(s.TrySetResidency(K(0),false,false,1),Is.False);
            Assert.That(s.TrySetResidency(K(0),true,false,1),Is.False);
            s.TrySetResidency(K(1),true,true,1);Assert.That(s.TryMovePlayer(K(1)),Is.True);
            Assert.That(s.TrySetResidency(K(0),false,false,2),Is.True);
        }
        [Test] public void PhysicsAndResidentCapsFailWithoutPartiallyAddingARegion()
        {
            var s=New(Small(resident:2,physics:1));s.TrySetResidency(K(0),true,true,1);
            Assert.That(s.TrySetResidency(K(1),true,true,2),Is.False);Assert.That(s.RegionCount,Is.EqualTo(1));
            Assert.That(s.TrySetResidency(K(1),true,false,2),Is.True);
            Assert.That(s.TrySetResidency(K(2),true,false,2),Is.False);Assert.That(s.RegionCount,Is.EqualTo(2));
            Assert.That(s.ResidentCount,Is.EqualTo(2));Assert.That(s.PhysicsCount,Is.EqualTo(1));
        }
        [Test] public void HistoryAndDeltaCapsNeverEvictOrTruncateAcceptedState()
        {
            var s=New(Small(regions:3,resident:3,physics:2));
            s.RecordDelta(Delta("a",1));s.RecordDelta(Delta("b",2));
            Assert.Throws<InvalidOperationException>(()=>s.RecordDelta(Delta("c",3)));
            Assert.That(s.TryVisit(K(3)),Is.False);Assert.That(s.RegionCount,Is.EqualTo(3));Assert.That(s.DeltaCount,Is.EqualTo(2));
            Assert.That(s.GetDeltas(K(1)).Single().DeltaId,Is.EqualTo("a"));Assert.That(s.GetRegion(K(3)),Is.Null);
        }
        [Test] public void DeltaUpdatesKeepIdentityAndRejectRetargetingAtomically()
        {
            var s=New();var d=Delta("a");s.RecordDelta(d);s.RecordDelta(d);Assert.That(s.DeltaCount,Is.EqualTo(1));
            d.Health=7;d.Destroyed=false;s.RecordDelta(d);d.Health=99;
            Assert.That(s.GetDeltas(K(0)).Single().Health,Is.EqualTo(7));
            var wrong=Delta("a",1);Assert.Throws<ArgumentException>(()=>s.RecordDelta(wrong));
            Assert.That(s.GetRegion(K(1)),Is.Null);Assert.That(s.GetDeltas(K(0)).Single().Health,Is.EqualTo(7));
        }
        [TestCase(double.NaN)] [TestCase(double.PositiveInfinity)] [TestCase(-.01)] [TestCase(32d)]
        public void InvalidLocalDeltaCoordinatesDoNotChangeHistory(double value)
        {
            var s=New();var d=Delta("bad",1);d.X=value;
            Assert.Throws<ArgumentException>(()=>s.RecordDelta(d));Assert.That(s.RegionCount,Is.EqualTo(1));Assert.That(s.DeltaCount,Is.Zero);
        }
        [Test] public void PinsAreReferenceCountedByOwnerAndReasonAndProtectGeometry()
        {
            var s=New();s.TrySetResidency(K(1),true,true,0);
            Assert.That(s.TryPin(K(1),1,"duel"),Is.True);Assert.That(s.TryPin(K(1),1,"duel"),Is.True);
            Assert.That(s.TryPin(K(1),2,"attack"),Is.True);Assert.That(s.PinCount,Is.EqualTo(2));
            Assert.That(s.TrySetResidency(K(1),false,false,1),Is.False);
            Assert.That(s.ReleasePin(K(1),1,"duel"),Is.True);Assert.That(s.TrySetResidency(K(1),true,false,1),Is.False);
            Assert.That(s.ReleasePin(K(1),2,"attack"),Is.True);Assert.That(s.TrySetResidency(K(1),false,false,1),Is.True);
        }
        [Test] public void ExternalPinBudgetCountsDistinctKeysAndUsesWideCoordinateArithmetic()
        {
            var s=New(Small(pins:1));Assert.That(s.TryPin(K(int.MinValue),1,"duel"),Is.True);
            Assert.That(s.TryPin(K(int.MinValue),2,"attack"),Is.True);
            Assert.That(s.TryPin(K(int.MaxValue),3,"attack"),Is.False);
            Assert.That(s.PinCount,Is.EqualTo(2));Assert.That(s.GetRegion(K(int.MaxValue)),Is.Null);
        }
        [Test] public void PlayerMoveThatWouldExceedExternalPinsIsRejectedWithoutMoving()
        {
            var s=New(Small(pins:1));s.TryPin(K(-1),1,"duel");s.TryPin(K(1),2,"attack");
            s.TrySetResidency(K(4),true,true,0);
            Assert.That(s.TryMovePlayer(K(4)),Is.False);Assert.That(s.PlayerRegion,Is.EqualTo(K(0)));
        }
        [Test] public void StreamingRequestsDeduplicateReprioritizeAndKeepOriginalOrdinalAndTick()
        {
            var s=New();s.TryRequest(K(1),3,10);s.TryRequest(K(2),2,5);s.TryRequest(K(1),0,50);
            var snapshot=s.Export();Assert.That(snapshot.NextRequestOrdinal,Is.EqualTo(3));Assert.That(snapshot.StreamingQueue.Length,Is.EqualTo(2));
            Assert.That(snapshot.StreamingQueue[0].X,Is.EqualTo(1));Assert.That(snapshot.StreamingQueue[0].Ordinal,Is.EqualTo(1));
            Assert.That(snapshot.StreamingQueue[0].RequestedTick,Is.EqualTo(10));
        }
        [Test] public void QueueCountsInProgressAndFullQueueDoesNotSpendIdentityOrHistory()
        {
            var s=New();s.TryRequest(K(1),0,0);s.TryRequest(K(2),1,0);Assert.That(s.BeginNextRequest(),Is.True);
            Assert.That(s.BeginNextRequest(),Is.False);Assert.That(s.TryRequest(K(3),0,1),Is.False);
            Assert.That(s.RequestCount,Is.EqualTo(2));Assert.That(s.GetRegion(K(3)),Is.Null);Assert.That(s.NextRequestOrdinal,Is.EqualTo(3));
        }
        [Test] public void CancelOnlyUnpinnedSpeculativeRequestsAndKeepTheirAcceptedWorldHistory()
        {
            var s=New();s.TryRequest(K(1),3,0);s.TryRequest(K(2),0,0);
            s.RecordDelta(Delta("kept",1));s.TryPin(K(1),1,"attack");
            Assert.That(s.CancelSpeculativeRequest(K(1)),Is.False);s.ReleasePin(K(1),1,"attack");
            Assert.That(s.CancelSpeculativeRequest(K(1)),Is.True);Assert.That(s.CancelSpeculativeRequest(K(2)),Is.False);
            Assert.That(s.GetDeltas(K(1)).Length,Is.EqualTo(1));Assert.That(s.GetRegion(K(1)),Is.Not.Null);
        }
        [Test] public void FullResidencyDoesNotLoseConstructionOrAdvanceCommitOrdinal()
        {
            var s=New(Small(resident:1,physics:1));s.TrySetResidency(K(0),true,true,0);
            s.TryRequest(K(1),0,0);s.BeginNextRequest();s.AdvanceConstruction(7);
            Assert.That(s.CompleteConstruction(true,1),Is.False);var snapshot=s.Export();
            Assert.That(snapshot.InProgress.GenerationStage,Is.EqualTo(7));Assert.That(snapshot.NextCommitOrdinal,Is.EqualTo(1));
            Assert.That(s.RequestCount,Is.EqualTo(1));
        }
        [Test] public void SuccessfulConstructionPublishesOnlyOnceAndPreservesMonotonicStage()
        {
            var s=New();s.TryRequest(K(1),0,0);s.BeginNextRequest();s.AdvanceConstruction(2);
            Assert.Throws<InvalidOperationException>(()=>s.AdvanceConstruction(1));
            Assert.That(s.CompleteConstruction(true,10),Is.True);Assert.That(s.CompleteConstruction(true,10),Is.False);
            Assert.That(s.NextCommitOrdinal,Is.EqualTo(2));Assert.That(s.RequestCount,Is.Zero);Assert.That(s.GetRegion(K(1)).PhysicsEnabled,Is.True);
            Assert.Throws<ArgumentException>(()=>s.TrySetResidency(K(1),true,true,9));
        }
        [Test] public void DetachedRoundTripPreservesQueueConstructionPinsOriginAndAllLogicalFields()
        {
            var s=New();s.Rebase(100000,-200000);s.TrySetResidency(K(0),true,true,3);
            s.TryVisit(K(-1,2));s.RecordDelta(Delta("rock"));s.TryPin(K(-1,2),77,"duel");
            s.TryRequest(K(-1,2),0,4);s.TryRequest(K(2),1,5);s.BeginNextRequest();s.AdvanceConstruction(11);
            var snapshot=s.Export();var restored=new WorldState(snapshot,Small());var actual=restored.Export();
            Assert.That(JsonUtility.ToJson(actual),Is.EqualTo(JsonUtility.ToJson(snapshot)));
            snapshot.Regions[0].Visited=false;snapshot.Deltas[0].Destroyed=false;snapshot.Pins[0].ReasonId="changed";
            snapshot.StreamingQueue[0].Priority=9;snapshot.InProgress.GenerationStage=99;
            Assert.That(restored.Export().InProgress.GenerationStage,Is.EqualTo(11));Assert.That(restored.Export().Pins[0].ReasonId,Is.EqualTo("duel"));
            Assert.That(restored.Export().StreamingQueue[0].Priority,Is.EqualTo(1));Assert.That(restored.GetDeltas(K(0)).Single().Destroyed,Is.True);
            Assert.That(restored.OriginX,Is.EqualTo(100000));Assert.That(restored.OriginY,Is.EqualTo(-200000));
        }
        [Test] public void InvalidImportsRejectDuplicatesReferencesAndBudgetsWithoutMutatingInput()
        {
            var s=New();s.TryRequest(K(1),0,0);var saved=s.Export();
            saved.StreamingQueue=new[]{saved.StreamingQueue[0],saved.StreamingQueue[0]};
            string before=JsonUtility.ToJson(saved);Assert.Throws<ArgumentException>(()=>new WorldState(saved));Assert.That(JsonUtility.ToJson(saved),Is.EqualTo(before));
            saved=s.Export();saved.Regions=new[]{saved.Regions[0],saved.Regions[0]};Assert.Throws<ArgumentException>(()=>new WorldState(saved));
            saved=s.Export();saved.Pins=new[]{new SessionRegionPin{X=99,OwnerEntityId=1,ReasonId="duel"}};
            Assert.Throws<ArgumentException>(()=>new WorldState(saved));
            Assert.Throws<ArgumentException>(()=>new WorldState(s.Export(),Small(regions:1,resident:1,physics:1)));
        }
        [Test] public void OrdinalOverflowFailsBeforeAcceptingAnotherRequestOrCommit()
        {
            var s=New();var saved=s.Export();saved.NextRequestOrdinal=long.MaxValue;s=new WorldState(saved);
            Assert.Throws<OverflowException>(()=>s.TryRequest(K(1),0,0));Assert.That(s.RegionCount,Is.EqualTo(1));
            var c=New();c.TryRequest(K(1),0,0);c.BeginNextRequest();saved=c.Export();saved.NextCommitOrdinal=long.MaxValue;c=new WorldState(saved);
            Assert.Throws<OverflowException>(()=>c.CompleteConstruction(true,0));Assert.That(c.GetRegion(K(1)).Resident,Is.False);Assert.That(c.RequestCount,Is.EqualTo(1));
        }
        [Test] public void DefaultLimitsMatchSchemaAndRejectLargerCapacities()
        {
            var limits=new WorldLimits();Assert.That(limits.Regions,Is.EqualTo(4096));Assert.That(limits.Deltas,Is.EqualTo(32768));
            Assert.That(limits.Resident,Is.EqualTo(29));Assert.That(limits.Physics,Is.EqualTo(16));Assert.That(limits.Requests,Is.EqualTo(64));
            Assert.Throws<ArgumentException>(()=>new WorldLimits(regions:4097));Assert.Throws<ArgumentException>(()=>new WorldLimits(deltas:32769));
            Assert.Throws<ArgumentException>(()=>new WorldLimits(resident:30));Assert.Throws<ArgumentException>(()=>new WorldLimits(physics:17));
            Assert.Throws<ArgumentException>(()=>new WorldLimits(requests:65));Assert.Throws<ArgumentOutOfRangeException>(()=>new WorldLimits(externalPins:5));
        }
        [TestCase(0d)] [TestCase(-1d)] [TestCase(double.NaN)] [TestCase(double.PositiveInfinity)]
        public void InvalidRegionSizeDoesNotPermitCoordinateMapping(double size)
        {Assert.Throws<ArgumentOutOfRangeException>(()=>RegionKey.FromWorld(0,0,size));}
        [Test] public void ImportRejectsMissingPlayerInvalidClocksAndDuplicatePins()
        {
            var s=New();var saved=s.Export();saved.PlayerRegionX=99;Assert.Throws<ArgumentException>(()=>new WorldState(saved));
            saved=s.Export();saved.Regions[0].LastSimulationTick=-1;Assert.Throws<ArgumentException>(()=>new WorldState(saved));
            saved=s.Export();saved.NextRequestOrdinal=0;Assert.Throws<ArgumentException>(()=>new WorldState(saved));
            s.TryPin(K(1),1,"attack");saved=s.Export();saved.Pins=new[]{saved.Pins[0],saved.Pins[0]};Assert.Throws<ArgumentException>(()=>new WorldState(saved));
        }
        [Test] public void PinRelationCapacityRejectsWithoutAddingAnotherHistoricalRegion()
        {
            var s=New(new WorldLimits(8,2,3,2,2,2,1));s.TryPin(K(1),1,"attack");
            Assert.That(s.TryPin(K(2),2,"attack"),Is.False);Assert.That(s.GetRegion(K(2)),Is.Null);Assert.That(s.PinCount,Is.EqualTo(1));
        }
        private static bool ContainsUnityObject(Type type,System.Collections.Generic.HashSet<Type> seen)
        {
            if(typeof(Object).IsAssignableFrom(type))return true;
            if(type.IsPrimitive||type.IsEnum||type==typeof(string)||!seen.Add(type))return false;
            if(type.IsArray)return ContainsUnityObject(type.GetElementType(),seen);
            if(type.IsGenericType)return type.GetGenericArguments().Any(t=>ContainsUnityObject(t,seen));
            return type.GetFields(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
                .Any(f=>ContainsUnityObject(f.FieldType,seen));
        }
    }

    public class WorldDefinitionTests
    {
        private WorldDefinition definition;
        [SetUp] public void Setup()
        {definition=ScriptableObject.CreateInstance<WorldDefinition>();Set("id",p=>p.stringValue="lake-world");}
        [TearDown] public void Teardown(){Object.DestroyImmediate(definition);}
        [Test] public void DefaultTechnicalProfileCreatesDetachedStateWithoutStartingGeneration()
        {
            Assert.That(definition.IsValid(out var reason),Is.True,reason);Assert.That(definition.CellsPerAxis,Is.EqualTo(32));
            var s=definition.CreateState();Assert.That(s.Seed,Is.EqualTo(42));Assert.That(s.DefinitionId,Is.EqualTo("lake-world"));
            Assert.That(s.RegionCount,Is.EqualTo(1));Assert.That(s.RequestCount,Is.Zero);Assert.That(s.ResidentCount,Is.Zero);
        }
        [Test] public void AuthoredLakeProfileIsValidAndMatchesTheInitialT032Envelope()
        {
            var asset=AssetDatabase.LoadAssetAtPath<WorldDefinition>("Assets/QuackQuack/Content/World/LakeWorld.asset");
            Assert.That(asset,Is.Not.Null);Assert.That(asset.IsValid(out var reason),Is.True,reason);
            Assert.That(asset.Id,Is.EqualTo("lake-world"));Assert.That(asset.Seed,Is.EqualTo(42));
            Assert.That(asset.CreateLimits().Resident,Is.EqualTo(29));Assert.That(asset.CreateLimits().Physics,Is.EqualTo(16));
        }
        [TestCase("generatorVersion",2)] [TestCase("cellsPerAxis",64)] [TestCase("maxResidentRegions",30)]
        [TestCase("maxPhysicsRegions",17)] [TestCase("maxStreamingRequests",65)] [TestCase("maxRegions",4097)]
        [TestCase("maxDeltas",32769)] [TestCase("maxExternalPins",5)] [TestCase("maxConcurrentBuilds",2)]
        [TestCase("maxHostiles",401)] [TestCase("maxMobileAttacks",129)] [TestCase("maxRewards",65537)]
        [TestCase("maxQueryResults",128)] [TestCase("maxPhysicsRegions",9)] [TestCase("cellsPerSlice",65)]
        public void InvalidCapacityProfileCannotCreateAWorld(string field,int value)
        {
            Set(field,p=>p.intValue=value);Assert.That(definition.IsValid(out var reason),Is.False);
            Assert.That(reason,Is.Not.Null.And.Not.Empty);Assert.Throws<InvalidOperationException>(()=>definition.CreateState());
            Assert.Throws<InvalidOperationException>(()=>definition.CreateLimits());
        }
        [TestCase("streamingBudgetMs",float.NaN)] [TestCase("generationBudgetMs",.6f)]
        [TestCase("commitBudgetMs",float.PositiveInfinity)] [TestCase("retireBudgetMs",-.1f)]
        [TestCase("regionReadyMaxMs",1001f)] [TestCase("maxPlayerSpeedEnvelope",17f)]
        [TestCase("regionSize",0f)] [TestCase("collisionSkin",float.NaN)]
        public void InvalidTimeGeometryOrEnvelopeIsRejected(string field,float value)
        {Set(field,p=>p.floatValue=value);Assert.That(definition.IsValid(out _),Is.False);}
        [Test] public void WorldIdMustFitTheSnapshotContentIdLimit()
        {Set("id",p=>p.stringValue=new string('x',129));Assert.That(definition.IsValid(out _),Is.False);}
        private void Set(string field,Action<SerializedProperty> update)
        {var so=new SerializedObject(definition);var property=so.FindProperty(field);Assert.That(property,Is.Not.Null,field);update(property);so.ApplyModifiedPropertiesWithoutUndo();}
    }
}
