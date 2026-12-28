using System;
using System.Collections.Generic;

namespace QuackQuack.Core.Run
{
    /// <summary>
    /// Session-owned logical identities, independent of Unity instances and pool
    /// leases. Access belongs to the simulation thread. Registered descriptors
    /// may outlive their views while an owner or target relation still needs them.
    /// </summary>
    public sealed class SimulationIdentity
    {
        private struct Relations
        {
            public long Owner, Target, IncomingReferences;
        }

        private readonly Dictionary<long, Relations> entities;
        public Guid SessionId { get; }
        public long NextEntityId { get; private set; }
        public long NextAttackOrdinal { get; private set; }
        public long NextEventOrdinal { get; private set; }
        public int EntityCount => entities.Count;

        public SimulationIdentity(Guid sessionId)
            : this(sessionId, 1, 1, 1, Array.Empty<long>(), Array.Empty<long>(), Array.Empty<long>()) { }

        /// <summary>
        /// Restores logical descriptors only. The persisted next values include
        /// retired IDs; they must never be inferred from the remaining entities.
        /// Arrays are copied and the entire relationship graph is validated before
        /// construction succeeds. No allocation ordinal, gameplay event or lease
        /// is consumed by restoration.
        /// </summary>
        public SimulationIdentity(Guid sessionId, long nextEntityId, long nextAttackOrdinal, long nextEventOrdinal,
            long[] entityIds, long[] ownerEntityIds, long[] targetEntityIds)
        {
            if (sessionId == Guid.Empty) throw new ArgumentException("A nonempty session ID is required.", nameof(sessionId));
            if (nextEntityId <= 0) throw new ArgumentOutOfRangeException(nameof(nextEntityId));
            if (nextAttackOrdinal <= 0) throw new ArgumentOutOfRangeException(nameof(nextAttackOrdinal));
            if (nextEventOrdinal <= 0) throw new ArgumentOutOfRangeException(nameof(nextEventOrdinal));
            if (entityIds == null) throw new ArgumentNullException(nameof(entityIds));
            if (ownerEntityIds == null) throw new ArgumentNullException(nameof(ownerEntityIds));
            if (targetEntityIds == null) throw new ArgumentNullException(nameof(targetEntityIds));
            if (entityIds.Length != ownerEntityIds.Length || entityIds.Length != targetEntityIds.Length)
                throw new ArgumentException("Identity and relationship arrays must have the same length.");

            entities = new Dictionary<long, Relations>(entityIds.Length);
            for (int i = 0; i < entityIds.Length; i++)
            {
                long id = entityIds[i];
                if (id <= 0 || id >= nextEntityId)
                    throw new ArgumentException("Restored IDs must be positive and below NextEntityId.", nameof(entityIds));
                if (entities.ContainsKey(id)) throw new ArgumentException("Duplicate restored entity ID.", nameof(entityIds));
                entities.Add(id, new Relations { Owner = ownerEntityIds[i], Target = targetEntityIds[i] });
            }
            // All descriptors exist before resolving forward references.
            foreach (var entry in entities)
                if (!ValidReference(entry.Value.Owner) || !ValidReference(entry.Value.Target))
                    throw new ArgumentException("Every nonzero relationship must reference a registered identity.");
            ValidateOwnershipForest();
            for (int i = 0; i < entityIds.Length; i++)
            {
                var entry = entities[entityIds[i]];
                ChangeReferenceCount(entry.Owner, 1);
                ChangeReferenceCount(entry.Target, 1);
            }

            SessionId = sessionId;
            NextEntityId = nextEntityId;
            NextAttackOrdinal = nextAttackOrdinal;
            NextEventOrdinal = nextEventOrdinal;
        }

        public bool ContainsEntity(Guid sessionId, long entityId) =>
            sessionId == SessionId && entityId > 0 && entities.ContainsKey(entityId);

        public long AllocateEntityId()
        {
            long id = NextEntityId;
            long next = checked(id + 1); // Fail before registration if the sequence is exhausted.
            entities.Add(id, default);
            NextEntityId = next;
            return id;
        }

        public long AllocateAttackOrdinal()
        {
            long ordinal = NextAttackOrdinal;
            NextAttackOrdinal = checked(ordinal + 1);
            return ordinal;
        }

        public long AllocateEventOrdinal()
        {
            long ordinal = NextEventOrdinal;
            NextEventOrdinal = checked(ordinal + 1);
            return ordinal;
        }

        public long GetOwnerEntityId(long entityId) => entities[entityId].Owner;
        public long GetTargetEntityId(long entityId) => entities[entityId].Target;

        public bool TrySetRelations(long entityId, long ownerEntityId, long targetEntityId)
        {
            if (!entities.TryGetValue(entityId, out var previous) ||
                !ValidReference(ownerEntityId) || !ValidReference(targetEntityId) ||
                WouldCreateOwnershipCycle(entityId, ownerEntityId)) return false;
            if (previous.Owner == ownerEntityId && previous.Target == targetEntityId) return true;

            ChangeReferenceCount(previous.Owner, -1);
            ChangeReferenceCount(previous.Target, -1);
            ChangeReferenceCount(ownerEntityId, 1);
            ChangeReferenceCount(targetEntityId, 1);
            // A self-target may have changed this descriptor's incoming count.
            // Read it again rather than overwriting that count with a stale copy.
            var current = entities[entityId];
            current.Owner = ownerEntityId;
            current.Target = targetEntityId;
            entities[entityId] = current;
            return true;
        }

        public bool TryUnregisterEntity(long entityId)
        {
            if (!entities.TryGetValue(entityId, out var entry)) return false;
            long selfReferences = entry.Target == entityId ? 1 : 0;
            if (entry.IncomingReferences > selfReferences) return false;
            ChangeReferenceCount(entry.Owner, -1);
            ChangeReferenceCount(entry.Target, -1);
            entities.Remove(entityId);
            // Retiring a descriptor never rewinds any of the session sequences.
            return true;
        }

        private bool ValidReference(long entityId) => entityId == 0 || (entityId > 0 && entities.ContainsKey(entityId));

        private void ChangeReferenceCount(long entityId, int delta)
        {
            if (entityId == 0) return;
            var entry = entities[entityId];
            // At most two incoming edges per registered descriptor. Int64 also
            // accommodates both edges pointing at the same owner/target.
            entry.IncomingReferences += delta;
            entities[entityId] = entry;
        }

        private bool WouldCreateOwnershipCycle(long entityId, long ownerEntityId)
        {
            for (long current = ownerEntityId; current != 0; current = entities[current].Owner)
                if (current == entityId) return true;
            return false;
        }

        private void ValidateOwnershipForest()
        {
            // Iterative two-colour traversal: O(V+E), without recursive stack
            // growth or walking every ancestor again for each restored entity.
            var colours = new Dictionary<long, byte>(entities.Count);
            foreach (long start in entities.Keys)
            {
                long current = start;
                while (current != 0 && !colours.ContainsKey(current))
                {
                    colours.Add(current, 1);
                    current = entities[current].Owner;
                }
                if (current != 0 && colours[current] == 1)
                    throw new ArgumentException("An entity cannot own itself or participate in an ownership cycle.");
                current = start;
                while (current != 0 && colours[current] == 1)
                {
                    colours[current] = 2;
                    current = entities[current].Owner;
                }
            }
        }
    }
}
