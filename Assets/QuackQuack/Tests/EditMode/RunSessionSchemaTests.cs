using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Systems.Run;
using UnityEngine;

namespace QuackQuack.Tests.EditMode
{
    // T008 is the red stage. Only reflection at the missing T009 API boundary:
    // no substitute DTO, validator, serializer or live session is provided here.
    public class RunSessionSchemaTests
    {
        private const string Session = "a67dba2c-caf6-4da7-9d6a-b0236cd28eef";
        private const string Revision = "schema-fixture-003-v1";
        private const long MaxBytes = 32L * 1024 * 1024;
        private static readonly string[] Streams = { "terrain", "spawn", "drops", "offers", "auto-choice" };

        [SetUp] public void RequireProductionContractsBeforeRejectionAssertions()
        { Contract("SaveEnvelope"); Contract("RunSessionSnapshot"); Contract("RunSessionSchema"); }

        [TestCase("", "SchemaVersion ContentRevision GeneratorVersion BuildVersion SessionId SaveRevision SimulationTick Generation IntegrityAlgorithm IntegrityBytes Payload")]
        [TestCase("Payload", "SourcePhase ResumePhase ElapsedSeconds PhysicsAccumulator NextEntityId NextAttackOrdinal NextEventOrdinal Entities RandomStreams Player Build Progression World Actors SpiderWebs Projectiles Areas Rewards Timeline Duel Boss ProducerClocks PendingCommands Result Context Music")]
        [TestCase("Payload.Entities[]", "EntityId OwnerEntityId TargetEntityId")]
        [TestCase("Payload.Player", "EntityId ContentId X Y VelocityX VelocityY Heading Health MaxHealth Breath MaxBreath InvulnerabilityRemaining LastFacingX LastFacingY Terrain Modifiers PrimaryAttack")]
        [TestCase("Payload.Player.PrimaryAttack", "UsesInSequence RecoveryLocked RemainingCooldown LastFacingX LastFacingY SimulationTick AttackOrdinal Waves")]
        [TestCase("Payload.Player.Modifiers[]", "SourceId Attribute Value")]
        [TestCase("Payload.Build", "PrimaryWeaponId Weapons Passives Evolutions RelicIds RerollsRemaining BanishesRemaining ChoiceHistory")]
        [TestCase("Payload.Build.Weapons[]", "ContentId Level")]
        [TestCase("Payload.Build.Passives[]", "ContentId Level")]
        [TestCase("Payload.Progression", "Experience Level PendingLevels UpgradeMode OpenOffer BanishedIds ConfirmedOfferIds")]
        [TestCase("Payload.Progression.OpenOffer", "OfferId Candidates IsClosed")]
        [TestCase("Payload.World", "Seed GeneratorVersion PlayerRegionX PlayerRegionY OriginX OriginY Regions Deltas StreamingQueue Pins")]
        [TestCase("Payload.World.Regions[]", "X Y")]
        [TestCase("Payload.Actors[]", "EntityId ContentId RegionX RegionY X Y VelocityX VelocityY Heading Health MaxHealth OwnerEntityId TargetEntityId Phase RemainingTime NextContactTime NextAttackTime KnockbackX KnockbackY Effects")]
        [TestCase("Payload.SpiderWebs[]", "EntityId OwnerEntityId X Y Radius Phase RemainingTime")]
        [TestCase("Payload.Projectiles[]", "EntityId ContentId OwnerEntityId AttackOrdinal X Y VelocityX VelocityY Age RemainingLife OriginX OriginY DestinationX DestinationY Radius Phase OutboundHitIds InboundHitIds")]
        [TestCase("Payload.Areas[]", "EntityId ContentId OwnerEntityId AttackOrdinal X Y Radius Phase RemainingTime NextDamageTime HitIds")]
        [TestCase("Payload.Rewards", "Defeats Entries PendingOrder IsClosed Closure")]
        [TestCase("Payload.Rewards.Entries[]", "RewardId SourceEntityId DefeatOrdinal Kind Value X Y State AttractionTargetEntityId Emitted Claimed")]
        [TestCase("Payload.Timeline", "Tick ElapsedSeconds EmittedSpecialIds PendingSpawns PendingSpecials ActiveEncounterId Phase")]
        [TestCase("Payload.Duel", "EncounterId Phase RegionKeys ParticipantIds SuspendedCommonIds ExternalQueue BarrierState")]
        [TestCase("Payload.Boss", "EntityId Phase RemainingTime Abilities RefugeStates")]
        [TestCase("Payload.ProducerClocks[]", "ProducerId Tick Accumulator NextEventTime")]
        [TestCase("Payload.PendingCommands[]", "Ordinal Tick Kind SourceEntityId TargetEntityId")]
        [TestCase("Payload.Result", "Outcome Statistics TransactionId TransactionPhase")]
        [TestCase("Payload.Context", "PauseOwners OpenModal FocusId")]
        [TestCase("Payload.Music", "Context ClipId SamplePosition")]
        public void SchemaExposesRequiredStateGroupsAndMembers(string path, string members)
        {
            Type type = TypeAt(Contract("SaveEnvelope"), path);
            foreach (string name in members.Split(' ')) MemberType(type, name);
        }

