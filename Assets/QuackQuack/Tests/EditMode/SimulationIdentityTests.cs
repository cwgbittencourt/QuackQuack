using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using QuackQuack.Core.Combat;
using QuackQuack.Core.Run;

namespace QuackQuack.Tests.EditMode
{
    // T004 is the red stage; T005 supplies the production type. Reflection exists
    // only at this boundary so an absent future type cannot break test discovery
    // or compilation of the existing assemblies. There is no substitute registry.
    public class SimulationIdentityTests
    {
        private static readonly Guid Session = new Guid("a67dba2c-caf6-4da7-9d6a-b0236cd28eef");
        private static readonly Guid OtherSession = new Guid("a33c7cad-a67b-426e-9ec3-8b13711446a8");
        private static readonly long[] Empty = Array.Empty<long>();

        [SetUp]
        public void RequireProductionTypeBeforeAssertionsThatExpectArgumentRejection()
        {
            // Keep a missing T005 type outside Throws constraints: otherwise its
            // assertion would be reported merely as an unexpected exception type.
            ContractType();
        }

        [Test]
        public void ProductionContractLivesInCoreAndDoesNotRequireAUnityObject()
        {
            Type type = ContractType();
            Assert.That(type.Assembly, Is.SameAs(typeof(RunState).Assembly));
            Assert.That(typeof(UnityEngine.Object).IsAssignableFrom(type), Is.False);
            Assert.That(type.IsAbstract, Is.False);
        }

        [Test]
        public void NewSessionKeepsItsIdentityAndStartsAllSequencesAtOne()
        {
            var ids = New();
            Assert.That(ids.SessionId, Is.EqualTo(Session));
            Assert.That(ids.NextEntityId, Is.EqualTo(1L));
            Assert.That(ids.NextAttackOrdinal, Is.EqualTo(1L));
            Assert.That(ids.NextEventOrdinal, Is.EqualTo(1L));
            Assert.That(ids.EntityCount, Is.Zero);
            foreach (string name in new[] { "SessionId", "NextEntityId", "NextAttackOrdinal", "NextEventOrdinal" })
            {
                var setter = ContractType().GetProperty(name).GetSetMethod();
                Assert.That(setter, Is.Null, name + " must not have a public setter.");
            }
        }

        [Test]
        public void EmptySessionIsRejectedForNewAndRestoredRegistries()
        {
            Assert.That(() => New(Guid.Empty), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => Restore(Guid.Empty, 1, 1, 1, Empty, Empty, Empty),
                Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void EntityIdsAreStrictlyIncreasingAndRegisteredExactlyOnce()
        {
            var ids = New();
            var seen = new HashSet<long>();
            for (long expected = 1; expected <= 2048; expected++)
            {
                long id = ids.AllocateEntityId();
                Assert.That(id, Is.EqualTo(expected));
                Assert.That(seen.Add(id), Is.True);
                Assert.That(ids.Contains(Session, id), Is.True);
                Assert.That(ids.Owner(id), Is.Zero);
                Assert.That(ids.Target(id), Is.Zero);
            }
            Assert.That(ids.NextEntityId, Is.EqualTo(2049L));
            Assert.That(ids.EntityCount, Is.EqualTo(2048));
        }

        [Test]
        public void UnregisteringAnEntityNeverRecyclesItsId()
        {
            var ids = New();
            long first = ids.AllocateEntityId();
            Assert.That(ids.Unregister(first), Is.True);
            Assert.That(ids.Unregister(first), Is.False);
            Assert.That(ids.Contains(Session, first), Is.False);
            Assert.That(ids.NextEntityId, Is.EqualTo(2L));
            Assert.That(ids.EntityCount, Is.Zero);
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(2L));
        }

        [Test]
        public void SeparateSessionsMayUseTheSameLocalIdWithoutCrossResolving()
        {
            var first = New();
            var second = New(OtherSession);
            long a = first.AllocateEntityId(), b = second.AllocateEntityId();
            Assert.That(a, Is.EqualTo(1L));
            Assert.That(b, Is.EqualTo(1L));
            Assert.That(first.Contains(OtherSession, b), Is.False);
            Assert.That(second.Contains(Session, a), Is.False);
            Assert.That(first.Contains(Session, a), Is.True);
            Assert.That(second.Contains(OtherSession, b), Is.True);
        }

        [TestCase(0L)]
        [TestCase(-1L)]
        [TestCase(long.MinValue)]
        [TestCase(long.MaxValue)]
        public void UnknownEntityLookupAndRemovalDoNotAdvanceSequences(long unknown)
        {
            var ids = New();
            Assert.That(ids.Contains(Session, unknown), Is.False);
            Assert.That(ids.Unregister(unknown), Is.False);
            Assert.That(ids.NextEntityId, Is.EqualTo(1L));
            Assert.That(ids.NextAttackOrdinal, Is.EqualTo(1L));
            Assert.That(ids.NextEventOrdinal, Is.EqualTo(1L));
        }

        [Test]
        public void RestorePreservesSparseIdsAndDoesNotFillRetiredHoles()
        {
            var ids = Restore(Session, 90, 17, 25, new long[] { 7, 2, 81 }, EmptyRelations(3), EmptyRelations(3));
            Assert.That(ids.SessionId, Is.EqualTo(Session));
            Assert.That(ids.Contains(Session, 2), Is.True);
            Assert.That(ids.Contains(Session, 7), Is.True);
            Assert.That(ids.Contains(Session, 81), Is.True);
            Assert.That(ids.Contains(Session, 3), Is.False);
            Assert.That(ids.EntityCount, Is.EqualTo(3));
            Assert.That(ids.NextEntityId, Is.EqualTo(90L));
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(90L));
            Assert.That(ids.NextEntityId, Is.EqualTo(91L));
            Assert.That(ids.AllocateAttackOrdinal(), Is.EqualTo(17L));
            Assert.That(ids.AllocateEventOrdinal(), Is.EqualTo(25L));
        }

