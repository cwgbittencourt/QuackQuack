using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using NUnit.Framework;
using QuackQuack.Core.Run;
using QuackQuack.Core.Shared;
using QuackQuack.Core.Progression;
using QuackQuack.Systems.Upgrades;

namespace QuackQuack.Tests.EditMode
{
    // T006 specifies game simulation replay. T007 supplies the generator/state;
    // the reflection boundary keeps this red stage compilable without a fake RNG.
    public class RandomStreamStateTests
    {
        private static readonly string[] StreamIds = { "terrain", "spawn", "drops", "offers", "auto-choice" };
        private const int ContinuationLength = 1024;

        [SetUp]
        public void RequireProductionTypesBeforeAssertionsThatExpectInvalidStateRejection()
        {
            StateType();
            GeneratorType();
        }

        [Test]
        public void ProductionTypesBelongToCoreWithoutUnityObjectInheritance()
        {
            foreach (var type in new[] { StateType(), GeneratorType() })
            {
                Assert.That(type.Assembly, Is.SameAs(typeof(RunState).Assembly));
                Assert.That(typeof(UnityEngine.Object).IsAssignableFrom(type), Is.False);
                Assert.That(type.IsAbstract, Is.False);
            }
        }

        [TestCaseSource(nameof(StreamIds))]
        public void SameSeedAndStreamReproduceTheSameRawDraws(string streamId)
        {
            var first = New(42, streamId); var second = New(42, streamId);
            Assert.That(first.DrawCount, Is.Zero);
            Assert.That(first.StreamId, Is.EqualTo(streamId));
            for (int i = 0; i < ContinuationLength; i++)
                Assert.That(first.NextUInt32(), Is.EqualTo(second.NextUInt32()), "Draw " + i);
            Assert.That(first.DrawCount, Is.EqualTo((long)ContinuationLength));
            EqualState(first.Export(), second.Export());
        }

        [TestCaseSource(nameof(StreamIds))]
        public void ImportContinuesTheNext1024DrawsAfterTheConsumedPrefix(string streamId)
        {
            var original = New(42, streamId);
            for (int i = 0; i < 37; i++) original.NextUInt32();
            var saved = original.Export();
            Assert.That(saved.DrawCount, Is.EqualTo(37L));
            var restored = Import(saved);
            EqualState(saved, restored.Export());
            Assert.That(restored.StreamId, Is.EqualTo(streamId));
            for (int i = 0; i < ContinuationLength; i++)
                Assert.That(restored.NextUInt32(), Is.EqualTo(original.NextUInt32()), "Continuation " + i);
            Assert.That(restored.DrawCount, Is.EqualTo(37L + ContinuationLength));
            EqualState(original.Export(), restored.Export());
            Assert.That(saved.DrawCount, Is.EqualTo(37L), "An exported snapshot cannot advance with its generator.");
        }

        [TestCaseSource(nameof(StreamIds))]
        public void MixedConsumerCallsResumeExactlyWithoutAssumingOneWordPerCall(string streamId)
        {
            var original = New(-1729, streamId);
            for (int i = 0; i < 53; i++)
            {
                original.NextInt(17); original.NextDouble(); original.NextUInt32();
            }
            var restored = Import(original.Export());
            for (int i = 0; i < ContinuationLength; i++)
            {
                Assert.That(restored.NextInt(7), Is.EqualTo(original.NextInt(7)));
                Assert.That(restored.NextDouble(), Is.EqualTo(original.NextDouble()));
                Assert.That(restored.NextUInt32(), Is.EqualTo(original.NextUInt32()));
            }
            EqualState(original.Export(), restored.Export());
        }

        [TestCase(0)] [TestCase(-1)] [TestCase(42)]
        [TestCase(int.MinValue)] [TestCase(int.MaxValue)]
        public void BoundarySeedsCanRoundTripEveryStream(int seed)
        {
            foreach (string streamId in StreamIds)
            {
                var original = New(seed, streamId);
                for (int i = 0; i < 19; i++) original.NextUInt32();
                var restored = Import(original.Export());
                for (int i = 0; i < ContinuationLength; i++)
                    Assert.That(restored.NextUInt32(), Is.EqualTo(original.NextUInt32()), streamId + ":" + i);
            }
        }

