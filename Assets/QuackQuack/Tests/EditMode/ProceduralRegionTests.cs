using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using QuackQuack.Core.Run;

namespace QuackQuack.Tests.EditMode
{
    // T033 red contracts. Reflection only bridges the absent T034/T035 APIs.
    // There is no test-side terrain generator, world store or RNG replacement.
    public class ProceduralRegionTests
    {
        private const int Cells=32, Version=1;
        private const double Size=32, BodyRadius=.42+.02;

        [TestCase(0,0)] [TestCase(-1,0)] [TestCase(0,-1)]
        [TestCase(int.MinValue,int.MaxValue)]
        public void RegionKeysPreserveBothSignedIntegerCoordinatesAndValueEquality(int x,int y)
        {
            var a=Key(x,y);var b=Key(x,y);
            Assert.That(Read<int>(a,"X"),Is.EqualTo(x));Assert.That(Read<int>(a,"Y"),Is.EqualTo(y));
            Assert.That(a,Is.EqualTo(b));Assert.That(a.GetHashCode(),Is.EqualTo(b.GetHashCode()));
            Assert.That(new HashSet<object>{a,b}.Count,Is.EqualTo(1));
        }

        [Test] public void SwappingAxesOrChangingEitherCoordinateNeverAliasesARegion()
        {
            var keys=new[]{Key(1,2),Key(2,1),Key(-1,2),Key(1,-2),Key(1,3)};
            Assert.That(new HashSet<object>(keys).Count,Is.EqualTo(keys.Length));
        }

        [TestCase(0d,0d,0,0)] [TestCase(31.999d,31.999d,0,0)]
        [TestCase(32d,32d,1,1)] [TestCase(-.001d,-.001d,-1,-1)]
        [TestCase(-32d,0d,-1,0)] [TestCase(-32.001d,64d,-2,2)]
        public void WorldCoordinatesUseFloorAndHalfOpenRegions(double x,double y,int rx,int ry)
        {
            var key=CallStatic(TypeOf("RegionKey"),"FromWorld",x,y,Size);
            Assert.That(key,Is.EqualTo(Key(rx,ry)));
        }