        [Test]
        public void EmptyRestoredRegistryStillPreservesItsIssuedHighWatermark()
        {
            var ids = Restore(Session, 9000, 19, 37, Empty, Empty, Empty);
            Assert.That(ids.EntityCount, Is.Zero);
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(9000L));
            Assert.That(ids.AllocateAttackOrdinal(), Is.EqualTo(19L));
            Assert.That(ids.AllocateEventOrdinal(), Is.EqualTo(37L));
        }

        [TestCase(0L)]
        [TestCase(-1L)]
        [TestCase(long.MinValue)]
        public void NonPositiveRestoredEntityIdsAreRejected(long invalid)
        {
            Assert.That(() => Restore(Session, 8, 1, 1, new[] { invalid }, new long[1], new long[1]),
                Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void DuplicateRestoredIdsAreRejectedInsteadOfReplacingAnEntity()
        {
            Assert.That(() => Restore(Session, 10, 1, 1, new long[] { 3, 3 }, new long[2], new long[2]),
                Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(7L)]
        [TestCase(6L)]
        public void RestoredNextEntityIdMustExceedEveryDeclaredEntityId(long next)
        {
            Assert.That(() => Restore(Session, next, 1, 1, new long[] { 2, 7 }, new long[2], new long[2]),
                Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(0, 0L)] [TestCase(0, -1L)] [TestCase(0, long.MinValue)]
        [TestCase(1, 0L)] [TestCase(1, -1L)] [TestCase(1, long.MinValue)]
        [TestCase(2, 0L)] [TestCase(2, -1L)] [TestCase(2, long.MinValue)]
        public void NonPositiveRestoredCountersAreRejected(int counter, long invalid)
        {
            var next = new long[] { 1, 1, 1 }; next[counter] = invalid;
            Assert.That(() => Restore(Session, next[0], next[1], next[2], Empty, Empty, Empty),
                Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void NullRestorationArraysAreRejected(int missing)
        {
            var arrays = new[] { new long[] { 1 }, new long[1], new long[1] }; arrays[missing] = null;
            Assert.That(() => Restore(Session, 2, 1, 1, arrays[0], arrays[1], arrays[2]),
                Throws.InstanceOf<ArgumentException>());
        }

        [TestCase(0, 1)] [TestCase(2, 1)] [TestCase(1, 0)] [TestCase(1, 2)]
        public void MismatchedRestorationArraysAreRejected(int ownerLength, int targetLength)
        {
            Assert.That(() => Restore(Session, 2, 1, 1, new long[] { 1 }, new long[ownerLength], new long[targetLength]),
                Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void RestoreResolvesForwardReferencesWithoutDependingOnArrayOrder()
        {
            var ids = Restore(Session, 8, 1, 1,
                new long[] { 7, 2, 4 }, new long[] { 2, 0, 0 }, new long[] { 4, 7, 0 });
            Assert.That(ids.Owner(7), Is.EqualTo(2L));
            Assert.That(ids.Target(7), Is.EqualTo(4L));
            Assert.That(ids.Target(2), Is.EqualTo(7L));
            Assert.That(ids.NextEntityId, Is.EqualTo(8L));
        }

        [TestCase(99L, 0L)] [TestCase(0L, 99L)]
        [TestCase(-1L, 0L)] [TestCase(0L, -1L)]
        public void DanglingOrNegativeRestoredReferencesAreRejected(long owner, long target)
        {
            Assert.That(() => Restore(Session, 2, 1, 1, new long[] { 1 }, new[] { owner }, new[] { target }),
                Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void SelfOwnershipAndOwnershipCyclesAreRejectedOnRestore()
        {
            Assert.That(() => Restore(Session, 2, 1, 1, new long[] { 1 }, new long[] { 1 }, new long[] { 0 }),
                Throws.InstanceOf<ArgumentException>());
            Assert.That(() => Restore(Session, 3, 1, 1, new long[] { 1, 2 }, new long[] { 2, 1 }, new long[2]),
                Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void RestoreCopiesIdentityAndRelationshipArrays()
        {
            var entities = new long[] { 1, 2 }; var owners = new long[] { 0, 1 }; var targets = new long[] { 2, 0 };
            var ids = Restore(Session, 3, 4, 5, entities, owners, targets);
            entities[0] = 99; owners[1] = 99; targets[0] = 99;
            Assert.That(ids.Contains(Session, 1), Is.True);
            Assert.That(ids.Contains(Session, 99), Is.False);
            Assert.That(ids.Owner(2), Is.EqualTo(1L));
            Assert.That(ids.Target(1), Is.EqualTo(2L));
        }

        [Test]
        public void RelationsCanChangeAtomicallyWithoutAllocatingAnIdentity()
        {
            var ids = New(); long owner = ids.AllocateEntityId(), target = ids.AllocateEntityId(), attack = ids.AllocateEntityId();
            Assert.That(ids.SetRelations(attack, owner, target), Is.True);
            Assert.That(ids.Owner(attack), Is.EqualTo(owner));
            Assert.That(ids.Target(attack), Is.EqualTo(target));
            Assert.That(ids.SetRelations(attack, target, 999), Is.False);
            Assert.That(ids.Owner(attack), Is.EqualTo(owner), "Rejected updates cannot partially replace the owner.");
            Assert.That(ids.Target(attack), Is.EqualTo(target));
            Assert.That(ids.NextEntityId, Is.EqualTo(4L));
            Assert.That(ids.NextAttackOrdinal, Is.EqualTo(1L));
            Assert.That(ids.NextEventOrdinal, Is.EqualTo(1L));
        }

        [TestCase(0L, 0L, 0L)] [TestCase(-1L, 0L, 0L)] [TestCase(99L, 0L, 0L)]
        [TestCase(1L, -1L, 0L)] [TestCase(1L, 0L, -1L)]
        [TestCase(1L, 99L, 0L)] [TestCase(1L, 0L, 99L)]
        public void InvalidRelationChangesLeaveTheRegistryUntouched(long entity, long owner, long target)
        {
            var ids = New(); long first = ids.AllocateEntityId();
            Assert.That(ids.SetRelations(entity, owner, target), Is.False);
            Assert.That(ids.Owner(first), Is.Zero);
            Assert.That(ids.Target(first), Is.Zero);
            Assert.That(ids.EntityCount, Is.EqualTo(1));
            Assert.That(ids.NextEntityId, Is.EqualTo(2L));
        }

        [Test]
        public void OwnershipCannotBecomeCyclicButTargetsMayReferToSelf()
        {
            var ids = New(); long a = ids.AllocateEntityId(), b = ids.AllocateEntityId();
            Assert.That(ids.SetRelations(b, a, b), Is.True, "Self-targeting is not self-ownership.");
            Assert.That(ids.SetRelations(a, b, 0), Is.False);
            Assert.That(ids.SetRelations(a, a, 0), Is.False);
            Assert.That(ids.Owner(a), Is.Zero);
            Assert.That(ids.Owner(b), Is.EqualTo(a));
            Assert.That(ids.Target(b), Is.EqualTo(b));
        }

        [Test]
        public void ReferencedIdentityIsRetainedUntilRelationshipsAreExplicitlyCleared()
        {
            var ids = New(); long owner = ids.AllocateEntityId(), target = ids.AllocateEntityId(), attack = ids.AllocateEntityId();
            Assert.That(ids.SetRelations(attack, owner, target), Is.True);
            Assert.That(ids.Unregister(owner), Is.False, "Keep a descriptor for the owner of an active attack.");
            Assert.That(ids.Unregister(target), Is.False, "Do not silently change a saved locked target.");
            Assert.That(ids.Contains(Session, owner), Is.True);
            Assert.That(ids.SetRelations(attack, 0, 0), Is.True);
            Assert.That(ids.Unregister(owner), Is.True);
            Assert.That(ids.Unregister(target), Is.True);
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(4L));
        }

        [Test]
        public void AttackAndEventOrdinalsAreMonotonicIndependentSessionSequences()
        {
            var ids = New();
            Assert.That(ids.AllocateAttackOrdinal(), Is.EqualTo(1L));
            Assert.That(ids.AllocateEventOrdinal(), Is.EqualTo(1L));
            Assert.That(ids.AllocateAttackOrdinal(), Is.EqualTo(2L));
            Assert.That(ids.AllocateEventOrdinal(), Is.EqualTo(2L));
            Assert.That(ids.AllocateEventOrdinal(), Is.EqualTo(3L));
            Assert.That(ids.NextAttackOrdinal, Is.EqualTo(3L));
            Assert.That(ids.NextEventOrdinal, Is.EqualTo(4L));
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(1L));
            var other = New(OtherSession);
            Assert.That(other.AllocateAttackOrdinal(), Is.EqualTo(1L));
            Assert.That(other.AllocateEventOrdinal(), Is.EqualTo(1L));
        }

        [Test]
        public void IdentifiersRetainIntegerPrecisionAboveInt32AndDoubleExactRange()
        {
            const long high = 9007199254740993L;
            var ids = Restore(Session, high, high + 2, high + 4, Empty, Empty, Empty);
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(high));
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(high + 1));
            Assert.That(ids.AllocateAttackOrdinal(), Is.EqualTo(high + 2));
            Assert.That(ids.AllocateEventOrdinal(), Is.EqualTo(high + 4));
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void SequenceExhaustionThrowsBeforeWrappingOrMutating(int counter)
        {
            var next = new long[] { 5, 7, 9 }; next[counter] = long.MaxValue;
            var ids = Restore(Session, next[0], next[1], next[2], Empty, Empty, Empty);
            TestDelegate allocate = counter == 0 ? (TestDelegate)(() => ids.AllocateEntityId()) :
                counter == 1 ? (TestDelegate)(() => ids.AllocateAttackOrdinal()) : () => ids.AllocateEventOrdinal();
            Assert.Throws<OverflowException>(allocate);
            Assert.That(ids.NextEntityId, Is.EqualTo(next[0]));
            Assert.That(ids.NextAttackOrdinal, Is.EqualTo(next[1]));
            Assert.That(ids.NextEventOrdinal, Is.EqualTo(next[2]));
            Assert.That(ids.EntityCount, Is.Zero);
        }

        [Test]
        public void LastRepresentableSuccessLeavesAnExhaustedPositiveNextId()
        {
            var ids = Restore(Session, long.MaxValue - 1, 1, 1, Empty, Empty, Empty);
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(long.MaxValue - 1));
            Assert.That(ids.NextEntityId, Is.EqualTo(long.MaxValue));
            Assert.That(ids.Contains(Session, long.MaxValue - 1), Is.True);
            Assert.Throws<OverflowException>(() => ids.AllocateEntityId());
            Assert.That(ids.EntityCount, Is.EqualTo(1));
        }

        [Test]
        public void DurableEntityIdentitySurvivesAChangeOfEphemeralPoolLease()
        {
            var ids = Restore(Session, 1000, 1, 1, Empty, Empty, Empty);
            long entity = ids.AllocateEntityId();
            var pooledState = new EnemyState();
            Assert.That(pooledState.TryActivate(1, "formiga", 8, 2, 1, UnityEngine.Vector2.zero, 0), Is.True);
            Assert.That(pooledState.Reset(1), Is.True);
            Assert.That(pooledState.TryActivate(2, "formiga", 8, 2, 1, UnityEngine.Vector2.zero, 0), Is.True);
            var restored = Restore(Session, ids.NextEntityId, 1, 1, new[] { entity }, new long[1], new long[1]);
            Assert.That(restored.Contains(Session, entity), Is.True);
            Assert.That(entity, Is.EqualTo(1000L));
            Assert.That(entity, Is.Not.EqualTo(pooledState.LeaseId));
            Assert.That(pooledState.TryDamage(1, 100, out _, out _), Is.False, "Durable identity must not bypass lease guards.");
            Assert.That(restored.AllocateEntityId(), Is.EqualTo(1001L));
        }

        [Test]
        public void RestoredLogicalIdentityDoesNotBecomeTheNewViewsInstanceId()
        {
            const long high = 9007199254740993L;
            var original = Restore(Session, high, 1, 1, Empty, Empty, Empty);
            long entity = original.AllocateEntityId();
            var firstView = new UnityEngine.GameObject("T004 original view");
            var secondView = new UnityEngine.GameObject("T004 replacement view");
            try
            {
                var restored = Restore(Session, original.NextEntityId, 1, 1,
                    new[] { entity }, new long[1], new long[1]);
                Assert.That(firstView.GetInstanceID(), Is.Not.EqualTo(secondView.GetInstanceID()));
                Assert.That(entity, Is.Not.EqualTo((long)firstView.GetInstanceID()));
                Assert.That(entity, Is.Not.EqualTo((long)secondView.GetInstanceID()));
                Assert.That(restored.Contains(Session, entity), Is.True);
                Assert.That(restored.NextEntityId, Is.EqualTo(high + 1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(secondView);
                UnityEngine.Object.DestroyImmediate(firstView);
            }
        }

        [Test]
        public void UnregisteringADependentReleasesOwnerAndTargetReferences()
        {
            var ids = New(); long owner = ids.AllocateEntityId(), target = ids.AllocateEntityId();
            long first = ids.AllocateEntityId(), second = ids.AllocateEntityId();
            Assert.That(ids.SetRelations(first, owner, owner), Is.True);
            Assert.That(ids.SetRelations(second, owner, target), Is.True);
            Assert.That(ids.Unregister(first), Is.True);
            Assert.That(ids.Unregister(owner), Is.False, "The second dependent still needs the owner.");
            Assert.That(ids.Unregister(target), Is.False);
            Assert.That(ids.Unregister(second), Is.True);
            Assert.That(ids.Unregister(owner), Is.True);
            Assert.That(ids.Unregister(target), Is.True);
            Assert.That(ids.EntityCount, Is.Zero);
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(5L));
        }

        [Test]
        public void SelfTargetDoesNotPreventRetiringAnOtherwiseUnreferencedIdentity()
        {
            var ids = New(); long entity = ids.AllocateEntityId();
            Assert.That(ids.SetRelations(entity, 0, entity), Is.True);
            Assert.That(ids.Unregister(entity), Is.True);
            Assert.That(ids.EntityCount, Is.Zero);
            Assert.That(ids.NextEntityId, Is.EqualTo(2L));
        }

        [Test]
        public void ClearingASelfTargetDoesNotLoseAnotherEntitysReference()
        {
            var ids = New(); long first = ids.AllocateEntityId(), second = ids.AllocateEntityId();
            Assert.That(ids.SetRelations(first, 0, first), Is.True);
            Assert.That(ids.SetRelations(second, 0, first), Is.True);
            Assert.That(ids.SetRelations(first, 0, 0), Is.True);
            Assert.That(ids.Unregister(first), Is.False);
            Assert.That(ids.Target(second), Is.EqualTo(first));
            Assert.That(ids.Unregister(second), Is.True);
            Assert.That(ids.Unregister(first), Is.True);
        }

        [TestCase(4096)]
        [TestCase(32768)]
        public void DeepRestoredOwnershipChainKeepsItsRootAndRejectsABackEdge(int count)
        {
            var entities = new long[count]; var owners = new long[count];
            for (int i = 0; i < count; i++)
            {
                entities[i] = count - i;
                owners[i] = count - i - 1;
            }
            var ids = Restore(Session, count + 1L, 1, 1, entities, owners, new long[count]);
            Assert.That(ids.EntityCount, Is.EqualTo(count));
            Assert.That(ids.Owner(count), Is.EqualTo(count - 1L));
            Assert.That(ids.Owner(1), Is.Zero);
            Assert.That(ids.SetRelations(1, count, 0), Is.False);
            Assert.That(ids.Owner(1), Is.Zero);
            Assert.That(ids.AllocateEntityId(), Is.EqualTo(count + 1L));
        }

        private static long[] EmptyRelations(int count) => new long[count];
        private static Contract New() => New(Session);
        private static Contract New(Guid session) => new Contract(Construct(new[] { typeof(Guid) }, session));
        private static Contract Restore(Guid session, long next, long attack, long events, long[] ids, long[] owners, long[] targets) =>
            new Contract(Construct(new[] { typeof(Guid), typeof(long), typeof(long), typeof(long), typeof(long[]), typeof(long[]), typeof(long[]) },
                session, next, attack, events, ids, owners, targets));

        private static Type ContractType()
        {
            const string name = "QuackQuack.Core.Run.SimulationIdentity";
            Type type = typeof(RunState).Assembly.GetType(name, false);
            Assert.That(type, Is.Not.Null, "T005_PENDING: production type " + name + " is not implemented. T004 supplies executable contract tests only.");
            return type;
        }

        private static object Construct(Type[] signature, params object[] args)
        {
            var constructor = ContractType().GetConstructor(signature);
            Assert.That(constructor, Is.Not.Null, "T005_CONTRACT: missing public identity constructor.");
            return Unwrap(() => constructor.Invoke(args));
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

        // Typed call boundary, not an implementation of identity rules. Any missing
        // member or incompatible signature is a failing assertion, never Ignore.
        private sealed class Contract
        {
            private readonly object value;
            public Contract(object value) { this.value = value; }
            public Guid SessionId => Property<Guid>("SessionId");
            public long NextEntityId => Property<long>("NextEntityId");
            public long NextAttackOrdinal => Property<long>("NextAttackOrdinal");
            public long NextEventOrdinal => Property<long>("NextEventOrdinal");
            public int EntityCount => Property<int>("EntityCount");
            public long AllocateEntityId() => Call<long>("AllocateEntityId", Type.EmptyTypes);
            public long AllocateAttackOrdinal() => Call<long>("AllocateAttackOrdinal", Type.EmptyTypes);
            public long AllocateEventOrdinal() => Call<long>("AllocateEventOrdinal", Type.EmptyTypes);
            public bool Contains(Guid session, long id) => Call<bool>("ContainsEntity", new[] { typeof(Guid), typeof(long) }, session, id);
            public bool Unregister(long id) => Call<bool>("TryUnregisterEntity", new[] { typeof(long) }, id);
            public bool SetRelations(long id, long owner, long target) => Call<bool>("TrySetRelations", new[] { typeof(long), typeof(long), typeof(long) }, id, owner, target);
            public long Owner(long id) => Call<long>("GetOwnerEntityId", new[] { typeof(long) }, id);
            public long Target(long id) => Call<long>("GetTargetEntityId", new[] { typeof(long) }, id);

            private T Property<T>(string name)
            {
                var property = value.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                Assert.That(property, Is.Not.Null, "T005_CONTRACT: missing property " + name);
                Assert.That(property.PropertyType, Is.EqualTo(typeof(T)), name + " must preserve its exact scalar type.");
                return (T)Unwrap(() => property.GetValue(value));
            }
            private T Call<T>(string name, Type[] signature, params object[] args)
            {
                var method = value.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance, null, signature, null);
                Assert.That(method, Is.Not.Null, "T005_CONTRACT: missing method " + name);
                Assert.That(method.ReturnType, Is.EqualTo(typeof(T)), name + " has an incompatible return type.");
                return (T)Unwrap(() => method.Invoke(value, args));
            }
        }
    }
}
