using System;
using QuackQuack.Core.Shared;
using QuackQuack.Core.Progression;

namespace QuackQuack.Core.Run
{
    // Detached schema data. Construction never opens a scene, allocates a logical
    // identity, draws randomness, applies a modifier or resumes the simulation.
    [Serializable] public sealed class SaveEnvelope
    {
        public int SchemaVersion = RunSessionSchema.CurrentSchemaVersion;
        public string ContentRevision = "", BuildVersion = "", SessionId = "";
        public int GeneratorVersion;
        public long SaveRevision, SimulationTick, Generation;
        public string IntegrityAlgorithm = "";
        public byte[] IntegrityBytes = Array.Empty<byte>();
        public RunSessionSnapshot Payload = new RunSessionSnapshot();
    }

    [Serializable] public sealed class RunSessionSnapshot
    {
        public RunPhase SourcePhase = RunPhase.Preparing, ResumePhase = RunPhase.Playing;
        public double ElapsedSeconds, PhysicsAccumulator;
        public long NextEntityId = 1, NextAttackOrdinal = 1, NextEventOrdinal = 1;
        public SessionIdentityRecord[] Entities = Array.Empty<SessionIdentityRecord>();
        public RandomStreamState[] RandomStreams = Array.Empty<RandomStreamState>();
        public SessionPlayer Player = new SessionPlayer();
        public SessionBuild Build = new SessionBuild();
        public SessionProgression Progression = new SessionProgression();
        public SessionWorld World = new SessionWorld();
        public SessionActor[] Actors = Array.Empty<SessionActor>();
        public SessionEnemyScheduler EnemyScheduler;
        public SessionWeb[] SpiderWebs = Array.Empty<SessionWeb>();
        public SessionProjectile[] Projectiles = Array.Empty<SessionProjectile>();
        public SessionArea[] Areas = Array.Empty<SessionArea>();
        public SessionRewards Rewards = new SessionRewards();
        public SessionTimeline Timeline = new SessionTimeline();
        public SessionDuel Duel = new SessionDuel();
        public SessionBoss Boss = new SessionBoss();
        public SessionClock[] ProducerClocks = Array.Empty<SessionClock>();
        public SessionCommand[] PendingCommands = Array.Empty<SessionCommand>();
        public SessionResult Result = new SessionResult();
        public SessionContext Context = new SessionContext();
        public SessionMusic Music = new SessionMusic();
        public SessionFeedback[] PresentationEffects = Array.Empty<SessionFeedback>();
    }

    [Serializable] public sealed class SessionIdentityRecord
    { public long EntityId, OwnerEntityId, TargetEntityId; }

    public enum SessionActorRole { Common, MiniBoss, Boss, Summon }
    public enum SessionActionPhase { Idle, Preparing, Active, Recovering, Finished }
    public enum SessionTravelPhase { Outbound, Inbound, Stationary, Finished }
    public enum SessionDuelPhase { None, Preparing, Active, Finishing, Released }
    public enum SessionUpgradeMode { Manual, Automatic }
    public enum SessionTransactionPhase { None, Intent, Committed, Invalidated }
    public enum SessionCommandKind { Move, PrimaryAttack, ChooseUpgrade, SkipUpgrade, BanishUpgrade, RerollUpgrade }
    public enum SessionMusicContext { None, Menu, Run, Duel, Boss, VictoryTransition, WinResults, LossResults }
    public enum SessionModifierMode { Add, Multiply }
    [Flags] public enum SessionAttackTraits { None=0, Reflected=1, Light=2, Reflectable=4, Interruptible=8 }
    public enum SessionAttribute { Damage, AttackInterval, Speed, Health, BreathCapacity, BreathRecovery, Range, Area, HitRadius, ProjectileSpeed, Knockback, Resistance }

