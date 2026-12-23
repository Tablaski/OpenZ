// OpenZ, GPL-3.0
// Local graphics on the field and the briefing props. Nothing on the HUD.
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    internal sealed class OzFieldArtwork34 : MonoBehaviour
    {
        readonly List<Texture2D> textures = new List<Texture2D>();
        Texture2D Paint(string label, int w, int h, Color32[] pixels, bool repeat)
        {
            var tex = new Texture2D(w,h,TextureFormat.RGBA32,true,false) {
                name=label,hideFlags=HideFlags.DontSave,filterMode=FilterMode.Trilinear,
                mipMapBias=-.26f,anisoLevel=4,wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            textures.Add(tex);
            return tex;
        }
        void OnDestroy() { foreach(var t in textures) if(t) Destroy(t); textures.Clear(); }

        internal Texture2D Sand()
        {
            const int w=384;
            var px = new Color32[w*w];
            var seed = new System.Random(8435);
            // Cyclic noise coordinates avoid a boundary at the wrap point.
            for(int y=0;y<w;y++)
            {
                float v=2f*Mathf.PI*y/w;
                for(int x=0;x<w;x++)
                {
                    float u=2f*Mathf.PI*x/w;
                    float a=5f+Mathf.Cos(u)*2.1f+Mathf.Sin(v)*1.6f;
                    float b=5f+Mathf.Sin(u)*2.2f+Mathf.Cos(v)*1.8f;
                    float patch=Mathf.PerlinNoise(a,b);
                    float grit=Mathf.PerlinNoise(3.1f*a+2,3.8f*b+9);
                    float wind=Mathf.Sin(22f*v+4f*u+5f*patch+1.6f*grit);
                    float d=(float)seed.NextDouble();
                    float k=.42f*patch+.25f*grit+.099f*wind+.26f*d;
                    if (d<.0085f) k-=.40f;
                    px[y*w+x]=Color.Lerp(new Color32(180,128,80,255),new Color32(247,200,146,255),k);
                }
            }
            return Paint("Wind ripples",w,w,px,true);
        }

        internal Texture2D Orbit()
        {
            const int w=384,h=192;
            var px=new Color32[w*h];
            for(int y=0;y<h;y++)
            {
                float lat=(y/(float)h-.5f)*Mathf.PI;
                for(int x=0;x<w;x++)
                {
                    float lon=2f*Mathf.PI*x/w;
                    float radius=Mathf.Cos(lat);
                    float u=6f+3.45f*Mathf.Cos(lon)*radius;
                    float v=7f+3.49f*Mathf.Sin(lon)*radius;
                    float s=11f+3.5f*Mathf.Sin(lat);
                    float a=.34f*Mathf.PerlinNoise(u,v)+.27f*Mathf.PerlinNoise(v,s)+.18f*Mathf.PerlinNoise(s,u)+
                        .13f*Mathf.PerlinNoise(3f*u+s,3f*v-s)+.06f*Mathf.PerlinNoise(u*9f-v,v*9f+s)+.02f*Mathf.PerlinNoise(u*29f,v*29f);
                    var col=a>.507f ? Color.Lerp(new Color32(42,123,181,255),new Color32(105,201,229,255),5f*(a-.507f))
                        : Color.Lerp(new Color32(5,25,53,255),new Color32(24,62,107,255),a*1.65f);
                    if (Mathf.Abs(a-.507f)<.012f) col=Color.Lerp(col,new Color(.61f,.93f,.98f),.61f);
                    if (x%24==0 || y%24==0) col=Color.Lerp(col,new Color(.30f,.93f,1f),.37f);
                    px[y*w+x]=col;
                }
            }
            return Paint("Orbital survey",w,h,px,true);
        }

        internal Texture2D BoardingPass()
        {
            const int w=416,h=172;
            var px=new Color32[w*h];
            var stock=new Color32(252,237,196,255);
            var navy=new Color32(19,40,67,255);
            var blue=new Color32(24,94,151,255);
            var gold=new Color32(238,153,39,255);
            void Box(int x,int y,int sx,int sy,Color32 c)
            {
                for(int i=Mathf.Max(0,y);i<Mathf.Min(h,y+sy);i++)
                    for(int j=Mathf.Max(0,x);j<Mathf.Min(w,x+sx);j++) px[i*w+j]=c;
            }
            void Stroke(int x,int y,int a,int b,int size,Color32 c)
            {
                int n=Mathf.Max(1,Mathf.Max(Mathf.Abs(a-x),Mathf.Abs(b-y)));
                for(int i=0;i<=n;i++) Box(x+(a-x)*i/n-size/2,y+(b-y)*i/n-size/2,size,size,c);
            }
            Box(0,0,w,h,stock);Box(0,0,w,13,gold);Box(0,h-34,w,34,blue);
            Box(0,0,121,h,blue);Box(0,h-9,w,9,gold);
            for (int i=12;i<h;i+=14) Box(313,i,3,7,navy);
            for (int i=0;i<7;i++)Box(137+22*i,h-22,15,7,stock);
            // Plane silhouette, route, tear-off strip and barcode.
            for(int i=38;i<122;i++)
            {
                int wing=i>65 && i<96 ? Mathf.RoundToInt(Mathf.Min((96-i)*1.3f,(i-65)*3.1f)) : 0;
                int tail=i>41 && i<59 ? Mathf.RoundToInt(17f-Mathf.Abs(49-i)*.9f) : 0;
                int nose=Mathf.RoundToInt(7f*Mathf.Sqrt(Mathf.Clamp01((122f-i)/7f)));
                int extent=Mathf.Max(nose,Mathf.Max(wing,tail));
                Box(72-extent,i,extent*2,1,stock);
            }
            Stroke(72,88,36,66,8,stock);Stroke(72,88,108,66,8,stock);
            Stroke(72,78,36,65,6,stock);Stroke(72,78,108,65,6,stock);
            Box(137,101,32,14,navy);Box(266,101,32,14,navy);
            for(int i=0;i<5;i++) Box(181+15*i,107,6,3,blue);
            Box(137,86,147,4,blue);Box(137,71,122,4,navy);
            for(int i=0;i<3;i++) Box(138+50*i,26,34,24,i==1?gold:blue);
            for(int i=0,x=326;x<405;i++)
            {
                int dx=(i*17%5)+2;
                Box(x,29,dx,90,navy); x+=dx+2+i%4;
            }
            return Paint("Desert air | economy",w,h,px,false);
        }
    }
}
