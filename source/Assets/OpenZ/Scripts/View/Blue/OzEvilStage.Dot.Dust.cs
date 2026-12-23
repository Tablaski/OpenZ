// OpenZ (GPL-3.0). Dot. Procedural real-time shock, smoke and dust built
// with the same fire ramp and smoke flipbook as OpenZ's battlefield effects.
using UnityEngine;
using System.Collections.Generic;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Mesh dotFx;
        readonly List<Vector3> dotVertex=new List<Vector3>(912);
        readonly List<Vector4> dotUv=new List<Vector4>(912);
        readonly List<Color> dotColor=new List<Color>(912);
        readonly List<int>[] dotElements={new List<int>(414),new List<int>(396),
            new List<int>(352),new List<int>(168)};
        readonly Transform[] dotChunks=new Transform[16];
        Vector3 dotAcross,dotAbove;

        void BuildDotDust()
        {
            var template=Resources.Load<Material>("OpenZ/FX/M_FxAdditive");
            var atlas=Resources.Load<Texture2D>("OpenZ/FX/Smoke/OpenZ_SmokeAtlas");
            var detail=Resources.Load<Texture2D>("OpenZ/FX/Smoke/OpenZ_SmokeDetail");
            var group=new GameObject("Aftershock");
            group.transform.SetParent(dotStrip,false);
            var effects=group.AddComponent<MeshRenderer>();
            Material Type(int kind,float opaq,float intensity,int order)
            {
                var m=new Material(template) {name="Escape "+kind,hideFlags=HideFlags.DontSave};
                dotAssets.Add(m);
                m.SetFloat("_Shape",kind);
                m.SetFloat("_UseVertexColor",1);
                m.SetFloat("_Intensity",intensity);
                m.SetFloat("_Opaqueness",opaq);
                m.SetFloat("_Lit",0f);
                m.SetFloat("_NoiseAmt",.714f);
                m.SetFloat("_EdgeSoft",.405f);
                m.SetFloat("_FireRamp",kind==3?1:0);
                m.SetFloat("_AtlasOn",kind==2 && atlas && detail?1:0);
                m.SetTexture("_SmokeAtlas",atlas);
                m.SetTexture("_SmokeDetail",detail);
                m.SetVector("_Color",Vector4.one);
                m.renderQueue=3000+order;
                return m;
            }
            effects.sharedMaterials=new[]{Type(2,1.0f,.88f,1),Type(3,.591f,1.578f,2),
                Type(1,.142f,2.981f,3),Type(2,.89f,1.02f,4)};
            dotFx=new Mesh {name="Fire and sand",hideFlags=HideFlags.DontSave};
            dotFx.MarkDynamic();
            dotAssets.Add(dotFx);
            group.AddComponent<MeshFilter>().sharedMesh=dotFx;
            var debris=Lit(new Color32(56,44,41,255),.34f,.65f);
            var metal=Lit(new Color32(133,105,87,255),.39f,.59f);
            for (int j=0;j<dotChunks.Length;j++)
            {
                var part=Box("Shrapnel",Vector3.zero,
                    new Vector3(.089f+.067f*(j%3),.119f+.089f*(j%4),.117f+.049f*(j%5)),j%3==0?metal:debris,dotStrip,false);
                dotChunks[j]=part.transform;
                part.enabled=true;
            }
        }

        static float DotSeed(int n) => Mathf.Repeat(Mathf.Sin(n*7.783f+8.89f)*4312.943f,1f);
        void SheetDot(int kind,Vector3 centre,float width,float height,float angle,Color rgb,
            float alpha,float age,int seed)
        {
            if(alpha<.005f || width<.004f) return;
            float sin=Mathf.Sin(angle),cos=Mathf.Cos(angle);
            Vector3 x=(cos*dotAcross+sin*dotAbove)*(.5f*width);
            Vector3 y=(-sin*dotAcross+cos*dotAbove)*(.5f*height);
            int k=dotVertex.Count;
            dotVertex.Add(centre-x-y);dotVertex.Add(centre+x-y);
            dotVertex.Add(centre+x+y);dotVertex.Add(centre-x+y);
            float rnd=DotSeed(seed);
            dotUv.Add(new Vector4(0,0,age,rnd));dotUv.Add(new Vector4(1,0,age,rnd));
            dotUv.Add(new Vector4(1,1,age,rnd));dotUv.Add(new Vector4(0,1,age,rnd));
            rgb.a=Mathf.Clamp01(alpha);
            dotColor.Add(rgb);dotColor.Add(rgb);dotColor.Add(rgb);dotColor.Add(rgb);
            var idx=dotElements[kind];
            idx.Add(k);idx.Add(k+2);idx.Add(k+1);
            idx.Add(k);idx.Add(k+3);idx.Add(k+2);
        }

        void AdvanceDotDust(float age, float timeOfCall)
        {
            dotVertex.Clear();dotUv.Clear();dotColor.Clear();
            foreach(var list in dotElements) list.Clear();
            dotAcross=transform.InverseTransformDirection(cam.transform.right);
            dotAbove=transform.InverseTransformDirection(cam.transform.up);
            if(dotCastle)
            {
                float sink=Rise34(age,.449f,2.784f);
                dotCastle.SetLocalPositionAndRotation(new Vector3(1.134f,-.062f-2.612f*sink,-12.924f),
                    Quaternion.Euler(3.43f*sink,-14f,10.66f*sink));
            }

            // The same fort is burning long before they take off. Low
            // drifting soot and irregular jets keep the horizon alive in the
            // dialogue shots, then the tower collapses as they flee.
            float early=timeOfCall+.695f;
            float burst=Beat34(early,-.12f,.231f,.395f,1.296f);
            for(int j=0;j<21;j++)
            {
                float bulb=DotSeed(j+746);
                float life=Mathf.Repeat(early*(.308f+.181f*bulb)+DotSeed(j+104),1f);
                float plume=Beat34(life,0f,.169f,.728f,1f);
                float side=(j%3==0 ? -1.2f : j%3==1 ? .51f : 2.71f)+.775f*Mathf.Sin(3.1935f*j);
                var p=new Vector3(side-2.76f*life,1.57f+1.108f*bulb+life*(2.99f+bulb),-11.71f-1.27f*DotSeed(j+821));
                float sz=(1.61f+.897f*bulb)*(.65f+life);
                SheetDot(0,p,sz*1.243f,sz,life*.46f+.524f*j,
                    Color.Lerp(new Color(.041f,.029f,.022f),new Color(.193f,.112f,.078f),bulb),
                    .862f*plume,.126f+life*.84f,j+531);
                float pop=Mathf.Repeat(early*(.79f+.419f*bulb)+DotSeed(j+27),1f);
                float flare=Beat34(pop,0,.088f,.317f,1f);
                var center=new Vector3(side+.246f*Mathf.Cos(j+pop*3f),
                    1.921f+bulb*.854f+pop*(.814f+burst),-10.738f-.77f*DotSeed(j+367));
                float flame=(.786f+bulb)*(.817f*flare+burst);
                SheetDot(1,center,flame*1.148f,flame,1.42f*j+.571f*pop,
                    new Color(1f,.331f,.103f),(.846f+.093f*burst)*flare,.157f+.538f*pop,j+287);
            }

            // Two staggered pressure fronts. Rising soot sits behind the
            // flame, then follows when the orange collapses to a red rim.
            for(int i=0;i<34;i++)
            {
                float r=DotSeed(i+8), a=i*2.39996f;
                bool late=i>=21;
                float ageS=age-(late?1.627f:.101f)-.421f*r;
                float u=Mathf.Clamp01(ageS/(1.59f+.861f*DotSeed(i+4)));
                float lead=Rise34(u,0,.309f);
                var p=new Vector3((late?2.395f:-.841f)+Mathf.Cos(a)*(.658f+lead*(1.027f+2.199f*r)),
                    1.781f+1.022f*DotSeed(i+9)+u*(1.943f+1.698f*r),-9.90f+1.048f*Mathf.Sin(a));
                var soot=p+new Vector3(-1.672f*u,.353f+.795f*u,-.594f);
                float sz=(1.34f+2.04f*DotSeed(i+73))*(.239f+.761f*lead);
                float sm=Beat34(u,.046f,.213f,.753f,1);
                float fire=Beat34(u,0,.061f,.259f,.743f);
                SheetDot(0,soot,sz*1.631f,sz*1.526f,.541f*a,
                    Color.Lerp(new Color(.053f,.036f,.026f),new Color(.246f,.186f,.145f),DotSeed(i+13)),
                    .94f*sm,.122f+.784f*u,i+92);
                SheetDot(1,p,sz*1.236f,sz*1.194f,a+.614f*u,new Color(1,.472f,.185f),fire,u*1.021f,i+7);
            }

            for(int j=0;j<68;j++)
            {
                float time=age-.174f-.29f*DotSeed(j+326)-(j>=45?1.621f:0f);
                float vx=(DotSeed(j*3)-.47f)*11.537f, vy=1.526f+6.475f*DotSeed(j+8);
                var p=new Vector3((j>=45?1.794f:-.974f)+vx*time,
                    2.19f+vy*time-5.533f*time*time,-10.442f+(1.218f+DotSeed(j+77)*2.831f)*time);
                if(j<dotChunks.Length)
                {
                    bool show=time>.043f && p.y>.047f;
                    var piece=dotChunks[j];
                    if(piece.gameObject.activeSelf!=show)piece.gameObject.SetActive(show);
                    if(show)piece.SetLocalPositionAndRotation(p,
                        Quaternion.Euler(j*25f+time*121.7f,time*337.1f,j*32.47f+time*95.74f));
                }
                if(time<0 || p.y<0)continue;
                float c=1f-Rise34(time,.49f,1.23f);
                SheetDot(2,p,.216f+.351f*DotSeed(j+84),.053f,
                    Mathf.Atan2(vy-11.066f*time,-vx),new Color(1,.492f,.136f),.914f*c,.1f,j);
            }
            for(int j=0;j<21;j++)
            {
                float t=age-.29f-.349f*DotSeed(j);
                float u=Mathf.Clamp01(t/2.664f);
                float q=DotSeed(j+385)-.50f;
                float d=1.187f+3.717f*u;
                var p=new Vector3(.387f+q*(2.7f+12.117f*Rise34(u,0,.623f)),
                    .306f+.367f*u,-10.18f+5.913f*u+1.239f*DotSeed(j+32));
                SheetDot(3,p,d*1.618f,d*.675f,q*.517f,new Color(.724f,.411f,.184f),
                    .71f*Beat34(u,0,.184f,.596f,1),u,j+62);
            }
            // Footstep bursts are anchored at the point of contact and drift
            // behind the pair. Reconstruct them from the same clock when seeking.
            int step=Mathf.FloorToInt((age*DotCycle+.153f)*2f);
            for(int j=0;j<9 && age>=0;j++)
            {
                int n=step-j;
                float stamp=(n*.5f-.153f)/DotCycle;
                float u=Mathf.Clamp01((age-stamp)/1.414f);
                float side=(n&1)==0?1f:-1f;
                var p=new Vector3(.47f+.153f*side+.431f*u*side,.052f+.172f*u,
                    stamp*DotChaseRate+.137f-.381f*u);
                float d=.19f+.757f*u;
                SheetDot(3,p,1.637f*d,d,.174f*side,new Color(.832f,.592f,.361f),
                    .87f*Beat34(u,0,.061f,.126f,1),u,n+321);
                int foot=Mathf.FloorToInt((age*DotCycle*.783f+.314f)*2f)-j;
                stamp=(foot*.5f-.314f)/(DotCycle*.783f);
                u=Mathf.Clamp01((age-stamp)/1.517f);
                side=(foot&1)==0?1f:-1f;
                p=new Vector3(-.51f+.259f*side+.624f*u*side,.052f+.218f*u,stamp*DotChaseRate+.109f-.405f*u);
                d=.329f+1.056f*u;
                SheetDot(3,p,1.411f*d,d,.205f*side,new Color(.758f,.491f,.291f),
                    .781f*Beat34(u,0,.057f,.148f,1),u,foot+498);
            }
            dotFx.Clear(false);
            dotFx.SetVertices(dotVertex);
            dotFx.SetUVs(0,dotUv);
            dotFx.SetColors(dotColor);
            dotFx.subMeshCount=4;
            for(int k=0;k<4;k++) dotFx.SetTriangles(dotElements[k],k,false);
            dotFx.bounds=new Bounds(new Vector3(0,3,0),new Vector3(36,28,34));
        }
    }
}
