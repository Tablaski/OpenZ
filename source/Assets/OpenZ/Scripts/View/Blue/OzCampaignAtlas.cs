// OpenZ (GPL-3.0). Printed graphics for the finale's physical charts. No
// camera overlays. Paper is drawn once per set and released with the set.
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    internal sealed class OzCampaignAtlas : MonoBehaviour
    {
        readonly List<Texture2D> art=new List<Texture2D>();
        readonly List<Mesh> pages=new List<Mesh>();
        internal Mesh NewSurvey(string title)
        {
            var m=new Mesh { name=title,hideFlags=HideFlags.DontSave };
            m.MarkDynamic(); pages.Add(m); return m;
        }
        void OnDestroy()
        {
            foreach(var t in art) if(t) Destroy(t);
            foreach(var m in pages) if(m) Destroy(m);
        }
        Texture2D Sheet(int width,int height,string title,Color32[] data)
        {
            var t=new Texture2D(width,height,TextureFormat.RGBA32,true,false) {
                name=title,wrapMode=TextureWrapMode.Clamp,anisoLevel=6,filterMode=FilterMode.Trilinear,
                mipMapBias=-.42f,hideFlags=HideFlags.DontSave };
            art.Add(t); t.SetPixels32(data); t.Apply(true,true); return t;
        }

        static Color32 Ink(int r,int g,int b) => new Color32((byte)r,(byte)g,(byte)b,255);
        static readonly Color32 Paper=Ink(238,222,180), Light=Ink(255,244,208), Navy=Ink(14,37,63),
            Red=Ink(210,30,26), Deep=Ink(109,16,19), Pen=Ink(0,51,170), Cyan=Ink(101,218,250);
        sealed class Press
        {
            internal readonly int w,h;
            internal readonly Color32[] px;
            internal Press(int width,int height)
            { w=width;h=height;px=new Color32[w*h];for(int i=0;i<px.Length;i++)px[i]=Paper; }
            internal void Rect(int x,int y,int sx,int sy,Color32 c)
            {
                int x0=Mathf.Max(0,x), x1=Mathf.Min(x+sx,w), y1=Mathf.Min(y+sy,h);
                for(int j=Mathf.Max(0,y);j<y1;j++) for(int i=x0;i<x1;i++)px[j*w+i]=c;
            }
            internal void Stroke(int x,int y,int xx,int yy,int width,Color32 c)
            {
                int n=Mathf.Max(1,Mathf.Max(Mathf.Abs(xx-x),Mathf.Abs(yy-y)));
                for(int i=0;i<=n;i++) Rect(x+(xx-x)*i/n-width/2,y+(yy-y)*i/n-width/2,width,width,c);
            }
            // Same gate, two shoulders and three crenellations as the HUD's ic_fort_192.
            internal void Fort(int x,int y,int u)
            {
                void Silhouette(Color32 c,int d)
                {
                    Rect(x-u*4-d,y-2*u-d,u*8+2*d,u*4+2*d,c);
                    for(int i=-1;i<=1;i++)Rect(x+i*3*u-u-d,y+u-d,2*u+2*d,3*u+2*d,c);
                    Rect(x-u*4-d,y-4*u-d,u*3+d*2,3*u+d*2,c);
                    Rect(x+u-d,y-4*u-d,u*3+d*2,3*u+d*2,c);
                }
                Silhouette(Light,u/2+1); Silhouette(Deep,0);
                Rect(x-4*u+2,y-u,8*u-4,3*u,Red);
                for(int i=-1;i<=1;i++)Rect(x+i*3*u-u+2,y+u,2*u-4,3*u-2,Red);
                Rect(x-u*4+2,y-4*u+2,u*3-3,4*u-2,Red);
                Rect(x+u+1,y-4*u+2,u*3-3,4*u-2,Red);
            }
            static readonly string[] digits={"111101101101111","010110010010111","111001111100111","111001111001111",
                "101101111001001","111100111001111","111100111101111","111001001001001","111101111101111","111101111001111"};
            internal void Number(int x,int y,int value,int scale,Color32 colour)
            {
                for(int k=0;k<2;k++)
                {
                    string bits=digits[k==0 ? value/10 : value%10];
                    for(int i=0;i<15;i++)if(bits[i]=='1')
                        Rect(x+scale*(4*k+i%3),y+scale*(4-i/3),scale,scale,colour);
                }
            }
        }

        // A coastal chart with 5 by 4 non-rectangular regions. All 20 fortress
        // marks remain individually readable at the small transmission size.
        internal Texture2D Conquest()
        {
            const int w=768,h=512;
            var p=new Press(w,h);
            var rng=new System.Random(2037);
            var palette=new[]{Ink(78,158,210),Ink(53,115,184),Ink(66,136,208),Ink(84,166,224),Ink(49,122,202)};
            var wx=new int[w];var wy=new int[h];
            for(int x=0;x<w;x++)wx[x]=(int)(10*Mathf.Sin(.033f*x)+4*Mathf.Sin(.104f*x)+2*Mathf.Sin(.292f*x));
            for(int y=0;y<h;y++)wy[y]=(int)(14*Mathf.Sin(.041f*y)+5*Mathf.Sin(.109f*y)+2*Mathf.Sin(.239f*y));
            p.Rect(8,8,752,496,Navy);p.Rect(13,13,742,486,Light);p.Rect(20,20,728,466,Navy);
            for(int y=24;y<448;y++)
            for(int x=24;x<744;x++)
            {
                int i=Mathf.Clamp(x-24+wy[y]+wx[x]/3,0,719),j=Mathf.Clamp(y-24+wx[x]+wy[y]/3,0,423);
                int ix=i/144, iy=j/106, u=i%144,v=j%106;
                Color32 c=palette[(ix+iy*3)%5];
                int noise=((x*29+y*17+(x*y)%41)%9)-4;
                if((x+wy[y]*3+wx[x])%43<2) noise+=10;
                if((x+12)%72==0 || (y+4)%53==0)noise+=17;
                c=Ink(c.r+noise,c.g+noise,c.b+noise);
                if(u<5 || v<5) c=Navy;
                if(u==5 || v==5) c=Cyan;
                p.px[y*w+x]=c;
            }
            for(int j=0;j<4;j++)for(int i=0;i<5;i++)
            {
                int x=96+i*144+rng.Next(-5,7),y=77+j*106+rng.Next(-5,6);
                p.Fort(x,y,7);
                p.Number(x-59,y-36,(3-j)*5+i+1,3,Light);
                // A generous pale rim separates the ink from the blue terrain.
                int a=rng.Next(27,36),b=rng.Next(30,40),c=rng.Next(29,36);
                for(int k=0;k<2;k++)
                {
                    int r=k==0 ? 14 : 9;var pen=k==0 ? Light : Pen;
                    p.Stroke(x-34,y+a,x+b,y-c,r,pen);
                    p.Stroke(x-b+2,y-34,x+29,y+b,r,pen);
                }
                p.Stroke(x-36,y+a-4,x+b+2,y-c-3,2,Pen);
            }
            for(int i=0;i<20;i++)p.Rect(35+26*i,460,20,15,Cyan);
            p.Number(567,454,20,5,Light);p.Stroke(613,454,624,478,4,Cyan);p.Number(638,454,20,5,Light);
            for(int i=0;i<4;i++)p.Rect(691+i*10,454,6,6+i*6,Cyan);
            return Sheet(w,h,"Campaign | 20 of 20",p.px);
        }

        internal Texture2D RedPlanet(int planet)
        {
            // A folded field survey. Use the existing numbered sectors and
            // red forts, but keep the open ground and river legible on a fold.
            const int w=384,h=288;
            var p=new Press(w,h);
            var border=Ink(71,79,72);
            var terrain=planet==0 ? Ink(197,171,101) : planet==1 ? Ink(163,175,118) : Ink(177,160,103);
            var river=Ink(45,133,162);
            var contour=Ink(129,109,66);
            var grid=Ink(176,157,118);
            p.Rect(10,10,w-20,h-20,border);p.Rect(12,12,w-24,h-24,Paper);
            int[] east=new int[h],west=new int[h];
            for(int y=15;y<h-15;y++)
            {
                float offset=planet*1.52f;
                int bend=(int)(29*Mathf.Sin(.035f*y+offset)+9*Mathf.Sin(.074f*y+3f)+4*Mathf.Sin(.189f*y));
                int mid=planet==0 ? 205 : planet==1 ? 128 : 245;
                west[y]=mid+bend-7-(int)(3*Mathf.Cos(.064f*y));
                east[y]=mid+bend+6+(int)(4*Mathf.Sin(.089f*y));
            }
            int[] ridge=new int[w];
            for(int x=15;x<w-15;x++)
                ridge[x]=(int)(15*Mathf.Sin(.097f*x+planet)+34*Mathf.Sin(.027f*x-1.6f*planet)+5*Mathf.Cos(.215f*x));
            for(int y=15;y<h-15;y++)
            for(int x=15;x<w-15;x++)
            {
                int level=(y+ridge[x]+128+planet*24+(x<west[y]?x/7:-x/6))%131;
                var c=level<74 ? terrain : Paper;
                if(level%24<1)c=contour;
                if(x%48==0 || y%43==0)c=grid;
                if(x>=west[y] && x<=east[y])c=x==west[y] || x==east[y] ? Navy : river;
                int grit=((x*29+y*17+(x*y)%41)%11)-5;
                int fold=Mathf.Min(x%128,127-x%128);
                int tone=grit+(fold==0?-43:fold<4?12:y==144?-26:0);
                p.px[y*w+x]=Ink(Mathf.Max(0,c.r+tone),Mathf.Max(0,c.g+tone),Mathf.Max(0,c.b+tone));
            }
            for(int x=22;x<361;x+=16){p.Rect(x,11,2,5,border);p.Rect(x,272,2,5,border);}
            for(int y=22;y<267;y+=16){p.Rect(11,y,5,2,border);p.Rect(368,y,5,2,border);}
            // The route bridges the river. Its destinations deliberately
            // occupy different elevations on consecutive sheets.
            int[] px={54,128,222,308,329};
            int[] py=planet==0 ? new[]{73,122,86,174,225}
                   : planet==1 ? new[]{132,71,207,191,94}
                               : new[]{73,154,109,191,92};
            for(int j=0;j<2;j++)
            for(int i=1;i<px.Length;i++)
                p.Stroke(px[i-1],py[i-1],px[i],py[i],j==0?10:5,j==0?Light:Deep);
            for(int i=0;i<px.Length;i++) p.Fort(px[i],py[i],i==2?6:5);
            p.Rect(19,214,77,53,Deep);p.Rect(21,216,73,49,Navy);
            p.Number(31,221,21+planet,8,Light);
            for(int x=0;x<5;x++)p.Rect(263+18*x,27,18,6,(x&1)==0?Navy:Light);
            p.Stroke(354,217,354,257,2,Navy);
            p.Stroke(348,243,354,257,3,Deep);p.Stroke(360,243,354,257,3,Deep);
            return Sheet(w,h,"Survey | "+(21+planet),p.px);
        }
    }
}
