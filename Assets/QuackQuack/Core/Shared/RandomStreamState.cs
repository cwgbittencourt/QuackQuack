using System;
using System.Text;

namespace QuackQuack.Core.Shared
{
    /// <summary>Detached, versioned state for a game simulation random stream.</summary>
    public sealed class RandomStreamState
    {
        private readonly byte[] bytes;
        public string AlgorithmId { get; }
        public int AlgorithmVersion { get; }
        public string StreamId { get; }
        public long DrawCount { get; }
        public byte[] StateBytes => (byte[])bytes.Clone();

        public RandomStreamState(string algorithmId, int algorithmVersion, string streamId, long drawCount, byte[] stateBytes)
        {
            ValidateId(algorithmId, nameof(algorithmId));
            ValidateId(streamId, nameof(streamId));
            if (algorithmVersion <= 0) throw new ArgumentOutOfRangeException(nameof(algorithmVersion));
            if (drawCount < 0) throw new ArgumentOutOfRangeException(nameof(drawCount));
            if (stateBytes == null) throw new ArgumentNullException(nameof(stateBytes));
            if (stateBytes.Length == 0 || stateBytes.Length > 256) throw new ArgumentException("State payload must contain 1 to 256 bytes.", nameof(stateBytes));
            AlgorithmId = algorithmId; AlgorithmVersion = algorithmVersion; StreamId = streamId; DrawCount = drawCount;
            bytes = (byte[])stateBytes.Clone();
        }

