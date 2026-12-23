// OpenZ (GPL-3.0). The little blue dot, under a single voice-relative clock.
using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Transform dotSet, dotScope, dotSignal, dotFortIcon, dotBrace, dotScreen;
        readonly Transform[] dotHistory=new Transform[9];
        readonly List<UnityEngine.Object> dotAssets = new List<UnityEngine.Object>();
        Vector3 dotEZ, dotSK;
        float dotReveal;
        Color dotOldSky;
        float dotOldFar;
        int dotSteps;

        // The runway is 39 metres from HQ. Bind just this inset camera to
        // its own local grading volume even at the far end of the chase.
        // Otherwise stepping out of HQ also steps out of the ACES shoulder.
        Transform dotGradeAnchor;
        float dotStops,dotContrast,dotSat,dotBloom,dotVignette;
        bool dotGraded;

        void GradeOutside(bool on)
        {
            if(!vol || !vol.sharedProfile || !cam || dotGraded==on) return;
            var data=cam.GetUniversalAdditionalCameraData();
            if(on) dotGradeAnchor=data.volumeTrigger;
            data.volumeTrigger=on ? vol.transform : dotGradeAnchor;
            var p=vol.sharedProfile;
            if(p.TryGet<ColorAdjustments>(out var g))
            {
                if(on) {dotStops=g.postExposure.value;dotContrast=g.contrast.value;dotSat=g.saturation.value;}
                g.postExposure.value=on ? -.105f : dotStops;
                g.contrast.value=on ? 8.5f : dotContrast;
                g.saturation.value=on ? 7f : dotSat;
            }
            if(p.TryGet<Bloom>(out var b))
            {
                if(on) dotBloom=b.intensity.value;
                b.intensity.value=on ? .486f : dotBloom;
            }
            if(p.TryGet<Vignette>(out var v))
            {
                if(on) dotVignette=v.intensity.value;
                v.intensity.value=on ? .204f : dotVignette;
            }
            dotGraded=on;
        }

        internal void BeginBlueDot(OzBlueScene take)
        {
            if(dotSet) EndBlueDot();
            dotEZ=ez.Root.localPosition;
            dotSK=sk.Root.localPosition;
            dotOldSky=cam.backgroundColor;
            // The final oblique reverse and the long running shot both
            // see the distant sky plane. Keep its far corner in the frustum.
            dotOldFar=cam.farClipPlane;
            cam.farClipPlane=Mathf.Max(dotOldFar,82f);
            dotReveal=take.lines[2].end+.064f;
            dotSet=Station("Blue command report",Vector3.zero);
            dotSet.gameObject.layer=Layer;
            BuildScope();
            PrepareDotRun();
            GradeOutside(true);
            dotSteps=-1;
            Debug.Log($"[BlueDot] {take.id} lost at {take.lines[0].start-.15f:F2} reveal {dotReveal:F2}");
        }

        internal void EndBlueDot()
        {
            if(!dotSet) return;
            GradeOutside(false);
            dotSet.gameObject.SetActive(false);
            Destroy(dotSet.gameObject);
            dotSet=null;
            foreach(var asset in dotAssets) if(asset) Destroy(asset);
            dotAssets.Clear();
            if(ez?.Root) ez.Root.localPosition=dotEZ;
            if(sk?.Root) sk.Root.localPosition=dotSK;
            if(cam) {cam.backgroundColor=dotOldSky;cam.farClipPlane=dotOldFar;}
            PlaceCharacterLights();
            PlaceFloorShadows();
        }

        internal void TickBlueDot(float t,float dt,bool silent)
        {
            if(!dotSet) return;
            bool running=t>=dotReveal;
            float age=t-dotReveal;
            cam.backgroundColor=new Color(.422f,.509f,.596f);
            ScopeAction(t);
            if(running) DotPair(t,age,dt,silent);
            else
            {
                HoldDotReport(t,dt);
                PlaceCharacterLights();
                dotLight.intensity=10f + 36f*Beat34(t,-.58f,-.351f,-.29f,.468f);
                dotLight.transform.localPosition=new Vector3(.86f,2.4f,-10.65f);
            }
            AdvanceDotDust(age,t);
            PlaceFloorShadows();
            if(silent) return;
            Accent34(t,-.535f,"Sfx/explosion-v2-20260909",-18.12f,.763f,"far fort",true);
            Accent34(t,-.397f,"Sfx/sd_radar_ping_a",-17.4f,1.08f,"last signal");
            Accent34(t,Cue34(0)-.071f,"Sfx/sd_robot_servo_c",-20f,1.32f,"fort offline",true);
            Accent34(t,Cue34(1)-.047f,"Sfx/sd_robot_servo_a",-22f,1.28f,"turn aside",true);
            Accent34(t,Cue34(2)+.865f,"Sfx/sd_radar_ping_a",-21f,1.29f,"outbound",true);
            Accent34(t,dotReveal-.274f,"Sfx/sd_body_whoosh_b",-19f,1.16f,"report out");
            Accent34(t,dotReveal+.154f,"Sfx/explosion-heavy-2",-7.9f,.938f,"fort going up");
            Accent34(t,dotReveal+1.764f,"Sfx/explosion-v2-20260909",-13.6f,.854f,"tower collapse");
        }

        void BuildScope()
        {
            // The aide holds the same handheld display throughout. The close
            // lens tracks its transform, keeping the active screen pin sharp.
            var night=Lit(new Color32(27,39,47,255),.54f,.66f);
            var zinc=Lit(new Color32(112,121,119,255),.32f,.58f);
            var gold=Glow(new Color32(135,62,11,255),new Color(1,.407f,.035f),1.832f);
            var paper=Glow(new Color32(10,21,32,255),new Color(.302f,.466f,.495f),.765f);
            var red=Glow(new Color32(144,15,12,255),new Color(1,.033f,.016f),1.064f);
            var blue=Glow(new Color32(3,43,207,255),new Color(.006f,.13f,1),2.714f);
            var cyan=Glow(new Color32(38,106,198,255),new Color(.012f,.51f,1),1.935f);
            var grid=Glow(new Color32(15,35,42,255),new Color(.21f,.54f,.61f),.335f);
            var dim=Glow(new Color32(4,17,28,255),new Color(.005f,.081f,.135f),.24f);
            var screen=boardMat ? boardMat.GetTexture("_BaseMap") : null;
            if(screen) { paper.SetTexture("_BaseMap",screen); paper.SetTexture("_EmissionMap",screen); }
            dotScope=Station("Last sector",Vector3.zero);
            dotScope.SetParent(dotSet,false);
            dotScope.gameObject.layer=Layer;
            void Panel(string name,Transform p,Vector3 centre,Vector3 size,Material mat)
                => Box(name,centre,size,mat,p,false);
            Panel("Rubber shell",dotScope,new Vector3(0,0,-.091f),new Vector3(3.43f,2.1f,.122f),night);
            Panel("Alloy rim",dotScope,new Vector3(0,0,-.03f),new Vector3(2.917f,1.798f,.05f),zinc);
            Panel("CRT",dotScope,new Vector3(0,0,.002f),new Vector3(2.837f,1.717f,.041f),dim);
            dotScreen=Quad("Map plate",new Vector3(0,0,.024f),new Vector2(2.784f,1.66f),paper,180f,dotScope).transform;
            for(int i=-6;i<=6;i++)
            {
                float x=.212f*i;
                Panel("Grid",dotScope,new Vector3(x,0,.029f),new Vector3(.003f,1.654f,.001f),grid);
                if(Mathf.Abs(i)<=3)
                    Panel("Grid",dotScope,new Vector3(0,x,.029f),new Vector3(2.761f,.003f,.001f),grid);
                for(int sign=-1;sign<=1;sign+=2)
                    Panel("Scale",dotScope,new Vector3(x,.798f*sign,.036f),new Vector3(.011f,.023f,.001f),cyan);
            }
            void Blip(float x,float y,float width,Material m)
            {
                var p=new Vector3(x,y,.045f);
                Panel("Border",dotScope,p,new Vector3(width+.034f,width+.034f,.009f),night);
                Panel("Occupied",dotScope,p+Vector3.forward*.008f,new Vector3(width,width,.006f),m);
            }
            Blip(1.056f,.428f,.141f,red); Blip(.43f,-.422f,.125f,red);
            Blip(-.638f,.427f,.174f,red); Blip(-.848f,.004f,.097f,red);
            Blip(-1.063f,.424f,.094f,red);
            dotFortIcon=Station("Fort",new Vector3(.476f,.223f,.089f));
            dotFortIcon.SetParent(dotScope,false);
            Panel("Sector",dotFortIcon,Vector3.zero,new Vector3(.377f,.377f,.012f),cyan);
            Panel("Blue sector",dotFortIcon,new Vector3(0,0,.017f),new Vector3(.341f,.341f,.013f),blue);
            Panel("Battlements",dotFortIcon,new Vector3(0,-.039f,.026f),new Vector3(.222f,.119f,.003f),cyan);
            for(int i=-1;i<=1;i++) Panel("Turret",dotFortIcon,new Vector3(.08f*i,.041f,.029f),new Vector3(.061f,.063f,.003f),cyan);
            Panel("Door",dotFortIcon,new Vector3(0,-.069f,.033f),new Vector3(.057f,.069f,.003f),blue);
            Blip(.476f,.223f,.246f,red);
            dotSignal=Shape34("Runner",PrimitiveType.Sphere,dotScope,Vector3.zero,Vector3.one*.095f,blue,false);
            Shape34("Blue core",PrimitiveType.Sphere,dotSignal,new Vector3(0,0,.33f),Vector3.one*.487f,cyan,false);
            for(int i=0;i<dotHistory.Length;i++)
                dotHistory[i]=Shape34("Track",PrimitiveType.Sphere,dotScope,Vector3.zero,Vector3.one*.023f,cyan,false);
            dotBrace=Station("Field tablet",Vector3.zero);
            dotBrace.SetParent(dotSet,false);
            dotScope.SetParent(dotBrace,false);
            dotScope.localPosition=new Vector3(0,0,.018f);
            dotScope.localScale=Vector3.one*.108f;
            // Real panel, screen and grip on the same transform. The close
            // lens travels with the moving instrument, no flat cutaway.
            Panel("Back plate",dotBrace,new Vector3(0,0,-.013f),new Vector3(.347f,.205f,.025f),night);
            Panel("Alloy shell",dotBrace,new Vector3(0,0,-.026f),new Vector3(.303f,.171f,.012f),zinc);
            Panel("Power pack",dotBrace,new Vector3(0,0,-.034f),new Vector3(.263f,.148f,.016f),night);
            Panel("Signal",dotBrace,new Vector3(.111f,.059f,-.044f),new Vector3(.027f,.009f,.006f),gold);
            Panel("Grip",dotBrace,new Vector3(-.088f,-.116f,-.039f),new Vector3(.071f,.146f,.059f),night);
            Panel("Pommel",dotBrace,new Vector3(-.088f,-.185f,-.039f),new Vector3(.083f,.017f,.074f),zinc);
            for (int i=0;i<5;i++)
                Panel("Back vents",dotBrace,new Vector3(-.105f+.024f*i,.026f,-.044f),
                    new Vector3(.008f,.075f,.007f),zinc);
            for(int i=0;i<4;i++)
            {
                float side=(i%2==0?1f:-1f);
                float y=i<2?1f:-1f;
                Panel("Bumper",dotBrace,new Vector3(.173f*side,.091f*y,.003f),new Vector3(.031f,.056f,.048f),night);
                Panel("Fastener",dotBrace,new Vector3(.173f*side,.091f*y,.029f),new Vector3(.009f,.009f,.006f),zinc);
                Panel("Signal",dotBrace,new Vector3(-.17f,-.032f+i*.022f,.019f),
                    new Vector3(.013f,.009f,.005f),i==0?gold:cyan);
            }
            var phosphor=Glow(new Color32(9,65,58,255),new Color(.113f,.635f,.459f),.745f);
            RadarLines(phosphor);
            dotSweep=Station("Scan arm",Vector3.zero);
            dotSweep.SetParent(dotScope,false);
            dotSweep.localPosition=new Vector3(0,0,.035f);
            Panel("Trace",dotSweep,new Vector3(.365f,0,0),new Vector3(.731f,.012f,.002f),phosphor);
            foreach(var tr in dotBrace.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer=Layer;
        }

        // Two broken range rings and an azimuth scale in one draw.
        Transform dotSweep;
        void RadarLines(Material material)
        {
            var v=new List<Vector3>(980);var idx=new List<int>(1470);
            void Quad2(float r0,float r1,float a,float b)
            {
                Vector3 At(float r,float angle) => new Vector3(r*Mathf.Cos(angle),r*Mathf.Sin(angle),.033f);
                int n=v.Count;
                v.Add(At(r0,a));v.Add(At(r1,a));v.Add(At(r1,b));v.Add(At(r0,b));
                idx.Add(n);idx.Add(n+1);idx.Add(n+2);
                idx.Add(n);idx.Add(n+2);idx.Add(n+3);
            }
            for(int i=0;i<96;i++)
            {
                float a=i*Mathf.PI/48f,b=(i+1)*Mathf.PI/48f;
                if(i%8!=0) Quad2(.385f,.392f,a,b);
                Quad2(.733f,.742f,a,b);
                if((i&1)==0) Quad2(i%12==0?.661f:.707f,.728f,a-.005f,a+.005f);
            }
            var mesh=new Mesh{name="Range rings",hideFlags=HideFlags.DontSave};
            mesh.SetVertices(v);mesh.SetTriangles(idx,0);mesh.RecalculateNormals();
            dotAssets.Add(mesh);
            var go=new GameObject("Radar");
            go.transform.SetParent(dotScope,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>();
            Dress(go,material,false);
        }

        void ScopeAction(float t)
        {
            dotSweep.localRotation=Quaternion.AngleAxis(-116f*t,Vector3.forward);
            float disappear=Rise34(t,Cue34(0)-.241f,Cue34(0)-.007f);
            float when=Cue34(2)+.977f;
            float end=dotReveal-.21f;
            float run=Rise34(t,when,end);
            Vector3 Track(float x) => new Vector3(.475f-.269f*disappear-1.173f*x,
                .218f-.147f*disappear-.584f*x+.129f*Mathf.Sin(2.407f*Mathf.PI*x),.106f);
            dotFortIcon.localScale=new Vector3(1f-.969f*disappear,(1f-disappear)*(1f+.052f*Mathf.Sin(t*19)),1);
            dotFortIcon.gameObject.SetActive(disappear<.998f);
            dotSignal.localPosition=Track(run);
            dotSignal.localScale=Vector3.one*(.113f+.013f*Mathf.Sin(t*13.4f))*disappear;
            dotSignal.gameObject.SetActive(disappear>.324f);
            for(int i=0;i<dotHistory.Length;i++)
            {
                var h=dotHistory[i];
                float previous=run-(i+1)*.025f;
                h.gameObject.SetActive(previous>0);
                h.localPosition=Track(Mathf.Max(0,previous));
                h.localScale=Vector3.one*(.029f-.002f*i);
            }
        }
    }
}