        [Test]
        public void SchemaGraphIsPureCoreDataWithoutUnityObjectsDelegatesOrOpaqueState()
        {
            var visited = new HashSet<Type>();
            Visit(Contract("SaveEnvelope"), visited);
            Assert.That(Contract("RunSessionSnapshot").Assembly, Is.SameAs(typeof(RunState).Assembly));
        }

        [Test]
        public void DefaultEnvelopeIsInertAndIncompleteRatherThanAnImplicitNewGame()
        {
            int before = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length;
            var bootstrap = GameBootstrap.Instance; var envelope = New(Contract("SaveEnvelope"));
            Assert.That(Get(envelope, "SchemaVersion"), Is.EqualTo(1));
            Assert.That(Get(envelope, "Payload"), Is.Not.Null);
            foreach (string path in new[] { "Entities", "Actors", "Projectiles", "Areas", "SpiderWebs", "RandomStreams", "ProducerClocks", "PendingCommands" })
                Assert.That(((Array)Get(envelope, "Payload." + path)).Length, Is.Zero, path);
            Reject(envelope); // Identity/content/RNG must be explicitly supplied before restore.
            Assert.That(GameBootstrap.Instance, Is.SameAs(bootstrap));
            Assert.That(UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length, Is.EqualTo(before));
        }

        [Test]
        public void MinimalPreparedSnapshotValidatesWithoutStartingEntitiesOrConsumingRandomState()
        {
            int before = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length;
            var bootstrap = GameBootstrap.Instance; var envelope = ValidEnvelope();
            var random = (RandomStreamState[])Get(envelope, "Payload.RandomStreams");
            byte[][] bytes = random.Select(s => s.StateBytes).ToArray();
            Validate(envelope); Validate(envelope);
            Assert.That(GameBootstrap.Instance, Is.SameAs(bootstrap));
            Assert.That(UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length, Is.EqualTo(before));
            Assert.That(Get(envelope, "Payload.SourcePhase"), Is.EqualTo(RunPhase.Playing));
            Assert.That(Get(envelope, "SimulationTick"), Is.EqualTo(0L));
            for (int i=0;i<random.Length;i++) { Assert.That(random[i].DrawCount, Is.Zero); Assert.That(random[i].StateBytes, Is.EqualTo(bytes[i])); }
        }

        [TestCase(-1)] [TestCase(0)] [TestCase(2)] [TestCase(int.MaxValue)]
        public void UnsupportedSchemaVersionIsRejectedWithoutRewritingIt(int version)
        { var e=ValidEnvelope(); Set(e,"SchemaVersion",version); Reject(e); Assert.That(Get(e,"SchemaVersion"),Is.EqualTo(version)); }

