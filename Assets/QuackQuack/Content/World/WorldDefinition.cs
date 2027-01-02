using System;
using System.Text;
using QuackQuack.Content.Shared;
using QuackQuack.Core.Run;
using UnityEngine;

namespace QuackQuack.Content.World
{
    [CreateAssetMenu(menuName="QuackQuack/World definition")]
    public sealed class WorldDefinition : ContentDefinition
    {
        [SerializeField] private int seed=42,generatorVersion=1,cellsPerAxis=32;
        [SerializeField] private float regionSize=32,collisionSkin=.02f;
        [SerializeField] private int activeRadius=1,prefetchRadius=2,maxResidentRegions=29,maxPhysicsRegions=16;
        [SerializeField] private int maxRegions=4096,maxDeltas=32768,maxStreamingRequests=64,maxExternalPins=4,maxPinRelations=4096;
        [SerializeField] private int maxConcurrentBuilds=1,maxCommitsPerFrame=1,stagingPhysicsRegions=3,cellsPerSlice=64;
        [SerializeField] private int maxHostiles=400,maxMobileAttacks=128,maxAreas=128,maxHitIds=512,maxQueryResults=2048;
        [SerializeField] private int maxSpawnRequests=32,spawnBudget=8,maxSpecialRequests=3,maxActiveArenas=1;
        [SerializeField] private int maxDefeats=32768,maxRewards=65536,physicalXpViews=256,physicalHealViews=16,rewardBudget=256;
        [SerializeField] private float streamingBudgetMs=.5f,generationBudgetMs=.25f,commitBudgetMs=.15f,retireBudgetMs=.1f;
        [SerializeField] private float regionReadyP95Ms=250,regionReadyMaxMs=1000,maxPlayerSpeedEnvelope=16,maxAttackExtentEnvelope=32,maxCameraHalfHeight=9;
        [SerializeField] private int streamingMemoryMiB=8,logicalMemoryMiB=16,ioMemoryMiB=8;
        [SerializeField] private int waterThreshold=RegionGenerationPolicy.V1WaterThreshold,rockCandidateChance=RegionGenerationPolicy.V1RockChance;
        [SerializeField] private int featureStride=RegionGenerationPolicy.V1FeatureStride,spawnSafeRadius=RegionGenerationPolicy.V1SafeRadius;
        [SerializeField] private double traversalRadius=RegionGenerationPolicy.V1BodyRadius;
        public int Seed=>seed;
        public int GeneratorVersion=>generatorVersion;
        public int CellsPerAxis=>cellsPerAxis;
        public float RegionSize=>regionSize;
        public float CollisionSkin=>collisionSkin;
        public int ActiveRadius=>activeRadius;
        public int PrefetchRadius=>prefetchRadius;
        public int MaxConcurrentBuilds=>maxConcurrentBuilds;
        public int MaxCommitsPerFrame=>maxCommitsPerFrame;
        public int StagingPhysicsRegions=>stagingPhysicsRegions;
        public int CellsPerSlice=>cellsPerSlice;
        public int MaxHostiles=>maxHostiles;
        public int MaxMobileAttacks=>maxMobileAttacks;
        public int MaxAreas=>maxAreas;
        public int MaxHitIds=>maxHitIds;
        public int MaxQueryResults=>maxQueryResults;
        public int MaxSpawnRequests=>maxSpawnRequests;
        public int SpawnBudget=>spawnBudget;
        public int MaxSpecialRequests=>maxSpecialRequests;
        public int MaxActiveArenas=>maxActiveArenas;
        public int MaxDefeats=>maxDefeats;
        public int MaxRewards=>maxRewards;
        public int PhysicalXpViews=>physicalXpViews;
        public int PhysicalHealViews=>physicalHealViews;
        public int RewardBudget=>rewardBudget;
        public float StreamingBudgetMs=>streamingBudgetMs;
        public float GenerationBudgetMs=>generationBudgetMs;
        public float CommitBudgetMs=>commitBudgetMs;
        public float RetireBudgetMs=>retireBudgetMs;
        public float RegionReadyP95Ms=>regionReadyP95Ms;
        public float RegionReadyMaxMs=>regionReadyMaxMs;
        public float MaxPlayerSpeedEnvelope=>maxPlayerSpeedEnvelope;
        public float MaxAttackExtentEnvelope=>maxAttackExtentEnvelope;
        public float MaxCameraHalfHeight=>maxCameraHalfHeight;
        public int StreamingMemoryMiB=>streamingMemoryMiB;
        public int LogicalMemoryMiB=>logicalMemoryMiB;
        public int IoMemoryMiB=>ioMemoryMiB;
        private RegionGenerationPolicy BuildGenerationPolicy()=>new RegionGenerationPolicy(waterThreshold,rockCandidateChance,featureStride,spawnSafeRadius,traversalRadius);
        public ProceduralRegionGenerator CreateGenerator()
        {if(!IsValid(out var reason))throw new InvalidOperationException(reason);return new ProceduralRegionGenerator(seed,generatorVersion,cellsPerAxis,regionSize,BuildGenerationPolicy());}
        private WorldLimits BuildLimits()=>new WorldLimits(maxRegions,maxDeltas,maxResidentRegions,maxPhysicsRegions,
            maxStreamingRequests,maxExternalPins,maxPinRelations,activeRadius,regionSize);
        public WorldLimits CreateLimits()
        {if(!IsValid(out var reason))throw new InvalidOperationException(reason);return BuildLimits();}
        public WorldState CreateState()
        {if(!IsValid(out var reason))throw new InvalidOperationException(reason);return new WorldState(seed,generatorVersion,CreateLimits(),Id);}
        public override bool IsValid(out string reason)
        {
            if(!base.IsValid(out reason))return false;
            if(Encoding.UTF8.GetByteCount(Id)>128)reason="World ID exceeds the session schema limit.";
            else if(generatorVersion!=1||cellsPerAxis!=32||regionSize!=32||activeRadius!=1||prefetchRadius!=2)
                reason="Only the T032 initial layout/version is admitted; new layouts require budget review.";
            else if(!Positive(collisionSkin)||collisionSkin>.02f||maxConcurrentBuilds!=1||maxCommitsPerFrame!=1||stagingPhysicsRegions<1||stagingPhysicsRegions>3||cellsPerSlice<1||cellsPerSlice>64)
                reason="Invalid streaming preparation limits.";
            else if(maxResidentRegions<25+maxExternalPins||maxPhysicsRegions<9+maxExternalPins+stagingPhysicsRegions)
                reason="Region capacity cannot cover the local window, external pins and staging.";
            else if(!Within(maxHostiles,400)||!Within(maxMobileAttacks,128)||!Within(maxAreas,128)||!Within(maxHitIds,512)||
                !Within(maxQueryResults,2048)||maxQueryResults<2*(1+maxHostiles+maxMobileAttacks+maxAreas)||
                !Within(maxSpawnRequests,32)||!Within(spawnBudget,8)||maxSpecialRequests!=3||maxActiveArenas!=1)
                reason="Invalid actor/attack/queue partition or combat query capacity.";
            else if(!Within(maxDefeats,32768)||!Within(maxRewards,65536)||maxRewards<2*maxDefeats||
                !Within(physicalXpViews,256)||!Within(physicalHealViews,16)||!Within(rewardBudget,256))reason="Invalid reward capacity.";
            else if(!Positive(streamingBudgetMs)||streamingBudgetMs>.5f||!Positive(generationBudgetMs)||!Positive(commitBudgetMs)||!Positive(retireBudgetMs)||
                generationBudgetMs+commitBudgetMs+retireBudgetMs>streamingBudgetMs+.000001f)reason="Invalid streaming time partition.";
            else if(!Positive(regionReadyP95Ms)||!Positive(regionReadyMaxMs)||regionReadyP95Ms>250||regionReadyMaxMs>1000||regionReadyP95Ms>regionReadyMaxMs||
                !Positive(maxPlayerSpeedEnvelope)||maxPlayerSpeedEnvelope>16||!Positive(maxAttackExtentEnvelope)||maxAttackExtentEnvelope>32||!Positive(maxCameraHalfHeight)||maxCameraHalfHeight>9)
                reason="Invalid latency or spatial admission envelope.";
            else if(!Within(streamingMemoryMiB,8)||!Within(logicalMemoryMiB,16)||!Within(ioMemoryMiB,8))reason="Invalid memory partition.";
            else
            {
                try{BuildLimits();BuildGenerationPolicy();}catch(ArgumentException error){reason=error.Message;}
            }
            return reason==null;
        }
        private static bool Within(int value,int max)=>value>0&&value<=max;
        private static bool Positive(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value)&&value>0;
    }
}
