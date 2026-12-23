using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        readonly System.Collections.Generic.List<Bounds> driftSites=new System.Collections.Generic.List<Bounds>();
        void ReplaceLobes(Batch stoneBeds,Batch iceFloats)
        {
            uint state=seed;
            Seed(18119);
            foreach(var bounds in driftSites)
            {
                var o=bounds.center;
                for(int s=0;s<9;s++)
                {
                    float x=o.x+R(-.88f,.88f)*bounds.extents.x;
                    float z=o.z+R(-.72f,.72f)*bounds.extents.z;
                    var p=P(x,Sea-.21f,z);
                    float radius=R(.158f,.547f)*(s<2?1.57f:1f);
                    if(Field(x,z)>-.04f)
                    {
                        p.y=Height(x,z)-.231f;
                        Boulder(stoneBeds,p,radius*1.07f,.28f+radius*.67f,Tint(C(0x69767b),R(.731f,1.123f)));
                    }
                    else
                    {
                        Boulder(iceFloats,p,radius,.252f+radius*.361f,C(0x9db9ca));
                    }
                }
            }
            driftSites.Clear();
            seed=state;
        }
        void LowerWallRidge(MeshRenderer ridge)
        {
            var b=ridge.bounds;
            var o=b.center;
            o.y=b.min.y;
            float safe=lookout.Fit(o,new Vector2(b.extents.x,b.extents.z).magnitude,b.size.y);
            if(safe>=b.size.y)return;
            Transform t=ridge.transform;
            t.localScale*=safe/b.size.y;
            t.position+=o-(ridge.bounds.center-Up(ridge.bounds.extents.y));
        }
        // The continuous cliff/snow shells are separate from the rock
        // prefabs, with coincident seams. Bring the entire set down about
        // its shared sea-level origin, using the local vertical of the import.
        // Never edit source assets, terrain collision or the V1 scene.
        bool WallApron(MeshRenderer mr)
        {
            string s=mr.name;
            if(!(s.StartsWith("CLF3_Rock_")||s.StartsWith("CLF3_Snow_")||
                 s.StartsWith("OUT3_Rock_")||s.StartsWith("OUT3_Snow_")||
                 s.StartsWith("OUT3_Ground_")||s=="CLF3_RimRubble"||
                 s=="OUT3_RimRubble"||s=="EastSaddles"))return false;
            var t=mr.transform;
            if(t.childCount!=0 || mr.GetComponent<Collider>())return false;
            Vector3 local=t.InverseTransformDirection(Vector3.up),k=t.localScale;
            const float size=.395f;
            if(Abs(local.z)>.999f)k.z*=size;
            else if(Abs(local.y)>.999f)k.y*=size;
            else if(Abs(local.x)>.999f)k.x*=size;
            else return false;
            t.localScale=k;
            var p=t.position;
            p.y*=size;
            t.position=p;
            return true;
        }
        // Pieces were planted on the original outer shelf. Move their
        // roots with the lower shelf, without flattening the tree shapes.
        // On the very distant massifs tuck the flat bottoms into the hill.
        void PlantWallScenery(MeshRenderer mr)
        {
            Transform t=mr.transform;
            if(!t.parent || t.parent.name!="Pieces" || t.root.name!="L10_Outer" ||
                t.childCount!=0 || t.GetComponent<Collider>())return;
            Vector3 p=t.position;
            if(p.x>=0 && p.x<=W && p.z<=0 && p.z>=-H)return;
            string n=mr.name;
            bool mountain=n.StartsWith("MOU",System.StringComparison.Ordinal);
            bool hill=n.StartsWith("HIL",System.StringComparison.Ordinal);
            if(!hill && !mountain && !n.StartsWith("PIN",System.StringComparison.Ordinal)
                && !n.StartsWith("ROC",System.StringComparison.Ordinal)
                && !n.StartsWith("LOG",System.StringComparison.Ordinal)
                && !n.StartsWith("BUS",System.StringComparison.Ordinal))return;
            float foot=mr.bounds.min.y;
            float shelf=Min(foot,.395f*foot);
            float sink=mountain?Clamp(.34f*mr.bounds.extents.x,11f,35f):
                hill?Clamp(.24f*mr.bounds.extents.x,2f,9f):
                Clamp(Max(mr.bounds.extents.x,mr.bounds.extents.z)*.092f,.085f,.425f);
            t.position=p+Up(shelf-foot-sink);
        }

        void OuterDrift()
        {
            // L10's decorative ice backdrop is beyond either bank. Adjust
            // only distant scenery transforms in the live V2 copy.
            Seed(2711);
            foreach(var r in gameObject.scene.GetRootGameObjects())
            foreach(var m in r.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(WallApron(m))continue;
                PlantWallScenery(m);
                if(m.name.StartsWith("L10_NorthDrift_",System.StringComparison.Ordinal)&&!m.GetComponent<Collider>())
                {
                    if(!m.enabled)continue;
                    // Independent shallow lobes end up as identical flat discs
                    // in the inlet. Retain the locations as patches of broken ice.
                    m.enabled=false;
                    driftSites.Add(m.bounds);
                    continue;
                }
                if((m.name.StartsWith("MOU",System.StringComparison.Ordinal) ||
                    m.name.StartsWith("HIL",System.StringComparison.Ordinal)) &&
                    !m.GetComponent<Collider>() && m.transform.childCount==0)
                {
                    if(m.bounds.max.y>5.5f)LowerWallRidge(m);
                    continue;
                }
                bool ridge=m.name.StartsWith("RID",System.StringComparison.Ordinal)&&m.name.Contains("WIN_ice_ridge");
                if(!ridge&&!(m.name.StartsWith("BER",System.StringComparison.Ordinal)&&
                    m.name.Contains("WIN_iceberg"))) continue;
                var t=m.transform;
                var p=t.position;
                if(t.GetComponent<Collider>()||t.childCount!=0)continue;
                if(p.x>=-26 && p.x<=W+26 && p.z>=-H-26 && p.z<=26)
                {
                    if((p.x<0||p.x>W||p.z>0||p.z<-H)&&m.bounds.max.y>5.5f)LowerWallRidge(m);
                    continue;
                }
                int index=0;
                if(!int.TryParse(m.name.Substring(3,4),out index))continue;
                Seed(5300+index*419);
                if(ridge)
                {
                    if(index%5==1||index%9==2){m.enabled=false;continue;}
                    // Vary the skyline without protruding over the real bank. Lower
                    // each foot as the mesh scales down to keep it buried.
                    float k=R(.55f,1.14f);
                    var foot=m.bounds.min.y;
                    Vector3 size=new Vector3(R(.81f,1.34f),k,R(.78f,1.21f));
                    t.localScale=Vector3.Scale(size,t.localScale);
                    t.rotation=Quaternion.Euler(0,R(-171,171),0)*t.rotation;
                    float drop=foot-m.bounds.min.y-R(.36f,3.54f);
                    t.position=p+P(R(-4.4f,6.17f),drop,R(-4.12f,4.52f));
                    LowerWallRidge(m);
                    continue;
                }
                t.localScale*=R(.58f,1.24f);
                t.rotation=Quaternion.Euler(0,R(-171,171),0)*t.rotation;
                t.position=p+P(R(-10.2f,11.38f),R(-.66f,-.044f),R(-11.45f,10.09f));
                if(index%5==1)m.enabled=false; else if(m.bounds.max.y>5.5f)LowerWallRidge(m);
            }
        }

        // Wind-driven deposits gather in coves and on shaded ground, with
        // narrow lines of very small rubble outside the wheel ruts. These
        // never change the shore cut or any of the submerged bridge cells.
        // Island shelves beyond the playable eastern and western ridges.
        // Break up the baked apron seams, leaving the two water inlets open.
        void TidalShelves(Batch stoneBeds,Batch iceFloats)
        {
            uint state=seed;
            Seed(811390);
            void Cape(Vector3 start,Vector3 along,float length,float width,float height)
            {
                var across=Vector3.Cross(along,Vector3.up);
                for(float s=0;s<length;)
                {
                    float curve=Sin(PI*s/length);
                    float w=width*(.39f+.67f*curve);
                    var p=start+along*s+across*(Sin(s*.37f)*.38f*w+R(-.26f,.26f)*w);
                    p.y=Sea-1.08f;
                    float h=height*(.18f+.81f*curve)*R(.68f,1.22f);
                    float l=R(.54f,1.09f)*w;
                    Pillar(stoneBeds,p,h+1.09f,l,w,R(.1f,6),Tint(C(0x756957),R(.81f,1.14f)),true);
                    for(int j=0;j<7;j++)
                    {
                        var v=p+Axis(R(0,tau))*w*R(.7f,1.63f);
                        v.y=Sea-.27f;
                        float r=R(.23f,1.58f);
                        if(j>=4) Boulder(iceFloats,v,r,.29f+r*.22f,C(0xb7d2de));
                        else Pillar(stoneBeds,v,.32f+r*R(.27f,.98f),r,r*1.1f,R(0,tau),Tint(C(0x766c62),R(.52f,1.13f)),true);
                    }
                    s+=l*R(.76f,1.12f);
                }
            }
            // The old outer shelf is divided by long, ruler-straight leads.
            // Stagger broken blocks on opposite sides of the lead. Always
            // outside the playable edge so both mouths remain easy to read.
            // The outer NE sound is a baked strip separate from the playable terrain.
            // Drift aprons sit on the same shallow shelf at each projecting headland.
            Seed(178221);
            void Drift(float x,float z,float a,float b,float height,float turn)
            {
                var ax=Axis(turn)*a; var az=Axis(turn+PI*.5f)*b;
                var mid=P(x,Sea+height,z);
                int count=22;
                var heel=mid;var lip=mid;var hip=mid;
                Vector3 basal=mid,rim=mid,brow=mid;
                Color light=C(0xe4f0fa),sky=C(0xacc4d7),ice=C(0x7ea1b1);
                for(int j=0;j<=count;j++)
                {
                    Vector3 u=heel,v=lip,w=hip;
                    if(j<count)
                    {
                        float t=j*tau/count;
                        float bend=1+.101f*Sin(3*t+x)+.064f*Sin(5*t+z)+R(-.038f,.04f);
                        var dir=(ax*Cos(t)+az*Sin(t))*bend;
                        heel=mid+dir*1.14f-Up(height+.56f);
                        lip=mid+dir-Up(height-.059f+R(-.14f,.10f));
                        hip=mid+dir*R(.58f,.78f)-Up(height*R(.10f,.347f));
                        if(j==0){basal=heel;rim=lip;brow=hip;continue;}
                    }
                    else {heel=basal;lip=rim;hip=brow;}
                    stoneBeds.Quad(u,heel,lip,v,ice,sky);
                    stoneBeds.Quad(v,lip,hip,w,sky,light);
                    stoneBeds.Tri(mid,hip,w,light);
                }
            }
            Drift(185.73f,-4.41f,4.27f,3.55f,.52f,-.19f);
            Drift(191.30f,-5.62f,5.42f,3.67f,.69f,.14f);
            Drift(197.41f,-5.04f,4.98f,2.48f,.47f,.17f);
            Drift(202.12f,-4.63f,4.24f,3.63f,.83f,.21f);
            Drift(205.92f,19.41f,4.17f,2.94f,.51f,-.06f);
            Drift(207.09f,29.03f,5.12f,4.32f,.74f,-.65f);
            Drift(194.59f,40.5f,4.18f,4.98f,.54f,.31f);
            Drift(207.4f,11.44f,3.35f,3.93f,.58f,.09f);
            Drift(206.02f,-3.23f,2.62f,3.59f,.69f,-.67f);
            Cape(P(200.8f,0,-7.12f),P(.96f,0,.24f),6.4f,1.42f,1.25f);
            Cape(P(191.55f,0,42.96f),P(.99f,0,.12f),3.49f,1.07f,.47f);
            Cape(P(209.36f,0,26.06f),P(.16f,0,.98f),4.59f,1.14f,.76f);
            Cape(P(187.2f,0,-5.85f),P(.94f,0,.34f),4.45f,1.65f,1.05f);
            // Retire the last straight shelf cuts on the headland north of the gate.
            Drift(208.12f,19.74f,3.55f,3.51f,.63f,.19f);
            Drift(207.09f,-2.16f,1.76f,2.77f,.54f,-.27f);
            Drift(169.31f,4.27f,3.25f,3.25f,.76f,.87f);
            Drift(172.77f,4.67f,3.97f,3.63f,.59f,.42f);
            Cape(P(166.77f,0,1.17f),P(.55f,0,.84f),6.23f,1.12f,.95f);
            Cape(P(171.6f,0,6.17f),P(.94f,0,-.34f),4.76f,1.19f,1.14f);
            // West of the board the baked shelf has straight submerged seams
            // between its rock strips. Bridge those seams with broad overlapping
            // wind drifts, leaving the western channel and the board untouched.
            Seed(6218);
            Drift(-36.2f,-45.6f,9.3f,4.7f,.92f,-.09f);
            Drift(-24.6f,-46.3f,10.6f,5.4f,1.12f,-.19f);
            Drift(-11f,-48.3f,10.83f,6.1f,1.45f,-.12f);
            Drift(-36f,-54.1f,8.35f,4.47f,.96f,-.19f);
            Drift(-26.1f,-55.76f,8.97f,4.23f,.84f,-.18f);
            Drift(-13.83f,-57f,10.35f,5.37f,1.15f,-.18f);
            Drift(-37.45f,-75.1f,8.54f,5.67f,.98f,.15f);
            Drift(-25.8f,-74.7f,9.54f,5.73f,1.27f,-.13f);
            Drift(-13.85f,-75.88f,10.13f,4.77f,.97f,.11f);
            Drift(-35.6f,-91.4f,8.37f,5.8f,1.38f,-.25f);
            Drift(-25.1f,-92.6f,9.53f,6.29f,1.16f,.09f);
            Drift(-13.1f,-92.4f,9.77f,6.1f,.96f,.16f);
            Cape(P(-10.58f,0,-94.5f),P(.76f,0,.65f),5.87f,1.69f,1.28f);
            Cape(P(-43.8f,0,-54f),P(.62f,0,-.78f),6.38f,1.87f,1.09f);
            Cape(P(-20.96f,0,-53.86f),P(.96f,0,.28f),7.49f,1.33f,1.74f);
            // Tuck in the last square ends. Keep the little tidal pool in
            // original water tile (0,37) open, with a round, off-board foot.
            Drift(-40.98f,-44.12f,4.21f,4.15f,1.04f,.05f);
            Drift(-41.77f,-89.68f,3.98f,4.45f,.97f,-.21f);
            Drift(-46.25f,-75.16f,3.37f,3.69f,.84f,.48f);
            Drift(-4.84f,-49.97f,3.31f,4.07f,.86f,.14f);
            Drift(-5.3f,-58.63f,3.57f,4.32f,.92f,-.28f);
            Drift(-5.02f,-74.26f,2.95f,3.27f,.48f,.05f);
            Drift(-2.41f,-77.95f,1.55f,2.84f,.48f,.18f);
            Boulder(iceFloats,P(-1.61f,Sea-.13f,-74.61f),.42f,.29f,C(0xb7d2de));
            Seed(65919);
            Cape(P(W+4.9f,0,-80.1f),P(.96f,0,-.28f),9.2f,2.77f,2.55f);
            Cape(P(W+9.4f,0,-83.3f),P(.85f,0,.53f),5.65f,1.67f,1.7f);
            Cape(P(W+16.8f,0,-81.6f),P(.98f,0,-.19f),10.85f,3.8f,4.35f);
            Cape(P(W+26.1f,0,-83.5f),P(.93f,0,.37f),7.25f,2.4f,1.72f);
            Cape(P(W+31.8f,0,-80.8f),P(.65f,0,-.76f),6.75f,1.93f,1.4f);
            Cape(P(W+5.5f,0,-39.2f),P(.83f,0,.54f),10f,2.26f,2.8f);
            Cape(P(W+14,0,-37),P(.99f,0,-.14f),6f,1.8f,1.34f);
            Cape(P(W+7,0,-23),P(.89f,0,-.46f),9.2f,2.26f,1.77f);
            Cape(P(W+15,0,-25),P(.79f,0,.6f),4.3f,1.71f,2.8f);
            Cape(P(W+22,0,-24.4f),P(.99f,0,-.13f),10.3f,2.31f,2.12f);
            Seed(811390);
            Cape(P(187,0,-71),P(.96f,0,-.28f),11,3.8f,3.9f);
            Cape(P(200,0,-74),P(.97f,0,-.19f),12,2.88f,1.9f);
            Cape(P(203,0,-97),P(.31f,0,-.94f),20,4.14f,2.64f);
            Cape(P(220,0,-111),P(-.18f,0,-.98f),14,3.8f,1.4f);
            Cape(P(-23,0,-6),P(-.93f,0,-.34f),10,3.3f,1.41f);
            Cape(P(-36,0,-12),P(-.77f,0,-.65f),6,1.53f,1.16f);
            Cape(P(-31,0,-26),P(-.83f,0,-.56f),13,2.28f,1.35f);
            Cape(P(56,0,45),P(.91f,0,-.41f),6.6f,2.18f,1.31f);
            Cape(P(83,0,45),P(.72f,0,.68f),7.1f,2.69f,1.94f);
            Cape(P(72,0,17),P(.83f,0,.56f),5.41f,2.32f,1.06f);
            // Low, broken snow toes around the west inlet. Leave the dark
            // channel open between banks and the seaward end free of debris.
            Seed(18117);
            Cape(P(-26.6f,0,-12.1f),P(.96f,0,-.28f),7.8f,1.53f,1.31f);
            Cape(P(-19.1f,0,-12.6f),P(.77f,0,.62f),4.6f,1.19f,.72f);
            Cape(P(-11.8f,0,-11.8f),P(.89f,0,-.45f),5.2f,1.66f,1.38f);
            Cape(P(-12.2f,0,-25.6f),P(-.96f,0,.28f),7.4f,1.21f,.88f);
            Cape(P(-8.6f,0,-24.3f),P(.8f,0,-.60f),3.7f,1.06f,.55f);
            // The tide exposes one triangular end of the snow mesh here.
            // Carry the ledge around it, set well clear of both channels.
            Cape(P(-29.5f,0,-13.7f),P(.55f,0,-.83f),4.3f,1.31f,.68f);
            Pillar(stoneBeds,P(-26.99f,Sea-.71f,-16.10f),1.02f,1.56f,.92f,.38f,C(0x756957),true);
            Boulder(iceFloats,P(-25.73f,Sea-.16f,-16.52f),.61f,.41f,C(0xb7d2de));
            // Short shelves run along, never across, the outward reach.
            Cape(P(-48.2f,0,-15.86f),P(.96f,0,.24f),5.22f,1.31f,.65f);
            Cape(P(-36.1f,0,-14.53f),P(.99f,0,-.08f),4.8f,1.13f,.64f);
            Cape(P(-25.03f,0,-15.41f),P(.27f,0,-.95f),3.22f,1.03f,.63f);
            Cape(P(-17.72f,0,-14.72f),P(.9f,0,.44f),5.37f,1.22f,1.04f);
            Cape(P(-5.3f,0,-14.7f),P(.98f,0,-.19f),4.68f,1.26f,.77f);

            // The backs of the old one-sided rock arches showed the distant sky.
            // Set a recessed granite spine behind the openings, with alternating
            // heights so it also reads from the other direction of travel.
            for(float x=21f;x<56f;x+=R(2.7f,4.2f))
            {
                float extent=R(2.81f,4.48f);
                float y=R(7.84f,9.36f)+1.62f*Sin(.35f*x);
                var p=P(x,-1.62f,R(8.15f,10.8f));
                Pillar(stoneBeds,p,y+1.23f,extent,extent*.94f,R(.1f,6f),Tint(C(0x514b49),R(.68f,.84f)),true);
            }
            // Broken shelves at the two unplayable river mouths behind the
            // southern fort. Keep an open middle channel and sloping termini.
            Cape(P(133,0,-227),P(.12f,0,-.99f),13.3f,3.8f,1.45f);
            Cape(P(131.8f,0,-238),P(-.34f,0,-.93f),11.5f,3.47f,1.4f);
            Cape(P(121.5f,0,-245),P(.21f,0,-.97f),10.75f,2.4f,1.43f);
            Cape(P(125.1f,0,-255),P(.4f,0,-.92f),12.8f,3.04f,1.71f);
            Cape(P(140.1f,0,-269),P(.25f,0,-.96f),12.6f,3.85f,1.86f);
            Cape(P(141.51f,0,-282),P(.65f,0,-.76f),11.93f,2.39f,1.38f);
            Cape(P(40,0,-260),P(-.19f,0,-.98f),13.9f,2.5f,2.04f);
            Cape(P(35.4f,0,-270),P(-.45f,0,-.89f),16.8f,3.51f,1.48f);
            Cape(P(27.5f,0,-284),P(-.35f,0,-.94f),17.4f,3.61f,1.9f);
            Cape(P(20.3f,0,-302),P(-.42f,0,-.91f),16.41f,3.63f,1.86f);
            Cape(P(13.45f,0,-313.6f),P(-.5f,0,-.86f),14.57f,3.12f,1.72f);

            // Low lips on the long smooth stretch. Keep the inlet open between
            // the two spits. All outcrops sit outside the last playable row.
            Cape(P(99.9f,0,-224.9f),P(-.41f,0,-.91f),9.83f,1.98f,.7f);
            Cape(P(96.8f,0,-235.2f),P(-.25f,0,-.97f),8.65f,2.26f,1.3f);
            Cape(P(96.55f,0,-250.1f),P(.42f,0,-.91f),12.8f,2.82f,.91f);
            Cape(P(82.54f,0,-227.8f),P(-.09f,0,-.995f),9.77f,1.87f,1.19f);
            Cape(P(82.72f,0,-240.8f),P(.19f,0,-.98f),8.73f,1.61f,.72f);
            Cape(P(84.04f,0,-258.35f),P(.47f,0,-.88f),10.57f,2.4f,1.06f);
            Cape(P(119.3f,0,-235.7f),P(.7f,0,-.71f),10.7f,2.17f,.91f);
            Cape(P(35.62f,0,-251.1f),P(-.47f,0,-.88f),8.95f,1.34f,.82f);
            Cape(P(29.72f,0,-253.8f),P(.14f,0,-.99f),9.21f,1.38f,.76f);
            Cape(P(20.3f,0,-257.5f),P(.17f,0,-.98f),6.69f,1.43f,.94f);
            Cape(P(19.1f,0,-262.34f),P(-.49f,0,-.87f),10.21f,2.04f,1.12f);

            // Close the gaps between bent stone shells and the white backing
            // mesh with an overlapping face. A pair of narrow, recessed ledges
            // makes the cap appear to break down into smaller blocks.
            void Facet(float x,float z,float elevation,float w,float depth,float skew)
            {
                float margin=Min(Abs(z),Abs(z+H));
                // No high crowns directly over the base approaches.
                elevation=Min(elevation,3.35f+.143f*margin);
                if (z<0 && z>-H || margin<1.38f*Max(w,depth)) return;
                // Match the angular slabs of the original cliff. The snow lip
                // follows the sloping crown, above the vertical fracture faces.
                const int cuts=9;
                var rock=Tint(C(0x65594f),R(.88f,1.04f));
                var snow=C(0xe4eff6);
                var a=P(x,-1.62f,z);
                var tilt=Axis(skew*2.7f+1.6f);
                var centre=P(x,elevation,z)+tilt*R(.12f,.29f)*w;
                var b=a;var t=a;var m=a;var d=a;var lip=a;
                Vector3 b0=a,t0=a,m0=a,d0=a,lip0=a;
                float roll=R(.13f,.26f);
                for(int i=0;i<=cuts;i++)
                {
                    var pb=b;var pt=t;var pm=m;var pd=d;var ps=lip;
                    if(i==cuts){ b=b0;t=t0;m=m0;d=d0;lip=lip0; }
                    else
                    {
                        float phi=tau*(i+R(-.12f,.12f))/cuts;
                        var r=(Axis(skew)*Cos(phi)*w+Axis(skew+PI*.5f)*Sin(phi)*depth)*R(.89f,1.11f);
                        b=a+r*1.14f;
                        b.z=z>0?Max(b.z,.24f):Min(b.z,-H-.24f);
                        float rise=Vector3.Dot(r,tilt)*roll;
                        var edge=centre+r*R(.83f,.93f);
                        t=edge+Up(rise+R(-.092f,.046f)*w);
                        m=Vector3.Lerp(b,t,R(.42f,.74f))+r*R(-.053f,.154f);
                        d=Vector3.Lerp(m,t,R(.64f,.88f))+r*R(.023f,.12f);
                        lip=t+Up(.104f+R(.012f,.056f)*w)-r*R(.012f,.114f);
                        if(i==0){ b0=b;t0=t;m0=m;d0=d;lip0=lip;continue; }
                    }
                    var face=Tint(rock,R(.94f,1.12f));
                    stoneBeds.Quad(pb,pm,m,b,Tint(face,.48f),face);
                    stoneBeds.Quad(pm,pd,d,m,face,Tint(face,.87f));
                    stoneBeds.Quad(pd,pt,t,d,Tint(face,.87f),Tint(face,1.19f));
                    stoneBeds.Quad(pt,ps,lip,t,C(0x919ca5),snow);
                    stoneBeds.Tri(centre+Up(.44f),lip,ps,snow);
                }
            }
            Facet(93.7f,5.8f,6.91f,3.54f,2.48f,.05f);
            Facet(97.42f,5.64f,9.82f,3.35f,3.56f,.58f);
            Facet(101.6f,5.35f,8.83f,3.63f,3.21f,.31f);
            Facet(105.4f,5.28f,6.84f,2.48f,3.35f,.86f);
            Facet(108.52f,6.31f,8.68f,3.98f,3.33f,2.4f);
            Facet(112.92f,6.07f,9.33f,3.86f,3.49f,.65f);
            Facet(115.84f,4.87f,7.44f,2.43f,2.95f,.48f);
            Facet(103.3f,2.78f,4.78f,1.83f,1.63f,.55f);
            Facet(96.77f,3.28f,4.36f,2.12f,1.98f,1.29f);
            Facet(158.85f,-225.5f,7.85f,3.45f,3.68f,.27f);
            Facet(154.3f,-225.7f,9.34f,4.1f,3.33f,.08f);
            Facet(149.22f,-225.9f,8.66f,4.15f,3.64f,.39f);
            Facet(144.38f,-225.76f,7.63f,4.14f,3.71f,.55f);
            Facet(138.8f,-225.43f,6.72f,3.81f,3.67f,.98f);
            Facet(134.7f,-224.55f,5.21f,2.91f,3.19f,1.28f);
            Facet(151.64f,-223.1f,4.94f,2.12f,2.22f,1.11f);
            Facet(141.12f,-222.79f,5.42f,1.96f,1.78f,1.31f);
            Facet(115.95f,-227.35f,6.34f,3.43f,3.12f,.33f);
            Facet(112.87f,-225.12f,5.72f,3.36f,2.68f,.56f);
            Facet(72.97f,-228.76f,8.25f,4.62f,3.67f,.86f);
            seed=state;
        }
        // COL_Terrain includes a raised perimeter beyond the visible bank.
        // Its rim rises more than five metres above the water level. Only
        // attach loose shore chips and plants to the low snow apron. Suppress
        // emission after sampling to keep all unrelated scatter deterministic.
        bool OnWallSkirt(Vector3 p) => wall && p.y>.46f;

        void Moraine(Batch small,Batch shrubs,Batch iceFloats)
        {
            Seed(910);
            for(int j=0;j<W*H/2;j++)
            {
                float x=R(.28f,W-.28f),z=R(.28f-H,-.28f);
                float edge=Field(x,z);
                if(edge<.021f||edge>3.74f||Field(x,z,3)<1.17f||Road(x,z)||ReserveSpan(x,z,1.76f))continue;
                float coarse=N(x*.079f,z*.086f);
                float trace=.37f*N(x*.43f,z*.49f)+coarse*.63f;
                if(trace<.48f)continue;
                var p=At(x,z,.021f);
                if(p.y<-.166f) continue;
                int group=trace>.57f?5:3;
                for(int l=0;l<group;l++)
                {
                    var q=p+Axis(R(0,tau))*R(.068f,.647f);
                    if(Field(q.x,q.z)<.083f || Road(q.x,q.z))continue;
                    q=At(q.x,q.z,.022f);
                    float radius=R(.065f,.273f)*(trace>.67f?1.64f:.84f);
                    bool bright=R()<.52f;
                    Color c=C(bright?0xb7c4d2:0x707375);
                    Boulder(bright?iceFloats:small,q,radius,radius*R(.31f,.83f),c);
                    if(!bright&&trace>.58f&&edge>.38f&&R()<.48f)
                        Spray(shrubs,q,.39f,5,C(0xb9c7d2),C(0x454239));
                }
                if(trace>.61f&&R()<.33f&&edge>1.15f)
                {
                    if(!ClearNear(p,2.4f))continue;
                    var h=R(.49f,1.34f);
                    if(R()>.22f)Model("berries",p,h,R(0,359),false);
                    else
                    {
                        h*=1.22f;
                        // Actual cliff rock geometry, three directions of exposed stone.
                        var u=Axis(tau*R());
                        for(int s=-1;s<2;s++)
                        {
                            var q=p+u*s*.54f;
                            if(!Dry(q.x,q.z,.411f))continue;
                            Pillar(small,q-Up(.37f),h*R(.68f,1.19f),R(.28f,.59f),R(.38f,.62f),R(0,tau),Tint(C(0x6a5549),R(.47f,1.18f)),true);
                        }
                    }
                }
            }
        }

        void Igloo(Vector3 p)
        {
            float width=R(3.45f,4.04f);
            float best=-1f;float yaw=R(-17,17);
            Vector3 face=Vector3.back;
            // WIN_igloo's door axis is +Z, same convention as L10's live huts.
            for(int k=0;k<8;k++)
            {
                var look=Axis(tau*k/8);
                var q=p+look*2.35f;
                if(!Dry(q.x,q.z,.28f)||ReserveSpan(q.x,q.z,2.98f)||Field(q.x,q.z,3)<1.07f)continue;
                float score=DotFlat(look,Vector3.back)+.09f*N(q.x,q.z);
                if(score<best)continue;
                best=score;face=look;yaw=Atan2(look.x,look.z)*Rad2Deg;
            }
            if(best<=-1)yaw=180;
            Model("igloo",p,width,yaw);
            if(!stationNorth || best<=-1)return;
            var step=p+face*(width*.426f);
            flares.Add((step,1.75f));
            var side=Vector3.Cross(face,Vector3.up);
            // Pair of boots in deep snow. A warm recessed light at the mouth keeps
            // the doorway readable even on the first night.
            var toe=new Batch();var glint=new Batch();
            var door=step-face*.159f+Up(.189f);
            // A recessed, hooded wick with a dark iron surround.
            toe.Stack(door-Up(.05f),.078f,.15f,.127f,10,C(0x413834));
            glint.Stack(door+Up(.024f),.164f,.088f,.084f,10,C(0xf46d1f));
            toe.Stack(door+Up(.192f),.068f,.131f,.065f,10,C(0x372b23));
            toe.Stack(door+Up(.259f),.044f,.058f,.034f,10,C(0x695447));
            for(int k=0;k<4;k++)
            {
                var rail=door+Axis(k*PI*.5f+.31f)*.099f;
                toe.Rail(rail+Up(.017f),rail+Up(.20f),.017f,.018f,C(0x291e18));
            }
            particles.Add((door+Up(.097f),1.08f,1.08f,4));
            for(int j=0;j<7;j++)
            {
                var hand=(j%2==0?1:-1);
                var a=step+face*(.337f+.295f*j)+side*(.097f*hand+.14f*Sin(j*.695f));
                if(!Dry(a.x,a.z,.201f)||Road(a.x,a.z)||Field(a.x,a.z,3)<.66f) break;
                // Thin depressions that follow the surface. Distinct rounded heel and toe.
                float turn=.13f*hand+.23f*Cos(j*.483f);
                var u=side*Cos(turn)-face*Sin(turn);
                var v=face*Cos(turn)+side*Sin(turn);
                void Mark(float along,float breadth,float length)
                {
                    Vector3 OnSnow(float x,float z,float rise)
                    {
                        var point=a+u*(breadth*x)+v*(along+length*z);
                        return At(point.x,point.z,-rise);
                    }
                    var mid=OnSnow(0,0,.011f);
                    var deep=Tint(C(0x8cacca),1f+.059f*j);
                    var edge=C(0xccdaec);
                    var lip=OnSnow(1,0,.008f);
                    for(int i=1;i<=9;i++)
                    {
                        var q=OnSnow(Cos(i*tau/9),Sin(i*tau/9),.008f);
                        toe.Tri(mid,lip,q,deep,edge,edge);
                        lip=q;
                    }
                }
                Mark(.052f,.059f,.075f);
                Mark(-.072f,.049f,.043f);
            }
            Flush(toe,"Snow prints",trim,false);
            Flush(glint,"Kitchen fire",lamp,false);
        }
    }
}
