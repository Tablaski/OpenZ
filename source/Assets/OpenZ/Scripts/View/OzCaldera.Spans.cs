using OpenZ.Sim;

namespace OpenZ
{
    // Bridge endplates, rails and their cast shadows are marked as blocked terrain
    // in the source palette. They belong to the bridge, not to the basalt massif.
    public sealed partial class OzCaldera
    {
        byte[] span;
        void IndexSpans()
        {
            foreach (var b in map.objects)
            {
                bool north=b.kind=="building:bridge_vert";
                if (!north && b.kind!="building:bridge_horz") continue;
                if (span==null) span=new byte[map.width*map.height];
                int n=5+b.extra_links;
                for (int j=0;j<n;j++)
                for (int i=0;i<5;i++)
                {
                    int x=b.x+(north?i:j), y=b.y+(north?j:i);
                    if (x<0 || y<0 || x>=map.width || y>=map.height) continue;
                    if (i==4 && map.ClassAt(x,y)!=ZClass.Impassable) continue;
                    // Continue the material under the suspended part only.
                    // Keep the two banks level beneath the sloped bridge ends.
                    span[y*map.width+x]=(byte)(j>=2 && j<n-2 ? 2:1);
                }
            }
        }
        byte Deck(int x,int y) => span!=null && x>=0 && y>=0 && x<map.width && y<map.height ? span[y*map.width+x] : (byte)0;
        internal bool UnderSpan(int x,int y) => Deck(x,y)==2;
    }
}