        [TestCase(null)] [TestCase("")] [TestCase(" ")] [TestCase("other-content")]
        public void ContentRevisionMustMatchTheExpectedRevision(string revision)
        { var e=ValidEnvelope(); Set(e,"ContentRevision",revision); Reject(e); }

        [TestCase(-1)] [TestCase(0)] [TestCase(2)] [TestCase(int.MaxValue)]
        public void IncompatibleGeneratorVersionIsRejected(int version)
        { var e=ValidEnvelope(); Set(e,"GeneratorVersion",version); Reject(e); }

        [Test] public void WorldAndEnvelopeGeneratorVersionsMustAgree()
        { var e=ValidEnvelope(); Set(e,"Payload.World.GeneratorVersion",2); Reject(e); }

        [Test] public void NullEnvelopeCannotCreateAnImplicitSession()
        { Reject(null); }

        [TestCase("Payload.SourcePhase")] [TestCase("Payload.ResumePhase")]
        public void UnknownPhaseValuesAreRejected(string path)
        { var e=ValidEnvelope(); Set(e,path,int.MaxValue); Reject(e); }

        [TestCase(null)] [TestCase("")] [TestCase("not-a-session")] [TestCase("00000000-0000-0000-0000-000000000000")]
        [TestCase("a67dba2ccaf64da79d6ab0236cd28eef")]
        public void SessionIdentityRequiresANonemptyCanonicalDashedGuid(string value)
        { var e=ValidEnvelope(); Set(e,"SessionId",value); Reject(e); }

        [TestCase("SaveRevision")] [TestCase("Generation")] [TestCase("Payload.NextEntityId")]
        [TestCase("Payload.NextAttackOrdinal")] [TestCase("Payload.NextEventOrdinal")]
        public void SequenceCountersArePositiveInt64(string path)
        {
            Assert.That(TypeAt(Contract("SaveEnvelope"),path),Is.EqualTo(typeof(long)));
            foreach(long value in new[]{0L,-1L}) { var e=ValidEnvelope(); Set(e,path,value); Reject(e); }
        }

        [Test] public void TicksMayStartAtZeroButCannotBeNegative()
        { var e=ValidEnvelope(); Validate(e); Set(e,"SimulationTick",-1L); Reject(e); }

        [Test] public void LogicalEntityIdsRetainAll64Bits()
        {
            var e=ValidEnvelope(); long id=(long)int.MaxValue+71;
            Set(e,"Payload.Player.EntityId",id); Set(e,"Payload.NextEntityId",id+1);
            Set(((Array)Get(e,"Payload.Entities")).GetValue(0),"EntityId",id); Validate(e);
            Assert.That(Get(e,"Payload.Player.EntityId"),Is.EqualTo(id));
        }

        [TestCase(0L)] [TestCase(-1L)] [TestCase(long.MaxValue)]
        public void InvalidOrUnallocatableEntityIdsAreRejected(long id)
        { var e=ValidEnvelope(); Set(((Array)Get(e,"Payload.Entities")).GetValue(0),"EntityId",id); Set(e,"Payload.Player.EntityId",id); Reject(e); }

        [TestCase("OwnerEntityId")] [TestCase("TargetEntityId")]
        public void RelationshipsCannotPointOutsideTheIdentityRegistry(string member)
        { var e=ValidEnvelope(); Set(((Array)Get(e,"Payload.Entities")).GetValue(0),member,999L); Reject(e); }

        [Test] public void DuplicateDescriptorsAreRejectedEvenIfTheirOtherFieldsMatch()
        { var e=ValidEnvelope(); var one=(Array)Get(e,"Payload.Entities"); var two=Array.CreateInstance(one.GetType().GetElementType(),2); two.SetValue(one.GetValue(0),0); two.SetValue(one.GetValue(0),1); Set(e,"Payload.Entities",two); Reject(e); }

