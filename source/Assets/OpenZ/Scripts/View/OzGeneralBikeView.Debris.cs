// OpenZ (GPL-3.0). Costume-only debris and foley for the mounted General.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public partial class AudioDirector
    {
        internal const string RiderSpinId="bike_servo_spin", RiderDropId="bike_brass_drop";
        void LoadRiderSounds()
        {
            if(!game) return;
            void Register(string id,float db,float distance,params string[] files)
            {
                var clips = new SoundClipRef[files.Length];
                for(int i=0;i<clips.Length;++i)
                    clips[i] = new SoundClipRef {res="OpenZ/Zod/Bike/"+files[i], line=files[i]};
                var d = new SoundEventDef {
                    id=id, bus="SFX/Weapons", channel="", status="final", is3D=true, blend=.76f, minDist=13f, maxDist=distance,
                    noRepeat=true,pitchMul=1f, pitchVar=.021f,volDb=db, maxVoices=3,priority=60, cooldown=.028f, inViewOnly=true,
                    routes=System.Array.Empty<string>(), clips=clips, loaded=new List<AudioClip>(), gains=new List<float>(),
                    lines=new List<string>(),standins=new List<bool>()
                };
                LoadClips(d);defs[id]=d;
            }
            Register(RiderSpinId, .5f, 90f, "Spin66");
            Register(RiderDropId, -2.25f, 57f, "Glint66a","Glint66b");
        }
    }

    public sealed partial class OzGeneralBikeView
    {
        // Four transform slots cover two volleys, including the last bounce.
        // No physics bodies, colliders, shared random state or frame allocations.
        struct Drop
        {
            public Transform art;
            public Vector3 p,v,axis;
            public float omega,radius,age;
            public int taps;
            public Quaternion rotation;
        }
        Drop[] drops;
        int nextDrop;
        Mesh caseMesh;
        Material caseFinish;

        void CreateCases()
        {
            if(drops!=null) return;
            var shader=Shader.Find("OpenZ/TeamLit");
            if(!shader) return;
            caseFinish=new Material(shader){name="General props",hideFlags=HideFlags.DontSave};
            caseFinish.SetFloat("_UseVertexColor",1);caseFinish.SetFloat("_VertexColorSRGB",1);
            caseFinish.SetFloat("_TeamMode",0);caseFinish.SetFloat("_Smoothness",.46f);
            caseFinish.SetFloat("_Metallic",.23f);
            const int n=10;
            var vertices=new List<Vector3>(n*11);
            var triangles=new List<int>(n*60);
            var colors=new List<Color32>(n*11);
            void Ring(float y,float r,Color32 c)
            {
                int start=vertices.Count;
                for(int j=0;j<n;j++)
                {
                    float a=2*Mathf.PI*j/n;
                    vertices.Add(new Vector3(r*Mathf.Cos(a),y,r*Mathf.Sin(a)));colors.Add(c);
                    if(start<n)continue;
                    int l=start+j, m=start+(j+1)%n;
                    triangles.Add(l-n);triangles.Add(l);triangles.Add(m);
                    triangles.Add(l-n);triangles.Add(m);triangles.Add(m-n);
                }
            }
            Color32 gold=new Color32(255,194,71,255), glint=new Color32(255,231,141,255), red=new Color32(236,44,14,255),dark=new Color32(66,21,10,255);
            Ring(-1.22f,0,gold);Ring(-1.22f,.48f,gold);Ring(-1.09f,.48f,glint);Ring(-1.05f,.405f,gold);Ring(-.62f,.405f,gold);
            Ring(-.61f,.395f,red);Ring(.88f,.399f,red);Ring(.99f,.4f,glint);Ring(1.13f,.405f,red);Ring(1.14f,.29f,dark);Ring(.83f,0,dark);
            caseMesh=new Mesh{name="Zod arcade brass",hideFlags=HideFlags.DontSave};
            caseMesh.SetVertices(vertices);caseMesh.SetTriangles(triangles,0);caseMesh.SetColors(colors);
            caseMesh.RecalculateNormals();caseMesh.RecalculateBounds();caseMesh.UploadMeshData(true);
            drops=new Drop[4];
            for(int i=0;i<drops.Length;++i)
            {
                var go=new GameObject("Falling brass"){hideFlags=HideFlags.DontSave};
                go.SetActive(false);go.transform.SetParent(transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=caseMesh;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=caseFinish;
                r.lightProbeUsage=LightProbeUsage.Off;r.shadowCastingMode=ShadowCastingMode.Off;r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                drops[i].art=go.transform;
            }
        }

        void TossCase(bool first,float k,Vector3 velocity)
        {
            CreateCases();if(drops==null)return;
            ref var d=ref drops[nextDrop++ & 3];
            d.age=0;d.taps=0;d.radius=.059f*k;
            d.p=Prop.position+Frame.right*.078f*k;
            d.v=Vector3.ClampMagnitude(velocity,5f)*.40f+
                Frame.right*(first?2.16f:1.55f)+Vector3.up*(first?2.58f:1.60f)-Frame.forward*(first?.32f:1.69f);
            d.rotation=Quaternion.LookRotation(Frame.forward,Frame.right);
            d.axis=(Frame.forward*.63f+Frame.right*.39f+Vector3.up*(first?.38f:-.59f)).normalized;
            d.omega=first?720f:-861f;
            d.art.SetPositionAndRotation(d.p,d.rotation);
            d.art.localScale=Vector3.one*(d.radius/transform.lossyScale.x);
            d.art.gameObject.SetActive(true);CaseCount++;
        }
        void StepCases(float dt)
        {
            if(drops==null)return;
            for(int i=0;i<drops.Length;i++)
            {
                ref var d=ref drops[i];
                if(!d.art.gameObject.activeSelf)continue;
                d.age+=dt;
                if(d.age>2.65f){d.art.gameObject.SetActive(false);continue;}
                if(d.taps<3)
                {
                    d.p+=dt*(d.v+Vector3.down*(4.905f*dt)); d.v.y-=dt*9.81f;
                    d.rotation=Quaternion.AngleAxis(d.omega*dt,d.axis)*d.rotation;
                    float floor=FloorAt(d.p);
                    float contact=floor+d.radius*(.45f+.75f*Mathf.Abs((d.rotation*Vector3.up).y));
                    if(d.p.y<contact && d.v.y<0)
                    {
                        if(d.taps++==0)
                        {
                            Touchdowns++;
                            if(AudioDirector.I && body.enabled) AudioDirector.I.Play(AudioDirector.RiderDropId,d.p,view.Obj.Id);
                        }
                        d.omega*=.55f; d.v*=.54f;d.v.y*=-.61f;
                        d.p.y=contact;
                        if(d.taps==3)
                        {
                            Vector3 a=d.rotation*Vector3.up;
                            d.rotation=Quaternion.FromToRotation(a,Vector3.ProjectOnPlane(a,Vector3.up).normalized)*d.rotation;
                            d.p.y=floor+d.radius*.45f;
                        }
                    }
                }
                d.art.SetPositionAndRotation(d.p,d.rotation);
                d.art.localScale=Vector3.one*(d.radius/transform.lossyScale.x)*(1f-Ease(2.42f,2.65f,d.age));
            }
        }
        void HideCases()
        {
            if(drops==null)return;
            for(int i=0;i<drops.Length;i++) if(drops[i].art)drops[i].art.gameObject.SetActive(false);
        }
        void OnDestroy()
        {
            if(caseMesh) Destroy(caseMesh);
            if(caseFinish) Destroy(caseFinish);
        }
    }
}
