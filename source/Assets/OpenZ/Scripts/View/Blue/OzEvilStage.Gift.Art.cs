// OpenZ (GPL-3.0). A souvenir concession on the way to Gate Z, on the radio layer.
using System;
using UnityEngine;
using OpenZ.View;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        const float NorthGate=10.5f;
        static readonly Vector3 Traveller8=new Vector3(.69f,0f,-.53f);
        static readonly Vector3 Porter8=new Vector3(.222f,0f,1.008f);
        static readonly Vector3 Display8=new Vector3(-.122f,.591f,1.046f);
        static readonly Vector3 Luggage8=new Vector3(1.383f,1.203f,-.381f);
        Transform souvenir8, planet8;

        void BuildGift(Transform hall)
        {
            name="L08 | Gate Z";
            BoardLevel="L08";
            // The common hall gives us the same immigration terminal, without
            // the glass screen and passport reader from the previous crossing.
            foreach(Transform child in hall)
            {
                switch(child.name)
                {
                    case "Gate sign": case "Indicator": case "Gate numeral": case "Glass channel":
                    case "Header": case "Cold strip": case "Booth glass": case "Glass lip":
                    case "Status light": case "Desk lens": case "Lens bezel": case "Readout":
                        child.gameObject.SetActive(false); break;
                }
            }
            queue=Array.Empty<Animator>();
            CalibratePass34();
            if(!ez.Rig.HasWalk || ez.Rig.WalkSpeed<.66f)
            {
                bool was=ez.Go.activeSelf;
                try { ez.SetActive(true); ez.Rig.LoadWalk(Folder,"EvilZod"); }
                finally { ez.SetActive(was); }
            }
            if(!ez.Rig.HasWalk || !sk.Rig.HasWalk) throw new InvalidOperationException("Missing Gate Z walk");

            var mahogany=Lit(new Color32(114,52,36,255),.37f,.33f);
            var night=Lit(new Color32(17,35,54,255),.42f,.27f);
            var red=Lit(new Color32(172,47,24,255),.36f,.25f);
            var cream=Glow(new Color32(253,226,168,255),new Color(1f,.824f,.423f),.82f);
            var globe=Glow(new Color32(203,163,122,255),new Color(1f,.726f,.39f),.88f);
            var texture=Resources.Load<Texture2D>("OpenZ/Command/World2");
            if(!texture) throw new InvalidOperationException("No Volcanic souvenir texture");
            globe.SetTexture("_BaseMap",texture);
            globe.SetTexture("_EmissionMap",texture);
            globe.SetFloat("_Smoothness",.342f);
            Transform Disc(Transform root,string label,Vector3 c,float d,float h,Material m)
                => Shape34(label,PrimitiveType.Cylinder,root,c,new Vector3(d,.5f*h,d),m);
            // Print() reads along local -Z. Face the shop sign into the concourse.
            var board=Station("Duty free",new Vector3(-1.11f,2.745f,-.52f),-128f);
            Panel("Lit fascia",board,0,0,0,2.813f,.616f,.147f,brass);
            Panel("Sign face",board,0,0,-.076f,2.756f,.554f,.022f,night);
            OzBorderType.Print(board,"VOLCANO GIFTS",new Vector3(0,.039f,-.091f),2.437f,.238f,cream,kitMeshes);
            Panel("Shelf light",board,0,-.195f,-.095f,2.435f,.018f,.018f,amber);
            for(int i=-1;i<=1;i+=2)
                Panel("Hanger",board,1.045f*i,.802f,0,.052f,1.20f,.062f,ink);
            var stock=Station("Volcanic souvenirs",new Vector3(-2.772f,0f,-.816f),-90f);
            Panel("Shadow box",stock,0,1.62f,0f,4.637f,3.239f,.11f,mahogany);
            Panel("Felt",stock,0,1.62f,-.076f,4.499f,3.14f,.061f,night);
            for(int i=0;i<4;i++)
            {
                float y=.601f+i*.65f;
                Panel("Shelf",stock,0,y,-.273f,4.62f,.063f,.468f,mahogany);
                Panel("Edge",stock,0,y,-.516f,4.641f,.038f,.032f,brass);
                Panel("Downlight",stock,0,y-.038f,-.401f,4.541f,.014f,.043f,cream);
                for(int j=0;j<7;j++)
                {
                    float x=(j-3)*.614f;
                    if((i*5+j)%3==0)
                    {
                        Panel("Parcel",stock,x,y+.211f,-.296f,.359f,.354f,.354f,(i+j)%2==0?enamel:red);
                        Panel("Ribbon",stock,x,y+.211f,-.296f,.068f,.365f,.367f,brass);
                        Panel("Ribbon",stock,x,y+.234f,-.296f,.368f,.064f,.365f,brass);
                    }
                    else
                    {
                        Disc(stock,"Stand",new Vector3(x,y+.068f,-.294f),.278f,.086f,brass);
                        Shape34("Volcanic world",PrimitiveType.Sphere,stock,new Vector3(x,y+.274f,-.296f),Vector3.one*.346f,globe)
                            .localRotation=Quaternion.Euler(8f,83f*j+18f*i,-18f);
                    }
                }
            }
            Panel("Register",hall,-.577f,CounterY+.088f,-1.152f,.484f,.176f,.643f,night);
            Panel("Cash drawer",hall,-.335f,CounterY+.08f,-1.15f,.033f,.108f,.562f,alloy);
            Panel("Display",hall,-.448f,CounterY+.294f,-1.152f,.12f,.246f,.579f,ink);
            var till=Station("Total",new Vector3(-.382f,CounterY+.296f,-1.15f),-90f);
            OzBorderType.Print(till,"9-99",Vector3.zero,.401f,.121f,strip,kitMeshes);
            for(int i=0;i<3;i++)
                Panel("Wrapped stock",hall,-.658f,CounterY+.101f+i*.214f,.471f,.406f,.189f,.329f,i==1?red:paper);
            Panel("Gilt cord",hall,-.663f,CounterY+.318f,.47f,.056f,.666f,.339f,brass);

            // The low display reaches the Corporal's mitts, so both hands can close
            // on the base in the same take that shows the model leaving its stand.
            Disc(hall,"Display foot",new Vector3(Display8.x,.04f,Display8.z),.472f,.082f,night);
            Disc(hall,"Column",new Vector3(Display8.x,.176f,Display8.z),.33f,.277f,mahogany);
            Disc(hall,"Lip",new Vector3(Display8.x,.292f,Display8.z),.479f,.045f,brass);
            Disc(hall,"Velvet",new Vector3(Display8.x,.316f,Display8.z),.461f,.014f,red);
            souvenir8=Station("One globe at a time",Display8,-82f);
            Disc(souvenir8,"Globe base",new Vector3(0,-.246f,0),.365f,.045f,ink);
            Disc(souvenir8,"Plinth",new Vector3(0,-.216f,0),.31f,.033f,brass);
            planet8=Shape34("Volcanic",PrimitiveType.Sphere,souvenir8,Vector3.zero,Vector3.one*.418f,globe);
            Disc(souvenir8,"North stud",new Vector3(0,.219f,0),.069f,.027f,brass);
            // A slim meridian, kept behind the illuminated face.
            for(int j=0;j<16;j++)
            {
                float a=(j+.5f)*Mathf.PI/16f;
                var arc=Shape34("Meridian",PrimitiveType.Cube,souvenir8,
                    new Vector3(.139f*Mathf.Sin(a),.237f*Mathf.Cos(a),-.192f*Mathf.Sin(a)),new Vector3(.025f,.049f,.024f),brass);
                arc.localRotation=Quaternion.FromToRotation(Vector3.up,new Vector3(.139f*Mathf.Cos(a),-.237f*Mathf.Sin(a),-.192f*Mathf.Cos(a)));
            }
            Panel("Bag rest",hall,Luggage8.x,.556f,Luggage8.z,.417f,.052f,.904f,alloy);
            Panel("Luggage stand",hall,Luggage8.x,.249f,Luggage8.z,.341f,.532f,.793f,night);
            Panel("Bag stripe",hall,Luggage8.x,.44f,Luggage8.z,.366f,.047f,.823f,brass);
            caseGrip.localPosition=Luggage8;
            caseGrip.localRotation=Quaternion.Euler(0,79f,0);
            AddLight("Gift lamps",LightType.Point,new Vector3(-.709f,2.29f,1.01f),Vector3.zero,new Color(1f,.708f,.411f),1.52f,2.97f);
            AddLight("Shelf lighting",LightType.Point,new Vector3(-1.309f,2.48f,-.6f),Vector3.zero,new Color(1f,.646f,.311f),3.12f,4.64f);

            // Extend the terminal with a continuous floor and a covered gate.
            DepartureTunnel(true);
            Panel("Departures floor",hall,0,-.116f,10.451f,17f,.20f,7.143f,ink);
            Panel("Departure ceiling",hall,0,4.14f,8.648f,17f,.15f,5.344f,slate);
            Panel("Window wall",hall,-3.3f,2f,9.5f,.16f,5f,3.1f,slate);
            Panel("Opposite wall",hall,5.07f,2f,3.081f,.18f,4.217f,14.911f,enamel);
            for(int i=0;i<11;i++)
            {
                float z=i+.5f;
                if(i>=8) Panel("Gate floor",hall,0,-.022f,z,17f,.04f,.985f,slate);
                Panel("Guide",hall,.052f,.001f,z,2.406f,.004f,.041f,alloy);
                if(i<2)continue;
                Panel("Recess",hall,-3.032f,1.981f,z,.081f,2.614f,.905f,night);
                Panel("Glass",hall,-2.974f,2.01f,z,.056f,2.311f,.765f,strip);
                Panel("Horizon",hall,-2.926f,1.579f,z,.084f,.064f,.823f,brass);
                Panel("Rib",hall,4.92f,2.05f,z,.19f,4.03f,.105f,slate);
                Panel("Floor lamp",hall,4.776f,.479f,z,.11f,.214f,.72f,amber);
                if(i%2==0)
                {
                    Panel("Lamp",hall,.643f,4.028f,z,2.81f,.065f,.29f,strip);
                    AddLight("Concourse",LightType.Point,new Vector3(.44f,2.909f,z),Vector3.zero,
                        new Color(.718f,.868f,1f),6.4f,4.347f);
                }
            }
        }
    }
}