        private static void ValidateId(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value) || Encoding.UTF8.GetByteCount(value) > 128)
                throw new ArgumentException("An identifier of at most 128 UTF-8 bytes is required.", name);
        }
    }

    /// <summary>
    /// Owned xorshift32 game stream. Version one specifies domain salts, shifts,
    /// sampling and a four-byte little-endian nonzero state. No runtime-specific
    /// System.Random internals or process-dependent string hashes are involved.
    /// </summary>
    public sealed class RandomStream
    {
        public const string CurrentAlgorithmId = "qq-xorshift32";
        public const int CurrentAlgorithmVersion = 1;
        private uint state;
        private int guards;
        public string StreamId { get; }
        public long DrawCount { get; private set; }

        public RandomStream(int seed, string streamId)
        {
            uint salt;
            switch (StreamIndex(streamId))
            {
                case 0: salt = 0x54455252u; break; // TERR
                case 1: salt = 0x53504157u; break; // SPAW
                case 2: salt = 0x44524F50u; break; // DROP
                case 3: salt = 0x4F464652u; break; // OFFR
                default: salt = 0x4155544Fu; break; // AUTO
            }
            StreamId = streamId;
            state = unchecked((uint)seed) ^ salt;
            if (state == 0) state = 0x9E3779B9u;
        }

        private RandomStream(string streamId, uint state, long drawCount)
        { StreamId = streamId; this.state = state; DrawCount = drawCount; }

        public static RandomStream FromState(RandomStreamState saved)
        {
            if (saved == null) throw new ArgumentNullException(nameof(saved));
            if (saved.AlgorithmId != CurrentAlgorithmId || saved.AlgorithmVersion != CurrentAlgorithmVersion)
                throw new ArgumentException("Unsupported random algorithm or version.", nameof(saved));
            StreamIndex(saved.StreamId);
            byte[] bytes = saved.StateBytes;
            if (bytes.Length != 4) throw new ArgumentException("Version one requires exactly four state bytes.", nameof(saved));
            uint word = (uint)bytes[0] | ((uint)bytes[1] << 8) | ((uint)bytes[2] << 16) | ((uint)bytes[3] << 24);
            if (word == 0) throw new ArgumentException("Xorshift state cannot be zero.", nameof(saved));
            return new RandomStream(saved.StreamId, word, saved.DrawCount);
        }

        public RandomStreamState ExportState() => new RandomStreamState(CurrentAlgorithmId, CurrentAlgorithmVersion,
            StreamId, DrawCount, new[] { (byte)state, (byte)(state >> 8), (byte)(state >> 16), (byte)(state >> 24) });

        public uint NextUInt32()
        {
            CheckConsumption();
            long nextCount = checked(DrawCount + 1);
            state = Step(state); DrawCount = nextCount;
            return state;
        }

        public double NextDouble() => NextUInt32() * (1d / 4294967296d);

        public int NextInt(int exclusiveMax)
        {
            CheckConsumption();
            if (exclusiveMax <= 0) throw new ArgumentOutOfRangeException(nameof(exclusiveMax));
            uint bound = (uint)exclusiveMax;
            // The nonzero xorshift word has uint.MaxValue possible values.
            // Work locally so exhaustion during rejection never partially advances.
            uint limit = uint.MaxValue - uint.MaxValue % bound;
            uint nextState = state, value; long nextCount = DrawCount;
            do
            {
                nextCount = checked(nextCount + 1);
                nextState = Step(nextState); value = nextState - 1;
            } while (value >= limit);
            state = nextState; DrawCount = nextCount;
            return (int)(value % bound);
        }

        public IDisposable PreventConsumption() { guards++; return new Guard(this); }
        private void CheckConsumption() { if(guards!=0)throw new InvalidOperationException("Snapshot callbacks cannot consume random state."); }
        private sealed class Guard : IDisposable
        {
            private RandomStream owner;
            public Guard(RandomStream owner){this.owner=owner;}
            public void Dispose(){if(owner==null)return;owner.guards--;owner=null;}
        }

        private static uint Step(uint value)
        { value ^= value << 13; value ^= value >> 17; value ^= value << 5; return value; }

        internal static int StreamIndex(string streamId)
        {
            switch (streamId)
            {
                case "terrain": return 0;
                case "spawn": return 1;
                case "drops": return 2;
                case "offers": return 3;
                case "auto-choice": return 4;
                default: throw new ArgumentException("Unknown game random stream.", nameof(streamId));
            }
        }
    }

    /// <summary>One owner for the five independent streams of a run.</summary>
    public sealed class SimulationRandomStreams
    {
        private readonly RandomStream[] streams;
        public RandomStream Terrain => streams[0];
        public RandomStream Spawn => streams[1];
        public RandomStream Drops => streams[2];
        public RandomStream Offers => streams[3];
        public RandomStream AutoChoice => streams[4];

        public SimulationRandomStreams(int seed)
        {
            streams = new[] { new RandomStream(seed, "terrain"), new RandomStream(seed, "spawn"),
                new RandomStream(seed, "drops"), new RandomStream(seed, "offers"), new RandomStream(seed, "auto-choice") };
        }

        private SimulationRandomStreams(RandomStream[] restored) { streams = restored; }

        public IDisposable PreventConsumption() => new Guards(streams);
        private sealed class Guards : IDisposable
        {
            private readonly IDisposable[] tokens;
            public Guards(RandomStream[] streams)
            {
                tokens=new IDisposable[streams.Length];
                for(int i=0;i<tokens.Length;i++)tokens[i]=streams[i].PreventConsumption();
            }
            public void Dispose(){foreach(var token in tokens)token.Dispose();}
        }

        public RandomStreamState[] ExportStates()
        {
            var states = new RandomStreamState[streams.Length];
            for (int i = 0; i < streams.Length; i++) states[i] = streams[i].ExportState();
            return states;
        }

        public static SimulationRandomStreams FromStates(RandomStreamState[] states)
        {
            if (states == null) throw new ArgumentNullException(nameof(states));
            if (states.Length != 5) throw new ArgumentException("All five stream states are required.", nameof(states));
            var restored = new RandomStream[5];
            foreach (var state in states)
            {
                if (state == null) throw new ArgumentException("Missing stream state.", nameof(states));
                int index = RandomStream.StreamIndex(state.StreamId);
                if (restored[index] != null) throw new ArgumentException("Duplicate stream state.", nameof(states));
                restored[index] = RandomStream.FromState(state);
            }
            return new SimulationRandomStreams(restored);
        }
    }
}