        [TestCase(double.NaN)] [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void NonfiniteWorldCoordinatesAreRejected(double value)
        {
            var type=TypeOf("RegionKey");
            Assert.Throws<ArgumentOutOfRangeException>(()=>CallStatic(type,"FromWorld",value,0d,Size));
            Assert.Throws<ArgumentOutOfRangeException>(()=>CallStatic(type,"FromWorld",0d,value,Size));
        }

        [Test] public void CoordinateOverflowIsRejectedInsteadOfWrappingToAnotherRegion()
        {
            var type=TypeOf("RegionKey");
            Assert.Throws<ArgumentOutOfRangeException>(()=>CallStatic(type,"FromWorld",((double)int.MaxValue+1)*Size,0d,Size));
            Assert.Throws<ArgumentOutOfRangeException>(()=>CallStatic(type,"FromWorld",0d,((double)int.MinValue-1)*Size,Size));
        }

        [TestCase(0)] [TestCase(42)] [TestCase(-1)]
        [TestCase(int.MinValue)] [TestCase(int.MaxValue)]
        public void SameSeedVersionAndKeyReproduceEveryCellAcrossFreshGenerators(int seed)
        {
            var key=Key(-3,2);var a=Generate(Generator(seed),key);var b=Generate(Generator(seed),key);
            AssertRegion(a,key);AssertRegion(b,key);
            Assert.That(Read<int>(a,"Seed"),Is.EqualTo(seed));Assert.That(Read<int>(a,"GeneratorVersion"),Is.EqualTo(Version));
            Assert.That(CellsOf(b),Is.EqualTo(CellsOf(a)),"Compare terrain, not object identity or only a hash.");
        }

        [TestCase(0)] [TestCase(42)] [TestCase(-991)]
        public void ForwardReverseAndInterleavedVisitsProduceTheSameRegions(int seed)
        {
            var coordinates=Neighborhood();var baseline=Generator(seed);
            var expected=coordinates.Select(k=>CellsOf(Generate(baseline,k))).ToArray();
            foreach(var order in new[]{Enumerable.Range(0,coordinates.Length).Reverse().ToArray(),new[]{4,0,8,2,6,1,7,3,5}})
            {
                var generator=Generator(seed);
                foreach(int index in order)
                    Assert.That(CellsOf(Generate(generator,coordinates[index])),Is.EqualTo(expected[index]),"Visit order changed region "+index);
                foreach(int index in order)
                    Assert.That(CellsOf(Generate(generator,coordinates[index])),Is.EqualTo(expected[index]),"Revisit changed base terrain.");
            }
        }

        [Test] public void DifferentSeedsDoNotAllCollapseToTheSameWorld()
        {
            var keys=Neighborhood();
            var a=Generator(42);var b=Generator(71);
            var first=keys.SelectMany(k=>CellsOf(Generate(a,k))).ToArray();
            var second=keys.SelectMany(k=>CellsOf(Generate(b,k))).ToArray();
            Assert.That(second.SequenceEqual(first),Is.False,"Seed must affect terrain, not only metadata.");
        }

        [TestCase(0)] [TestCase(-1)] [TestCase(int.MaxValue)]
        public void UnsupportedGeneratorVersionsAreRejectedWithoutFallback(int version)
        {
            var type=TypeOf("ProceduralRegionGenerator");
            Assert.Throws<ArgumentOutOfRangeException>(()=>Construct(type,42,version,Cells,Size));
        }

        [TestCase(1,0)] [TestCase(-1,0)] [TestCase(0,1)] [TestCase(0,-1)]
        public void SharedBordersAgreeInEitherGenerationOrderAndHaveABodyWidePassage(int dx,int dy)
        {
            var origin=Key(-2,-3);var adjacent=Key(-2+dx,-3+dy);
            var g=Generator(42);var a=Generate(g,origin);var b=Generate(g,adjacent);
            var reverse=Generator(42);var br=Generate(reverse,adjacent);var ar=Generate(reverse,origin);
            int passages=0;
            for(int i=0;i<Cells;i++)
            {
                int ax=dx==0?i:dx>0?Cells-1:0, ay=dy==0?i:dy>0?Cells-1:0;
                int bx=dx==0?i:dx>0?0:Cells-1, by=dy==0?i:dy>0?0:Cells-1;
                Assert.That(Cell(a,ax,ay),Is.EqualTo(Cell(b,bx,by)),"Canonical shared-edge terrain differs at "+i);
                Assert.That(Cell(ar,ax,ay),Is.EqualTo(Cell(a,ax,ay)));
                Assert.That(Cell(br,bx,by),Is.EqualTo(Cell(b,bx,by)));
                if(Cell(a,ax,ay)!="Rock")
                {
                    // Check the actual disc across the seam using both tiles; no point-only oracle.
                    double x=dx==0?i+.5:dx>0?Cells:0;
                    double y=dy==0?i+.5:dy>0?Cells:0;
                    if(SeamFits(a,b,dx,dy,x,y))passages++;
                }
            }
            Assert.That(passages,Is.GreaterThan(0),"Every neighboring pair needs a traversable connection for the full body.");
        }

        [TestCase(0)] [TestCase(42)] [TestCase(71)] [TestCase(-991)]
        public void InitialSpawnHasBodyClearanceAndConnectedAccessToLandWaterAndAllFourEdges(int seed)
        {
            var region=Generate(Generator(seed),Key(0,0));
            int sx=Read<int>(region,"SpawnCellX"),sy=Read<int>(region,"SpawnCellY");
            Assert.That(sx,Is.InRange(0,Cells-1));Assert.That(sy,Is.InRange(0,Cells-1));
            Assert.That(DiscFits(region,sx+.5,sy+.5),Is.True,"Spawn body overlaps a rock.");
            var reachable=Flood(region,sx,sy);
            Assert.That(reachable.Any(c=>Cell(region,c%Cells,c/Cells)=="Land"),Is.True,"No reachable land.");
            Assert.That(reachable.Any(c=>Cell(region,c%Cells,c/Cells)=="Water"),Is.True,"No reachable water.");
            Assert.That(reachable.Any(c=>c%Cells==0),Is.True,"West disconnected.");
            Assert.That(reachable.Any(c=>c%Cells==Cells-1),Is.True,"East disconnected.");
            Assert.That(reachable.Any(c=>c/Cells==0),Is.True,"South disconnected.");
            Assert.That(reachable.Any(c=>c/Cells==Cells-1),Is.True,"North disconnected.");
        }

        [Test] public void TerrainContainsRecognizableRocksAndRejectsTheirBodyFootprint()
        {
            var g=Generator(42);int rocks=0;
            foreach(var key in Neighborhood())
            {
                var region=Generate(g,key);
                for(int y=0;y<Cells;y++)for(int x=0;x<Cells;x++)
                {
                    bool expected=DiscFits(region,x+.5,y+.5);
                    Assert.That((bool)Call(region,"CanOccupy",x+.5,y+.5,BodyRadius),Is.EqualTo(expected),"Terrain query disagrees with rock footprint.");
                    if(Cell(region,x,y)=="Rock")rocks++;
                }
            }
            Assert.That(rocks,Is.GreaterThan(0),"An empty all-passable world does not satisfy the rock contract.");
        }

        [Test] public void ABodyCannotClipARockEvenWhenItsCenterIsInTheAdjacentCell()
        {
            var g=Generator(42);int checkedEdges=0;
            foreach(var key in Neighborhood())
            {
                var region=Generate(g,key);
                for(int y=1;y<Cells-1;y++)for(int x=1;x<Cells-1;x++)
                    if(Cell(region,x,y)=="Rock"&&Cell(region,x-1,y)!="Rock")
                    {
                        double cx=x-BodyRadius/2,cy=y+.5;
                        Assert.That(DiscFits(region,cx,cy),Is.False);
                        Assert.That((bool)Call(region,"CanOccupy",cx,cy,BodyRadius),Is.False,"Center outside rock is insufficient for body clearance.");
                        checkedEdges++;
                    }
            }
            Assert.That(checkedEdges,Is.GreaterThan(0),"Fixture needs an interior rock edge against traversable terrain.");
        }

        [Test] public void DestroyedRockDeltaSurvivesRegenerationWithoutEditingBaseTerrain()
        {
            var g=Generator(42);var key=Key(0,0);var pristine=Generate(g,key);
            var before=CellsOf(pristine);int index=Array.IndexOf(before,"Rock");
            Assert.That(index,Is.GreaterThanOrEqualTo(0),"Initial reference region needs a rock for the delta fixture.");
            int x=index%Cells,y=index/Cells;var world=World();
            var delta=Delta("rock-cleared",0,0,x,y);
            Call(world,"RecordDelta",delta);
            var saved=Deltas(world,key);
            Assert.That(saved.Length,Is.EqualTo(1));
            var changed=Generate(Generator(42),key,saved);
            Assert.That(Cell(changed,x,y),Is.EqualTo("Land"));
            var expected=(string[])before.Clone();expected[index]="Land";
            Assert.That(CellsOf(changed),Is.EqualTo(expected),"Delta must not reroll unrelated cells.");
            Assert.That(CellsOf(pristine),Is.EqualTo(before),"Applying a delta mutated the base data.");
            Assert.That(CellsOf(Generate(Generator(42),key)),Is.EqualTo(before));
            var restored=Restore((SessionWorld)Call(world,"Export"));
            Assert.That(CellsOf(Generate(Generator(42),key,Deltas(restored,key))),Is.EqualTo(expected));
        }

        [Test] public void RegionDeltasRemainIsolatedIdempotentAndDetachedAcrossLogicalRoundTrip()
        {
            var world=World();var a=Key(-1,2);var b=Key(2,-1);
            Call(world,"RecordDelta",Delta("destroyed-a",-1,2,4,6));
            Call(world,"RecordDelta",Delta("destroyed-a",-1,2,4,6));
            Call(world,"RecordDelta",Delta("destroyed-b",2,-1,7,8));
            Assert.That(Deltas(world,a).Length,Is.EqualTo(1),"Replaying the same delta must not duplicate it.");
            Assert.That(Deltas(world,b).Length,Is.EqualTo(1));Assert.That(Deltas(world,Key(9,9)),Is.Empty);
            var snapshot=(SessionWorld)Call(world,"Export");var copy=Restore(snapshot);
            Assert.That(snapshot.Seed,Is.EqualTo(42));Assert.That(snapshot.GeneratorVersion,Is.EqualTo(Version));
            Assert.That(Deltas(copy,a).Single().DeltaId,Is.EqualTo("destroyed-a"));
            Assert.That(Deltas(copy,b).Single().DeltaId,Is.EqualTo("destroyed-b"));
            snapshot.Deltas[0].Health=99;snapshot.Deltas[0].Destroyed=false;
            var exported=Deltas(copy,a);exported[0].Destroyed=false;
            Assert.That(Deltas(copy,a).Single().Destroyed,Is.True,"Imported state leaked caller-owned DTO references.");
            Assert.That(Deltas(world,a).Single().Health,Is.Zero);
            Assert.That(Deltas(world,a).Single().Destroyed,Is.True,"Export leaked references to the live world.");
        }

        private static SessionWorldDelta Delta(string id,int rx,int ry,int x,int y)=>new SessionWorldDelta
        {DeltaId=id,ContentId="rock",RegionX=rx,RegionY=ry,X=x+.5,Y=y+.5,Health=0,Destroyed=true};
        private static object World()=>Construct(TypeOf("WorldState"),42,Version);
        private static object Restore(SessionWorld saved)=>Construct(TypeOf("WorldState"),saved);
        private static SessionWorldDelta[] Deltas(object world,object key)=>(SessionWorldDelta[])Call(world,"GetDeltas",key);
        private static object[] Neighborhood()=>Enumerable.Range(-1,3).SelectMany(y=>Enumerable.Range(-1,3).Select(x=>Key(x,y))).ToArray();
        private static object Key(int x,int y)=>Construct(TypeOf("RegionKey"),x,y);
        private static object Generator(int seed)=>Construct(TypeOf("ProceduralRegionGenerator"),seed,Version,Cells,Size);
        private static object Generate(object generator,object key,SessionWorldDelta[] deltas=null)=>Call(generator,"Generate",key,deltas??Array.Empty<SessionWorldDelta>());
        private static string Cell(object region,int x,int y)
        {var cell=Call(region,"GetCell",x,y);Assert.That(cell,Is.Not.Null);string kind=cell.ToString();Assert.That(new[]{"Land","Water","Rock"},Does.Contain(kind));return kind;}
        private static string[] CellsOf(object region)
        {var cells=new string[Cells*Cells];for(int y=0;y<Cells;y++)for(int x=0;x<Cells;x++)cells[y*Cells+x]=Cell(region,x,y);return cells;}
        private static void AssertRegion(object region,object key)
        {Assert.That(Read<int>(region,"Width"),Is.EqualTo(Cells));Assert.That(Read<int>(region,"Height"),Is.EqualTo(Cells));Assert.That(Read<double>(region,"CellSize"),Is.EqualTo(1));Assert.That(Read<object>(region,"Key"),Is.EqualTo(key));}

        // Independent geometry oracle: circle versus rock-cell AABBs, not the production CanOccupy query.
        private static bool DiscFits(object region,double cx,double cy)
        {
            for(int y=Math.Max(0,(int)Math.Floor(cy-BodyRadius));y<=Math.Min(Cells-1,(int)Math.Floor(cy+BodyRadius));y++)
            for(int x=Math.Max(0,(int)Math.Floor(cx-BodyRadius));x<=Math.Min(Cells-1,(int)Math.Floor(cx+BodyRadius));x++)
                if(Cell(region,x,y)=="Rock"&&Touches(cx,cy,x,y))return false;
            return true;
        }
        private static bool Touches(double cx,double cy,int x,int y)
        {double dx=cx-Math.Max(x,Math.Min(x+1,cx)),dy=cy-Math.Max(y,Math.Min(y+1,cy));return dx*dx+dy*dy<BodyRadius*BodyRadius;}
        private static bool SeamFits(object a,object b,int dx,int dy,double cx,double cy)
        {
            for(int y=(int)Math.Floor(cy-BodyRadius);y<=(int)Math.Floor(cy+BodyRadius);y++)
            for(int x=(int)Math.Floor(cx-BodyRadius);x<=(int)Math.Floor(cx+BodyRadius);x++)
            {
                int bx=x-dx*Cells,by=y-dy*Cells;string kind;
                if(x>=0&&x<Cells&&y>=0&&y<Cells)kind=Cell(a,x,y);
                else if(bx>=0&&bx<Cells&&by>=0&&by<Cells)kind=Cell(b,bx,by);
                else return false; // Test only crossings away from an unchecked third region.
                if(kind=="Rock"&&Touches(cx,cy,x,y))return false;
            }
            return true;
        }
        private static HashSet<int> Flood(object region,int sx,int sy)
        {
            var found=new HashSet<int>();var pending=new Queue<int>();pending.Enqueue(sy*Cells+sx);found.Add(sy*Cells+sx);
            while(pending.Count>0)
            {
                int cell=pending.Dequeue(),x=cell%Cells,y=cell/Cells;
                foreach(var step in new[]{new[]{1,0},new[]{-1,0},new[]{0,1},new[]{0,-1}})
                {
                    int nx=x+step[0],ny=y+step[1],next=ny*Cells+nx;
                    if(nx<0||nx>=Cells||ny<0||ny>=Cells||found.Contains(next))continue;
                    if(!DiscFits(region,nx+.5,ny+.5)||!DiscFits(region,(x+nx)/2d+.5,(y+ny)/2d+.5))continue;
                    found.Add(next);pending.Enqueue(next);
                }
            }
            return found;
        }

        private static Type TypeOf(string name)
        {
            var type=typeof(RunState).Assembly.GetType("QuackQuack.Core.Run."+name);
            Assert.That(type,Is.Not.Null,"T033_RED_CONTRACT: production "+name+" belongs to T034/T035 and is not implemented yet.");return type;
        }
        private static T Read<T>(object value,string name)
        {
            var property=value.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public);
            var field=value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public);
            Assert.That(property!=null||field!=null,Is.True,"T033_CONTRACT: missing public "+name);
            return (T)(property!=null?property.GetValue(value):field.GetValue(value));
        }
        private static object Construct(Type type,params object[] args)=>Unwrap(()=>Activator.CreateInstance(type,args));
        private static object Call(object target,string method,params object[] args)=>Invoke(target.GetType(),target,method,args);
        private static object CallStatic(Type type,string method,params object[] args)=>Invoke(type,null,method,args);
        private static object Invoke(Type type,object target,string name,object[] args)
        {
            var flags=BindingFlags.Public|(target==null?BindingFlags.Static:BindingFlags.Instance);
            var method=type.GetMethod(name,flags,null,args.Select(a=>a.GetType()).ToArray(),null);
            Assert.That(method,Is.Not.Null,"T033_CONTRACT: missing "+type.Name+"."+name);
            return Unwrap(()=>method.Invoke(target,args));
        }
        private static object Unwrap(Func<object> call)
        {try{return call();}catch(TargetInvocationException error) when(error.InnerException!=null){ExceptionDispatchInfo.Capture(error.InnerException).Throw();throw;}}
    }
}
