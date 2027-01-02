using System;
using System.Collections.Generic;
using System.Text;

namespace QuackQuack.Core.Run
{
    public enum RegionCellKind : byte { Land, Water, Rock }

    // The admitted version-one content profile. Changing output requires a new version.
    public sealed class RegionGenerationPolicy
    {
        public const int V1WaterThreshold=35,V1RockChance=12,V1FeatureStride=4,V1SafeRadius=2;
        public const double V1BodyRadius=.44;
        public int WaterThreshold { get; }
        public int RockChance { get; }
        public int FeatureStride { get; }
        public int SafeRadius { get; }
        public double BodyRadius { get; }
        public RegionGenerationPolicy(int waterThreshold=V1WaterThreshold,int rockChance=V1RockChance,
            int featureStride=V1FeatureStride,int safeRadius=V1SafeRadius,double bodyRadius=V1BodyRadius)
        {
            if(waterThreshold!=V1WaterThreshold||rockChance!=V1RockChance||featureStride!=V1FeatureStride||
                safeRadius!=V1SafeRadius||bodyRadius!=V1BodyRadius)
                throw new ArgumentOutOfRangeException(nameof(waterThreshold),"Unversioned terrain profile change; version one has a fixed authored profile.");
            WaterThreshold=waterThreshold;RockChance=rockChance;FeatureStride=featureStride;SafeRadius=safeRadius;BodyRadius=bodyRadius;
        }
    }

    public sealed class ProceduralRegion
    {
        private readonly RegionCellKind[] cells;
        public RegionKey Key { get; }
        public int Seed { get; }
        public int GeneratorVersion { get; }
        public int Width { get; }
        public int Height=>Width;
        public double CellSize { get; }
        public int SpawnCellX=>Width/2;
        public int SpawnCellY=>Width/2;
        internal ProceduralRegion(int seed,int version,RegionKey key,int width,double cellSize,RegionCellKind[] ownedCells)
        {Seed=seed;GeneratorVersion=version;Key=key;Width=width;CellSize=cellSize;cells=ownedCells;}
        public RegionCellKind GetCell(int x,int y)
        {if((uint)x>=(uint)Width||(uint)y>=(uint)Height)throw new ArgumentOutOfRangeException(nameof(x));return cells[y*Width+x];}
        public bool CanOccupy(double x,double y,double radius)
        {
            if(!RegionKey.Finite(x)||!RegionKey.Finite(y)||!RegionKey.Finite(radius)||radius<=0)throw new ArgumentOutOfRangeException(nameof(radius));
            double size=Width*CellSize;
            // A single tile cannot assert clearance in unknown neighboring geometry.
            if(x-radius<0||y-radius<0||x+radius>size||y+radius>size)return false;
            int minX=(int)Math.Floor((x-radius)/CellSize),minY=(int)Math.Floor((y-radius)/CellSize);
            int maxX=Math.Min(Width-1,(int)Math.Floor((x+radius)/CellSize)),maxY=Math.Min(Height-1,(int)Math.Floor((y+radius)/CellSize));
            for(int cy=minY;cy<=maxY;cy++)for(int cx=minX;cx<=maxX;cx++)
                if(cells[cy*Width+cx]==RegionCellKind.Rock)
                {
                    double nearX=Math.Max(cx*CellSize,Math.Min((cx+1)*CellSize,x));
                    double nearY=Math.Max(cy*CellSize,Math.Min((cy+1)*CellSize,y));
                    double dx=x-nearX,dy=y-nearY;
                    if(dx*dx+dy*dy<radius*radius)return false;
                }
            return true;
        }

        internal bool HasConnectedTraversal(double radius)
        {
            var seen=new bool[cells.Length];var pending=new int[cells.Length];int head=0,tail=0;
            int start=SpawnCellY*Width+SpawnCellX;
            if(!CanOccupy((SpawnCellX+.5)*CellSize,(SpawnCellY+.5)*CellSize,radius))return false;
            seen[start]=true;pending[tail++]=start;bool land=false,water=false,west=false,east=false,south=false,north=false;
            while(head<tail)
            {
                int current=pending[head++],x=current%Width,y=current/Width;
                land|=cells[current]==RegionCellKind.Land;water|=cells[current]==RegionCellKind.Water;
                west|=x==0;east|=x==Width-1;south|=y==0;north|=y==Height-1;
                Visit(x-1,y,x,y);Visit(x+1,y,x,y);Visit(x,y-1,x,y);Visit(x,y+1,x,y);
            }
            for(int i=0;i<cells.Length;i++)if(cells[i]!=RegionCellKind.Rock&&!seen[i])return false;
            return land&&water&&west&&east&&south&&north;

            void Visit(int x,int y,int fromX,int fromY)
            {
                if((uint)x>=(uint)Width||(uint)y>=(uint)Height)return;
                int next=y*Width+x;if(seen[next]||!CanOccupy((x+.5)*CellSize,(y+.5)*CellSize,radius)||
                    !CanOccupy(((fromX+x)/2d+.5)*CellSize,((fromY+y)/2d+.5)*CellSize,radius))return;
                seen[next]=true;pending[tail++]=next;
            }
        }
    }

