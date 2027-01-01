using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        public void LightClock(DayNight dn,float t)
        {
            if(!sky||dn.gameObject.scene!=gameObject.scene)return;
            horizon = ApplyLighting(dn,t,id,sky,tide);
        }

        internal static Color ApplyLighting(DayNight dn,float t,int id,Material sky,Material tide)
        {
            bool winter=id<=12, tropical=id>=13 && id<=15, port=id==19, wall=id==10;
            float dark=NightGrade.Night(t);
            float gold=Max(Max(0,1-Abs(t-.35f)*8.9f),DayNight.MorningK(t));
            float late=Max(0,1-Abs(t-.421f)*12);
            Color over=C(winter?0x2b62ac:tropical?0x4d83b1:0x5d7484);
            Color horizonDay=C(winter?0xa9d8fa:tropical?0xc2ded4:0xd9cdb7);
            Color horizonNight=C(port?0x394b60:winter?0x28466b:0x314d5b);
            Color evening=Color.Lerp(C(0xefaa72),C(0xff9982),late);
            float g=Clamp01(Max(late,gold));
            if(id==12)g=Max(g,.753f*(1-Smooth(.065f,.174f,t)));
            Color horizon=Color.Lerp(Color.Lerp(horizonDay,evening,g),horizonNight,dark);
            sky?.SetColor("_Skydome",Color.Lerp(Color.Lerp(over,C(0x706692),g),C(winter?0x061432:0x101931),dark));
            sky?.SetColor("_SkyLow",horizon);
            if(port&&tide)tide.SetColor("_OuterHaze",horizon);
            sky?.SetFloat("_Twilight",gold);
            sky?.SetFloat("_Evening",dark);
            if(winter)
            {
                float storm=OzL10Weather.WCalm;
                sky?.SetFloat("_Squall",storm);
                horizon=Color.Lerp(horizon,Color.Lerp(C(0x9caec1),C(0x354157),dark),.72f*storm);
                sky?.SetColor("_SkyLow",horizon);
            }
            RenderSettings.fogColor=horizon;
            RenderSettings.ambientSkyColor=Color.Lerp(C(winter?0x9abff4:tropical?0x959f8a:0xb0bece),C(winter?0x768cbb:port?0x9eb4d8:0x95aabc),dark);
            RenderSettings.ambientEquatorColor=Color.Lerp(C(winter?0x71879f:tropical?0x828669:0x898581),C(winter?0x485576:port?0x787581:0x627177),dark);
            RenderSettings.ambientGroundColor=Color.Lerp(C(winter?0x7d8b98:tropical?0x584331:0x463d35),C(0x272233),dark);
            if(dn.sun)
            {
                Color daylight=C(wall?0xfff5df:id==12?0xffc279:winter?0xfff7f1:id==14?0xffe4c9:tropical?0xffe9bd:0xffe3c2);
                dn.sun.color=Color.Lerp(Color.Lerp(daylight,C(id==12?0xffab5a:0xffad6c),g),C(winter?0x8cbaff:tropical?0x869ab7:0x91aace),dark);
                dn.sun.intensity*=Lerp(id==12?1.32f:winter?1.06f:id==13?1.36f:tropical?1.26f:1.13f,id==15?2.87f:port?3.11f:id==14?2.57f:1.52f,dark);
                if(winter && !wall)
                    dn.sun.intensity*=1f-OzL10Weather.StormSunDim*OzL10Weather.WCalm;
            }
            Shader.SetGlobalFloat("_OzFrontNight",dark);
            Shader.SetGlobalFloat("_OzSalvageMoon",dark*(id==15?.87f:id==14?.53f:port?.46f:0f));
            return horizon;
        }
        bool shareHaze;
        Vector4 FarVolume=>tropical?new Vector4(38,142,0,1):new Vector4(83,296,0,1);
        Vector4 previousDistant,previousBounds;
        // The atmospheric pass normally grades the depth buffer and the
        // sky differently. At sea both sides of the far plane need sky fog.
        static readonly int AtmoDistant=Shader.PropertyToID("_AtmoFarSky");
        static readonly int AtmoBounds=Shader.PropertyToID("_AtmoFarRect");
        void LandscapeHorizon()
        {
            if(!port&&!tropical)return;
            if(!shareHaze)
            {
                previousDistant=Shader.GetGlobalVector(AtmoDistant);
                previousBounds=Shader.GetGlobalVector(AtmoBounds);
                shareHaze=true;
            }
            Shader.SetGlobalVector(AtmoBounds,new Vector4(0,-H,W,0));
            Shader.SetGlobalVector(AtmoDistant,FarVolume);
        }
        void ReleaseHorizon()
        {
            if(!shareHaze)return;
            if(Shader.GetGlobalVector(AtmoDistant)==FarVolume)
            {
                Shader.SetGlobalVector(AtmoDistant,previousDistant);
                Shader.SetGlobalVector(AtmoBounds,previousBounds);
            }
            shareHaze=false;
        }
        public void Air(float dark,float gold)
        {
            LandscapeHorizon();
            ApplyAir(horizon,gold,port,tropical,wall);
        }

        internal static void ApplyAir(Color horizon,float gold,bool port,bool tropical,bool wall)
        {
            Shader.SetGlobalColor("_FogColor",horizon);
            Shader.SetGlobalFloat("_FogDensity",port?.00134f:tropical?.00066f:Lerp(.0006f,wall?.0028f:.0051f,OzL10Weather.WCalm));
            Shader.SetGlobalFloat("_FogHeightFalloff",29f);
            Shader.SetGlobalFloat("_FogSunScatter",.45f+.21f*gold);
        }
        readonly List<Transform> pendants=new List<Transform>();
        readonly List<(Vector3 p,float fall)> flares=new List<(Vector3,float)>();
        readonly List<(Vector3 p,float w,float h,int kind)> particles=new List<(Vector3,float,float,int)>();
        void Update()
        {

            float t=Time.time;
            for(int i=0;i<pendants.Count;i++)
            {
                var swing=pendants[i];
                float a=Sin(t*2.7f+i*30);
                swing.localRotation=Quaternion.Euler(0,29+13*Sin(t*.42f+i)+a*4,-5+4*Sin(t*2.1f+i*28)+a*3.1f);
            }
        }
        Batch stems,coals;
        readonly List<(Site site,int a,int b,int c,int d)> stakes=new List<(Site,int,int,int,int)>();
        void Beacon(Batch post,Batch light,Vector3 p,float h,bool electric,bool stake=false)
        {
            // Gate lights share two meshes. Record the index range with its

            bool standalone=BeginBrush(stake?"stake":"lantern",p,h);
            if(standalone)
            {
                stems??=new Batch(); coals??=new Batch();
                post=stems; light=coals;
            }
            int a=post.indices.Count,b=light.indices.Count;
            if(stake)
            {
                post.Stack(p-Up(.31f),1.18f,.094f,.069f,7,C(0x57432f));
                post.Stack(p+Up(.66f),.13f,.094f,.10f,7,C(0xdac99b));
            }
            else BuildPost(post,light,p,h,electric);
            if(!standalone)return;
            stakes.Add((owner,a,post.indices.Count-a,b,light.indices.Count-b));
            EndSite();
        }
        void PlacePosts()
        {
            if(stakes.Count==0)return;
            var metal=Flush(stems,"Bollards",trim,true,true);
            var lit=Flush(coals,"Beacons",lamp,false,true);
            var poles=metal?metal.GetComponent<MeshFilter>().sharedMesh:null;
            var glow=lit?lit.GetComponent<MeshFilter>().sharedMesh:null;
            foreach(var x in stakes)
            {
                if(x.b>0)x.site.cuts.Add((poles,x.a,x.b));
                if(x.d>0)x.site.cuts.Add((glow,x.c,x.d));
            }
            stakes.Clear();stems=coals=null;
        }
        void BuildPost(Batch post,Batch light,Vector3 p,float h,bool electric)
        {
            var top=p+Up(h);
            Color wrought=C(electric?0x434046:0x594127);
            post.Stack(p-Up(.37f),h+.37f,.096f,.074f,7,wrought);
            post.Stack(p+Up(.03f),.21f,.171f,.14f,7,C(0x69625b));
            post.Stack(top-Up(.18f),.21f,.14f,.22f,8,C(0x623b26));
            if(!electric)
            {
                Flame(top,.84f);
                light.Stack(top,.21f,.13f,.051f,5,C(0xff9b32));return;
            }
            light.Stack(top,.34f,.158f,.15f,8,C(0xffb338));
            post.Stack(top+Up(.32f),.094f,.212f,.12f,8,wrought);
            for(int j=0;j<4;j++)
            {
                var q=top+Axis(j*PI*.5f)*.16f;
                post.Rail(q,q+Up(.34f),.026f,.027f,wrought);
            }
            flares.Add((p,3.54f));
            particles.Add((top+Up(.155f),1.48f,1.48f,4));
        }
        void Flame(Vector3 p,float size)
        {
            flares.Add((p,size*4.44f));
            particles.Add((p,1.3f*size,1.56f*size,2));
            particles.Add((p+Up(size*.23f),2.6f*size,2.25f*size,4));
            if(port)particles.Add((p+Up(.16f),3.12f*size,5.75f*size,3));
        }
        void Plume(Vector3 p,float size,int kind)=>particles.Add((p,size*1.67f,size*1.84f,kind));
        readonly System.Collections.Generic.List<(Vector3 p,float radius,float strength)> shadeAnchors = new System.Collections.Generic.List<(Vector3,float,float)>();
        void GroundShade(Vector3 p,float radius,float strength)
        {
            if(p.y<-.54f||p.y>.62f||p.x<0||p.x>W||p.z>0||p.z< -H)return;
            shadeAnchors.Add((p,radius,strength));
        }
        void PaintLamps()
        {
            int pad=port?36:0;
            int w=groundLight.width,h=groundLight.height;
            var occ=baked;
            System.Array.Clear(occ,0,occ.Length);
            for(int i=0;i<flares.Count;i++)
            {
                if(lightOwners.TryGetValue(i,out var site)&&site.gone)continue;
                var pair=flares[i];
                var q=pair.p;
                float px=3*q.x-.5f+pad,pz=-3*q.z-.5f+pad,d=pair.fall*3;
                for(int y=Max(0,(int)(pz-d));y<Min(h,pz+d);y++)
                for(int x=Max(0,(int)(px-d));x<Min(w,px+d);x++)
                {
                    float r2=((x-px)*(x-px)+(y-pz)*(y-pz))/(d*d);
                    if(r2>=1)continue;
                    float k=(1-r2)*(1-r2)/(1+5*r2);
                    int f=(x+y*w)*2;
                    occ[f]=(byte)Min(255,(int)(occ[f]+k*255));
                }
            }
            for(int i=0;i<shadeAnchors.Count;i++)
            {
                if(shadowOwners.TryGetValue(i,out var site)&&site.gone)continue;
                var pair=shadeAnchors[i];
                var q=pair.p;
                float px=3*q.x-.5f+pad,pz=-3*q.z-.5f+pad,d=pair.radius*3;
                for(int y=Max(0,(int)(pz-d));y<Min(h,pz+d);y++)
                for(int x=Max(0,(int)(px-d));x<Min(w,px+d);x++)
                {
                    float d2=((x-px)*(x-px)+(y-pz)*(y-pz))/(d*d);
                    if(d2>=1)continue;
                    float k=(1-d2)*(1-d2)*pair.strength;
                    int f=(x+y*w)*2+1;
                    occ[f]=(byte)Min(243,(int)(occ[f]+(255-occ[f])*k));
                }
            }
            groundLight.SetPixelData(occ,0);
            groundLight.Apply(true,false);
        }
        void ParticleFinish()
        {
            // Fixed light footprints for dozens of very small lanterns, plus moving
            // flame and water response. No additional dynamically shadowed URP lights.
            // Give the ruined district a margin. The orange fires under the arches
            // are outside the playable rectangle and used to lose their entire footprint.
            int pad=port?36:0;
            int w=W*3+pad*2,h=H*3+pad*2;
            baked=new byte[w*h*2];
            var emit=Own(new Texture2D(w,h,TextureFormat.RG16,true,true){name=level+" Lamps",wrapMode=TextureWrapMode.Clamp});
            groundLight=emit;PaintLamps();
            foreach(var m in new[]{ground,tide,cliff,stone,lamp,trim,ice,leaf})m.SetTexture("_LightmapOz",emit);
            foreach(var m in capMaterial.Values)m.SetTexture("_LightmapOz",emit);
            if(falls)falls.SetTexture("_LightmapOz",emit);
            if(particles.Count==0)return;
            var b=new Batch();
            foreach(var q in particles)
            {
                var c=new Color(R(),q.kind/5f,0,.91f);
                var u=P(q.w,q.h,0);
                int i=b.Push(q.p,u,c,Vector2.zero);
                b.Push(q.p,u,c,Vector2.up);
                b.Push(q.p,u,c,Vector2.one);
                b.Push(q.p,u,c,Vector2.right);
                b.QuadIds(i,i+1,i+2,i+3);
            }
            var stream=Own(new Material(vapour){name="Smoke"});
            stream.SetTexture("_Drift",noise);
            var go=Flush(b,"Hearths",stream,false,true);
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;
            var box=mesh.bounds;box.Expand(32);mesh.bounds=box;
            if(smokeOwners.Count==0)mesh.UploadMeshData(true);
            else foreach(var e in smokeOwners)e.Value.cuts.Add((mesh,e.Key*6,6));
        }
    }
}