        [Test] public void NextEntityIdCannotBeReconstructedFromTheCurrentLiveSet()
        {
            var e=ValidEnvelope(); Set(e,"Payload.NextEntityId",1000L); Validate(e);
            Assert.That(Get(e,"Payload.NextEntityId"),Is.EqualTo(1000L));
            Set(e,"Payload.NextEntityId",1L); Reject(e);
        }

        [Test] public void UnregisteredPlayerIsRejected()
        { var e=ValidEnvelope(); Set(e,"Payload.Entities",Array.CreateInstance(TypeAt(Contract("SaveEnvelope"),"Payload.Entities[]"),0)); Reject(e); }

        [Test] public void ForwardReferencesAndRetainedDestroyedOriginsAreLegal()
        {
            var e=ValidEnvelope(); var type=TypeAt(Contract("SaveEnvelope"),"Payload.Entities[]"); var entities=Array.CreateInstance(type,2);
            var player=New(type); Set(player,"EntityId",1L); Set(player,"TargetEntityId",2L);
            var retained=New(type); Set(retained,"EntityId",2L); Set(retained,"OwnerEntityId",1L);
            entities.SetValue(player,0); entities.SetValue(retained,1); Set(e,"Payload.Entities",entities); Set(e,"Payload.NextEntityId",3L);
            Validate(e); // A descriptor need not have a live enemy GameObject.
        }

        private static IEnumerable NonFiniteCases()
        {
            foreach(string path in new[]{"Payload.ElapsedSeconds","Payload.PhysicsAccumulator","Payload.Player.X","Payload.Player.Y","Payload.Player.VelocityX","Payload.Player.VelocityY","Payload.Player.Heading","Payload.Player.Health","Payload.Player.MaxHealth","Payload.Player.Breath","Payload.Player.MaxBreath","Payload.Player.InvulnerabilityRemaining","Payload.Player.PrimaryAttack.RemainingCooldown","Payload.World.OriginX","Payload.World.OriginY","Payload.Timeline.ElapsedSeconds","Payload.Boss.RemainingTime","Payload.Player.LastFacingX","Payload.Player.LastFacingY","Payload.Player.PrimaryAttack.LastFacingX","Payload.Player.PrimaryAttack.LastFacingY"})
                foreach(double value in new[]{double.NaN,double.PositiveInfinity,double.NegativeInfinity})
                    yield return new TestCaseData(path,value).SetName("NonFinite_"+path+"_"+value);
        }
        [TestCaseSource(nameof(NonFiniteCases))]
        public void NonFiniteGameplayValuesAreRejectedInsteadOfNormalized(string path,double value)
        { var e=ValidEnvelope(); Set(e,path,value); Reject(e); Assert.That(double.IsNaN(Convert.ToDouble(Get(e,path))),Is.EqualTo(double.IsNaN(value))); }

        [TestCase("Payload.ElapsedSeconds")] [TestCase("Payload.PhysicsAccumulator")]
        [TestCase("Payload.Player.InvulnerabilityRemaining")] [TestCase("Payload.Player.PrimaryAttack.RemainingCooldown")]
        public void RemainingTimesAndAccumulatorsCannotBeNegative(string path)
        { var e=ValidEnvelope(); Set(e,path,-0.01); Reject(e); }

        [TestCase("Payload.Player.Health","Payload.Player.MaxHealth")]
        [TestCase("Payload.Player.Breath","Payload.Player.MaxBreath")]
        public void ResourcesMustRemainWithinTheirSavedMaximum(string value,string maximum)
        { var e=ValidEnvelope(); Set(e,value,101); Reject(e); e=ValidEnvelope(); Set(e,maximum,0); Reject(e); }

        [TestCase(-1)] [TestCase(4)]
        public void PrimaryUseCounterCannotEscapeItsThreeUseSequence(int count)
        { var e=ValidEnvelope(); Set(e,"Payload.Player.PrimaryAttack.UsesInSequence",count); Reject(e); }

