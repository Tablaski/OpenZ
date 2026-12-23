using System;
using UnityEngine;
using UnityEngine.Rendering;
using OpenZ.View;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        bool passportDesk;
        GameObject officer;
        Transform caseGrip, document;
        Transform clerkHead;
        Vector3 ClerkEyes => officer.transform.TransformPoint(new Vector3(.008f,1.57f,-.143f));
        Animator[] queue;
        float clerkStamp;
        bool stamped;
        GameObject seal;
        float lastAt = -1;
        Material ink, enamel, brass, strip, alloy, amber, slate, paper;
        const float CounterY = 1.005f;
        const float PaperH = .019f;

        internal static OzEvilStage CreateCustoms(Transform owner, ZGame level, bool gift=false, bool security=false, bool outbound=false)
        {
            var obj = new GameObject("L01 | arrivals hall");
            var set = obj.AddComponent<OzEvilStage>();
            set.passportDesk = true;
            obj.transform.SetParent(owner,true);
            obj.transform.position = Origin;
            try
            {
                set.Layer = ZodStage.ResolveLayer();
                obj.layer = set.Layer;
                set.BoardLevel = "L01";
                set.BuildCamera();
                set.BuildEvilZod();
                set.BuildSidekick();
                if (!set.HasEvilZod || !set.HasSidekick) throw new InvalidOperationException("Missing arrivals cast");
                set.GunHidden();
                set.CustomsSet(level,gift,security,outbound);
                set.CustomsLights();
                set.sfxA = set.NewSource(30);
                set.sfxB = set.NewSource(31);
                foreach (var t in obj.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = set.Layer;
                foreach (var r in obj.GetComponentsInChildren<Renderer>(true))
                {
                    r.renderingLayerMask = LightMask;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                }
                set.ResetEvilZod(new Vector3(.259f,0,-.08f));
                set.ResetSidekick(new Vector3(1.48f,0,.37f),true);
                set.ezYaw = set.ezYawGoal = -49f;
                set.skYaw = set.skYawGoal = -56f;
                set.ezR = HandMode.Side;
                set.ezL = HandMode.Hip;
                set.skLook = SkLook.Cam;
                set.skMood = SkMood.Neutral;
                return set;
            }
            catch { Destroy(obj); throw; }
        }

                                                                                                           
        Transform Station(string title, Vector3 pos, float yaw = 0)
        {
            var t = new GameObject(title).transform;
            t.SetParent(transform,false);
            t.localPosition = pos; t.localRotation = Quaternion.Euler(0,yaw,0);
            return t;
        }
        void Panel(string name, Transform parent, float x,float y,float z,float w,float h,float d, Material surface)
        {
            Box(name,new Vector3(x,y,z),new Vector3(w,h,d),surface,parent);
        }
        void CustomsSet(ZGame level,bool gift,bool security,bool outbound)
        {
            ink = Lit(new Color32(23,28,37,255),.3f,.28f);
            enamel = Lit(new Color32(43,75,87,255),.4f,.35f);
            slate = Lit(new Color32(64,68,70,255),.26f,.12f);
            brass = Lit(new Color32(228,159,62,255),.47f,.4f);
            alloy = Lit(new Color32(144,155,158,255),.51f,.54f);
            paper = Lit(new Color32(226,216,185,255),.12f,0);
            strip = Glow(new Color32(120,199,210,255),new Color(.38f,.76f,.85f),1.25f);
            amber = Glow(new Color32(242,144,36,255), new Color(1f,.33f,.04f),1.45f);
            var hall = Station("Departure tubes",Vector3.zero);
            Panel("Floor",hall,3,-.11f,0,20,.2f,14,ink);
            for (int i=-4; i<8;i++)
            {
                Panel("Steel tile",hall,3,-.022f,i+.5f,17,.04f,.985f,slate);
                Panel("Dintel",hall,i*1.35f,2.4f,-4.32f,1.315f,5,.12f,enamel);
                Panel("Recess",hall,i*1.35f,2.75f,-4.23f,1.1f,2,.095f,ink);
                Panel("Frosted landing bay",hall,i*1.35f,2.75f,-4.16f,1.01f,1.88f,.055f,strip);
                Panel("Venetian",hall,i*1.35f,3.05f,-4.11f,1.05f,.085f,.1f,slate);
            }
            Panel("Dado",hall,0,1.49f,-4.21f,13,.13f,.19f,brass);
            Panel("Booth wall",hall,-3.3f,2,0,.16f,5,16,slate);
            Panel("South concourse",hall,3f,2,5.51f,17,5f,.14f,enamel);
            Panel("Ceiling",hall,3f,4.14f,0f,17,.15f,12f,slate);
            for (int i=0;i<5;i++)
            {
                float zz=1.27f+.93f*i;
                Panel("Wall rib",hall,-3.14f,2.1f,zz,.19f,4.2f,.09f,ink);
                Panel("Bay",hall,-3.17f,2.3f,zz+.46f,.11f,1.56f,.71f,enamel);
                Panel("Guide light",hall,-3.097f,2.95f,zz+.46f,.024f,.046f,.54f,strip);
            }
            // Illuminated gate number faces the approaching line, along +X.
            Panel("Gate sign",hall,-.41f,3.027f,-.58f,.19f,.44f,2.33f,ink);
            var go=Glow(new Color32(123,255,170,255),new Color(.14f,.95f,.41f),1.2f);
            for (int i=0;i<3;i++)
                Panel("Indicator",hall,-.303f,3.028f,-.01f+.15f*i,.026f,.055f,.10f,go);
            foreach (float zz in new[]{-1.355f,-1.207f,-.996f})
                Panel("Gate numeral",hall,-.301f,3.03f,zz,.024f,.246f,.041f,amber);
            foreach (float yy in new[]{2.898f,3.163f})
                Panel("Gate numeral",hall,-.301f,yy,-1.281f,.024f,.036f,.156f,amber);
            Panel("Routing stripe",hall,-3.15f,1.2f,0,.2f,.25f,11,brass);
            Panel("Booth",hall,-1.62f,.23f,-.63f,2.05f,.455f,2.72f,ink);
            Panel("Counter face",hall,-.61f,.48f,-.57f,.44f,.98f,2.39f,enamel);
            Panel("Metal edge",hall,-.61f,.9f,-.57f,.51f,.05f,2.48f,brass);
            Panel("Counter",hall,-.61f,CounterY-.039f,-.57f,.72f,.078f,2.54f,slate);
            Panel("Apron",hall,-.61f,.48f,.64f,.4f,.71f,.05f,ink);
            Panel("Card slot",hall,-.61f,.59f,.69f,.27f,.055f,.036f,strip);
            foreach (float z in new [] { -1.72f,.55f })
                Panel("Glass channel",hall,-.42f,2.1f,z,.031f,2.2f,.037f,enamel);
            Panel("Header",hall,-.42f,2.835f,-.585f,.15f,.09f,2.34f,ink);
            Panel("Cold strip",hall,-.42f,2.785f,-.58f,.08f,.025f,2.25f,strip);
            var glass = Lit(new Color32(104,185,195,30), .21f, .04f);
            glass.SetFloat("_Surface",1f);
            glass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite",0f);
            glass.SetFloat("_Cull",(float)CullMode.Off);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetOverrideTag("RenderType","Transparent");
            glass.renderQueue = 3000;
            Quad("Booth glass",new Vector3(-.425f,2.12f,-.58f),new Vector2(2.23f,1.73f),glass,90f,hall);
            // The lower edge leaves a slot for travel papers.
            Panel("Glass lip",hall,-.425f,1.26f,-.58f,.019f,.017f,2.23f,enamel);
            Panel("Status light",hall,-.425f,2.53f,.595f,.055f,.18f,.035f,amber);
            Panel("Desk lens",hall,-.76f,1.18f,.42f,.18f,.35f,.2f,ink);
            Panel("Lens bezel",hall,-.76f,1.285f,.53f,.126f,.091f,.035f,alloy);
            Panel("Readout",hall,-.76f,1.284f,.555f,.1f,.06f,.018f,strip);
            officer = OzPassportClerk.Create(transform);
            officer.transform.localPosition = new Vector3(-1.247f, CounterY + PaperH - .566f, -.44f);
            officer.transform.localRotation = Quaternion.Euler(0,-121f,0);
            clerkHead = officer.transform.Find("Body/Head");
            if (security) { SecurityArt(hall,outbound); return; }
            if (gift) { BuildCase(); BuildGift(hall); return; }
            Vector3 spot = officer.transform.TransformPoint(new Vector3(-.446f,.566f,-.444f));
            var paperAt = transform.InverseTransformPoint(spot);
            paperAt.y = CounterY;
            document = Station("Passport",paperAt,7f);
            Panel("Passport cover",document,0,.005f,0,.267f,.01f,.365f,ink);
            Panel("Open leaves",document,0,.0145f,0,.251f,.009f,.35f,paper);
            for (int i=0;i<3;i++) Panel("Documents",hall,-.62f,CounterY+.017f+i*.031f,-1.27f,.285f,.03f,.324f,i==1?paper:enamel);
            MakePassport();
            BorderSigns(hall);
            // The return flight takes the same dispatch case seen on the HQ desk.
                                                                                   
            if (level && level.level=="L04") TravelCase34();
            else BuildCase();
            BuildQueue(level);
        }


        // Printed detail and ink share the die's heading. +Y is the page normal, -Z is its top.
        void MakePassport()
        {
            void Type(Transform parent,string label,float x,float z,float w,float h,Material pigment)
            {
                OzBorderType.Print(parent,label,new Vector3(x,PaperH+.0013f,z),w,h,pigment,kitMeshes)
                    .localRotation=Quaternion.Euler(90f,180f,0f);
            }
            void Rule(Transform parent,float x,float z,float w,float h,Material pigment)
            {
                Box("Print",new Vector3(x,PaperH+.0005f,z),new Vector3(w,.0007f,h),pigment,parent,false);
            }
            Type(document,"PASSPORT",0,-.144f,.202f,.032f,enamel);
            Rule(document,0,-.119f,.212f,.004f,enamel);
            Type(document,"Z-01",-.031f,-.09f,.125f,.028f,ink);
            Rule(document,.08f,-.098f,.025f,.019f,enamel);
            Rule(document,.08f,-.078f,.046f,.014f,enamel);
            Rule(document,0,.079f,.211f,.004f,enamel);
            Type(document,"0007-018",0,.106f,.182f,.024f,ink);
            for (int i=0;i<21;i++)
                Rule(document,-.10f+i*.01f,.144f,i%3==0?.007f:.003f,.025f,ink);

            seal = new GameObject("Approved entry");
            seal.transform.SetParent(document,false);
            var dye=Lit(new Color32(9,74,45,255),.07f,0);
            foreach (int i in new[]{-1,1})
            {
                Rule(seal.transform,0,.044f*i,.201f,.008f,dye);
                Rule(seal.transform,.097f*i,0,.007f,.081f,dye);
            }
            Type(seal.transform,"APPROVED",0,0,.178f,.046f,dye);
            seal.SetActive(false);
        }

        Texture2D arrivalsDisplay;
        void BorderSigns(Transform hall)
        {
            OzBorderType.Print(hall,"CUSTOMS",new Vector3(-.306f,3.027f,-.52f),.78f,.15f,paper,kitMeshes)
                .localRotation=Quaternion.Euler(0,-90,0);
            var sign=Station("ID check",new Vector3(-.924f,2.29f,-1.78f),-170f);
            Panel("Bracket",sign,0,.96f,.03f,.043f,1.59f,.04f,ink);
            Panel("Frame",sign,0,0,0,.48f,.46f,.047f,brass);
            Panel("Sign",sign,0,0,-.025f,.45f,.433f,.012f,ink);
            OzBorderType.Print(sign,"ID",new Vector3(0,.068f,-.034f),.238f,.176f,paper,kitMeshes);
            OzBorderType.Print(sign,"CHECK",new Vector3(0,-.111f,-.034f),.378f,.092f,amber,kitMeshes);

            var board=Station("Flight arrivals",new Vector3(-2.303f,2.452f,-1.316f),-143f);
            board.localScale=Vector3.one*.954f;
            Panel("Bracket",board,0,.96f,.055f,.065f,1.59f,.05f,ink);
            Panel("Case",board,0,0,0,.69f,.47f,.091f,ink);
            arrivalsDisplay = ArrivalsPanel();
            var lcd = Glow(new Color32(55,60,67,255),Color.white,.58f);
            lcd.SetFloat("_Smoothness",.08f);
            lcd.SetTexture("_BaseMap",arrivalsDisplay);
            lcd.SetTexture("_EmissionMap",arrivalsDisplay);
            Quad("Timetable",new Vector3(0,0,-.049f),new Vector2(.625f,.396f),lcd,0,board)
                .receiveShadows=false;
        }

        // A single, static, filtered surface. The columns suggest times and gates
        // without real lettering, scrolling or any other motion behind the clerk.
        static Texture2D ArrivalsPanel()
        {
            const int w=256, h=160;
            var px=new Color32[w*h];
            void Bar(int x,int y,int width,int height,Color32 tint)
            {
                for (int j=y;j<y+height;j++)
                    for (int i=x;i<x+width;i++) px[(h-1-j)*w+i]=tint;
            }
            var ice=new Color32(148,200,232,255);
            var blue=new Color32(20,66,136,255);
            var pale=new Color32(113,169,210,255);
            var amberCell=new Color32(204,166,88,255);
            Bar(0,0,w,h,new Color32(10,44,106,255));
            Bar(0,0,w,29,new Color32(25,92,180,255));
            // Descending aircraft and runway pictogram.
            for (int i=0;i<30;i++)
                Bar(10+i,10+i/4,i==29?1:2,i==29?2:4,ice);
            for (int i=0;i<8;i++)
            {
                Bar(10+i/2,4+i,4,1,ice);
                Bar(18+i,4+i,5,2,ice);
            }
            Bar(8,23,35,2,pale);
            void Cells(int x,int y,int n,int seed,Color32 ink)
            {
                for (int i=0;i<n;i++)
                {
                    int k=(i*17+seed*3)%7;
                    Bar(x+5*i,y+k%2,3+(k&1),4+k%3,ink);
                }
            }
            Cells(51,11,11,1,ice);
            Cells(218,11,5,5,ice);
            Bar(0,29,w,2,pale);
            for(int i=0;i<8;i++)
            {
                int y=32+i*16;
                if((i&1)==0) Bar(0,y,w,16,blue);
                Cells(10,y+5,5,i,ice);
                Cells(49,y+5,4,i+1,pale);
                Cells(84,y+5,9+(i*5)%8,i+3,ice);
                Cells(176,y+5,3,i+4,pale);
                Cells(206,y+5,6+(i%3),i+2,i==1||i==5?amberCell:ice);
            }
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,true,false) {
                name="Terminal arrivals",hideFlags=HideFlags.DontSave,
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,mipMapBias=.4f
            };
            tex.SetPixels32(px);
            tex.Apply(true,true);
            return tex;
        }

        void BuildCase()
        {
            caseGrip = Station("Hand luggage",Vector3.zero);
            var hide = Lit(new Color32(151,75,32,255),.35f,.08f);
            var band = Lit(new Color32(68,39,26,255),.41f,.12f);
            Panel("Case",caseGrip,0,-.399f,0,.75f,.455f,.286f,hide);
            Panel("Lid",caseGrip,0,-.385f,0,.77f,.043f,.299f,band);
            foreach (int i in new [] {-1,1})
            {
                Panel("Handle mount",caseGrip,.118f*i,-.083f,0,.038f,.19f,.048f,brass);
                Panel("Band",caseGrip,.25f*i,-.397f,0,.062f,.478f,.305f,band);
                Panel("Buckle",caseGrip,.25f*i,-.329f,.159f,.086f,.073f,.018f,brass);
                for (int j=0;j<2;j++)
                    Panel("Corner",caseGrip,.349f*i,-.205f-j*.388f,0,.08f,.082f,.307f,brass);
            }
            Panel("Grip",caseGrip,0,0,0,.276f,.054f,.052f,band);
            Panel("Baggage tag",caseGrip,.055f,-.329f,.16f,.18f,.2f,.008f,paper);
            Panel("Tag stripe",caseGrip,.055f,-.275f,.171f,.18f,.052f,.008f,enamel);
            for (int i=0;i<5;i++) Panel("Bar code",caseGrip,-.019f+i*.032f,-.384f,.171f,i%2==0?.02f:.01f,.044f,.008f,ink);
        }

        void BuildQueue(ZGame level)
        {
            GameObject prefab = level.Prefab("Z_bs01_grunt");
            if (!prefab) throw new InvalidOperationException("Missing L01 blue grunts");
            var lane = Station("Border queue",Vector3.zero);
            lane.gameObject.SetActive(false);
            queue = new Animator[5];
            for (int i=0;i<queue.Length;i++)
            {
                var soldier = Instantiate(prefab,lane,false);
                soldier.name = "Blue traveller "+(i+1);
                                                                          
                                                                                 
                float turn = i==0 ? -9f : i==3 ? 5f : i%2==0 ? 2f : -4f;
                soldier.transform.localPosition = new Vector3(2.73f+1.035f*i,0,-.21f+(i%2==0 ? -.14f : .155f));
                soldier.transform.localRotation = Quaternion.Euler(0,90f+turn,0);
                soldier.transform.localScale *= .83f + .022f*(i%3);
                foreach (var script in soldier.GetComponentsInChildren<MonoBehaviour>(true))
                    if (script && !(script is TeamPaint)) DestroyImmediate(script);
                foreach (var collider in soldier.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                var paint = soldier.GetComponent<TeamPaint>();
                if (paint) paint.Team=Team.Blue;
                queue[i] = soldier.GetComponentInChildren<Animator>(true);
            }
            lane.gameObject.SetActive(true);
            for (int i=0;i<queue.Length;i++)
            {
                var anim=queue[i];
                if (!anim || !anim.runtimeAnimatorController) throw new InvalidOperationException("Traveller animator missing");
                anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion=false;
                anim.Play("idle",0,.215f*i);
                anim.Update(0f); anim.speed=0f;
            }
            for (int side=-1;side<=1;side+=2)
            {
                float z=-.21f+side*.8f;
                for (int i=0;i<5;i++)
                {
                    float x=1.98f+i*1.52f;
                    Panel("Stanchion",lane,x,.4f,z,.055f,.8f,.055f,alloy);
                    Panel("Stanchion foot",lane,x,.05f,z,.25f,.095f,.25f,ink);
                    Panel("Stanchion finial",lane,x,.844f,z,.104f,.105f,.104f,brass);
                    if (i<4) Panel("Blue queue tape",lane,x+.76f,.746f,z,1.51f,.103f,.026f,enamel);
                }
                Panel("Safety stripe",lane,4.93f,.003f,z,6.45f,.008f,.053f,brass);
            }
            Panel("Wait here",lane,1.91f,.003f,-.21f,.1f,.008f,1.4f,brass);
            for (int i=0;i<4;i++)
            {
                float x=1.85f+i*1.95f;
                Panel("Overhead gantry",lane,x,3.8f,-.27f,.32f,.11f,3.65f,ink);
                Panel("Tube light",lane,x,3.73f,-.27f,.26f,.026f,3.56f,strip);
            }
        }

        void CustomsLights()
        {
            key = AddLight("Fluorescent",LightType.Spot,new Vector3(1.15f,4.4f,3.35f),new Vector3(0,1.15f,-.45f),
                new Color(.90f,.97f,1),57f,10f,77f,true);
            fill = AddLight("Booth bounce",LightType.Point,new Vector3(-1.63f,2.32f,1.27f),Vector3.zero,
                new Color(1,.79f,.65f),7.3f,5);
            rim = AddLight("Sand reflection",LightType.Spot,new Vector3(2.64f,3.15f,-2.83f),new Vector3(.14f,1.3f,0),
                new Color(1,.51f,.21f),37f,9f,74f);
            AddLight("Overhead queue",LightType.Point,new Vector3(2.23f,2.75f,-1.18f),Vector3.zero,
                new Color(.46f,.68f,1),6.5f,5.6f);
            AddLight("Terminal",LightType.Point,new Vector3(5.96f,3.14f,.22f),Vector3.zero,
                new Color(.67f,.83f,1f),12f,6.5f);
            AddLight("Eye fill",LightType.Point,new Vector3(.19f,1.24f,1.5f),Vector3.zero,
                new Color(.64f,.79f,1),3.12f,4.1f);
        }
    }
}
