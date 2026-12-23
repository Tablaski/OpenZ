// OpenZ, GPL-3.0
using UnityEngine;
using System.Collections.Generic;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Transform globe34, pass34;
        Light tableGlow34;
        const float Console34 = .973f;
        static readonly Vector3 Atlas34 = new Vector3(.114f,1.483f,1.077f);

        void TravelSet34(bool parade)
        {
            CalibratePass34();
            var desk = Station("Sector terminal",Vector3.zero);
            var carbon = Lit(new Color32(54,63,74,255), .35f,.48f);
            var signal = Glow(new Color32(46,114,185,255),new Color(.031f,.49f,1f),1.07f);
            Panel("Cabinet",desk,-.698f,.42f,1.08f,1.59f,.83f,.83f,carbon);
            Panel("Base",desk,-.698f,.086f,1.08f,1.77f,.17f,.99f,ink);
            Panel("Armoured top",desk,-.595f,Console34-.09f,1.01f,2.196f,.174f,1.176f,carbon);
            Panel("Top",desk,-.595f,Console34-.012f,1.01f,2.198f,.024f,1.18f,ink);
            Panel("Strip",desk,-.595f,Console34-.035f,1.608f,2.205f,.034f,.028f,brass);
            Panel("Status light",desk,-.663f,Console34-.10f,1.604f,1.67f,.019f,.013f,signal);
            for (int i=0;i<8;i++) Panel("Cooling",desk,-.675f,.247f+i*.068f,1.508f,1.17f,.024f,.027f,ink);
            if (!parade) TravelCase34();
            // The raised dispatch platform keeps the Corporal level with the projection.
            sk.Root.localPosition = new Vector3(1.10f,.63f,.54f);
            Panel("Dispatch platform",desk,1.10f,.285f,.50f,1.04f,.57f,1.16f,carbon);
            Panel("Step rim",desk,1.10f,.584f,.50f,1.08f,.028f,1.20f,brass);
            Panel("Landing",desk,1.10f,.614f,.50f,1.08f,.032f,1.20f,ink);
            if(parade) { BuildParade20(desk); return; }
            var orbit=Station("Orbital projection",new Vector3(Atlas34.x,Console34,Atlas34.z));
            void Ring(string title,float y,float radius,float height,Material m)
                => Shape34(title,PrimitiveType.Cylinder,orbit,Vector3.up*y,
                    new Vector3(radius*2f,height*.5f,radius*2f),m);
            Ring("Projector",.034f,.327f,.068f,carbon);
            Ring("Light seal",.071f,.304f,.015f,signal);
            Ring("Lens",.087f,.270f,.024f,ink);
            Ring("Iris",.102f,.172f,.007f,signal);
            var globe=Glow(new Color32(14,32,55,255),Color.white,.80f);
            var plate=art34.Orbit();
            globe.SetTexture("_BaseMap",plate);
            globe.SetTexture("_EmissionMap",plate);
            globe.SetFloat("_Smoothness",.27f);
            globe34=Shape34("Desert World",PrimitiveType.Sphere,transform,Atlas34,
                Vector3.one*.68f,globe,false);
            MarkSectors34();
            tableGlow34=AddLight("Terminal bounce",LightType.Point,Atlas34+new Vector3(.02f,.16f,-.21f),
                EZ4+Vector3.up*1.72f,new Color(.18f,.61f,1f),.69f,1.35f);

            var ticket=Glow(new Color32(167,152,134,255),Color.white,.42f);
            var print=art34.BoardingPass();
            ticket.SetTexture("_BaseMap",print);
            ticket.SetTexture("_EmissionMap",print);
            ticket.SetFloat("_Smoothness",.13f);
            pass34=Station("Travel order",Vector3.zero);
            Panel("Boarding pass",pass34,0,0,0,.557f,.226f,.010f,paper);
            Quad("Ticket face",new Vector3(0f,0f,.006f),new Vector2(.555f,.224f),ticket,180f,pass34);
        }


        // L04 interior only. The finale still animates its own opening lid and hinge.
        // Generate the hide, rolled piping, cast corners and grip once, in case space.
        // One mesh per finish, managed by the room's existing DisposeKit path.
        sealed class Carrier34
        {
            readonly List<Vector3> pos=new List<Vector3>();
            readonly List<Vector3> normals=new List<Vector3>();
            readonly List<int> tris=new List<int>();
            void Patch(int a,int b,int c,int d) {
                tris.Add(a);tris.Add(b);tris.Add(c);
                tris.Add(a);tris.Add(c);tris.Add(d);
            }
            public void Shell(Vector3 center,Vector3 size,float radius,Quaternion rotation,int steps=3)
            {
                var h=size*.5f;
                float r=Mathf.Min(radius,Mathf.Min(h.x,Mathf.Min(h.y,h.z))*.98f);
                var core=h-Vector3.one*r;
                var side=2*steps+2;
                float Coord(float half,int i) => i<=steps ? -half+r*(i/(float)steps) :
                    half-r*((side-1-i)/(float)steps);
                foreach(var axis in new[]{Vector3.right,Vector3.up,Vector3.forward})
                foreach(float sign in new[]{-1f,1f})
                {
                    Vector3 n=axis*sign;
                    Vector3 u=axis==Vector3.up ? Vector3.forward : Vector3.up;
                    Vector3 v=Vector3.Cross(n,u);
                    float hu=Mathf.Abs(Vector3.Dot(u,h)),hv=Mathf.Abs(Vector3.Dot(v,h));
                    var at=Vector3.Scale(n,h);
                    for(int j=0;j<side;j++)
                    for(int i=0;i<side;i++)
                    {
                        Vector3 p=at+u*Coord(hu,i)+v*Coord(hv,j);
                        var nearest=Vector3.Max(-core,Vector3.Min(core,p));
                        var outward=(p-nearest).normalized;
                        pos.Add(center+rotation*(nearest+outward*r));
                        normals.Add(rotation*outward);
                        int k=pos.Count-1;
                        if(i!=0 && j!=0)Patch(k-1-side,k-side,k,k-1);
                    }
                }
            }
            public void Roll(float radius,params Vector3[] spine)
            {
                const int ring = 10;
                for(int i=0;i<spine.Length;++i)
                {
                    var tangent=(spine[Mathf.Min(spine.Length-1,i+1)]-spine[Mathf.Max(0,i-1)]).normalized;
                    var outer=Vector3.Cross(Vector3.forward,tangent).normalized;
                    int first=pos.Count;
                    for(int j=0;j<ring;j++)
                    {
                        float a=j*Mathf.PI*2f/ring;
                        Vector3 outward=outer*Mathf.Cos(a)+Vector3.forward*Mathf.Sin(a);
                        pos.Add(spine[i]+radius*outward); normals.Add(outward);
                        int k=first+j,l=first+((j+1)%ring);
                        if(i!=0)Patch(k-ring,l-ring,l,k);
                    }
                }
            }
            public Mesh Finish(string label) {
                var m=new Mesh {name=label,hideFlags=HideFlags.DontSave};
                m.SetVertices(pos); m.SetNormals(normals); m.SetTriangles(tris,0);
                m.RecalculateBounds();m.UploadMeshData(true);
                return m;
            }
        }

        void TravelCase34()
        {
            caseGrip = Station("Dispatch case",new Vector3(-.918f,Console34+.635f,.757f),11f);
            var saddle=Lit(new Color32(153,77,34,255),.38f,.06f);
            var burnish=Lit(new Color32(182,97,51,255),.43f,.04f);
            var strap=Lit(new Color32(68,39,26,255),.45f,.12f);
            var antique=Lit(new Color32(205,144,63,255),.54f,.56f);
            var parts=new Dictionary<Material,Carrier34>();
            Carrier34 Part(Material m) {
                if(!parts.TryGetValue(m,out var piece)) parts[m]=piece=new Carrier34();
                return piece;
            }
            void Piece(Material m,float x,float y,float z,float w,float h,float depth,float bevel,int steps=2) =>
                Part(m).Shell(new Vector3(x,y,z),new Vector3(w,h,depth),bevel,Quaternion.identity,steps);
            // Split halves and welt. Keep the centre seam on the narrow side.
            Piece(strap,0,-.399f,0,.752f,.458f,.124f,.065f,5);
            foreach(float side in new[]{-1f,1f})
                Piece(saddle,0,-.399f,.072f*side,.75f,.455f,.146f,.059f,5);
            Piece(burnish,0,-.399f,.125f,.695f,.407f,.058f,.024f);
            Piece(saddle,0,-.399f,.134f,.68f,.39f,.045f,.021f);
            foreach(float s in new[]{-1f,1f}) {
                float x=.237f*s;
                Piece(strap,x,-.399f,0,.064f,.472f,.332f,.021f,4);
                Piece(antique,x,-.348f,.167f,.089f,.096f,.032f,.012f,3);
                Piece(strap,x,-.348f,.181f,.064f,.072f,.016f,.007f);
                Piece(brass,x,-.347f,.19f,.069f,.016f,.009f,.004f);
                Piece(antique,x,-.363f,.195f,.018f,.045f,.011f,.005f);
                foreach(float yy in new[]{-.251f,-.436f,-.498f,-.560f})
                    Piece(antique,x,yy,.166f,.013f,.013f,.009f,.004f);
                foreach(float edge in new[]{-1f,1f}) {
                    float y=-.399f+.169f*edge;
                    Piece(antique,.323f*s,y,0,.121f,.126f,.312f,.052f,4);
                    Piece(brass,.318f*s,y,.156f,.018f,.018f,.009f,.004f);
                    Piece(strap,.242f*s,-.627f,.073f*edge,.075f,.016f,.062f,.007f);
                }
                Piece(antique,.112f*s,-.17f,0,.090f,.030f,.065f,.013f);
                Piece(antique,.112f*s,-.134f,0,.042f,.082f,.042f,.017f);
                Piece(brass,.112f*s,-.103f,0,.054f,.026f,.055f,.012f);
                Piece(antique,.112f*s,-.130f,.024f,.014f,.014f,.010f,.005f);
            }
            Part(strap).Roll(.024f,new Vector3(-.112f,-.108f,0),new Vector3(-.112f,-.073f,0),
                new Vector3(-.107f,-.039f,0),new Vector3(-.091f,-.019f,0),new Vector3(-.067f,-.009f,0),
                new Vector3(0,0,0),new Vector3(.067f,-.009f,0),new Vector3(.091f,-.019f,0),
                new Vector3(.107f,-.039f,0),new Vector3(.112f,-.073f,0),new Vector3(.112f,-.108f,0));
            void Cord(Vector3 a,Vector3 b) =>
                Part(strap).Shell((a+b)*.5f,new Vector3(.016f,.012f,Vector3.Distance(a,b)+.009f),
                    .005f,Quaternion.FromToRotation(Vector3.forward,b-a),2);
            var tie=new Vector3(.086f,-.149f,.102f);
            Cord(new Vector3(.111f,-.126f,.015f),tie);
            Cord(tie,new Vector3(.068f,-.170f,.171f));
            var hang=Quaternion.Euler(0,0,-12);
            var anchor=new Vector3(.068f,-.170f,.171f);
            void Ticket(Material m,float x,float y,float z,float w,float h,float depth)=>
                Part(m).Shell(anchor+hang*new Vector3(x,y,z),new Vector3(w,h,depth),.005f,hang,2);
            Ticket(strap,0,-.03f,0,.016f,.085f,.014f);
            Ticket(paper,0,-.119f,.006f,.117f,.154f,.014f);
            Ticket(antique,0,-.058f,.014f,.021f,.020f,.006f);
            Ticket(enamel,0,-.093f,.015f,.117f,.038f,.008f);
            for(int i=0;i<6;i++)Ticket(ink,-.040f+i*.016f,-.162f,.015f,(i%3==0?.012f:.006f),.034f,.006f);
            foreach(var pair in parts) {
                var go=new GameObject("Leather case / "+pair.Key.name);
                go.transform.SetParent(caseGrip,false);
                var mesh=pair.Value.Finish("L04 leather and fittings");
                kitMeshes.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>();
                Dress(go,pair.Key,true);
            }
        }
        // A rotating set of actual flag pins. Their footpoints follow the globe's
        // longitude, with the printed side facing the observer as on a map display.
        readonly List<Transform> atlasPins34=new List<Transform>();
        readonly List<Vector3> atlasZones34=new List<Vector3>();

        void MarkSectors34()
        {
            var porcelain=Glow(new Color32(211,233,251,255),new Color(.72f,.91f,1f),.61f);
            var cobalt=Glow(new Color32(13,59,236,255),new Color(.014f,.125f,1f),1.01f);
            var edge=Lit(new Color32(9,28,73,255),.3f,.11f);
            void Ring(int amount,float latitude,float phase) {
                for(int i=0;i<amount;i++) {
                    var q=Quaternion.Euler(-latitude,phase+360f*i/amount,0);
                    var pin=Station("Blue command marker",Atlas34);
                    atlasPins34.Add(pin);atlasZones34.Add(q*Vector3.forward);
                    void Tab(string label,Material colour,float x,float y,float z,float w,float h,float depth) =>
                        Box(label,new Vector3(x,y,z),new Vector3(w,h,depth),colour,pin,false);
                    // The pin stem ends at the surface. The flag is lifted slightly
                    // toward the eye to clear the sphere below the equator.
                    Tab("Stem",porcelain,0,.002f,.025f,.010f,.012f,.056f);
                    Tab("Pin",porcelain,0,.067f,.051f,.0095f,.14f,.011f);
                    Tab("Hem",edge,-.051f,.096f,.047f,.112f,.082f,.012f);
                    Tab("Field",cobalt,-.051f,.096f,.055f,.099f,.068f,.011f);
                    Tab("Piping",porcelain,-.051f,.122f,.064f,.098f,.01f,.005f);
                    var badge=Box("Insignia",new Vector3(-.052f,.092f,.064f),new Vector3(.029f,.029f,.006f),porcelain,pin,false);
                    badge.transform.localRotation=Quaternion.Euler(0,0,45);
                }
            }
            Ring(5,43f,18f); Ring(7,8f,0f); Ring(5,-26f,32f); Ring(2,-56f,-5f);
        }

        void AimPins34(float t)
        {
            Vector3 eye=cam.transform.localPosition;
            for(int i=0;i<atlasPins34.Count;i++) {
                var pin=atlasPins34[i];
                Vector3 normal=globe34.localRotation*atlasZones34[i];
                Vector3 p=Atlas34+normal*.343f;
                Vector3 toward=(eye-p).normalized;
                float dot=Vector3.Dot(toward,normal);
                bool present=dot>.14f;
                if(pin.gameObject.activeSelf!=present)pin.gameObject.SetActive(present);
                if(!present)continue;
                pin.localPosition=p;
                pin.localRotation=Quaternion.LookRotation(toward,Vector3.up)*Quaternion.Euler(0,9f*Mathf.Sin(2.4f*t+.86f*i),0);
                pin.localScale=Vector3.one*Rise34(dot,.14f,.49f);
            }
        }

        void TravelAct34(float t,float dt)
        {
            float claim=Cue34(1),offer=Cue34(2),order=Cue34(3),fare=Cue34(4);
            var r=ez.Rig;
            float stretch=Beat34(t,-.50f,.44f,claim-.51f,claim+.16f);
            float triumph=Beat34(t,.65f,1.41f,claim-.41f,claim+.19f);
            float sector=Beat34(t,claim-.47f,claim+.32f,claim+1.23f,claim+2.01f);
            float mine=Beat34(t,claim+1.16f,claim+2.36f,offer-.43f,offer+.20f);
            float victory=Beat34(t,End34(1)-1.21f,End34(1)-.79f,End34(1)-.58f,End34(1)-.17f);
            float listen=Beat34(t,offer-.16f,offer+.45f,order-.27f,order+.34f);
            float brow=Beat34(t,offer+.88f,offer+1.37f,order-.53f,order+.01f);
            float point=Beat34(t,order-.24f,order+.23f,fare-.57f,fare-.14f);
            float crush=Beat34(t,order+.49f,order+.94f,fare-.53f,fare-.11f);
            float turn=Rise34(t,fare-.42f,fare+.05f);
            float rant=Beat34(t,fare+.02f,fare+.61f,End34(4)-.2f,End34(4)+.44f);
            float accent=Beat34(t,End34(4)-1.23f,End34(4)-.77f,End34(4)-.52f,End34(4)-.13f);
            float orbit=Rise34(t,-scene.preroll,claim+.61f);
            var rot=Quaternion.Euler(-8.5f+2.7f*point,44f-56f*orbit-2.85f*t,0f);
            globe34.localRotation=rot;
            float pulse=.80f+.13f*Mathf.Sin(3.21f*t)+.18f*point;
            tableGlow34.intensity=.59f+.11f*pulse;
            var target=transform.TransformPoint(Atlas34+new Vector3(.012f,.211f,.104f));
            var sight=transform.TransformPoint(new Vector3(.04f,2.41f,3.54f));
            sight=Vector3.Lerp(sight,target,sector+.86f*point);
            // Let the first look find the clerk. Deliver the outburst in three-quarter,
            // keeping both eyes above the globe and visible beneath the hat.
            sight=Vector3.Lerp(sight,SkHeadWorld+Vector3.up*.156f,listen*.88f);
            var towardClerk=transform.TransformPoint(new Vector3(.66f,1.98f,2.38f));
            sight=Vector3.Lerp(sight,towardClerk,turn);
            General34(t,dt,14f+9f*listen+8f*turn, 1f-6f*triumph+9f*sector-5f*mine+6.6f*point+3.1f*rant,
                -2f*sector+2f*listen, -2f*mine+6f*listen+4f*turn,
                1.6f+4f*stretch+4f*mine+3.1f*accent,.036f+.037f*sector+.016f*point+.032f*accent,
                sight,-5f*triumph-6f*victory-1.6f*point+1.8f*accent-1.8f*turn, -4f*mine+8f*brow-3f*rant);

            var left=Vector3.Lerp(r.Local(-.57f,1.286f,.046f),r.Local(-.878f,1.88f,.229f),stretch);
            left=Vector3.Lerp(left,r.Local(-.554f,1.787f,.326f),mine);
            var right=Vector3.Lerp(r.Local(.624f,1.52f,.231f),r.Local(.902f,1.91f,.208f),stretch);
            right=Vector3.Lerp(right,r.Local(.556f,1.943f,.546f),sector);
            right=Vector3.Lerp(right,r.Local(.552f,1.923f+.234f*victory,.302f),mine);
            right=Vector3.Lerp(right,r.Local(.523f,1.337f,.168f),listen);
            right=Vector3.Lerp(right,r.Local(.432f,1.991f-.126f*crush,.522f),point);
            right=Vector3.Lerp(right,r.Local(.781f,1.867f+.195f*accent,.493f),rant);
            Hand34(false,left,.11f+.84f*stretch);
            Hand34(true,right,.13f+.84f*stretch-.12f*rant,Mathf.Max(sector,point)*(1f-crush),target);

            var skRig=sk.Rig;
            float up=Beat34(t,offer-.36f,offer+.39f,order+.18f,order+.86f);
            float consult=Beat34(t,offer-.97f,offer-.61f,offer+.15f,offer+.68f);
            float nod=Beat34(t,End34(2)-.58f,End34(2)-.36f,End34(2)-.32f,End34(2)-.09f);
            float flinch=Beat34(t,fare+.41f,fare+.69f,End34(4)-.39f,End34(4)+.23f);
            float recoil=Beat34(t,End34(4)-.87f,End34(4)-.63f,End34(4)-.59f,End34(4)-.27f);
            float retreat=Rise34(t,End34(4)-.11f,End34(4)+.31f);
            float blink=Beat34(t,offer+1.04f,offer+1.12f,offer+1.15f,offer+1.25f)
                +Beat34(t,fare+.58f,fare+.64f,fare+.77f,fare+.86f);
            var eyes=Vector3.Lerp(r.Head.position,skRig.Local(.01f,.688f,.69f),Mathf.Max(consult,retreat));
            SkMood mood=t<offer-.3f?SkMood.Neutral:t<order-.33f?SkMood.Confused:
                t<fare+.47f?SkMood.Worried:t<End34(4)+.09f?SkMood.Scared:SkMood.Suspicious;
            Corporal34(t,dt,-27f+9f*up,2.5f+6f*consult-8.5f*flinch+6f*retreat-3f*recoil,
                -5.8f*up+6f*retreat+2.3f*flinch,6f*nod+5f*retreat-4f*recoil,
                .048f*flinch+.019f*retreat,eyes,mood,blink);
            // The same contact geometry as the Corporal's return flight.
            // Work from the two actual grip webs, including at the peak of the lift.
            var center=skRig.Local(0f,.47f+.108f*up-.038f*flinch-.014f*retreat+.005f*Mathf.Sin(2.5f*t),
                .293f+.023f*up-.021f*flinch);
            pass34.position=center;
            pass34.localRotation=Quaternion.Euler(-8f+4f*up-4f*retreat,-27f+10f*up,-2f-4f*up+6f*recoil);
            GripPass34();
        }

        void TravelCamera34(float t)
        {
            float claim=Cue34(1),offer=Cue34(2),order=Cue34(3),fare=Cue34(4);
            // All angles retain the hat brim, transmitter, ticket and orbital projection.
            // A shallow turn keeps the larger foreground globe below the faces.
            void Dolly(string name,float a,float b,Vector3 start,Vector3 finish,
                Vector3 lookA,Vector3 lookB,float wide,float tight) {
                float u=Glide34(t,a,b);
                Vector3 eye=Vector3.Lerp(start,finish,u);
                if(alternate34) eye+=new Vector3(.075f,.037f,.098f);
                Shot34(name,eye,Vector3.Lerp(lookA,lookB,u),Mathf.Lerp(wide,tight,u),Vector3.Distance(eye,EZ4+Vector3.up*2f));
            }
            if(t<claim-.15f)
                Dolly("domination",-scene.preroll,claim-.15f,
                    new Vector3(-.409f,2.238f,4.76f),new Vector3(.135f,2.019f,4.545f),
                    new Vector3(.04f,1.564f,.546f),new Vector3(.043f,1.58f,.578f),35f,34.3f);
            else if(t<claim+1.62f)
                Dolly("last sector",claim-.15f,claim+1.62f,
                    new Vector3(-.273f,2.084f,4.088f),new Vector3(.087f,1.84f,4.024f),
                    new Vector3(.094f,1.621f,.588f),new Vector3(.128f,1.635f,.568f),35.06f,34.46f);
            else if(t<offer-.13f)
                Dolly("mine",claim+1.62f,offer-.13f,
                    new Vector3(-.718f,1.47f,4.266f),new Vector3(-.481f,1.313f,4.063f),
                    new Vector3(.102f,1.62f,.534f),new Vector3(.123f,1.678f,.517f),34.86f,34.46f);
            else if(t<order-.10f)
                Dolly("itinerary",offer-.13f,order-.10f,
                    new Vector3(.454f,1.91f,4.263f),new Vector3(.619f,1.779f,4.04f),
                    new Vector3(.105f,1.589f,.617f),new Vector3(.123f,1.593f,.636f),35.06f,34.46f);
            else if(t<fare-.14f)
                Dolly("crush the fort",order-.10f,fare-.14f,
                    new Vector3(-.133f,1.492f,4.333f),new Vector3(-.491f,1.597f,4.124f),
                    new Vector3(.103f,1.604f,.588f),new Vector3(.104f,1.633f,.551f),35.06f,34.46f);
            else
                Dolly("economy",fare-.14f,scene.length+scene.tail,
                    new Vector3(.526f,1.997f,4.625f),new Vector3(.008f,1.836f,4.476f),
                    new Vector3(.062f,1.526f,.613f),new Vector3(.058f,1.551f,.579f),34.5f,34.3f);
            AimPins34(t);
        }

        void TravelSound34(float t)
        {
            Accent34(t,Cue34(1)-.08f,"Sfx/sd_radar_ping_a",-20f,1.13f,"last sector");
            Accent34(t,Cue34(2)-.54f,"Sfx/oz_arrivals_chime",-16f,1f,"boarding",true);
            Accent34(t,Cue34(2)-.09f,"Sfx/SoundV3/s3_ui_paper_slide_b",-15f,.95f,"ticket");
            Accent34(t,Cue34(3)+.64f,"Sfx/sd_robot_servo_c",-20f,.90f,"fort",true);
            Accent34(t,End34(4)-.66f,"Sfx/SoundV3/s3_ui_paper_back_a",-16f,.98f,"economy");
        }
    }
}
