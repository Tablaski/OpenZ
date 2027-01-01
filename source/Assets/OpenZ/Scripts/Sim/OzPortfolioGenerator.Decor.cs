// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenZ.Sim
{
    internal static partial class OzPortfolioGenerator
    {
        internal static readonly bool AutoDetails = !Environment.GetCommandLineArgs().Contains("-oz-no-generated-details");

        // Pooled L01-L20 ground anchors, sampled by MapGenLab/Decor.cjs.
        // Shore, cliff, road, open. Each row starts with ground area, then (brush code, anchor count).
        static readonly Dictionary<string,int[][]> DecorationProfiles = new()
        {
            ["desert"] = new[] { new[] { 2296, -100, 0, -101, 0, -102, 0, -104, 0, -105, 2 }, new[] { 4304, -100, 0, -101, 2, -102, 2, -104, 0, -105, 4 }, new[] { 3463, -100, 0, -101, 4, -102, 1, -104, 0, -105, 8 }, new[] { 10444, -100, 7, -101, 17, -102, 24, -104, 10, -105, 43 } },
            ["volcanic"] = new[] { new[] { 3904, -110, 7, -111, 8 }, new[] { 3287, -110, 1, -111, 1 }, new[] { 9425, -110, 12, -111, 26 }, new[] { 7296, -110, 7, -111, 13 } },
            ["arctic"] = new[] { new[] { 7282, -120, 6, -121, 7, -122, 2, -122, 0 }, new[] { 5211, -120, 7, -121, 3, -122, 0, -122, 0 }, new[] { 5097, -120, 1, -121, 1, -122, 0, -122, 0 }, new[] { 9868, -120, 53, -121, 33, -122, 9, -122, 3 } },
            ["jungle"] = new[] { new[] { 8971, -141, 0, -142, 1, -144, 2, -145, 0 }, new[] { 6791, -141, 3, -142, 2, -144, 7, -145, 4 }, new[] { 6316, -141, 0, -142, 0, -144, 2, -145, 0 }, new[] { 12317, -141, 40, -142, 19, -144, 56, -145, 36 } },
            ["city"] = new[] { new[] { 5209, -131, 0, -132, 0, -133, 2, -130, 13 }, new[] { 6632, -131, 14, -132, 13, -133, 0, -130, 0 }, new[] { 8777, -131, 0, -132, 0, -133, 0, -130, 2 }, new[] { 22780, -131, 49, -132, 21, -133, 10, -130, 28 } },
        };

        // Shared by the jungle surface and the generator so gravel paths stay clear.
        internal static void ReserveJunglePaths(ZMapData map,bool[] reserved,float[] gravel=null)
        {
            int w=map.width,h=map.height;
            foreach(var obj in map.objects)
            {
                if(obj.ot!=2 || obj.Type.StartsWith("bridge_"))continue;
                bool fort=obj.Type.StartsWith("fort_");
                int cx=obj.x+(fort?3:1),cy=obj.y+(obj.Type=="fort_back"?0:fort?6:2);
                int limit=fort?11:7,closest=limit,dx=0,dy=0;
                foreach(var (ax,ay) in new[]{(0,1),(0,-1),(-1,0),(1,0)})
                {
                    if(fort && ay!=(obj.Type=="fort_back"?-1:1))continue;
                    for(int n=1;n<closest;n++)
                    {
                        int x=cx+ax*n,y=cy+ay*n;
                        if(x<0 || y<0 || x>=w || y>=h || map.LavaAt(x,y))break;
                        var terrain=map.ClassAt(x,y);
                        if(terrain==ZClass.Ground)continue;
                        if(terrain==ZClass.Road){closest=n;dx=ax;dy=ay;}
                        break;
                    }
                }
                if(closest==limit)continue;
                for(int n=0;n<=closest;n++)
                for(int side=-1;side<=1;side++)
                {
                    int x=cx+dx*n+dy*side,y=cy+dy*n-dx*side;
                    if(x<0 || y<0 || x>=w || y>=h)continue;
                    if(gravel!=null)gravel[y*w+x]=side==0?1:.45f;
                    reserved[y*w+x]=true;
                }
            }
        }

        internal static void Decorate(ZMapData map)
        {
            if(!AutoDetails || !DecorationProfiles.TryGetValue(map.planet,out var profile))return;
            if(map.tiles!=null && Array.Exists(map.tiles,code=>code<=-100))return;
            int w=map.width,h=map.height,length=w*h;
            var blocked=new bool[length];
            bool jungle=map.planet=="jungle";
            if(jungle)ReserveJunglePaths(map,blocked);
            foreach(var o in map.objects)
            {
                int pad=jungle?2:1,span=o.ot!=2?2:jungle?6:o.Type.StartsWith("fort_")?8:5;
                var (bw,bh)=o.ot==2?ZWorld.BuildingSize(o.Type,o.extra_links):(2,2);
                if(o.Type=="rock")bh=3;
                for(int y=Math.Max(0,o.y-pad);y<Math.Min(h,o.y+Math.Max(span,bh));y++)
                for(int x=Math.Max(0,o.x-pad);x<Math.Min(w,o.x+Math.Max(span,bw));x++)
                    blocked[y*w+x]=true;
            }
            var bridges=Experimental.OzAiTerrainV4.Bridges(map);
            int Zone(int k)
            {
                int x=k%w,y=k/w,zone=3;
                for(int j=Math.Max(0,y-2);j<=Math.Min(h-1,y+2);j++)
                for(int i=Math.Max(0,x-2);i<=Math.Min(w-1,x+2);i++)
                {
                    var terrain=(ZClass)map.classes[j*w+i];
                    if(terrain is ZClass.Water or ZClass.DeepWater || map.LavaAt(i,j))return 0;
                    if(terrain==ZClass.Impassable)zone=1;
                    if(terrain==ZClass.Road && zone==3)zone=2;
                }
                return zone;
            }
            var area=new int[4];
            var regions=new int[length];
            var pairs=new List<int>[] {new(),new(),new(),new()};
            for(int i=0;i<length;i++)
            {
                int x=i%w,y=i/w;
                if(map.classes[i]!=(int)ZClass.Ground || map.LavaAt(x,y) ||
                    map.tiles?.Length==length && map.tiles[i]!=0){blocked[i]=true;continue;}
                int region=regions[i]=Zone(i);
                area[region]++;
                if(blocked[i])continue;
                foreach(var bridge in bridges)
                    if(bridge.DistanceOutsideApproaches(2*x+1,2*y+1)<(jungle?.75f:2)){blocked[i]=true;break;}
                int opposite=length-1-i;
                if(opposite<i && !blocked[i] && !blocked[opposite] && regions[opposite]==region)pairs[region].Add(i);
            }
            var random=new RandomSeed(map.file+"/details-v1");
            for(int z=0;z<4;z++)
            {
                var row=profile[z];
                int anchors=0;
                for(int j=2;j<row.Length;j+=2)anchors+=row[j];
                var pool=pairs[z];
                int count=Math.Min(pool.Count,(area[z]*anchors+row[0])/(2*row[0]));
                for(int n=0;n<count;n++)
                {
                    int pick=n+random.Next(pool.Count-n),tile=pool[pick];
                    pool[pick]=pool[n];
                    int roll=random.Next(anchors),j=2;
                    while(roll>=row[j]){roll-=row[j];j+=2;}
                    if(map.tiles?.Length!=length)map.tiles=new int[length];
                    map.tiles[tile]=map.tiles[length-1-tile]=row[j-1];
                }
            }
        }
    }
}