        [TestCaseSource(nameof(StreamIds))]
        public void ConsumingOtherStreamsDoesNotChangeThisStreamsContinuation(string streamId)
        {
            var reference = New(71, streamId);
            var expected = new uint[ContinuationLength];
            for (int i = 0; i < expected.Length; i++) expected[i] = reference.NextUInt32();

            var subject = New(71, streamId);
            var others = new Generator[StreamIds.Length - 1]; int slot = 0;
            foreach (string other in StreamIds) if (other != streamId) others[slot++] = New(71, other);
            for (int i = 0; i < expected.Length; i++)
            {
                foreach (var other in others)
                {
                    other.NextDouble(); other.NextInt(31); other.NextUInt32();
                }
                Assert.That(subject.NextUInt32(), Is.EqualTo(expected[i]), "Other producer affected " + streamId);
            }
            EqualState(reference.Export(), subject.Export());
        }

        [Test]
        public void StreamTagSelectsADistinctReproducibleSequenceForTheSameSeed()
        {
            var vectors = new uint[StreamIds.Length][];
            for (int stream = 0; stream < StreamIds.Length; stream++)
            {
                var generator = New(42, StreamIds[stream]); vectors[stream] = new uint[16];
                for (int i = 0; i < 16; i++) vectors[stream][i] = generator.NextUInt32();
                for (int previous = 0; previous < stream; previous++)
                    Assert.That(vectors[stream], Is.Not.EqualTo(vectors[previous]), "Stream tag must participate in initialization.");
            }
        }

        [Test]
        public void ExportIsReadOnlyAndDoesNotConsumeAnyDraw()
        {
            var generator = New(42, "drops"); generator.NextUInt32();
            var before = generator.Export();
            for (int i = 0; i < 10; i++) EqualState(before, generator.Export());
            Assert.That(generator.DrawCount, Is.EqualTo(1L));
            var control = Import(before);
            Assert.That(generator.NextUInt32(), Is.EqualTo(control.NextUInt32()));
        }

        [Test]
        public void ExportIncludesTheAlgorithmVersionStreamCountAndBoundedStatePayload()
        {
            var saved = New(42, "offers").Export();
            Assert.That(string.IsNullOrWhiteSpace(saved.AlgorithmId), Is.False);
            Assert.That(Encoding.UTF8.GetByteCount(saved.AlgorithmId), Is.LessThanOrEqualTo(128));
            Assert.That(saved.AlgorithmVersion, Is.EqualTo(1), "Initial export contract starts at version one.");
            Assert.That(saved.StreamId, Is.EqualTo("offers"));
            Assert.That(saved.DrawCount, Is.Zero);
            Assert.That(saved.Bytes, Is.Not.Null);
            Assert.That(saved.Bytes.Length, Is.InRange(1, 256));
        }

        [Test]
        public void SavedStateIsNotReplacedWithOnlyTheOriginalSeed()
        {
            var original = New(42, "spawn");
            for (int i = 0; i < 100; i++) original.NextUInt32();
            var restored = Import(original.Export()); var restarted = New(42, "spawn");
            var next = new uint[64]; var initial = new uint[64];
            for (int i = 0; i < next.Length; i++)
            {
                next[i] = original.NextUInt32(); initial[i] = restarted.NextUInt32();
                Assert.That(restored.NextUInt32(), Is.EqualTo(next[i]));
            }
            Assert.That(next, Is.Not.EqualTo(initial), "Continuation must use consumed state, not a seed-only restart.");
        }

        [Test]
        public void StateGetterDoesNotExposeItsMutableBackingBytes()
        {
            var generator = New(42, "drops"); var snapshot = generator.Export();
            byte[] expected = snapshot.Bytes; byte[] exposed = snapshot.Bytes;
            exposed[0] ^= 0xff;
            Assert.That(snapshot.Bytes, Is.EqualTo(expected));
            var control = Import(snapshot);
            Assert.That(generator.NextUInt32(), Is.EqualTo(control.NextUInt32()));
        }

        [Test]
        public void StateConstructorCopiesTheSuppliedPayload()
        {
            var original = New(42, "terrain"); original.NextUInt32(); var saved = original.Export();
            byte[] supplied = saved.Bytes;
            var detached = State(saved.AlgorithmId, saved.AlgorithmVersion, saved.StreamId, saved.DrawCount, supplied);
            supplied[0] ^= 0xff;
            EqualState(saved, detached);
            Assert.That(Import(detached).NextUInt32(), Is.EqualTo(original.NextUInt32()));
        }