    [Serializable] public abstract class SessionBody
    {
        public long EntityId;
        public string ContentId = "";
        public int RegionX, RegionY;
        public double X, Y, VelocityX, VelocityY, Heading;
        public double AngularVelocity, ScaleX=1, ScaleY=1;
        public double Health, MaxHealth, KnockbackX, KnockbackY;
        public SessionAttributes BaseAttributes = new SessionAttributes();
        public SessionAttributes EffectiveAttributes = new SessionAttributes();
        public SessionModifier[] Modifiers = Array.Empty<SessionModifier>();
        public SessionEffect[] Effects = Array.Empty<SessionEffect>();
    }

    [Serializable] public sealed class SessionPlayer : SessionBody
    {
        public double Breath, MaxBreath, InvulnerabilityRemaining, LastFacingX, LastFacingY;
        public double EnemySlowMultiplier=1;
        public TerrainType Terrain;
        public long SimulationTick, LastWaveOrdinal, LastDamageEventOrdinal;
        public SessionPrimaryAttack PrimaryAttack = new SessionPrimaryAttack();
    }

    [Serializable] public sealed class SessionPrimaryAttack
    {
        public int UsesInSequence;
        public bool RecoveryLocked;
        public double RemainingCooldown, LastFacingX, LastFacingY;
        public long SimulationTick, AttackOrdinal, RecoveryLockedTick;
        public SessionArea[] Waves = Array.Empty<SessionArea>();
        public SessionPrimaryHit[] Hits = Array.Empty<SessionPrimaryHit>();
    }
    [Serializable] public sealed class SessionPrimaryHit
    {
        public long TargetEntityId;
        public float Damage, Knockback, InterruptSeconds;
        public bool Critical, Projectile, Collided, HitEmitted, CollisionEmitted;
    }

    [Serializable] public sealed class SessionActor : SessionBody
    {
        public SessionEnemyRuntime EnemyRuntime;
        public SessionActorRole Role;
        public long OwnerEntityId, TargetEntityId, EventOrdinal, AttackOrdinal;
        public SessionActionPhase Phase;
        public double RemainingTime, NextContactTime, NextAttackTime, PhaseElapsed;
        public double LockedDirectionX, LockedDirectionY, TargetX, TargetY;
        public int TacticalCounter, AbilityIndex;
        public bool Suspended, OutsideArena;
        public SessionAbility[] Abilities = Array.Empty<SessionAbility>();
    }

    [Serializable] public sealed class SessionAttributes
    {
        // Values at their semantic source, not bonuses reapplied to saved results.
        public string DefinitionId = "";
        public double Damage, AttackInterval, MovementSpeed, MaxHealth, BreathCapacity,
            BreathRecovery, Range, AreaRadius, HitRadius, ProjectileSpeed, Knockback, Resistance;
    }
    [Serializable] public sealed class SessionModifier
    {
        public string SourceId = "";
        public SessionAttribute Attribute;
        public SessionModifierMode Mode;
        public int SourceLevel;
        public double Value;
    }
    [Serializable] public sealed class SessionEffect
    {
        public string ContentId = "";
        public long SourceEntityId, AttackOrdinal, EventOrdinal;
        public double RemainingTime, NextTickTime, Magnitude;
        public int StackCount;
    }

