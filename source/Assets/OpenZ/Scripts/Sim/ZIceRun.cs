using System;

namespace OpenZ.Sim
{
    // Optional side crossings on Slippery Jim. These are additions to the
    // ice rule, never to the imported classes, roads or map-object records.
    public static class ZIceRun
    {
        public readonly struct Crossing
        {
            public readonly int X,Y,Across,Width,First;
            public Crossing(int x,int y,int across,int width,int first)
            { X=x;Y=y;Across=across;Width=width;First=first; }
        }
        // A two-tile slab spans the full lane. Vehicles cannot squeeze
        // around an open hole. The original causeways are the safe detour.
        public static readonly Crossing West = new Crossing(12,39,4,4,1);
        public static readonly Crossing South = new Crossing(30,59,6,3,3);
        public static Crossing At(int i)=>i==0?West:South;

        public static bool Near(float x,float z,float margin)
        {
            for(int i=0;i<2;i++)
            {
                var c=At(i);
                if(x>=2*c.X-margin && x<=2*(c.X+c.Across)+margin &&
                   -z>=2*c.Y-margin && -z<=2*(c.Y+c.Width)+margin)return true;
            }
            return false;
        }
        internal static void Apply(ZMapData m)
        {
            if(m.HasIce || m.file!="p02_bb_orig09.map" || m.planet!="arctic" || m.width!=98 || m.height!=98)return;
            int[] mask=new int[m.width*m.height], lanes=new int[mask.Length];
            for(int j=0;j<mask.Length;j++)if(m.classes[j]==(int)ZClass.Water)mask[j]=1;
            for(int i=0;i<2;i++)
            {
                var c=At(i);
                for(int y=0;y<c.Width;y++)for(int x=0;x<c.Across;x++)
                {
                    int k=c.X+x+(c.Y+y)*m.width;
                    if(mask[k]!=1) return;
                    lanes[k]=c.First+x/2;mask[k]=3;
                }
            }
            m.ice=mask; m.iceSlab=lanes;
        }
    }
}
