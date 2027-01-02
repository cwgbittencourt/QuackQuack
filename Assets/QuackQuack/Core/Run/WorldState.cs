using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace QuackQuack.Core.Run
{
    public readonly struct RegionKey : IEquatable<RegionKey>, IComparable<RegionKey>
    {
        public int X { get; }
        public int Y { get; }
        public RegionKey(int x,int y){X=x;Y=y;}
        public static RegionKey FromWorld(double x,double y,double size)
        {
            if(!Finite(x)||!Finite(y)||!Finite(size)||size<=0)throw new ArgumentOutOfRangeException(nameof(size));
            double rx=Math.Floor(x/size),ry=Math.Floor(y/size);
            if(rx<int.MinValue||rx>int.MaxValue||ry<int.MinValue||ry>int.MaxValue)throw new ArgumentOutOfRangeException(nameof(x));
            return new RegionKey((int)rx,(int)ry);
        }
        internal static bool Finite(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v);
        public bool Equals(RegionKey other)=>X==other.X&&Y==other.Y;
        public override bool Equals(object other)=>other is RegionKey key&&Equals(key);
        public override int GetHashCode(){unchecked{return (X*397)^Y;}}
        public int CompareTo(RegionKey other){int x=X.CompareTo(other.X);return x!=0?x:Y.CompareTo(other.Y);}
        public override string ToString()=>"("+X+","+Y+")";
    }

    // Immutable admission limits; presentation/tick processing belongs to T038.
    public sealed class WorldLimits
    {
        public int Regions { get; }
        public int Deltas { get; }
        public int Resident { get; }
        public int Physics { get; }
        public int Requests { get; }
        public int ExternalPins { get; }
        public int PinRelations { get; }
        public int ActiveRadius { get; }
        public double RegionSize { get; }
        public WorldLimits(int regions=4096,int deltas=32768,int resident=29,int physics=16,
            int requests=64,int externalPins=4,int pinRelations=4096,int activeRadius=1,double regionSize=32)
        {
            Count("Regions",regions);Count("WorldDeltas",deltas);Count("ResidentRegions",resident);
            Count("PhysicsRegions",physics);Count("StreamingQueue",requests);
            if(physics>resident||resident>regions||externalPins<0||externalPins>4||
                pinRelations<1||pinRelations>4096||activeRadius<0||activeRadius>1||
                !RegionKey.Finite(regionSize)||regionSize<=0)throw new ArgumentOutOfRangeException(nameof(regions));
            Regions=regions;Deltas=deltas;Resident=resident;Physics=physics;Requests=requests;
            ExternalPins=externalPins;PinRelations=pinRelations;ActiveRadius=activeRadius;RegionSize=regionSize;
        }
        private static void Count(string category,int value)
        {if(value<1)throw new ArgumentOutOfRangeException(category);RunSessionSchema.ValidateCollectionCount(category,value);}
    }

    // Detached logical state only. No Unity objects, physics, I/O, generation or RNG.
    public sealed class WorldState
    {
        private readonly WorldLimits limits;
        private readonly Dictionary<RegionKey,SessionRegion> regions=new Dictionary<RegionKey,SessionRegion>();
        private readonly Dictionary<string,SessionWorldDelta> deltas=new Dictionary<string,SessionWorldDelta>(StringComparer.Ordinal);
        private readonly Dictionary<RegionKey,SortedDictionary<string,SessionWorldDelta>> regionDeltas=new Dictionary<RegionKey,SortedDictionary<string,SessionWorldDelta>>();
        private readonly List<SessionRegionRequest> queue=new List<SessionRegionRequest>();
        private readonly List<SessionRegionPin> pins=new List<SessionRegionPin>();
        private SessionRegionRequest inProgress;
        private int residentCount,physicsCount;
        public int Seed { get; }
        public int GeneratorVersion { get; }
        public string DefinitionId { get; }
        public RegionKey PlayerRegion { get; private set; }
        public double OriginX { get; private set; }
        public double OriginY { get; private set; }
        public long NextRequestOrdinal { get; private set; }=1;
        public long NextCommitOrdinal { get; private set; }=1;
        public int RegionCount=>regions.Count;
        public int DeltaCount=>deltas.Count;
        public int ResidentCount=>residentCount;
        public int PhysicsCount=>physicsCount;
        public int RequestCount=>queue.Count+(inProgress==null?0:1);
        public int PinCount=>pins.Count;
        public WorldState(int seed,int version):this(seed,version,new WorldLimits(),""){}
        public WorldState(int seed,int version,WorldLimits limits,string definitionId="")
        {
            if(version!=1)throw new ArgumentOutOfRangeException(nameof(version));
            this.limits=limits??throw new ArgumentNullException(nameof(limits));Id(definitionId,true);
            Seed=seed;GeneratorVersion=version;DefinitionId=definitionId;
            PlayerRegion=new RegionKey(0,0);regions.Add(PlayerRegion,new SessionRegion{Visited=true});
        }
        public WorldState(SessionWorld saved):this(saved,new WorldLimits()){}
        public WorldState(SessionWorld saved,WorldLimits limits)
        {
            if(saved==null)throw new ArgumentNullException(nameof(saved));
            this.limits=limits??throw new ArgumentNullException(nameof(limits));
            if(saved.GeneratorVersion!=1)throw new ArgumentOutOfRangeException(nameof(saved.GeneratorVersion));
            Id(saved.DefinitionId,true);Finite(saved.OriginX,saved.OriginY);
            if(saved.NextRequestOrdinal<1||saved.NextCommitOrdinal<1)throw new ArgumentException("Invalid world ordinals.");
            Seed=saved.Seed;GeneratorVersion=saved.GeneratorVersion;DefinitionId=saved.DefinitionId;
            PlayerRegion=new RegionKey(saved.PlayerRegionX,saved.PlayerRegionY);OriginX=saved.OriginX;OriginY=saved.OriginY;
            NextRequestOrdinal=saved.NextRequestOrdinal;NextCommitOrdinal=saved.NextCommitOrdinal;
            if(saved.Regions==null||saved.Deltas==null||saved.StreamingQueue==null||saved.Pins==null)throw new ArgumentException("Missing world collections.");
            if(saved.Regions.Length>limits.Regions||saved.Deltas.Length>limits.Deltas||
                saved.StreamingQueue.Length+(saved.InProgress==null?0:1)>limits.Requests||saved.Pins.Length>limits.PinRelations)
                throw new ArgumentException("World exceeds configured limits.");
            foreach(var r in saved.Regions)
            {
                if(r==null||r.LastSimulationTick<0||r.PhysicsEnabled&&!r.Resident)throw new ArgumentException("Invalid region state.");
                var key=new RegionKey(r.X,r.Y);if(regions.ContainsKey(key))throw new ArgumentException("Duplicate region.");
                regions.Add(key,Copy(r));if(r.Resident)residentCount++;if(r.PhysicsEnabled)physicsCount++;
            }
            if(!regions.ContainsKey(PlayerRegion)||residentCount>limits.Resident||physicsCount>limits.Physics)throw new ArgumentException("Invalid world population.");
            foreach(var d in saved.Deltas)
            {
                ValidateDelta(d);if(!regions.ContainsKey(Key(d))||deltas.ContainsKey(d.DeltaId))throw new ArgumentException("Unknown/duplicate delta region or ID.");
                var copy=Copy(d);deltas.Add(d.DeltaId,copy);IndexDelta(copy);
            }
            var requests=new HashSet<RegionKey>();var ordinals=new HashSet<long>();
            foreach(var request in saved.StreamingQueue)
            {ValidateRequest(request,requests,ordinals);queue.Add(Copy(request));}
            for(int i=1;i<queue.Count;i++)if(Compare(queue[i-1],queue[i])>0)throw new ArgumentException("Noncanonical request order.");
            if(saved.InProgress!=null){ValidateRequest(saved.InProgress,requests,ordinals);inProgress=Copy(saved.InProgress);}
            foreach(var pin in saved.Pins)
            {
                ValidatePin(pin);
                if(!regions.ContainsKey(new RegionKey(pin.X,pin.Y))||pins.Any(p=>SamePin(p,pin)))throw new ArgumentException("Invalid/duplicate pin.");
                pins.Add(Copy(pin));
            }
            if(ExternalPinCount(PlayerRegion)>limits.ExternalPins)throw new ArgumentException("External pin capacity exceeded.");
        }

        public SessionRegion GetRegion(RegionKey key)=>regions.TryGetValue(key,out var r)?Copy(r):null;
        public SessionWorldDelta[] GetDeltas(RegionKey key)=>regionDeltas.TryGetValue(key,out var entries)?entries.Values.Select(Copy).ToArray():Array.Empty<SessionWorldDelta>();
        public bool TryVisit(RegionKey key)
        {if(!CanAdd(key))return false;Ensure(key).Visited=true;return true;}
        public bool TrySetResidency(RegionKey key,bool resident,bool physics,long tick)
        {
            if(tick<0||physics&&!resident)throw new ArgumentException("Invalid residency.");
            regions.TryGetValue(key,out var old);
            if(old!=null&&tick<old.LastSimulationTick)throw new ArgumentException("Region clock cannot rewind.");
            // No eviction of the player, explicit pin or a region still under construction.
            if(old!=null&&old.Resident&&!resident&&(key.Equals(PlayerRegion)||IsPinned(key)||IsBuilding(key)))return false;
            if(old!=null&&old.PhysicsEnabled&&!physics&&(key.Equals(PlayerRegion)||IsPinned(key)))return false;
            int nextResident=residentCount+(resident?1:0)-(old!=null&&old.Resident?1:0);
            int nextPhysics=physicsCount+(physics?1:0)-(old!=null&&old.PhysicsEnabled?1:0);
            if(!CanAdd(key)||nextResident>limits.Resident||nextPhysics>limits.Physics)return false;
            var region=Ensure(key);region.Resident=resident;region.PhysicsEnabled=physics;region.LastSimulationTick=tick;
            residentCount=nextResident;physicsCount=nextPhysics;return true;
        }
        public bool TryMovePlayer(RegionKey key)
        {
            if(!regions.TryGetValue(key,out var r)||!r.PhysicsEnabled||ExternalPinCount(key)>limits.ExternalPins)return false;
            PlayerRegion=key;r.Visited=true;return true;
        }
        public void Rebase(double x,double y){Finite(x,y);OriginX=x;OriginY=y;}
        public void RecordDelta(SessionWorldDelta delta)
        {
            ValidateDelta(delta);var key=Key(delta);
            if(deltas.TryGetValue(delta.DeltaId,out var old))
            {
                if(!Key(old).Equals(key)||old.ContentId!=delta.ContentId||old.EntityId!=delta.EntityId||old.X!=delta.X||old.Y!=delta.Y)
                    throw new ArgumentException("A delta ID cannot change its target.");
            }
            else if(deltas.Count>=limits.Deltas)throw new InvalidOperationException("Delta capacity exceeded; state was preserved.");
            if(!CanAdd(key))throw new InvalidOperationException("Region history capacity exceeded; state was preserved.");
            var copy=Copy(delta);Ensure(key);deltas[delta.DeltaId]=copy;IndexDelta(copy);
        }
        public bool TryPin(RegionKey key,long owner,string reason)
        {
            var pin=new SessionRegionPin{X=key.X,Y=key.Y,OwnerEntityId=owner,ReasonId=reason};ValidatePin(pin);
            if(pins.Any(p=>SamePin(p,pin)))return true;
            if(!CanAdd(key)||pins.Count>=limits.PinRelations)return false;
            bool external=OutsideActive(key,PlayerRegion);
            if(external&&!pins.Any(p=>new RegionKey(p.X,p.Y).Equals(key))&&ExternalPinCount(PlayerRegion)>=limits.ExternalPins)return false;
            Ensure(key);pins.Add(pin);return true;
        }
        public bool ReleasePin(RegionKey key,long owner,string reason)
        {
            int index=pins.FindIndex(p=>p.X==key.X&&p.Y==key.Y&&p.OwnerEntityId==owner&&p.ReasonId==reason);
            if(index<0)return false;pins.RemoveAt(index);return true;
        }
        public bool TryRequest(RegionKey key,int priority,long tick)
        {
            if(priority<0||tick<0)throw new ArgumentOutOfRangeException(nameof(priority));
            var existing=queue.FirstOrDefault(r=>r.X==key.X&&r.Y==key.Y);
            if(existing!=null){existing.Priority=Math.Min(priority,existing.Priority);queue.Sort(Compare);return true;}
            if(IsBuilding(key))return true;
            if(!CanAdd(key)||RequestCount>=limits.Requests)return false;
            long next=checked(NextRequestOrdinal+1);
            Ensure(key);queue.Add(new SessionRegionRequest{X=key.X,Y=key.Y,Priority=priority,RequestedTick=tick,Ordinal=NextRequestOrdinal});
            NextRequestOrdinal=next;queue.Sort(Compare);return true;
        }
        public bool CancelSpeculativeRequest(RegionKey key)
        {
            if(key.Equals(PlayerRegion)||IsPinned(key))return false;
            int i=queue.FindIndex(r=>r.X==key.X&&r.Y==key.Y&&r.Priority>=3);
            if(i<0)return false;queue.RemoveAt(i);return true; // Only requests, never history/deltas.
        }
        public bool BeginNextRequest()
        {if(inProgress!=null||queue.Count==0)return false;inProgress=queue[0];queue.RemoveAt(0);return true;}
        public void AdvanceConstruction(int stage)
        {if(inProgress==null||stage<inProgress.GenerationStage)throw new InvalidOperationException("Invalid construction stage.");inProgress.GenerationStage=stage;}
        public bool CompleteConstruction(bool physics,long tick)
        {
            if(inProgress==null)return false;
            long next=checked(NextCommitOrdinal+1);var key=new RegionKey(inProgress.X,inProgress.Y);
            if(!TrySetResidency(key,true,physics,tick))return false;
            NextCommitOrdinal=next;inProgress=null;return true;
        }
        public SessionWorld Export()=>new SessionWorld
        {
            Seed=Seed,GeneratorVersion=GeneratorVersion,DefinitionId=DefinitionId,PlayerRegionX=PlayerRegion.X,PlayerRegionY=PlayerRegion.Y,
            OriginX=OriginX,OriginY=OriginY,NextRequestOrdinal=NextRequestOrdinal,NextCommitOrdinal=NextCommitOrdinal,
            Regions=regions.OrderBy(p=>p.Key).Select(p=>Copy(p.Value)).ToArray(),
            Deltas=deltas.Values.OrderBy(d=>d.DeltaId,StringComparer.Ordinal).Select(Copy).ToArray(),
            StreamingQueue=queue.Select(Copy).ToArray(),InProgress=inProgress==null?null:Copy(inProgress),
            Pins=pins.OrderBy(p=>p.X).ThenBy(p=>p.Y).ThenBy(p=>p.OwnerEntityId).ThenBy(p=>p.ReasonId,StringComparer.Ordinal).Select(Copy).ToArray()
        };

        private bool CanAdd(RegionKey key)=>regions.ContainsKey(key)||regions.Count<limits.Regions;
        private void IndexDelta(SessionWorldDelta delta)
        {
            var key=Key(delta);
            if(!regionDeltas.TryGetValue(key,out var entries)){entries=new SortedDictionary<string,SessionWorldDelta>(StringComparer.Ordinal);regionDeltas.Add(key,entries);}
            entries[delta.DeltaId]=delta;
        }
        private SessionRegion Ensure(RegionKey key)
        {if(!regions.TryGetValue(key,out var r)){r=new SessionRegion{X=key.X,Y=key.Y};regions.Add(key,r);}return r;}
        private bool IsBuilding(RegionKey key)=>inProgress!=null&&inProgress.X==key.X&&inProgress.Y==key.Y;
        private bool IsPinned(RegionKey key)=>pins.Any(p=>p.X==key.X&&p.Y==key.Y);
        private bool OutsideActive(RegionKey a,RegionKey b)=>Math.Abs((long)a.X-b.X)>limits.ActiveRadius||Math.Abs((long)a.Y-b.Y)>limits.ActiveRadius;
        private int ExternalPinCount(RegionKey center)=>pins.Select(p=>new RegionKey(p.X,p.Y)).Where(k=>OutsideActive(k,center)).Distinct().Count();
        private void ValidateDelta(SessionWorldDelta d)
        {
            if(d==null)throw new ArgumentNullException(nameof(d));Id(d.DeltaId);Id(d.ContentId);Finite(d.X,d.Y,d.Health);
            if(d.EntityId<0||d.Health<0||d.X<0||d.Y<0||d.X>=limits.RegionSize||d.Y>=limits.RegionSize)throw new ArgumentException("Invalid local delta.");
        }
        private static void ValidatePin(SessionRegionPin p)
        {if(p==null||p.OwnerEntityId<=0)throw new ArgumentException("A pin needs a logical owner.");Id(p.ReasonId);}
        private void ValidateRequest(SessionRegionRequest r,HashSet<RegionKey> keys,HashSet<long> ordinals)
        {
            if(r==null||r.Priority<0||r.RequestedTick<0||r.GenerationStage<0||r.Ordinal<1||r.Ordinal>=NextRequestOrdinal||
                !regions.ContainsKey(new RegionKey(r.X,r.Y))||!keys.Add(new RegionKey(r.X,r.Y))||!ordinals.Add(r.Ordinal))
                throw new ArgumentException("Invalid streaming request.");
        }
        private static void Id(string id,bool optional=false)
        {if(id==null||((!optional||id.Length>0)&&string.IsNullOrWhiteSpace(id))||Encoding.UTF8.GetByteCount(id)>128)throw new ArgumentException("Invalid world content/identity string.");}
        private static void Finite(params double[] values)
        {if(values.Any(v=>!RegionKey.Finite(v)))throw new ArgumentException("Nonfinite world state.");}
        private static RegionKey Key(SessionWorldDelta d)=>new RegionKey(d.RegionX,d.RegionY);
        private static bool SamePin(SessionRegionPin a,SessionRegionPin b)=>a.X==b.X&&a.Y==b.Y&&a.OwnerEntityId==b.OwnerEntityId&&a.ReasonId==b.ReasonId;
        private static int Compare(SessionRegionRequest a,SessionRegionRequest b)
        {int p=a.Priority.CompareTo(b.Priority);if(p!=0)return p;p=a.RequestedTick.CompareTo(b.RequestedTick);return p!=0?p:a.Ordinal.CompareTo(b.Ordinal);}
        private static SessionRegion Copy(SessionRegion r)=>new SessionRegion{X=r.X,Y=r.Y,Visited=r.Visited,Resident=r.Resident,PhysicsEnabled=r.PhysicsEnabled,LastSimulationTick=r.LastSimulationTick};
        private static SessionWorldDelta Copy(SessionWorldDelta d)=>new SessionWorldDelta{DeltaId=d.DeltaId,ContentId=d.ContentId,RegionX=d.RegionX,RegionY=d.RegionY,EntityId=d.EntityId,X=d.X,Y=d.Y,Health=d.Health,Destroyed=d.Destroyed,EncounterTriggered=d.EncounterTriggered};
        private static SessionRegionRequest Copy(SessionRegionRequest r)=>new SessionRegionRequest{X=r.X,Y=r.Y,Priority=r.Priority,GenerationStage=r.GenerationStage,RequestedTick=r.RequestedTick,Ordinal=r.Ordinal};
        private static SessionRegionPin Copy(SessionRegionPin p)=>new SessionRegionPin{X=p.X,Y=p.Y,OwnerEntityId=p.OwnerEntityId,ReasonId=p.ReasonId};
    }
}