        [TestCase(0)] [TestCase(3)]
        public void ValidPrimarySequenceAndRecoveryLockArePreserved(int count)
        { var e=ValidEnvelope(); Set(e,"Payload.Player.PrimaryAttack.UsesInSequence",count); Set(e,"Payload.Player.PrimaryAttack.RecoveryLocked",true); Validate(e); Assert.That(Get(e,"Payload.Player.PrimaryAttack.RecoveryLocked"),Is.True); Assert.That(Get(e,"Payload.Player.PrimaryAttack.UsesInSequence"),Is.EqualTo(count)); }

        [Test] public void EveryRequiredRandomStreamMustExistExactlyOnce()
        {
            foreach(string stream in Streams)
            {
                var e=ValidEnvelope(); var states=(RandomStreamState[])Get(e,"Payload.RandomStreams");
                Set(e,"Payload.RandomStreams",states.Where(s=>s.StreamId!=stream).ToArray()); Reject(e);
            }
            var duplicate=ValidEnvelope(); var entries=(RandomStreamState[])Get(duplicate,"Payload.RandomStreams"); entries[4]=entries[0]; Reject(duplicate);
        }

        [Test] public void UnsupportedRandomAlgorithmStateCannotHideInsideAnOtherwiseValidEnvelope()
        {
            var e=ValidEnvelope(); var states=(RandomStreamState[])Get(e,"Payload.RandomStreams"); var s=states[0];
            states[0]=new RandomStreamState("unsupported",1,s.StreamId,0,s.StateBytes); Reject(e);
        }

        [TestCase(127)] [TestCase(128)]
        public void ContentRevisionAcceptsItsUtf8ByteBoundary(int count)
        { string revision=new string('a',count); var e=ValidEnvelope(); Set(e,"ContentRevision",revision); Validate(e,revision:revision); }

        [Test] public void Utf8ByteLengthRatherThanCharacterCountBoundsIdentifiers()
        {
            var e=ValidEnvelope(); string revision=new string('\u00e9',64); Set(e,"ContentRevision",revision); Validate(e,revision:revision);
            revision+="a"; Set(e,"ContentRevision",revision); Reject(e,revision:revision);
            e=ValidEnvelope(); Set(e,"Payload.Player.ContentId",new string('a',129)); Reject(e);
        }

        [TestCase(0L)] [TestCase(-1L)] [TestCase(MaxBytes+1)] [TestCase(long.MaxValue)]
        public void SerializedLengthRejectsEmptyNegativeExcessiveAndOverflowingInput(long bytes)
        { Reject(ValidEnvelope(),bytes:bytes); }

        [TestCase(MaxBytes-1)] [TestCase(MaxBytes)]
        public void SerializedLengthAcceptsTheInclusivePolicyBoundary(long bytes)
        { Validate(ValidEnvelope(),bytes:bytes); } // Metadata preflight, not a serializer capacity proof.

        [TestCase(0)] [TestCase(-1)] [TestCase(33)] [TestCase(int.MaxValue)]
        public void StructuralDepthRejectsInvalidAndExcessiveInput(int depth)
        { Reject(ValidEnvelope(),depth:depth); }
        [TestCase(31)] [TestCase(32)] public void StructuralDepthAcceptsItsInclusiveBoundary(int depth)
        { Validate(ValidEnvelope(),depth:depth); }

        [TestCase("Actors",400)] [TestCase("Projectiles",128)] [TestCase("Areas",128)]
        [TestCase("HitIds",512)] [TestCase("PendingSpawns",32)] [TestCase("PendingSpecials",3)]
        [TestCase("ResidentRegions",29)] [TestCase("PhysicsRegions",16)] [TestCase("StreamingQueue",64)]
        [TestCase("Regions",4096)] [TestCase("WorldDeltas",32768)] [TestCase("PendingCommands",256)]
        [TestCase("PendingLevels",1024)] [TestCase("ChoiceHistory",1024)]
        [TestCase("Defeats",32768)] [TestCase("RewardEntries",65536)] [TestCase("RandomStreams",8)] [TestCase("RandomStateBytes",256)]
        public void CollectionLimitsAcceptBoundaryAndRejectOverflowWithoutNarrowing(string category,int limit)
        {
            foreach(long count in new[]{0L,(long)limit-1,limit}) ValidateCount(category,count);
            foreach(long count in new[]{-1L,(long)limit+1,long.MaxValue})
                Assert.That(()=>ValidateCount(category,count),Throws.InstanceOf<ArgumentException>(),category+":"+count);
        }

