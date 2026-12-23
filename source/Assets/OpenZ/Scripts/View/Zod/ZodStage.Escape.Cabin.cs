// OpenZ (GPL-3.0). The two-seat cabin and the guidance override.
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        Transform EscapeRoot(string label,Transform parent,Vector3 position)
        {
            var t=new GameObject(label) { layer = Layer }.transform;
            t.SetParent(parent,false); t.localPosition=position;
            return t;
        }

        // Chamfered metal face with a bevel catching the key light. Reuse
        // the same small mesh for every instrument, switch and raised bezel.
        static Mesh EscapeCaseMesh()
        {
            Vector2[] edge={new Vector2(-.42f,-.5f),new Vector2(.42f,-.5f),
                new Vector2(.5f,-.42f),new Vector2(.5f,.42f),new Vector2(.42f,.5f),
                new Vector2(-.42f,.5f),new Vector2(-.5f,.42f),new Vector2(-.5f,-.42f)};
            var v=new System.Collections.Generic.List<Vector3>(132);
            var f=new System.Collections.Generic.List<int>(228);
            Vector3 Pin(int i,int r)
            {
                var point=edge[i%8]*(r==0 || r==3 ? .942f : 1f);
                return new Vector3(point.x,point.y,r==0 ? -.5f : r==1 ? -.418f : r==2 ? .418f : .5f);
            }
            void Tri(Vector3 a,Vector3 b,Vector3 c)
            {
                int i=v.Count; v.Add(a);v.Add(b);v.Add(c);
                f.Add(i);f.Add(i+1);f.Add(i+2);
            }
            for(int i=0;i<8;i++)
            {
                for(int r=0;r<3;r++)
                {
                    Tri(Pin(i,r),Pin(i+1,r),Pin(i+1,r+1));
                    Tri(Pin(i,r),Pin(i+1,r+1),Pin(i,r+1));
                }
                Tri(new Vector3(0,0,.5f),Pin(i,3),Pin(i+1,3));
                Tri(new Vector3(0,0,-.5f),Pin(i+1,0),Pin(i,0));
            }
            var m=new Mesh { name="Flight panel blank" };
            m.SetVertices(v);m.SetTriangles(f,0);m.RecalculateNormals();
            return m;
        }

        MeshRenderer EscapePiece(Transform parent,string label,Vector3 p,Vector3 size,Material mat,
            float angle=0f, Mesh mesh=null)
        {
            var t=EscapeRoot(label,parent,p);
            t.localScale=size;
            if(angle!=0f) t.localRotation=Quaternion.AngleAxis(angle,Vector3.forward);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh?mesh:escapeBoxMesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            Dress(t.gameObject,mat,false);
            return r;
        }

        static readonly Vector3 FlightOrigin = new Vector3(32f,0,0);
        static readonly Vector3 AutoKey = new Vector3(.118f,1.121f,.426f);
        readonly System.Collections.Generic.List<Object> flightOwned = new System.Collections.Generic.List<Object>();
        Transform escapeCabin,flightSwitch,flightStick;
        Mesh escapeBoxMesh;
        Material escapeHull,escapeGrey,escapeSteel,escapePad,escapeGold;
        Material escapeAmber,escapeMint,escapeFaint;
        Material flightIvory,flightSeat,flightVinyl,flightDark,flightRuby;
        Renderer flightPilot,flightAuto,flightLamp;
        Light flightGlow,flightGlass;

        Material FlightMat(Material m)
        {
            flightOwned.Add(m);
            return m;
        }
        Transform FlightPart(DiscoMesh shape, string label)
        {
            var tr=shape.Finish(escapeCabin,label);
            var mesh=tr.GetComponent<MeshFilter>().sharedMesh;
            discoOwned.Remove(mesh); flightOwned.Add(mesh);
            return tr;
        }
        Light FlightLamp(string label, Vector3 p, Color c, float power, float radius)
        {
            var l=AddLight(label,LightType.Point,FlightOrigin+p,FlightOrigin+p,c,power,radius);
            l.cullingMask=1<<Layer;
            l.transform.SetParent(escapeCabin,true);
            return l;
        }

        // Match the ribbed pressure shell, inset work lights and receding hatch of the L10 cabin.
        void CabinArc()
        {
            var m=new DiscoMesh(this);
            const int count=20;
            var centre=new Vector3(0,1.252f,0);
            for (int i=0;i<count;i++)
            {
                var a=Quaternion.AngleAxis(i*(360f/count),Vector3.forward);
                m.At(centre,a);
                m.Block(escapeHull,0,1.566f,-1.34f,.526f,.157f,5.48f);
                for(int j=0;j<5;j++)
                {
                    float z=.602f-1.11f*j;
                    m.Block(escapePad,0,1.469f,z,.48f,.128f,.116f);
                    m.Block(escapeGrey,0,1.421f,z,.46f,.051f,.149f);
                    m.Block(escapeSteel,0,1.401f,z+.061f,.443f,.039f,.013f);
                    m.Block(escapeGrey,0,1.493f,z-.549f,.448f,.093f,.871f,.039f);
                    if (i==2||i==18||i==0)
                    {
                        m.Block(escapePad,0,1.434f,z-.55f,.34f,.061f,.794f);
                        for (int k=0;k<8;k++)
                            m.Block(i==0 && j%2==0?escapeGrey:flightIvory,0,1.401f,z-.876f+.093f*k,.249f,.016f,.076f);
                    }
                    else if (i==5||i==15 || i==4||i==16)
                    {
                        m.Block(escapeHull,0,1.421f,z-.574f,.374f,.111f,.763f,.037f);
                        m.Block(escapePad,0,1.36f,z-.574f,.311f,.047f,.661f);
                        if(i==5 || i==15)
                        {
                            m.Block(flightIvory,0,1.332f,z-.709f,.155f,.032f,.275f);
                            for(int k=0;k<4;k++)
                                m.Block(k==0?flightRuby:k==1?escapeAmber:escapeSteel,.133f-.081f*k,1.33f,z-.418f,.041f,.029f,.092f);
                        }
                        else for(int k=0;k<5;k++) m.Block(escapeGrey,-.111f+.055f*k,1.344f,z-.53f,.026f,.035f,.43f);
                    }
                }
            }
            m.At(Vector3.zero,Quaternion.identity);
            m.Block(escapePad,0,1.242f,-3.96f,4f,3.54f,.146f);
            m.Block(escapeGrey,0,1.269f,-3.81f,2.184f,2.469f,.195f,.43f);
            m.Block(escapeHull,0,1.282f,-3.716f,1.855f,2.292f,.083f,.313f);
            m.Block(escapeSteel,0,1.31f,-3.642f,1.464f,2.184f,.115f,.271f);
            m.Block(escapePad,0,1.31f,-3.578f,1.392f,2.127f,.065f,.247f);
            m.Block(escapeGrey,0,1.31f,-3.533f,1.257f,2.048f,.047f,.206f);
            m.Block(escapeHull,0,.834f,-3.504f,1.034f,.753f,.068f,.157f);
            m.Block(escapePad,0,1.678f,-3.491f,.593f,.568f,.108f,.08f);
            m.Block(escapeSteel,0,1.678f,-3.427f,.513f,.494f,.072f,.058f);
            m.Block(flightDark,0,1.678f,-3.364f,.407f,.39f,.102f,.063f);
            m.Block(escapeGrey,0,1.678f,-3.308f,.351f,.337f,.035f,.043f);
            m.Block(escapeHull,0,1.68f,-3.279f,.255f,.252f,.063f,.034f);
            m.Block(escapePad,0,1.676f,-3.24f,.179f,.19f,.048f,.031f);
            for(int i=-1;i<=1;i+=2)
            {
                m.Block(escapeHull,.479f*i,1.673f,-3.491f,.152f,1.067f,.061f,.063f);
                for(int j=0;j<4;j++) m.Block(escapeSteel,.479f*i,1.457f+.123f*j,-3.457f,.104f,.044f,.021f,.005f);
                m.Block(escapePad,.492f*i,1.32f,-3.447f,.1f,.075f,.024f);
                m.Dial(escapeAmber,.491f*i,1.328f,-3.424f,.021f,.018f);
            }
            m.Block(escapePad,0,2.538f,-3.628f,.717f,.183f,.237f,.032f);
            m.Block(flightIvory,0,2.526f,-3.494f,.562f,.078f,.044f,.017f);
            for (int i=-1;i<=1;i+=2)
            {
                m.Block(escapePad,i*.85f,1.621f,-3.565f,.164f,.443f,.131f,.027f);
                for (int j=0;j<3;j++)
                    m.Dial(j==2?flightRuby:j==1?flightIvory:escapeAmber,i*.85f,1.49f+.121f*j,-3.489f,.027f,.037f);
                m.Block(escapePad,i*1.193f,.649f,-1.18f,.346f,.784f,4.145f,.086f);
            }
            FlightPart(m,"Passenger compartment and rear airlock");
        }

        void FlightSeats()
        {
            var m=new DiscoMesh(this);
            for(int i=-1;i<=1;i+=2)
            {
                float x=.608f*i;
                float high=i>0?0f:.055f;
                m.At(new Vector3(x,high,-.352f),Quaternion.Euler(0,-6f*i,0));
                m.Block(escapePad,0,1.18f,-.062f,.819f,1.485f,.291f,.123f);
                m.Block(flightVinyl,0,1.241f,.021f,.776f,1.17f,.232f,.114f);
                m.Block(flightSeat,0,1.255f,.122f,.676f,.725f,.145f,.071f);
                m.Block(flightVinyl,0,1.774f,0,.616f,.412f,.32f,.084f);
                m.Block(flightSeat,0,1.777f,.083f,.55f,.36f,.199f,.073f);
                for(int j=-1;j<=1;j+=2)
                {
                    m.Block(escapePad,.313f*j,1.164f,.142f,.081f,.675f,.124f,.033f);
                    m.Block(escapeGrey,.33f*j,1.382f,.19f,.095f,.182f,.039f,.017f);
                }
                m.At(Vector3.zero,Quaternion.identity);
                m.Block(escapeHull,i*.978f,.842f,.45f,.29f,.426f,1.383f,.044f);
                m.Block(escapePad,i*.978f,1.028f,.42f,.244f,.109f,1.372f,.019f);
                m.Block(escapeGrey,i*.977f,.939f,1.028f,.223f,.217f,.486f,.033f);
                m.Block(escapePad,i*.977f,1.063f,1.01f,.191f,.082f,.386f,.017f);
                m.Block(flightVinyl,.612f*i,.67f+high,.147f,.708f,.241f,.693f,.084f);
                m.Block(flightSeat,.612f*i,.754f+high,.129f,.645f,.121f,.583f,.05f);
                m.Block(escapePad,.612f*i,.598f,.776f,.723f,.502f,.599f,.062f);
                for (int j=0;j<3;j++)
                    m.Block(j==0?escapeMint:escapeGrey,i*.979f,1.108f,.934f+.083f*j,.11f,.017f,.039f);
            }
            FlightPart(m,"Burnt orange flight seats and armrests");

            // The stick stays with Brad before and after the change in flight mode.
            var joy=new DiscoMesh(this);
            joy.At(Vector3.zero,Quaternion.Euler(-90,0,0));
            joy.Dial(escapePad,0,0,-.077f,.133f,.144f);
            joy.Dial(escapeGrey,0,0,.061f,.093f,.044f);
            joy.Dial(escapeSteel,0,0,.099f,.038f,.143f);
            joy.Dial(flightDark,0,0,.207f,.05f,.223f);
            for (int j=0;j<4;j++) joy.Dial(escapePad,0,0,.224f+.044f*j,.054f,.022f);
            joy.Dial(escapeGrey,0,0,.407f,.062f,.056f);
            joy.Dial(flightRuby,0,0,.459f,.027f,.023f);
            flightStick=FlightPart(joy,"Starboard flight stick");
            flightStick.localPosition=new Vector3(-.669f,.927f,.501f);
        }

        void PilotConsole()
        {
            var m=new DiscoMesh(this);
            m.Block(escapeHull,0,.651f,.612f,.503f,.748f,1.08f,.062f);
            m.Block(escapeGrey,0,.965f,.688f,.468f,.138f,1.088f,.024f);
            m.Block(escapePad,0,1.025f,.689f,.435f,.07f,.997f,.019f);
            for (int i=-1;i<=1;i+=2)
            {
                m.Block(escapeSteel,.227f*i,1.036f,.736f,.024f,.037f,1.025f,.009f);
                m.Block(escapeGrey,.212f*i,.927f,1.162f,.072f,.206f,.264f,.027f);
            }
            // Keyboard uses the red/amber matrix and wide space bar of the original flight deck.
            m.At(new Vector3(0,1.071f,.934f),Quaternion.Euler(-83,0,0));
            m.Block(escapePad,0,0,0,.431f,.413f,.054f,.033f);
            for (int j=0;j<4;j++)
            for (int i=0;i<8;i++)
            {
                if(j==0&&i>1&&i<6) continue;
                float col=(i-3.5f)*.048f;
                float row=(j-1.5f)*.086f;
                int id=(i*17+j*11)%7;
                m.Block(id==0?escapeAmber:id<=3?flightRuby:flightVinyl,col,row,.028f,.039f,.065f,.026f,.006f);
            }
            m.Block(escapeGold,0,-.129f,.028f,.182f,.065f,.026f,.009f);
            m.At(Vector3.zero,Quaternion.identity);
            m.Block(escapeGrey,AutoKey.x,1.066f,AutoKey.z,.17f,.057f,.205f,.018f);
            m.Block(flightDark,AutoKey.x,1.082f,AutoKey.z,.143f,.053f,.177f,.009f);
            m.Block(escapeGrey,-.093f,1.068f,AutoKey.z,.186f,.046f,.213f,.011f);
            for (int j=0;j<5;j++)
               m.Block(flightDark,-.099f,1.093f,.351f+j*.037f,.149f,.02f,.017f);
            // Slanted annunciator just ahead of the switch. Letters face the reverse cockpit camera.
            var p=new Vector3(-.031f,1.182f,.25f);
            var tilt=Quaternion.Euler(-24,0,0);
            m.At(p,tilt);
            m.Block(escapeHull,0,-.018f,0,.383f,.24f,.131f,.034f);
            m.Block(escapeSteel,0,.012f,.056f,.338f,.132f,.041f,.018f);
            m.Block(flightDark,0,.012f,.082f,.313f,.113f,.018f,.012f);
            for(int i=0;i<2;i++) m.Dial(escapePad,(i==0?-.109f:.109f),-.084f,.064f,.021f,.017f);
            FlightPart(m,"Comms and guidance computer");
            var letters=new DiscoMesh(this);
            string[] glyphs={"01110/10001/10001/11111/10001/10001/10001",
                "10001/10001/10001/10001/10001/10001/01110",
                "11111/00100/00100/00100/00100/00100/00100",
                "01110/10001/10001/10001/10001/10001/01110"};
            for (int i=0;i<4;i++)
            for (int row=0;row<7;row++)
            for (int col=0;col<5;col++)
            {
                if(glyphs[i][row*6+col]!='1')continue;
                letters.Block(escapeAmber,.124f-i*.069f-col*.0106f,.046f-row*.0116f,.094f,.0107f,.0117f,.005f);
            }
            var display=FlightPart(letters,"AUTO");
            display.SetLocalPositionAndRotation(p,tilt);
            flightAuto=display.GetComponent<Renderer>();
            flightPilot=EscapePiece(escapeCabin,"Manual",p+tilt*new Vector3(-.109f,-.084f,.083f),new Vector3(.026f,.017f,.009f),escapeMint);
            flightLamp=EscapePiece(escapeCabin,"Guidance",p+tilt*new Vector3(.109f,-.084f,.083f),new Vector3(.026f,.017f,.009f),escapeFaint);
            flightLamp.transform.localRotation=flightPilot.transform.localRotation=tilt;
            var key=EscapePiece(escapeCabin,"Engage automatic flight",AutoKey,new Vector3(.126f,.046f,.144f),escapeGold);
            flightSwitch=key.transform;
        }

        void CockpitView()
        {
            escapeBoxMesh=EscapeCaseMesh();
            escapeCabin=EscapeRoot("Shuttle flight deck",transform,FlightOrigin);
            escapeHull=FlightMat(Lit(new Color32(47,54,57,255),.54f,.53f));
            escapeGrey=FlightMat(Lit(new Color32(79,87,89,255),.43f,.51f));
            escapeSteel=FlightMat(Lit(new Color32(135,141,136,255),.58f,.63f));
            escapePad=FlightMat(Lit(new Color32(33,38,43,255),.36f,.18f));
            escapeFaint=FlightMat(Lit(new Color32(81,28,12,255),.54f,.14f));
            escapeGold=FlightMat(Lit(new Color32(229,143,45,255),.56f,.31f));
            escapeMint=FlightMat(Glow(new Color32(9,65,58,255),new Color(.066f,.89f,.52f),2.1f));
            escapeAmber=FlightMat(Glow(new Color32(133,76,15,255),new Color(1f,.357f,.034f),2.21f));
            flightIvory=FlightMat(Glow(new Color32(182,185,173,255),new Color(1,.944f,.779f),1.944f));
            flightRuby=FlightMat(Glow(new Color32(135,28,12,255),new Color(.685f,.044f,.017f),.88f));
            flightSeat=FlightMat(Lit(new Color32(139,70,42,255),.314f,.086f));
            flightVinyl=FlightMat(Lit(new Color32(77,40,28,255),.395f,.13f));
            flightDark=FlightMat(Lit(new Color32(12,17,20,255),.63f,.28f));
            CabinArc();
            FlightSeats();
            PilotConsole();
            FlightLamp("Hatch downlight",new Vector3(0,2.38f,-2.14f),new Color(1,.909f,.726f),1.807f,3.38f);
            FlightLamp("Cabin rim",new Vector3(-.38f,2.471f,-.862f),new Color(.542f,.738f,1f),3.41f,3.098f);
            FlightLamp("Pilot light",new Vector3(-1.11f,2.247f,1.512f),new Color(1f,.857f,.71f),5.24f,4.72f);
            FlightLamp("Window fill",new Vector3(1.307f,1.884f,1.722f),new Color(.664f,.836f,1),3.988f,4.77f);
            flightGlass=FlightLamp("Fort reflection",new Vector3(.822f,1.288f,1.442f),new Color(1,.377f,.112f),1.84f,4.98f);
            flightGlow=FlightLamp("Guidance bounce",new Vector3(-.011f,1.35f,.671f),new Color(.276f,.868f,1),.29f,1.14f);
        }
    }
}