    [Serializable] public sealed class SessionBuild
    {
        public SessionBuildChange[] Changes = Array.Empty<SessionBuildChange>();
        public bool HasRelicLoadout;
        public SessionWeaponScheduler Scheduler;
        public string PrimaryWeaponId = "";
        public SessionItem[] Weapons = Array.Empty<SessionItem>(), Passives = Array.Empty<SessionItem>();
        public SessionEvolution[] Evolutions = Array.Empty<SessionEvolution>();
        public string[] RelicIds = Array.Empty<string>();
        public string[] UnlockedRelicIds = Array.Empty<string>();
        public long RelicLoadoutVersion;
        public long RerollsRemaining, BanishesRemaining, SkipsUsed;
        public SessionChoice[] ChoiceHistory = Array.Empty<SessionChoice>();
        public SessionWeaponClock[] WeaponClocks = Array.Empty<SessionWeaponClock>();
    }
    [Serializable] public sealed class SessionBuildChange
    { public QuackQuack.Core.Progression.BuildChangeKind Kind; public string ItemId="", PreviousId=""; public int Level; }
    [Serializable] public sealed class SessionWeaponScheduler
    {
        public double Clock, FacingX, FacingY;
        public long Tick, Correlation;
        public int HistoryVersion, Capacity, ActiveProjectiles;
        public SessionWeaponSlot[] Slots=Array.Empty<SessionWeaponSlot>();
    }
    [Serializable] public sealed class SessionWeaponSlot
    { public int Index, Level; public string ContentId=""; public double Next; }
    [Serializable] public sealed class SessionItem { public string ContentId = ""; public int Level; }
    [Serializable] public sealed class SessionEvolution
    { public string EvolutionId = "", SourceWeaponId = "", ResultWeaponId = ""; public bool IsPrimary; }
    [Serializable] public sealed class SessionChoice
    { public string OfferId = "", ContentId = ""; public bool Skipped, Automatic, BanishedOut; public long Ordinal; }
    [Serializable] public sealed class SessionWeaponClock
    { public string ContentId = ""; public double RemainingCooldown; public long AttackOrdinal; }
    [Serializable] public sealed class SessionProgression
    {
        public bool HasExperienceState;
        public string CurrentOfferId="";
        public string[] LevelCandidateIds=Array.Empty<string>();
        public long Experience, Level, NextOfferOrdinal = 1;
        public long[] ExperienceThresholds = Array.Empty<long>(), PendingLevels = Array.Empty<long>();
        public SessionUpgradeMode UpgradeMode;
        public SessionOffer OpenOffer;
        public SessionOffer[] ClosedOffers = Array.Empty<SessionOffer>();
        public string[] BanishedIds = Array.Empty<string>(), ConfirmedOfferIds = Array.Empty<string>(), CandidateIds = Array.Empty<string>();
    }
    [Serializable] public sealed class SessionOffer
    { public string OfferId = ""; public string[] Candidates = Array.Empty<string>(); public bool IsClosed; }

    [Serializable] public sealed class SessionWorld
    {
        public int Seed, GeneratorVersion, PlayerRegionX, PlayerRegionY;
        public string DefinitionId = "";
        public double OriginX, OriginY;
        public SessionRegion[] Regions = Array.Empty<SessionRegion>();
        public SessionWorldDelta[] Deltas = Array.Empty<SessionWorldDelta>();
        public SessionRegionRequest[] StreamingQueue = Array.Empty<SessionRegionRequest>();
        public SessionRegionPin[] Pins = Array.Empty<SessionRegionPin>();
        public SessionRegionRequest InProgress;
        public long NextRequestOrdinal = 1, NextCommitOrdinal = 1;
    }
    [Serializable] public sealed class SessionRegion
    { public int X, Y; public bool Resident, PhysicsEnabled, Visited; public long LastSimulationTick; }
    [Serializable] public sealed class SessionWorldDelta
    { public string DeltaId = "", ContentId = ""; public int RegionX, RegionY; public long EntityId; public double X, Y, Health; public bool Destroyed, EncounterTriggered; }
    [Serializable] public sealed class SessionRegionRequest
    { public int X, Y, Priority, GenerationStage; public long Ordinal, RequestedTick; }
    [Serializable] public sealed class SessionRegionPin
    { public int X, Y; public long OwnerEntityId; public string ReasonId = ""; }