        [Test] public void UnknownCountCategoryCannotBypassPreflight()
        { Assert.That(()=>ValidateCount("unknown",1),Throws.InstanceOf<ArgumentException>()); }

        [TestCase(0)] [TestCase(399)] [TestCase(400)] [TestCase(401)]
        public void ActualActorArrayIsCheckedAlongWithItsLogicalIdentityGraph(int count)
        {
            var e=WithActors(count);
            if(count<=400) Validate(e); else Reject(e);
        }

        [TestCase("OwnerEntityId")] [TestCase("TargetEntityId")]
        public void ActualActorRelationshipsMustResolveInTheRegistry(string member)
        {
            var e=WithActors(1); Validate(e);
            Set(((Array)Get(e,"Payload.Actors")).GetValue(0),member,999L); Reject(e);
        }

        [Test] public void DuplicateLiveActorsCannotShareOneLogicalDescriptor()
        {
            var e=WithActors(2); Validate(e); var actors=(Array)Get(e,"Payload.Actors");
            actors.SetValue(actors.GetValue(0),1); Reject(e);
        }

        private static object WithActors(int count)
        {
            var e=ValidEnvelope(); var actors=Array.CreateInstance(TypeAt(Contract("SaveEnvelope"),"Payload.Actors[]"),count);
            var entityType=TypeAt(Contract("SaveEnvelope"),"Payload.Entities[]"); var entities=Array.CreateInstance(entityType,count+1);
            entities.SetValue(((Array)Get(e,"Payload.Entities")).GetValue(0),0);
            for(int i=0;i<count;i++)
            {
                var actor=New(actors.GetType().GetElementType()); Set(actor,"EntityId",i+2L); Set(actor,"ContentId","formiga"); Set(actor,"Health",1); Set(actor,"MaxHealth",1); actors.SetValue(actor,i);
                var identity=New(entityType); Set(identity,"EntityId",i+2L); entities.SetValue(identity,i+1);
            }
            Set(e,"Payload.Actors",actors); Set(e,"Payload.Entities",entities); Set(e,"Payload.NextEntityId",count+2L);
            return e;
        }

        [TestCase(0)] [TestCase(4095)] [TestCase(4096)] [TestCase(4097)]
        public void ActualRegionRecordsRespectTheSnapshotBoundWithoutDroppingHistory(int count)
        {
            var e=ValidEnvelope(); var type=TypeAt(Contract("SaveEnvelope"),"Payload.World.Regions[]"); var regions=Array.CreateInstance(type,count);
            for(int i=0;i<count;i++){var region=New(type);Set(region,"X",i);Set(region,"Y",0);regions.SetValue(region,i);}
            Set(e,"Payload.World.Regions",regions);
            if(count>0&&count<=4096) Validate(e); else Reject(e); // The player region must exist.
            Assert.That(((Array)Get(e,"Payload.World.Regions")).Length,Is.EqualTo(count));
        }

        [TestCase("Payload")] [TestCase("Payload.Player")] [TestCase("Payload.Build")]
        [TestCase("Payload.World")] [TestCase("Payload.Rewards")] [TestCase("Payload.Timeline")]
        [TestCase("Payload.Context")] [TestCase("Payload.Entities")] [TestCase("Payload.RandomStreams")]
        public void MissingRequiredGroupCannotBeTreatedAsAnEmptyOrNewSession(string path)
        { var e=ValidEnvelope(); Set(e,path,null); Reject(e); }