        [Test]
        public void ReusingOneSnapshotCreatesIndependentGeneratorsAndLeavesItUnchanged()
        {
            var source = New(42, "auto-choice"); source.NextUInt32(); var saved = source.Export();
            var first = Import(saved); var second = Import(saved); var control = Import(saved);
            for (int i = 0; i < 100; i++) first.NextUInt32();
            EqualState(saved, second.Export());
            for (int i = 0; i < ContinuationLength; i++)
                Assert.That(second.NextUInt32(), Is.EqualTo(control.NextUInt32()));
            Assert.That(saved.DrawCount, Is.EqualTo(1L));
            Assert.That(source.DrawCount, Is.EqualTo(1L));
        }

        [TestCase(0)] [TestCase(-1)] [TestCase(int.MaxValue)]
        public void UnsupportedAlgorithmVersionsAreRejected(int version)
        {
            var saved = New(42, "spawn").Export();
            Assert.That(() => Import(State(saved.AlgorithmId, version, saved.StreamId, saved.DrawCount, saved.Bytes)),
                Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(null)] [TestCase("")] [TestCase(" ")] [TestCase("unsupported/fixture")]
        public void InvalidOrUnknownAlgorithmsAreRejected(string algorithm)
        {
            var saved = New(42, "drops").Export();
            Assert.That(() => Import(State(algorithm, saved.AlgorithmVersion, saved.StreamId, saved.DrawCount, saved.Bytes)),
                Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(null)] [TestCase("")] [TestCase(" ")] [TestCase("unknown-stream")]
        public void InvalidStreamTagsAreRejectedOnCreation(string streamId)
        {
            Assert.That(() => New(42, streamId), Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(null)] [TestCase("")] [TestCase(" ")] [TestCase("unknown-stream")]
        public void InvalidStreamTagsAreRejectedOnImport(string streamId)
        {
            var saved = New(42, "offers").Export();
            Assert.That(() => Import(State(saved.AlgorithmId, saved.AlgorithmVersion, streamId, saved.DrawCount, saved.Bytes)),
                Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(-1L)] [TestCase(long.MinValue)]
        public void NegativeDrawCountsAreRejected(long drawCount)
        {
            var saved = New(42, "terrain").Export();
            Assert.That(() => Import(State(saved.AlgorithmId, saved.AlgorithmVersion, saved.StreamId, drawCount, saved.Bytes)),
                Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(-1)] [TestCase(0)] [TestCase(257)]
        public void NullEmptyOrExcessiveStatePayloadIsRejected(int length)
        {
            var saved = New(42, "auto-choice").Export();
            byte[] payload = length < 0 ? null : new byte[length];
            Assert.That(() => Import(State(saved.AlgorithmId, saved.AlgorithmVersion, saved.StreamId, saved.DrawCount, payload)),
                Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(-1)] [TestCase(1)]
        public void TruncatedOrTrailingStateBytesAreRejected(int change)
        {
            var saved = New(42, "spawn").Export(); byte[] original = saved.Bytes;
            var payload = new byte[original.Length + change];
            Array.Copy(original, payload, Math.Min(original.Length, payload.Length));
            Assert.That(() => Import(State(saved.AlgorithmId, saved.AlgorithmVersion, saved.StreamId, saved.DrawCount, payload)),
                Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void NullStateImportIsRejected()
        {
            Assert.That(() => Import(null), Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void RejectedImportDoesNotChangeAnExistingGeneratorOrItsSnapshot()
        {
            var generator = New(42, "drops"); generator.NextUInt32(); var before = generator.Export();
            Assert.That(() => Import(State("unsupported/fixture", before.AlgorithmVersion,
                before.StreamId, before.DrawCount, before.Bytes)), Throws.InstanceOf<ArgumentException>());
            EqualState(before, generator.Export());
            var control = Import(before);
            Assert.That(generator.NextUInt32(), Is.EqualTo(control.NextUInt32()));
        }

        [TestCase(0)] [TestCase(-1)] [TestCase(int.MinValue)]
        public void InvalidIntegerBoundsDoNotAdvanceTheStream(int exclusiveMax)
        {
            var generator = New(42, "offers"); var before = generator.Export();
            Assert.That(() => generator.NextInt(exclusiveMax), Throws.InstanceOf<ArgumentException>());
            EqualState(before, generator.Export());
        }

        [TestCase(1)] [TestCase(3)] [TestCase(17)] [TestCase(int.MaxValue)]
        public void IntegerResultsRespectTheirExclusiveUpperBound(int exclusiveMax)
        {
            var generator = New(42, "auto-choice");
            for (int i = 0; i < ContinuationLength; i++)
            {
                int value = generator.NextInt(exclusiveMax);
                Assert.That(value, Is.GreaterThanOrEqualTo(0));
                Assert.That(value, Is.LessThan(exclusiveMax));
            }
        }

        [Test]
        public void DoubleResultsAreFiniteAndInTheHalfOpenUnitInterval()
        {
            var generator = New(42, "drops");
            for (int i = 0; i < ContinuationLength; i++)
            {
                double value = generator.NextDouble();
                Assert.That(double.IsNaN(value) || double.IsInfinity(value), Is.False);
                Assert.That(value, Is.GreaterThanOrEqualTo(0d));
                Assert.That(value, Is.LessThan(1d));
            }
        }

        [TestCase("terrain", 1062175453u, 765259703u, 3173033922u, 2463028974u)]
        [TestCase("spawn", 881218690u, 1020992169u, 2924263598u, 309716034u)]
        [TestCase("drops", 3122412836u, 2326584568u, 927553601u, 2490350145u)]
        [TestCase("offers", 1990832700u, 1563188011u, 526602735u, 3733971776u)]
        [TestCase("auto-choice", 2431234217u, 2036644151u, 638053590u, 2822070808u)]
        public void VersionOneMatchesFixedReferenceVectors(string stream, uint a, uint b, uint c, uint d)
        {
            var generator = new RandomStream(42, stream);
            foreach (uint expected in new[] { a, b, c, d }) Assert.That(generator.NextUInt32(), Is.EqualTo(expected));
            var state = generator.ExportState();
            Assert.That(state.AlgorithmId, Is.EqualTo("qq-xorshift32"));
            Assert.That(state.AlgorithmVersion, Is.EqualTo(1));
            Assert.That(state.StateBytes, Is.EqualTo(new[] { (byte)d, (byte)(d >> 8), (byte)(d >> 16), (byte)(d >> 24) }));
        }

        [TestCase("terrain", 0x54455252)] [TestCase("spawn", 0x53504157)]
        [TestCase("drops", 0x44524F50)] [TestCase("offers", 0x4F464652)] [TestCase("auto-choice", 0x4155544F)]
        public void ZeroDerivedStateUsesTheVersionedNonzeroFallback(string stream, int seed)
        {
            var generator = new RandomStream(seed, stream);
            Assert.That(generator.ExportState().StateBytes, Is.EqualTo(new byte[] { 0xb9, 0x79, 0x37, 0x9e }));
            Assert.That(generator.DrawCount, Is.Zero);
        }

        [Test]
        public void VersionOneRejectsTheForbiddenAllZeroState()
        {
            var zero = new RandomStreamState("qq-xorshift32", 1, "spawn", 10, new byte[4]);
            Assert.That(() => RandomStream.FromState(zero), Throws.InstanceOf<ArgumentException>());
        }

        [TestCase("raw")] [TestCase("double")] [TestCase("int")]
        public void DrawCountExhaustionCannotWrapOrAdvanceThePayload(string operation)
        {
            var saved = new RandomStream(42, "drops").ExportState();
            var generator = RandomStream.FromState(new RandomStreamState(saved.AlgorithmId, 1, saved.StreamId,
                long.MaxValue, saved.StateBytes));
            Assert.Throws<OverflowException>(() =>
            {
                if (operation == "raw") generator.NextUInt32();
                else if (operation == "double") generator.NextDouble();
                else generator.NextInt(17);
            });
            Assert.That(generator.DrawCount, Is.EqualTo(long.MaxValue));
            Assert.That(generator.ExportState().StateBytes, Is.EqualTo(saved.StateBytes));
        }

        [Test]
        public void StreamSetRestoresAllFiveConsumedStatesWithoutDependingOnArrayOrder()
        {
            var original = new SimulationRandomStreams(42);
            var sources = Members(original);
            for (int i = 0; i < sources.Length; i++) for (int n = 0; n <= i; n++) sources[i].NextUInt32();
            var saved = original.ExportStates(); Array.Reverse(saved);
            var restored = SimulationRandomStreams.FromStates(saved); var copies = Members(restored);
            for (int i = 0; i < sources.Length; i++)
            {
                Assert.That(copies[i].DrawCount, Is.EqualTo(i + 1L));
                for (int n = 0; n < ContinuationLength; n++) Assert.That(copies[i].NextUInt32(), Is.EqualTo(sources[i].NextUInt32()));
            }
            saved[0] = null;
            Assert.That(restored.ExportStates().Length, Is.EqualTo(5));
        }

        [TestCase(0)] [TestCase(4)] [TestCase(6)]
        public void StreamSetRejectsIncompleteOrExtraStateCollections(int count)
        {
            Assert.That(() => SimulationRandomStreams.FromStates(new RandomStreamState[count]), Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void StreamSetRejectsNullDuplicateAndUnknownMembersWithoutChangingItsSource()
        {
            var original = new SimulationRandomStreams(42); var saved = original.ExportStates();
            Assert.That(() => SimulationRandomStreams.FromStates(null), Throws.InstanceOf<ArgumentException>());
            var invalid = (RandomStreamState[])saved.Clone(); invalid[0] = null;
            Assert.That(() => SimulationRandomStreams.FromStates(invalid), Throws.InstanceOf<ArgumentException>());
            invalid = (RandomStreamState[])saved.Clone(); invalid[0] = saved[1];
            Assert.That(() => SimulationRandomStreams.FromStates(invalid), Throws.InstanceOf<ArgumentException>());
            invalid = (RandomStreamState[])saved.Clone();
            invalid[0] = new RandomStreamState(saved[0].AlgorithmId, 1, "unknown", 0, saved[0].StateBytes);
            Assert.That(() => SimulationRandomStreams.FromStates(invalid), Throws.InstanceOf<ArgumentException>());
            foreach (var source in Members(original)) Assert.That(source.DrawCount, Is.Zero);
        }

        [Test]
        public void UpgradeProducerContinuesItsShuffleFromAnImportedOfferStream()
        {
            var random = new RandomStream(42, "offers");
            string[] candidates = { "a", "b", "c", "d", "e", "f", "g" };
            using (var original = new UpgradeSystem(random, new BuildState()))
            {
                var first = original.GenerateOffer("prefix", candidates);
                Assert.That(original.TrySkip(first.OfferId), Is.True);
                var saved = original.ExportRandomState();
                Assert.That(saved.DrawCount, Is.GreaterThan(0));
                Assert.That(saved.DrawCount, Is.EqualTo(random.DrawCount));
                using (var restored = new UpgradeSystem(RandomStream.FromState(saved), new BuildState()))
                {
                    Assert.That(restored.ExportRandomState().DrawCount, Is.EqualTo(saved.DrawCount));
                    Assert.That(restored.GenerateOffer("next", candidates).Choices,
                        Is.EqualTo(original.GenerateOffer("next", candidates).Choices));
                    Assert.That(restored.ExportRandomState().StateBytes, Is.EqualTo(original.ExportRandomState().StateBytes));
                }
            }
        }

        [TestCase("terrain")] [TestCase("spawn")] [TestCase("drops")] [TestCase("auto-choice")]
        public void UpgradeProducerRejectsAStreamFromAnotherDomain(string stream)
        {
            var random = new RandomStream(42, stream);
            Assert.That(() => new UpgradeSystem(random, new BuildState()), Throws.InstanceOf<ArgumentException>());
            Assert.That(random.DrawCount, Is.Zero);
        }

        private static RandomStream[] Members(SimulationRandomStreams streams) =>
            new[] { streams.Terrain, streams.Spawn, streams.Drops, streams.Offers, streams.AutoChoice };

        private static void EqualState(Snapshot expected, Snapshot actual)
        {
            Assert.That(actual.AlgorithmId, Is.EqualTo(expected.AlgorithmId));
            Assert.That(actual.AlgorithmVersion, Is.EqualTo(expected.AlgorithmVersion));
            Assert.That(actual.StreamId, Is.EqualTo(expected.StreamId));
            Assert.That(actual.DrawCount, Is.EqualTo(expected.DrawCount));
            Assert.That(actual.Bytes, Is.EqualTo(expected.Bytes));
        }

        private static Generator New(int seed, string streamId)
        {
            var constructor = GeneratorType().GetConstructor(new[] { typeof(int), typeof(string) });
            Assert.That(constructor, Is.Not.Null, "T007_CONTRACT: missing RandomStream(int, string).");
            return new Generator(Unwrap(() => constructor.Invoke(new object[] { seed, streamId })));
        }

        private static Snapshot State(string algorithm, int version, string streamId, long count, byte[] bytes)
        {
            var constructor = StateType().GetConstructor(new[] { typeof(string), typeof(int), typeof(string), typeof(long), typeof(byte[]) });
            Assert.That(constructor, Is.Not.Null, "T007_CONTRACT: missing state constructor.");
            return new Snapshot(Unwrap(() => constructor.Invoke(new object[] { algorithm, version, streamId, count, bytes })));
        }

        private static Generator Import(Snapshot state)
        {
            var method = GeneratorType().GetMethod("FromState", BindingFlags.Public | BindingFlags.Static,
                null, new[] { StateType() }, null);
            Assert.That(method, Is.Not.Null, "T007_CONTRACT: missing RandomStream.FromState.");
            Assert.That(method.ReturnType, Is.EqualTo(GeneratorType()));
            return new Generator(Unwrap(() => method.Invoke(null, new[] { state == null ? null : state.Value })));
        }

        private static Type StateType() => RequireType("QuackQuack.Core.Shared.RandomStreamState");
        private static Type GeneratorType() => RequireType("QuackQuack.Core.Shared.RandomStream");
        private static Type RequireType(string name)
        {
            Type type = typeof(RunState).Assembly.GetType(name, false);
            Assert.That(type, Is.Not.Null, "T007_PENDING: production type " + name + " is not implemented. T006 supplies contract tests only.");
            return type;
        }
        private static object Unwrap(Func<object> invoke)
        {
            try { return invoke(); }
            catch (TargetInvocationException error) when (error.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                throw;
            }
        }
        private static T Property<T>(object value, string name)
        {
            var property = value.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(property, Is.Not.Null, "T007_CONTRACT: missing property " + name);
            Assert.That(property.PropertyType, Is.EqualTo(typeof(T)));
            return (T)Unwrap(() => property.GetValue(value));
        }

        // Only public contract dispatch; neither wrapper owns generator state.
        private sealed class Snapshot
        {
            public readonly object Value;
            public Snapshot(object value) { Value = value; }
            public string AlgorithmId => Property<string>(Value, "AlgorithmId");
            public int AlgorithmVersion => Property<int>(Value, "AlgorithmVersion");
            public string StreamId => Property<string>(Value, "StreamId");
            public long DrawCount => Property<long>(Value, "DrawCount");
            public byte[] Bytes => Property<byte[]>(Value, "StateBytes");
        }
        private sealed class Generator
        {
            private readonly object value;
            public Generator(object value) { this.value = value; }
            public string StreamId => Property<string>(value, "StreamId");
            public long DrawCount => Property<long>(value, "DrawCount");
            public uint NextUInt32() => Call<uint>("NextUInt32", Type.EmptyTypes);
            public double NextDouble() => Call<double>("NextDouble", Type.EmptyTypes);
            public int NextInt(int maximum) => Call<int>("NextInt", new[] { typeof(int) }, maximum);
            public Snapshot Export()
            {
                var method = value.GetType().GetMethod("ExportState", Type.EmptyTypes);
                Assert.That(method, Is.Not.Null, "T007_CONTRACT: missing ExportState.");
                Assert.That(method.ReturnType, Is.EqualTo(StateType()));
                return new Snapshot(Unwrap(() => method.Invoke(value, null)));
            }
            private T Call<T>(string name, Type[] signature, params object[] args)
            {
                var method = value.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance, null, signature, null);
                Assert.That(method, Is.Not.Null, "T007_CONTRACT: missing method " + name);
                Assert.That(method.ReturnType, Is.EqualTo(typeof(T)));
                return (T)Unwrap(() => method.Invoke(value, args));
            }
        }
    }
}