    [Serializable] public abstract class SessionAttack
    {
        public SessionEnemyField EnemyField;
        public long EntityId, OwnerEntityId, AttackOrdinal, EventOrdinal;
        public string ContentId = "";
        public int RegionX, RegionY;
        public double X, Y, Radius, DirectionX, DirectionY, ArcDegrees;
        public SessionAttackTraits Traits;
        public double InterruptedRemaining;
        public SessionAttributes EffectiveAttributes = new SessionAttributes();
    }
    [Serializable] public sealed class SessionProjectile : SessionAttack
    {
        public SessionTravelPhase Phase;
        public string TrajectoryId = "";
        public double VelocityX, VelocityY, Age, RemainingLife, OriginX, OriginY, DestinationX, DestinationY;
        public long[] OutboundHitIds = Array.Empty<long>(), InboundHitIds = Array.Empty<long>();
    }
    [Serializable] public sealed class SessionArea : SessionAttack
    {
        public SessionActionPhase Phase;
        public double RemainingTime, ElapsedTime, NextDamageTime, LockedTargetX, LockedTargetY;
        public long TargetEntityId;
        public long[] HitIds = Array.Empty<long>();
        public long[] CollisionIds = Array.Empty<long>(), EmittedHitEventOrdinals = Array.Empty<long>();
    }
    [Serializable] public sealed class SessionWeb : SessionAttack
    {
        public SessionActionPhase Phase;
        public double RemainingTime, ElapsedTime;
        public bool OwnerDead, CleanupPending;
    }

    [Serializable] public sealed class SessionEnemyScheduler
    {
        public bool Enabled = true;
        public double Clock;
        public long Tick, Correlation;
        public int Cursor, Capacity;
        public SessionEnemySlot[] Slots = Array.Empty<SessionEnemySlot>();
    }
    [Serializable] public sealed class SessionEnemySlot
    {
        public int Index;
        public long EntityId, WarningEntityId;
        public double HeadingX, HeadingY, LockedX, LockedY;
        public double NextAttack, NextContact, WarningUntil, ChargeFrom, ChargeUntil;
    }
    [Serializable] public sealed class SessionEnemyRuntime
    {
        public int DirectorSlot, Experience, Coins;
        public long DamageOrdinal;
        public int BodyType, Constraints, Layer;
        public bool Simulated = true, Awake = true;
        public bool EncounterScaled, ContactsSuppressed, Enabled = true;
        public double DamageMultiplier = 1, InterruptionRemaining;
        public double StateX, StateY;
    }
    [Serializable] public sealed class SessionEnemyField
    {
        public int Index;
        public int AudioSample;
        public bool AudioPlaying;
        public bool Warning, OwnerCurrent;
        public double Age, Duration, SlowMultiplier, LaunchX, LaunchY;
    }

    [Serializable] public sealed class SessionRewards
    {
        public SessionDefeat[] Defeats = Array.Empty<SessionDefeat>();
        public SessionReward[] Entries = Array.Empty<SessionReward>();
        public string[] PendingOrder = Array.Empty<string>();
        public bool IsClosed;
        public SessionRewardClosure Closure = new SessionRewardClosure();
        public long NextDefeatOrdinal = 1, NextRewardOrdinal = 1;
    }
    [Serializable] public sealed class SessionDefeat
    { public long DefeatOrdinal, SourceEntityId; public string ContentId = ""; public RewardOrigin Origin; }
    [Serializable] public sealed class SessionReward
    {
        // Logical IDs deliberately contain no pool lease or Unity instance ID.
        public string RewardId = "";
        public long SourceEntityId, DefeatOrdinal, Ordinal, AttractionTargetEntityId;
        public RewardKind Kind;
        public RewardState State;
        public double Value, X, Y, AttractionSpeed;
        public bool Emitted, Claimed;
    }
    [Serializable] public sealed class SessionRewardClosure
    { public long Registered, Claimed, Discarded, Cancelled, InFlight, CancelledExperience; }

