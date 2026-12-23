using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        // Runtime scenery ONLY. Leave the authored crater, eruptors, cliff masks,
        // playable terrain and the entire V1 scene alone. Use the existing rows as
        // surveyed foot points, preserving the original pivot height and depth.
        // Created only while baking the four continuous shelf meshes.
        readonly System.Collections.Generic.List<Vector4> mouths=new System.Collections.Generic.List<Vector4>();
        float VentGrade(Vector3 p,float y,float extra)
        {
            for(int i=0;i<mouths.Count;i++)
            {
                var m=mouths[i];
                if(y<=m.y)continue;
                float dx=m.x-p.x, dz=m.z-p.z, reach=m.w+extra;
                float sq=dx*dx+dz*dz;
                if(sq>=reach*reach)continue;
                float a=Mathf.Clamp01((Mathf.Sqrt(sq)-m.w-extra*.41f)*(1f/(extra*.59f)));
                y=Mathf.Lerp(m.y,y,a*a*(3-2*a));
            }
            return y;
        }

        // Cap even the tallest rotated shoulder, including alternate LODs.
        // Leave the bottom seated while changing the height of the whole cone.
        void SeatCone(Transform rock)
        {
            var roofs=rock.GetComponentsInChildren<MeshRenderer>(true);
            if(roofs.Length==0)return;
            Bounds box=roofs[0].bounds;
            for(int j=1;j<roofs.Length;j++)box.Encapsulate(roofs[j].bounds);
            var foot=box.center;
            foot.y=Mathf.Min(0,box.min.y);
            float h=box.max.y-foot.y;
            float w=new Vector2(box.extents.x,box.extents.z).magnitude;
            float fit=lookout.Fit(foot,w,h);
            if(fit>=h||h<=.01f)return;
            // Keep each peak's planted anchor. This also keeps local smoke
            // and crater trims on the lowered mouth.
            float k=fit/h;
            rock.position=foot+(rock.position-foot)*k;
            rock.localScale*=k;
        }
        void SerrateHorizon()
        {
            foreach(var root in gameObject.scene.GetRootGameObjects())
            {
                if(root.name!="L07_Rim") continue;
                foreach(Transform row in root.transform)
                {
                    bool front=row.name=="ring" || row.name=="second";
                    if(!front && row.name!="far" && row.name!="far2") continue;
                    foreach(Transform rock in row)
                    {
                        if(!rock.name.StartsWith("L07_Volcano_",System.StringComparison.Ordinal))continue;
                        Vector3 p=rock.position;
                        float margin=Mathf.Max(-p.x,p.x-W);
                        margin=Mathf.Max(margin,Mathf.Max(p.z,-p.z-H));
                        if(margin<.25f)continue;
                        // Independent of enumeration and framerate. Alternate saddles and tall
                        // shoulders across a massif, with a different rhythm on the far face.
                        Seed(2707+Mathf.RoundToInt(p.x*117.53f+p.z*383.17f));
                        float a=Mathf.Sin(p.x*.103f+p.z*.146f);
                        float low=Mathf.SmoothStep(0,1,.43f-.39f*a+R(-.26f,.26f));
                        float h=Mathf.Lerp(R(.98f,1.36f),R(.46f,.78f),low);
                        float strength=front?Mathf.Lerp(.48f,.94f,Mathf.Clamp01((margin-1)*.091f)):1f;
                        float yaw=(R()<.52f?1f:-1f)*R(23f,173f);
                        Vector3 scale=rock.localScale;
                        scale.x*=Mathf.Lerp(1,R(.78f,1.22f),strength);
                        scale.z*=Mathf.Lerp(1,R(.88f,1.24f),strength);
                        scale.y*=Mathf.Lerp(1,h,strength);
                        rock.localScale=scale;
                        rock.localRotation=Quaternion.Euler(R(-6,6)*strength,yaw*strength,R(-9,9)*strength)*rock.localRotation;
                        // The three surveyed vent centres differ from the mesh pivots.
                        // Preserve the irregular summit profile where the scree climbs
                        // behind the cone. Never let a ridge run across its opening.
                        int kind=rock.name[12]-'0';
                        Vector3 tip=kind==1?new Vector3(-1.52f,13.51f,-2.92f):
                            kind==2?new Vector3(.48f,13.60f,-.19f):new Vector3(2.63f,9.49f,-1.44f);
                        if(kind==3 && front && margin<14)
                        {
                            // Nearest row also intersects the authored terrain berm.
                            // The low chamber must clear it at steep landing angles.
                            Vector3 pit=rock.TransformPoint(new Vector3(-2.61f,4.35f,-1.35f));
                            float floor=4.26f+1.33f*N(p.x*.175f,p.z*.253f);
                            if(pit.y<floor)
                            {
                                float rise=rock.TransformVector(Vector3.up*4.35f).y;
                                scale.y*=1+(floor-pit.y)/Mathf.Max(1f,rise);
                                rock.localScale=scale;
                            }
                        }
                        Vector3 mouth=rock.TransformPoint(tip);
                        float d=Mathf.Max(Mathf.Max(mouth.x-W,-mouth.x),Mathf.Max(mouth.z,-mouth.z-H));
                        if(d<5f){SeatCone(rock);continue;}
                        float relief=FootSlope(mouth,d,out _);
                        float visible=4.9f+3.1f*N(p.x*.095f,p.z*.113f);
                        float need=relief+visible-mouth.y;
                        if(need>0)
                        {
                            float lift=rock.TransformVector(Vector3.up*tip.y).y;
                            scale.y*=1+need/Mathf.Max(lift,1f);
                            rock.localScale=scale;
                            mouth=rock.TransformPoint(tip);
                        }
                        SeatCone(rock);
                        mouth=rock.TransformPoint(tip);
                        scale=rock.localScale;
                        p=rock.position;
                        float radius=(kind==1?2.54f:kind==2?1.86f:1.55f)*Mathf.Max(scale.x,scale.z);
                        mouths.Add(new Vector4(mouth.x,mouth.y-Mathf.Max(3.9f,(mouth.y-p.y)*.33f),mouth.z,radius+1.6f));
                        // Model three has a lower side vent on its opposite flank.
                        // Its lip reaches 6.65 m but the inside is only 4.5 m high.
                        if(kind==3)
                        {
                            var basin=rock.TransformPoint(new Vector3(-2.61f,3.8f,-1.35f));
                            mouths.Add(new Vector4(basin.x,basin.y-.68f,basin.z,1.9f*Mathf.Max(scale.x,scale.z)+1.55f));
                        }
                    }
                }
            }
        }

        // A collapsed volcanic shelf, with a coarse toe of slabs. b.Quad builds
        // hard face normals. Keep the bottom buried below the distant ash skirt.
        void ScreeSlab(Batch b, Vector3 o, Vector3 tangent, Vector3 outwards,
            float length,float width,float height,float shear,Color c)
        {
            var end=tangent*length;
            var back=outwards*width;
            var center=o+Up(height)+tangent*shear;
            var toe=center-back*.27f;
            Vector3 p=o-end-back*.61f, q=o+end*.54f-back, t=o+end+back*.05f,
                u=o+end*.5f+back*.88f, v=o-end*.87f+back;
            Vector3 a=toe-end*R(.32f,.72f)-Up(height*R(.04f,.25f)),
                d=toe+end*.24f-back*.19f-Up(height*.18f),
                e=center+end*R(.5f,.83f),
                f=center+back*.55f+end*.21f+Up(height*R(-.08f,.18f)),
                g=center-end*.56f+back*.44f;
            Color foot=Tint(c,.44f),crease=Tint(c,.77f),ridge=Tint(c,1.23f);
            b.Quad(p,a,d,q,foot,c);
            b.Quad(q,d,e,t,foot,crease);
            b.Quad(t,e,f,u,foot,c);
            b.Quad(u,f,g,v,foot,crease);
            b.Quad(v,g,a,p,foot,c);
            b.Tri(a,g,d,ridge,c,ridge);
            b.Tri(g,f,d,c,ridge,c);
            b.Tri(d,f,e,c,ridge,ridge);
        }

        // Meet adjacent sides along a shared diagonal. Every vertex is sampled
        // in world coordinates, so the four corners have identical elevations.
        float FootSlope(Vector3 p,float d,out float tone)
        {
            float x=p.x,z=p.z;
            float terrace=N(.047f*x+.013f*z,z*.057f-.01f*x);
            float coarse=N(x*.154f,z*.13f);
            float cut=Mathf.Abs(.5f-N(x*.079f+terrace*.66f,z*.082f+coarse*.25f));
            float spur=(1f-Mathf.SmoothStep(0,1,cut*4.2f))*.71f+coarse*.29f;
            float a=N(.009f*x+.018f*z,z*.024f);
            float toe=Mathf.Clamp01((d+(terrace-.5f)*5-(stratovolcano?9.25f:5f))/(stratovolcano?10f:8f));
            float ridge=Mathf.Clamp01((d-16f)*.017f);
            float h=stratovolcano?
                1.35f+4.4f*terrace+3.1f*spur+ridge*(7.8f*a+2.7f*spur):
                -1.87f+4.7f*terrace+3.6f*spur+ridge*(5.6f*a+3.7f*terrace);
            // Bury the older extended ground at the contact line, then ease
            // the blend over to the natural outboard relief.
            if(stratovolcano)
                h+=Mathf.Max(1f,2.52f-.158f*h);
            else
                h=Mathf.Max(h+.43f,2.68f+.53f*coarse+.75f*spur);
            tone=.43f+.41f*coarse+.26f*spur+.16f*terrace;
            return Mathf.Lerp(-5.4f,h,Mathf.SmoothStep(0,1,toe));
        }

        void AshBank(Batch b,int side,float extent)
        {
            // Increasingly coarse outboard. Fixed triangulation. No colliders,
            // shadow casters, lod transitions, gameplay or per-frame updates.
            const int rows=40;
            int width=Mathf.CeilToInt((extent+108f)/2.46f)+1;
            Color tint=stratovolcano?C(0x413c3a):C(0x3e4655);
            for(int j=0;j<=rows;j++)
            {
                float v=j/(float)rows;
                float d=4+v*(58+v*42);
                for(int i=0;i<width;i++)
                {
                    float t=i/(float)(width-1);
                    Vector3 p=Side(side,Mathf.Lerp(-d,extent+d,t),d);
                    var lateral=Side(side,1,0)-Side(side,0,0);
                    if(i>0&&i<width-1)
                        p+=lateral*((N(p.x*.709f,p.z*.637f)-.5f)*.95f);
                    p.y=FootSlope(p,d,out float tone);
                    if(stratovolcano) p.y=VentGrade(p,p.y,7f);
                    int k=b.Push(p,Vector3.zero,Tint(tint,tone),new Vector2(.495f,.495f));
                    if(i==0||j==0)continue;
                    int l=k-width-1,r=k-width,u=k-1;
                    b.QuadIds(l,u,k,r);
                    var n0=Vector3.Cross(b.v[u]-b.v[l],p-b.v[l]).normalized;
                    var n1=Vector3.Cross(b.v[r]-p,b.v[l]-p).normalized;
                    b.n[l]+=n0+n1; b.n[u]+=n0; b.n[k]+=n0+n1; b.n[r]+=n1;
                }
            }
            for(int i=0;i<b.n.Count;i++)b.n[i]=b.n[i].normalized;
        }

        void FaultAprons()
        {
            if(stratovolcano) SerrateHorizon();
            Material fault=Surface("rim strata",1.087f);
            for(int side=0;side<4;side++)
            {
                float extent=side%2==0?W:H;
                Vector3 along=Side(side,1,0)-Side(side,0,0);
                Vector3 back=Side(side,0,1)-Side(side,0,0);
                Seed(722+side*71);
                var b=new Batch();
                AshBank(b,side,extent);
                int slabStart=b.v.Count;
                for(int row=0;row<3;row++)
                {
                    float depth=stratovolcano ? row==0?19:row==1?33:51 : row==0?18:row==1?37:61;
                    float gap=row==0?9:row==1?12:15;
                    float phase=R(0,tau);
                    for(float t=-depth;t<extent+depth;t+=gap*R(.7f,1.32f))
                    {
                        float arc=Mathf.Sin(t*.085f+phase);
                        float lift=.5f+.33f*arc+.17f*Mathf.Sin(t*.247f+side*4.11f);
                        float d=depth+gap*(.38f*arc+R(-.26f,.26f));
                        float r=gap*R(.26f,.51f);
                        if(row==1 && lift<.15f) continue;
                        Color c=Tint(stratovolcano ? C(0x403833):C(0x3d485c),R(.81f,1.19f));
                        int count=2+(int)(lift*4.85f);
                        float baseAng=R(-.14f,.38f);
                        float sweep=R(-1.51f,1.28f);
                        for(int k=0;k<count;k++)
                        {
                            float run=R(-.87f,.88f);
                            float w=r*R(.21f,.73f);
                            float outward=Mathf.Max(stratovolcano?14:7,d+gap*R(-.49f,.31f));
                            var pos=Side(side,t+gap*run,outward);
                            float groundY=FootSlope(pos,outward,out _);
                            float hh=2.95f+lift*w*R(1f,2.1f);
                            pos.y=groundY-3.1f-w*.26f;
                            float height=hh+w*.26f;
                            if(stratovolcano)
                            {
                                float top=pos.y+height;
                                pos.y+=VentGrade(pos,top,w*2.7f+1.25f)-top;
                            }
                            if(!stratovolcano && (k==0 || k==1))
                                Shaft(b,pos,w,height+lift*3.86f,baseAng,back*.42f+along*sweep,6,false,.81f);
                            else
                                ScreeSlab(b,pos,along,back,w,w*R(.74f,1.24f),height,sweep*.42f,Tint(c,R(.82f,1.26f)));
                        }
                    }
                }
                if(stratovolcano)
                {
                    for(int i=slabStart;i<b.v.Count;i++)
                    {
                        Vector3 p=b.v[i];
                        p.y=VentGrade(p,p.y,7f);
                        b.v[i]=p;
                    }
                }
                Flush(b,"Fault apron "+side,fault,false);
            }
            mouths.Clear();
        }
    }
}