        [Test] public void SnapshotMustNotPersistHeldInputOrUserPreferenceOverrides()
        {
            foreach(string typePath in new[]{"Payload","Payload.Context","Payload.Player","Payload.Music"})
                foreach(string name in new[]{"QuackPressed","SubmitPressed","HeldButtons","PointerDown","MasterVolume","MusicVolume","SfxVolume","ControlProfile"})
                    Assert.That(Find(TypeAt(Contract("SaveEnvelope"),typePath),name),Is.Null,typePath+"."+name);
        }

        private static object ValidEnvelope()
        {
            var e=New(Contract("SaveEnvelope"));
            Set(e,"SchemaVersion",1); Set(e,"ContentRevision",Revision); Set(e,"GeneratorVersion",1); Set(e,"BuildVersion","T008-fixture");
            Set(e,"SessionId",Session); Set(e,"SaveRevision",1L); Set(e,"Generation",1L); Set(e,"SimulationTick",0L);
            Set(e,"Payload.SourcePhase",RunPhase.Playing); Set(e,"Payload.ResumePhase",RunPhase.Playing);
            Set(e,"Payload.NextEntityId",2L); Set(e,"Payload.NextAttackOrdinal",1L); Set(e,"Payload.NextEventOrdinal",1L);
            Set(e,"Payload.RandomStreams",new SimulationRandomStreams(42).ExportStates());
            Set(e,"Payload.World.Seed",42); Set(e,"Payload.World.GeneratorVersion",1);
            var regionType=TypeAt(Contract("SaveEnvelope"),"Payload.World.Regions[]");
            var regions=Array.CreateInstance(regionType,1); regions.SetValue(New(regionType),0); Set(e,"Payload.World.Regions",regions);
            Set(e,"Payload.Player.EntityId",1L); Set(e,"Payload.Player.ContentId","pato");
            Set(e,"Payload.Player.Health",100); Set(e,"Payload.Player.MaxHealth",100); Set(e,"Payload.Player.Breath",100); Set(e,"Payload.Player.MaxBreath",100);
            Set(e,"Payload.Player.LastFacingX",1); Set(e,"Payload.Player.PrimaryAttack.LastFacingX",1);
            Set(e,"Payload.Build.PrimaryWeaponId","quack-frontal");
            var weapons=Array.CreateInstance(TypeAt(Contract("SaveEnvelope"),"Payload.Build.Weapons[]"),1);
            var weapon=New(weapons.GetType().GetElementType()); Set(weapon,"ContentId","quack-frontal"); Set(weapon,"Level",1); weapons.SetValue(weapon,0); Set(e,"Payload.Build.Weapons",weapons);
            Set(e,"Payload.Progression.Level",1);
            var entities=Array.CreateInstance(TypeAt(Contract("SaveEnvelope"),"Payload.Entities[]"),1);
            var player=New(entities.GetType().GetElementType()); Set(player,"EntityId",1L); entities.SetValue(player,0); Set(e,"Payload.Entities",entities);
            return e;
        }

