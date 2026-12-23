// OpenZ (GPL-3.0). The fake victory display is a physical prop in the HQ.
using UnityEngine;
using OpenZ.View;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Transform campaignStatus, aiStamp;

        void BuildBlueWorld()
        {
            boardScreen.localScale = new Vector3(1.48f,1.04f,1f);
            var display = gameObject.AddComponent<OzWarRoomChart>().Draw();
            boardMat.SetTexture("_BaseMap",display);
            boardMat.SetTexture("_EmissionMap",display);
            boardMat.SetColor("_EmissionColor",new Color(1.12f,1.10f,1.04f));
            var panel=Station("Mission telemetry",boardScreen.localPosition+Vector3.forward*.009f,180);
            var white=Glow(new Color32(32,45,57,255),new Color(.82f,.95f,1),1.44f);
            var orange=Glow(new Color32(75,22,10,255),new Color(1,.18f,.035f),1.24f);
            campaignStatus=OzBorderType.Print(panel,"WORLD SECURED",new Vector3(0,.433f,0),.96f,.086f,white,kitMeshes);
            aiStamp=new GameObject("AI provenance").transform;
            aiStamp.SetParent(panel,false);
            aiStamp.localRotation=Quaternion.Euler(0,0,8);
            Quad("Redaction",Vector3.zero,new Vector2(1.38f,.278f),Glow(new Color32(20,6,6,255),new Color(.044f,.006f,.009f),.7f),0,aiStamp);
            foreach(int sign in new[]{-1,1})
                Quad("Trim",new Vector3(0,sign*.134f,-.003f),new Vector2(1.38f,.012f),orange,0,aiStamp);
            OzBorderType.Print(aiStamp,"AI GENERATED",new Vector3(0,0,-.006f),1.27f,.15f,orange,kitMeshes);
            foreach(var r in panel.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer=Layer;
                r.renderingLayerMask=LightMask;
            }
            aiStamp.gameObject.SetActive(false);
        }

        void WorldTruth(float t)
        {
            bool exposed=t>=13.65f;
            if(aiStamp.gameObject.activeSelf!=exposed)
            {
                aiStamp.gameObject.SetActive(exposed);
                campaignStatus.gameObject.SetActive(!exposed);
            }
            if(exposed && t<14f)
                aiStamp.localScale=Vector3.one*(1f+.06f*(1-Mathf.SmoothStep(0,1,(t-13.65f)*7f)));
        }
    }

    // A small polar-compressed chart in HQ display colours. Authored lon/lat coastlines,
    // overprinted banner pins and scan lines. Bake once when the monitor powers up.
    sealed class OzWarRoomChart : MonoBehaviour
    {
        const int W=768,H=540;
        Texture2D texture;
        void OnDestroy(){if(texture)Destroy(texture);}
        internal Texture2D Draw()
        {
            var p=new Color32[W*H];
            Color32 navy=new Color32(5,16,34,255),ice=new Color32(192,244,255,255),
                gold=new Color32(255,199,88,255),blue=new Color32(19,80,252,255);
            void Rect(int x,int y,int w,int h,Color32 ink)
            {
                for(int j=Mathf.Max(y,0);j<Mathf.Min(y+h,H);j++)
                    for(int i=Mathf.Max(x,0);i<Mathf.Min(x+w,W);i++) p[j*W+i]=ink;
            }
            int X(int lon)=>W/2+lon*2;
            int Y(int lat)=>218+lat*3;
            for(int y=0;y<H;y++)
            for(int x=0;x<W;x++)
            {
                int k=((x+36)%60<1 || (y+22)%60<1)?22:0;
                k+=((x*11+y*13)%5);
                p[y*W+x]=new Color32(6,(byte)(27+k),(byte)(52+k),255);
            }
            // Ease sharp joins without moving coastlines more than a few
            // pixels. Paint the rim along the edge itself, so a nearly
            // horizontal coastline has the same coverage as a vertical one.
            var coast=new byte[p.Length];
            void Land(params int[] edge)
            {
                int n=edge.Length;
                var shore=new Vector2[n];
                Vector2 Point(int i)=>new Vector2(X(edge[i]),Y(edge[i+1]));
                for(int i=0;i<n;i+=2)
                {
                    Vector2 a=Point(i),delta=Point((i+2)%n)-a;
                    Vector2 inset=delta*Mathf.Min(.18f,8f/Mathf.Max(1f,delta.magnitude));
                    shore[i]=a+inset;
                    shore[i+1]=a+delta-inset;
                }
                var cuts=new float[n];
                for(int y=29;y<470;y++)
                {
                    int count=0;
                    for(int i=0;i<n;i++)
                    {
                        Vector2 a=shore[i],b=shore[(i+1)%n];
                        if((a.y<=y)==(b.y<=y))continue;
                        cuts[count++]=a.x+(y-a.y)*(b.x-a.x)/(b.y-a.y);
                    }
                    System.Array.Sort(cuts,0,count);
                    for(int i=1;i<count;i+=2)
                    {
                        int lo=Mathf.CeilToInt(cuts[i-1]),hi=Mathf.FloorToInt(cuts[i]);
                        for(int x=lo;x<=hi;x++)
                        {
                            int tone=(x*5+y*3)%13+(y%5==1?10:0);
                            p[y*W+x]=new Color32((byte)(34+tone),(byte)(126+tone),(byte)(166+tone),255);
                        }
                    }
                }
                for(int i=0;i<n;i++)
                {
                    Vector2 a=shore[i],b=shore[(i+1)%n],d=b-a;
                    float inv=1f/Mathf.Max(.0001f,d.sqrMagnitude);
                    int left=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.x,b.x))-1);
                    int right=Mathf.Min(W-1,Mathf.CeilToInt(Mathf.Max(a.x,b.x))+1);
                    int bottom=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.y,b.y))-1);
                    int top=Mathf.Min(H-1,Mathf.CeilToInt(Mathf.Max(a.y,b.y))+1);
                    for(int y=bottom;y<=top;y++)
                    for(int x=left;x<=right;x++)
                    {
                        Vector2 q=new Vector2(x,y)-a;
                        float dist=(q-d*Mathf.Clamp01(Vector2.Dot(q,d)*inv)).magnitude;
                        if(dist>=1.15f)continue;
                        int k=y*W+x;
                        byte value=(byte)Mathf.RoundToInt(255f*Mathf.Min(1f,1.15f-dist));
                        if(value>coast[k])coast[k]=value;
                    }
                }
            }
            Land(-169,65,-152,71,-134,68,-106,73,-86,68,-96,58,-83,51,-78,62,-60,53,-55,46,-67,46,-76,38,-80,25,-84,30,-97,28,-95,19,-87,21,-88,16,-78,8,-85,8,-105,20,-115,31,-124,39,-124,50,-143,60,-160,56);
            Land(-73,77,-44,83,-19,76,-24,67,-44,60,-54,70);
            Land(-81,9,-65,11,-50,3,-34,-6,-43,-23,-54,-32,-65,-55,-73,-51,-74,-22,-82,-4);
            Land(-18,15,-9,34,10,37,22,32,33,31,43,12,52,12,42,-3,40,-18,31,-34,19,-35,12,-16,10,2,-5,6,-14,9);
            Land(-10,36,-9,44,2,47,10,55,5,60,21,71,40,67,62,70,105,77,115,72,145,72,178,65,161,53,151,60,135,49,126,37,121,22,107,18,104,4,94,19,88,22,77,7,67,25,51,29,53,18,43,13,35,33,29,42,18,43,13,38,7,43,0,36);
            Land(-9,50,-5,59,1,53,0,50);
            Land(131,31,143,45,142,36);
            Land(113,-21,124,-14,136,-12,141,-17,145,-11,154,-26,146,-38,130,-32,115,-35);
            Land(47,-14,51,-16,46,-26,44,-20);
            Land(96,5,105,0,110,-6,121,-8,104,-6);
            Land(109,2,118,6,119,-4,112,-4);
            Land(132,-2,149,-5,148,-10,136,-7);
            Land(165,-47,176,-36,173,-44);
            for(int i=0;i<coast.Length;i++)
                if(coast[i]!=0)p[i]=Color32.Lerp(p[i],ice,coast[i]/255f);
            Rect(0,465,W,75,navy);
            Rect(18,463,W-36,2,ice);
            Rect(18,18,W-36,2,ice);
            for(int x=24;x<W-18;x+=12)Rect(x,20,2,x%60==0?13:6,gold);
            void Flag(int lon,int lat)
            {
                int x=X(lon),y=Y(lat);
                Rect(x-4,y-4,9,65,navy);Rect(x-2,y,4,59,ice);
                Rect(x-6,y-3,13,6,gold);
                for(int i=0;i<55;i++)
                {
                    int b=y+22+Mathf.RoundToInt(3*Mathf.Sin(.12f*i));
                    Rect(x+i,b-2,2,40,navy);Rect(x+i,b,2,36,ice);Rect(x+i,b+2,2,32,blue);
                }
                for(int j=0;j<2;j++)
                    for(int i=-13;i<=13;i++) Rect(x+26+i,y+35+j*9-Mathf.Abs(i)*6/10,2,5,ice);
            }
            Flag(-145,56);Flag(-100,35);Flag(-70,0);Flag(-63,-34);
            Flag(-9,43);Flag(5,12);Flag(25,-25);Flag(42,56);Flag(74,17);
            Flag(97,54);Flag(122,24);Flag(134,-31);Flag(110,-8);
            texture=new Texture2D(W,H,TextureFormat.RGBA32,true,false){name="HQ | all sectors claimed",wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Trilinear,anisoLevel=4,mipMapBias=-.35f,hideFlags=HideFlags.DontSave};
            texture.SetPixels32(p);texture.Apply(true,true);return texture;
        }
    }
}