    // Pure coordinate sampling: no mutable stream, cache, Unity object or history of visits.
    public sealed class ProceduralRegionGenerator
    {
        private readonly int seed,version,width;
        private readonly double size;
        private readonly RegionGenerationPolicy policy;
        public ProceduralRegionGenerator(int seed,int version,int cells,double size):this(seed,version,cells,size,new RegionGenerationPolicy()){}
        public ProceduralRegionGenerator(int seed,int version,int cells,double size,RegionGenerationPolicy policy)
        {
            if(version!=1)throw new ArgumentOutOfRangeException(nameof(version));
            if(cells!=32||size!=32)throw new ArgumentOutOfRangeException(nameof(cells),"Unsupported T032 layout.");
            this.policy=policy??throw new ArgumentNullException(nameof(policy));this.seed=seed;this.version=version;width=cells;this.size=size;
        }
        public ProceduralRegion Generate(RegionKey key,SessionWorldDelta[] deltas)
        {
            if(deltas==null)throw new ArgumentNullException(nameof(deltas));
            if(deltas.Length>32768)throw new ArgumentException("World delta budget exceeded.",nameof(deltas));
            var cells=new RegionCellKind[width*width];int stride=policy.FeatureStride;
            for(int y=0;y<width;y++)for(int x=0;x<width;x++)
            {
                // N-1 sampling makes both cells facing a seam share one canonical lattice point,
                // including four-way corners and negative/extreme signed region coordinates.
                long gx=(long)key.X*(width-1)+x,gy=(long)key.Y*(width-1)+y;
                var kind=WaterSample(gx,gy)<policy.WaterThreshold?RegionCellKind.Water:RegionCellKind.Land;
                // Isolated candidates leave complete orthogonal corridors; borders never gain rocks.
                if(x>0&&y>0&&x<width-1&&y<width-1&&x%stride==1&&y%stride==1&&
                    Sample(gx,gy,0x524F434Bu)%100<(uint)policy.RockChance)kind=RegionCellKind.Rock;
                cells[y*width+x]=kind;
            }
            int middle=width/2;
            for(int y=middle-policy.SafeRadius;y<=middle+policy.SafeRadius;y++)
            for(int x=middle-policy.SafeRadius;x<=middle+policy.SafeRadius;x++)cells[y*width+x]=RegionCellKind.Land;
            // Small guaranteed features prevent a seed from removing either tactical terrain or all obstacles.
            int anchor=stride+1;cells[anchor*width+anchor]=RegionCellKind.Rock;
            cells[middle*width+middle+policy.SafeRadius+2]=RegionCellKind.Water;
            ApplyDeltas(key,cells,deltas);
            var result=new ProceduralRegion(seed,version,key,width,size/width,cells);
            if(!result.HasConnectedTraversal(policy.BodyRadius))throw new InvalidOperationException("Generated region failed body-clearance/connectivity admission.");
            return result;
        }
        private void ApplyDeltas(RegionKey key,RegionCellKind[] cells,SessionWorldDelta[] deltas)
        {
            if(deltas.Length==0)return;
            var ids=new HashSet<string>(StringComparer.Ordinal);var cleared=new HashSet<int>();
            foreach(var delta in deltas)
            {
                if(delta==null||string.IsNullOrWhiteSpace(delta.DeltaId)||string.IsNullOrWhiteSpace(delta.ContentId)||
                    Encoding.UTF8.GetByteCount(delta.DeltaId)>128||Encoding.UTF8.GetByteCount(delta.ContentId)>128||!ids.Add(delta.DeltaId)||
                    delta.RegionX!=key.X||delta.RegionY!=key.Y||delta.EntityId<0||!RegionKey.Finite(delta.X)||!RegionKey.Finite(delta.Y)||
                    !RegionKey.Finite(delta.Health)||delta.Health<0||delta.X<0||delta.Y<0||delta.X>=size||delta.Y>=size)
                    throw new ArgumentException("Invalid, duplicated or foreign region delta.",nameof(deltas));
                // Other delta kinds remain owned by WorldState; terrain generation does not consume them.
                if(delta.ContentId!="rock"||!delta.Destroyed)continue;
                int index=(int)Math.Floor(delta.Y/(size/width))*width+(int)Math.Floor(delta.X/(size/width));
                if(cells[index]!=RegionCellKind.Rock)throw new ArgumentException("Destroyed-rock delta does not reference a base rock.",nameof(deltas));
                cleared.Add(index);
            }
            foreach(int index in cleared)cells[index]=RegionCellKind.Land;
        }
        private int WaterSample(long x,long y)
        {
            int scale=policy.FeatureStride;long qx=FloorDiv(x,scale),qy=FloorDiv(y,scale);
            int fx=(int)(x-qx*scale),fy=(int)(y-qy*scale);
            long a=Sample(qx,qy,0x57415452u)%100,b=Sample(qx+1,qy,0x57415452u)%100;
            long c=Sample(qx,qy+1,0x57415452u)%100,d=Sample(qx+1,qy+1,0x57415452u)%100;
            return (int)((a*(scale-fx)*(scale-fy)+b*fx*(scale-fy)+c*(scale-fx)*fy+d*fx*fy)/(scale*scale));
        }
        private static long FloorDiv(long value,int divisor)
        {long q=value/divisor;return value%divisor<0?q-1:q;}
        private uint Sample(long x,long y,uint domain)
        {
            // Fixed non-cryptographic coordinate mixer; unsigned overflow is part of generator v1.
            unchecked
            {
                ulong h=(uint)seed^((ulong)(uint)version<<32)^domain;
                h=(h^(ulong)x)*0x9E3779B185EBCA87UL;
                h=(h^(ulong)y)*0xC2B2AE3D27D4EB4FUL;
                h^=h>>33;h*=0xFF51AFD7ED558CCDUL;h^=h>>33;
                return (uint)(h^(h>>32));
            }
        }
    }
}