    [Serializable] public sealed class SessionTimeline
    {
        public long Tick, NextRequestOrdinal = 1;
        public double ElapsedSeconds;
        public string[] EmittedSpecialIds = Array.Empty<string>();
        public SessionSpawnRequest[] PendingSpawns = Array.Empty<SessionSpawnRequest>();
        public SessionSpecialRequest[] PendingSpecials = Array.Empty<SessionSpecialRequest>();
        public SessionWaveClock[] WaveClocks = Array.Empty<SessionWaveClock>();
        public string ActiveEncounterId = "";
        public SessionActionPhase Phase;
    }
    [Serializable] public sealed class SessionSpawnRequest
    {
        public long Ordinal, RequestedTick, DeadlineTick;
        public string EncounterId = "", ContentId = "";
        public int Quantity, Remaining, Priority;
        public double X, Y, Width, Height, MinimumDistance;
    }
    [Serializable] public sealed class SessionSpecialRequest
    { public string EncounterId = "", DelayReasonId = ""; public double RequestedTime, StartedTime; public long Ordinal; }
    [Serializable] public sealed class SessionWaveClock
    { public string ContentId = ""; public double NextEmissionTime; public long EmissionOrdinal; public bool Completed; }

    [Serializable] public sealed class SessionDuel
    {
        public string EncounterId = "";
        public SessionDuelPhase Phase;
        public SessionRegion[] RegionKeys = Array.Empty<SessionRegion>();
        public long[] ParticipantIds = Array.Empty<long>(), SuspendedCommonIds = Array.Empty<long>(), ExternalQueue = Array.Empty<long>();
        public SessionBarrier[] BarrierState = Array.Empty<SessionBarrier>();
        public SessionDisplacedActor[] DisplacedActors = Array.Empty<SessionDisplacedActor>();
    }
    [Serializable] public sealed class SessionBarrier
    { public string SegmentId = ""; public double X, Y, Width, Height; public bool Open; }
    [Serializable] public sealed class SessionDisplacedActor
    { public long EntityId; public double OriginalX, OriginalY, OriginalVelocityX, OriginalVelocityY; }
    [Serializable] public sealed class SessionBoss
    {
        public long EntityId;
        public SessionActionPhase Phase;
        public int AbilityIndex, Cycle;
        public double RemainingTime, PhaseElapsed;
        public SessionAbility[] Abilities = Array.Empty<SessionAbility>();
        public SessionRefuge[] RefugeStates = Array.Empty<SessionRefuge>();
    }
    [Serializable] public sealed class SessionAbility
    {
        public string AbilityId = "";
        public SessionActionPhase Phase;
        public long AttackOrdinal, NextEventOrdinal;
        public double ElapsedTime, RemainingTime, TargetX, TargetY, LockedDirectionX, LockedDirectionY, NextEventTime;
        public long[] HitIds = Array.Empty<long>();
    }
    [Serializable] public sealed class SessionRefuge
    { public long EntityId; public string ContentId = ""; public double X, Y, Radius, Health, MaxHealth; public bool Destroyed; }

    [Serializable] public sealed class SessionClock
    { public string ProducerId = ""; public long Tick, EventOrdinal; public double Accumulator, NextEventTime; }
    [Serializable] public sealed class SessionCommand
    {
        // Accepted domain commands only; never a held device/submit state.
        public long Ordinal, Tick, SourceEntityId, TargetEntityId;
        public SessionCommandKind Kind;
        public double MoveX, MoveY;
        public string OfferId = "", ContentId = "";
    }
    [Serializable] public sealed class SessionResult
    {
        public RunPhase? Outcome;
        public SessionStatistics Statistics = new SessionStatistics();
        public string TransactionId = "";
        public SessionTransactionPhase TransactionPhase;
        public bool SessionInvalidated;
    }
    [Serializable] public sealed class SessionStatistics
    { public long Defeats, ExperienceEarned, QuacksUsed, DamageEvents, ResultReward; public double DamageDealt, DamageTaken, Duration; }
    [Serializable] public sealed class SessionContext
    { public string[] PauseOwners = Array.Empty<string>(); public string OpenModal = "", FocusId = ""; }
    [Serializable] public sealed class SessionMusic
    { public SessionMusicContext Context; public string ClipId = ""; public long SamplePosition; public bool Paused; }
    [Serializable] public sealed class SessionFeedback
    { public string ContentId = ""; public long OwnerEntityId, EventOrdinal; public double Age, Duration, Radius; public bool FollowOwner; }
}