        private static void Validate(object envelope,long bytes=1024,int depth=16,string revision=Revision)
        { Invoke("Validate",new[]{Contract("SaveEnvelope"),typeof(string),typeof(int),typeof(long),typeof(int)},envelope,revision,1,bytes,depth); }
        private static void Reject(object envelope,long bytes=1024,int depth=16,string revision=Revision)
        { Assert.That(()=>Validate(envelope,bytes,depth,revision),Throws.InstanceOf<ArgumentException>()); }
        private static void ValidateCount(string category,long count)
        { Invoke("ValidateCollectionCount",new[]{typeof(string),typeof(long)},category,count); }
        private static void Invoke(string method,Type[] signature,params object[] arguments)
        {
            var api=Contract("RunSessionSchema").GetMethod(method,BindingFlags.Public|BindingFlags.Static,null,signature,null);
            Assert.That(api,Is.Not.Null,"T009_CONTRACT: missing RunSessionSchema."+method);
            try{api.Invoke(null,arguments);}catch(TargetInvocationException ex) when(ex.InnerException!=null){ExceptionDispatchInfo.Capture(ex.InnerException).Throw();throw;}
        }
        private static Type Contract(string name)
        {
            var type=typeof(RunState).Assembly.GetType("QuackQuack.Core.Run."+name,false);
            Assert.That(type,Is.Not.Null,"T009_PENDING: production type "+name+" is not implemented. T008 defines schema tests only.");return type;
        }
        private static object New(Type type)
        { Assert.That(type.GetConstructor(Type.EmptyTypes),Is.Not.Null,"T009_CONTRACT: public parameterless DTO constructor: "+type);return Activator.CreateInstance(type); }
        private static MemberInfo Find(Type type,string name)
        { return (MemberInfo)type.GetField(name,BindingFlags.Public|BindingFlags.Instance)??type.GetProperty(name,BindingFlags.Public|BindingFlags.Instance); }
        private static Type MemberType(Type type,string name)
        {
            var member=Find(type,name);Assert.That(member,Is.Not.Null,"T009_CONTRACT: missing "+type.Name+"."+name);
            return member is FieldInfo field?field.FieldType:((PropertyInfo)member).PropertyType;
        }
        private static Type TypeAt(Type root,string path)
        {
            foreach(string segment in path.Split(new[]{'.'},StringSplitOptions.RemoveEmptyEntries))
            {bool array=segment.EndsWith("[]",StringComparison.Ordinal);root=MemberType(root,array?segment.Substring(0,segment.Length-2):segment);if(array){Assert.That(root.IsArray,Is.True,"T009_CONTRACT: expected array "+segment);root=root.GetElementType();}}
            return root;
        }
        private static object Get(object root,string path)
        {
            foreach(string segment in path.Split('.'))
            {Assert.That(root,Is.Not.Null,"T009_CONTRACT: missing object before "+segment);var member=Find(root.GetType(),segment);MemberType(root.GetType(),segment);root=member is FieldInfo field?field.GetValue(root):((PropertyInfo)member).GetValue(root);}
            return root;
        }
        private static void Set(object root,string path,object value)
        {
            int dot=path.LastIndexOf('.');if(dot>=0){root=Get(root,path.Substring(0,dot));path=path.Substring(dot+1);}
            var type=MemberType(root.GetType(),path);var member=Find(root.GetType(),path);
            if(value!=null&&!type.IsInstanceOfType(value))value=type.IsEnum?Enum.ToObject(type,value):Convert.ChangeType(value,type,System.Globalization.CultureInfo.InvariantCulture);
            if(member is FieldInfo field)field.SetValue(root,value);else{var property=(PropertyInfo)member;Assert.That(property.SetMethod!=null&&property.SetMethod.IsPublic,Is.True,"T009_CONTRACT: writable DTO "+path);property.SetValue(root,value);}
        }
        private static void Visit(Type type,HashSet<Type> visited)
        {
            if(!visited.Add(type))return;
            Assert.That(type,Is.Not.EqualTo(typeof(object)),"Opaque state hides schema fields.");
            Assert.That(type.Namespace==null||!type.Namespace.StartsWith("UnityEngine",StringComparison.Ordinal),Is.True,"Unity state in DTO: "+type);
            Assert.That(typeof(Delegate).IsAssignableFrom(type)||type==typeof(System.Random),Is.False,"Runtime state in DTO: "+type);
            if(type.IsArray){Visit(type.GetElementType(),visited);return;}
            foreach(var argument in type.GetGenericArguments())Visit(argument,visited);
            if(type.IsPrimitive||type.IsEnum||type==typeof(string)||type.Namespace=="System"||type.Namespace?.StartsWith("System.Collections",StringComparison.Ordinal)==true)return;
            Assert.That(type.Assembly,Is.SameAs(typeof(RunState).Assembly),"DTO must remain in Core: "+type);
            foreach(var field in type.GetFields(BindingFlags.Public|BindingFlags.Instance))Visit(field.FieldType,visited);
            foreach(var property in type.GetProperties(BindingFlags.Public|BindingFlags.Instance))Visit(property.PropertyType,visited);
        }
    }
}
