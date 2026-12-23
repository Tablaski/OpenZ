using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        // The conventional lava material has an absolute-address flow atlas. Rebuild
        // direction, distance to solid ground and river weight from this map's banks.
        internal bool WetNeighbour(int x,int y)
        {
            for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                if(Lava(x+dx,y+dy))return true;
            return false;
        }
        public Material Flow(Material original)
        {
            var lava = Own(new Material(original) { name = level + " channels" });
            const int scale=5;
            int w=W*scale, h=H*scale;
            var flow=Own(new Texture2D(w,h,TextureFormat.RGBA32,true,true)
            {
                name=level + " thermal field", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear
            });
            var pixels=new Color32[w*h];
            for(int y=0;y<map.height;y++)
            for(int x=0;x<map.width;x++)
            {
                if(!Lava(x,y) && !(RoundedBanks && WetNeighbour(x,y))) continue;
                float gradientX=(Lava(x-1,y)?1:0)-(Lava(x+1,y)?1:0);
                float gradientZ=(Lava(x,y+1)?1:0)-(Lava(x,y-1)?1:0);
                float d=RangedCurrent(x,y);
                var hot=map.LavaKind(x,y)==2;
                // Straight runs in the mill carry hotter currents in the middle.
                // Natural lava develops broad veins through a cooler crust.
                float heat=hot?.167f:.022f;
                bool nx=!Lava(x-1,y),px=!Lava(x+1,y),nz=!Lava(x,y-1),pz=!Lava(x,y+1);
                for(int j=0;j<2*scale;j++)
                for(int i=0;i<2*scale;i++)
                {
                    float u=(i+.5f)/scale, v=(j+.5f)/scale;
                    float a=nx?u:3, b=px?2-u:3, c=nz?v:3, e=pz?2-v:3;
                    float dist=Mathf.Min(Mathf.Min(a,b),Mathf.Min(c,e));
                    if (u<1 && v<1 && !Lava(x-1,y-1)) dist=Mathf.Min(dist,Mathf.Sqrt(u*u+v*v));
                    if (u>1 && v<1 && !Lava(x+1,y-1)) dist=Mathf.Min(dist,Mathf.Sqrt((2-u)*(2-u)+v*v));
                    if (u<1 && v>1 && !Lava(x-1,y+1)) dist=Mathf.Min(dist,Mathf.Sqrt(u*u+(2-v)*(2-v)));
                    if (u>1 && v>1 && !Lava(x+1,y+1)) dist=Mathf.Min(dist,Mathf.Sqrt((2-u)*(2-u)+(2-v)*(2-v)));
                    float px2=x+.5f*u,py2=y+.5f*v;
                    if(RoundedBanks)dist=ShoreDist(2*px2,2*py2);
                    float t=N(px2*.254f,py2*.239f);
                    float pulse=mill?.5f+.5f*Mathf.Sin((px2+py2)*.848f+t*3.1f):
                        Mathf.Clamp01((t-.25f)*1.947f);
                    float river=Mathf.Min(1,heat+(mill?.53f:.807f)*pulse*pulse);
                    if(!mill)
                    {
                        // Offset the cooling front within the original cells, also across adjoining tiles.
                        float lobes=N(px2*1.06f+4.18f,py2*1.046f+8.66f);
                        float crust=N(px2*.314f,py2*.418f+43.1f);
                        dist=Mathf.Max(-.094f,dist+Mathf.Clamp01(1-dist*.48f)*
                            ((RoundedBanks?.51f:1.163f)*(crust-.557f)+(RoundedBanks?.39f:.782f)*(lobes-.524f)));
                        float cut=Mathf.Clamp01((lobes-.57f)*3.147f);
                        river*=.97f-.47f*cut;
                        if(stratovolcano)
                        {
                            float dx=px2-53.145f,dy=py2-51.35f;
                            float rush=Mathf.Clamp01(1-dx*dx*.87f-dy*dy*.64f);
                            river=Mathf.Lerp(river,.356f+.73f*lobes,rush);
                            dist+=rush*.371f;
                        }
                    }
                    pixels[(h-1-2*scale*y-j)*w+2*scale*x+i]=new Color(.5f+.33f*gradientZ+.12f*Mathf.Sin(d),.5f-.33f*gradientX+.12f*Mathf.Cos(d),Mathf.Clamp01((dist+.16f)*.49f),river);
                }
            }
            flow.SetPixels32(pixels); flow.Apply(true,true);
            lava.SetTexture("_FieldMap", flow);
            lava.SetVector("_FieldRect",new Vector4(0,-H,1f/W,1f/H));
            lava.SetFloat("_ShorePlate",mill?.013f:.329f);
            lava.SetFloat("_ShoreReach",mill?.015f:.22f);
            lava.SetFloat("_ShoreWidth",mill?.15f:.564f);
            lava.SetFloat("_ONoise",mill?1.531f:1.291f);
            lava.SetFloat("_OBase",stratovolcano?.421f:mill?.365f:sulphur?.382f:.388f);
            lava.SetFloat("_ORiver",mill?.674f:.882f);
            lava.SetFloat("_Tile",stratovolcano?47.2f:mill?31f:sulphur?43.9f:44.7f);
            lava.SetFloat("_FineTile",mill?10.4f:14.73f);
            lava.SetFloat("_CrustGain",stratovolcano?1.54f:1.83f);
            lava.SetFloat("_FlowSpeed",.027f);
            lava.SetFloat("_OzRolling",1f);
            lava.SetFloat("_ShoreT",mill?.303f:.333f);
            if(!mill)
            {
                lava.SetFloat("_FacetK",.26f);
                lava.SetFloat("_NormalK",.811f);
                lava.SetFloat("_FineMix",.32f);
                lava.SetFloat("_Lit",.63f);
                lava.SetFloat("_Ao",1.24f);
                lava.SetFloat("_SunGain",.41f);
                lava.SetColor("_SunTint",new Color(1f,1.08f,1.19f));
                lava.SetColor("_ShoreWarm",new Color(2.07f,.314f,.047f));
                lava.SetColor("_AlbMid",new Color(.351f,.32f,.255f));
                lava.SetColor("_AlbDark",new Color(.207f,.138f,.12f));
            }
            return lava;
        }
        static float RangedCurrent(int x,int y) => 11*N(.15f*x,.15f*y);

        void Relief()
        {
            // R relief beneath columns, G warm spill, B road edge, A foundry guides.
            // Values describe the fixed terrain only. A destroyed unit leaves no baked shadow.
            const int q=3;
            int w=W*q,h=H*q;
            var t=Own(new Texture2D(w,h,TextureFormat.RGBA32,true,true) {name=level+" relief",wrapMode=TextureWrapMode.Clamp});
            var px=new Color32[w*h];
            for (int z=0;z<map.height;z++)
            for (int x=0;x<map.width;x++)
            {
                bool stoneHere=Cliff(x,z),hotHere=Lava(x,z),roadHere=map.ClassAt(x,z)==ZClass.Road && map.tiles[z*map.width+x]!=18 && map.tiles[z*map.width+x]!=19;
                if (!stoneHere&&!hotHere&&!roadHere)continue;
                int coreX=x*q*2+q,coreZ=z*q*2+q;
                int pad=hotHere?17:stoneHere?10:5;
                for(int y0=Mathf.Max(coreZ-pad,0);y0<Mathf.Min(h,coreZ+pad);y0++)
                for(int x0=Mathf.Max(coreX-pad,0);x0<Mathf.Min(w,coreX+pad);x0++)
                {
                    int k=y0*w+x0;
                    float a=Mathf.Abs(x0+.5f-coreX)/q, b=Mathf.Abs(y0+.5f-coreZ)/q;
                    float dx=Mathf.Max(0,a-.87f),dy=Mathf.Max(0,b-.87f);
                    float d2=dx*dx+dy*dy;
                    if(stoneHere)
                    {
                        float r2=a*a+b*b;
                        float c=Mathf.Clamp01((8f-r2)*.128f);
                        var m=(byte)Mathf.Min(255,(int)(277*c*c+38*c));
                        if (m>px[k].r) px[k].r=m;
                    }
                    else if(hotHere)
                    {
                        float reach=Mathf.Clamp01(1-.052f*d2);
                        byte heat=(byte)(255*reach*reach/(1+.87f*d2));
                        if(heat>px[k].g)px[k].g=heat;
                    }
                    else
                    {
                        byte p=(byte)(255*Mathf.Clamp01(1.39f-Mathf.Sqrt(d2)*1.69f));
                        if(p>px[k].b)px[k].b=p;
                    }
                }
            }
            if (mill) foreach(var v in streetLights)
            {
                int a=(int)(v.x*q),b=(int)(-v.z*q);
                for (int y0=Mathf.Max(0,b-13); y0<Mathf.Min(h,b+14); y0++)
                for (int x0=Mathf.Max(a-13,0); x0<Mathf.Min(w,a+14); x0++)
                {
                    float x=(x0+.5f)/q-v.x,z=-(y0+.5f)/q-v.z;
                    float d=x*x+z*z;
                    int k=y0*w+x0;
                    float spot=Mathf.Clamp01(1-d/17f);
                    px[k].a=(byte)Mathf.Max(px[k].a,255f*spot*spot/(1+.46f*d));
                }
            }
            YardLights(px,w,h,q);
            t.SetPixels32(px);t.Apply(true,true);
            foreach (var m in new [] {stone,metal,ground}) m.SetTexture("_Relief",t);
        }
    }
}
