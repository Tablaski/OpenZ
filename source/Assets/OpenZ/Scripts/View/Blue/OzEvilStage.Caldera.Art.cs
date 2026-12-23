using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Transform visor, terminal, luggageLid, scanHead, thermalImage, travelLabel;
        Material signalAmber, signalRed, signalGreen, xray;
        Renderer alarmRail;
        bool scanning;
        readonly Transform[] rollers=new Transform[16];
        const float Belt=.828f;
        const float BeltX=1.296f;
        static readonly Vector3 AlertOfficer = new Vector3(-1.247f,1.835f,-.412f);
        // The two leather feet project .266 below the flat case grip.
        const float Top=.826f, TableFront=1.542f, TableBack=.486f;
        static readonly Vector3 Intake = new Vector3(BeltX,Belt+.266f,.279f);
        static readonly Vector3 TrayHandle = new Vector3(BeltX,Top+.266f,.481f);
        Vector3 Receipt => scanning ? Intake : TrayHandle;
        Transform Brick(Transform parent,string label,Vector3 p,Vector3 size,Material m)
            => Shape34(label,PrimitiveType.Cube,parent,p,size,m);
        Transform Roller(Transform parent,string label,Vector3 p,float diam,float width,Material m)
        {
            var a=Shape34(label,PrimitiveType.Cylinder,parent,p,new Vector3(diam,width*.5f,diam),m);
            a.localRotation=Quaternion.Euler(0,0,90);
            return a;
        }

        void SecurityArt(Transform hall,bool outbound)
        {
            scanning=outbound;
            AddLight("Terminal bounce",LightType.Point,new Vector3(1.7f,2.669f,4.301f),new Vector3(.21f,1.39f,2.3f),
                new Color(.86f,.908f,1f),outbound?7.53f:4.08f,4.91f);
            if(!outbound) AddLight("Detector pin",LightType.Point,new Vector3(1.13f,2.426f,.903f),
                new Vector3(.316f,1.952f,-.422f),new Color(.978f,.817f,.685f),1.142f,2.64f);
            if(outbound)
                AddLight("Ice rim",LightType.Point,new Vector3(-.368f,2.60f,.334f),new Vector3(.38f,2.01f,-.21f),
                    new Color(.504f,.81f,1f),3.238f,2.317f);
            else
                AddLight("Copper rim",LightType.Point,new Vector3(.174f,2.675f,-1.341f),new Vector3(.4f,1.935f,-.453f),
                    new Color(1f,.68f,.316f),4.638f,2.58f);
            name=outbound ? "Terminal A | screened baggage" : "Terminal A | incoming";
            BoardLevel=outbound?"L12":"L05";
            queue=Array.Empty<Animator>();
            CalibratePass34();
            if(!ez.Rig.HasWalk || ez.Rig.WalkSpeed<.66f)
            {
                bool was=ez.Go.activeSelf;
                try { ez.SetActive(true); ez.Rig.LoadWalk(Folder,"EvilZod"); }
                finally { ez.SetActive(was); }
            }
            if(!ez.Rig.HasWalk || !sk.Rig.HasWalk) throw new InvalidOperationException("Screening cast needs boarding animation");
            signalGreen=Glow(new Color32(23,125,93,255),new Color(.056f,1,.46f),1.75f);
            signalRed=Glow(new Color32(161,20,7,255),new Color(1f,.024f,.005f),2.16f);
            signalAmber=Glow(new Color32(229,115,41,255),new Color(1f,.247f,.021f),1.44f);
            var smog=outbound ? Glow(new Color32(132,193,216,255),new Color(.44f,.755f,1f),.86f) : Glow(new Color32(133,76,45,255),new Color(.91f,.278f,.059f),.88f);
            foreach(Transform child in hall)
            {
                switch(child.name)
                {
                    case "Gate sign": case "Indicator": case "Gate numeral": case "Glass channel":
                    case "Header": case "Cold strip": case "Booth glass": case "Glass lip":
                    case "Status light":case "Desk lens": case "Lens bezel": case "Readout":
                        child.gameObject.SetActive(false);break;
                    case "Frosted landing bay": child.GetComponent<Renderer>().sharedMaterial=smog;break;
                }
            }

            var lane=Station("Checkpoint",new Vector3(.726f,0,outbound?-3.8f:-1.62f));
            var ivory=Lit(new Color32(209,199,160,255),.364f,.287f);
            var orange=Lit(new Color32(165,63,23,255),.32f,.21f);
            for(int i=0;i<2;i++)
            {
                float sign=i==0?-1:1;
                float col=sign*1.142f;
                Panel("Recess",lane,col,1.344f,0,.181f,2.669f,.528f,ink);
                Panel("Detector coil",lane,col,1.309f,.173f,.166f,2.578f,.2f,ivory);
                Panel("Cast foot",lane,col,.116f,0,.234f,.207f,.741f,enamel);
                Panel("Rubber",lane,col,1.72f,.28f,.14f,1.61f,.014f,ink);
                for(int j=0;j<12;j++)
                    Panel("Signal",lane,col,1.077f+.112f*j,.294f,.079f,.048f,.018f,j%4==0?amber:strip);
                Panel("Tape",lane,col,.46f,.284f,.164f,.12f,.01f,orange);
                Panel("Floor lane",lane,.997f*sign,.005f,.5f,.054f,.006f,5.86f,brass);
                Panel("Bay rail",lane,col,2.611f,0,.237f,.167f,.543f,slate);
            }
            Panel("Overhead",lane,0,2.728f,0,2.558f,.257f,.566f,ivory);
            Panel("Display",lane,0,2.725f,.3f,2.18f,.182f,.041f,ink);
            alarmRail=Brick(lane,"Metal alarm",new Vector3(0,2.728f,.326f),new Vector3(1.11f,.07f,.033f),signalGreen).GetComponent<Renderer>();
            for(int i=0;i<4;i++)
            {
                Panel("Vent",lane,-.952f+.078f*i,2.73f,.328f,.033f,.118f,.015f,alloy);
                Panel("Vent",lane,.952f-.078f*i,2.73f,.328f,.033f,.118f,.015f,alloy);
            }

            var tray=Station("Security bench",new Vector3(BeltX,0,(TableBack+TableFront)*.5f));
            // Maintain clearance behind the metal detector. Keep the table's
            // fascia attached to the narrower top and the short inspection reach.
            tray.localScale=new Vector3(1f,1f,(TableFront-TableBack)/1.36f);
            Panel("Lower",tray,0,.364f,0,1.165f,.71f,1.115f,enamel);
            Panel("Skirting",tray,0,.081f,0,1.216f,.141f,1.169f,ink);
            Panel("Insert",tray,0,.437f,.56f,1.03f,.293f,.035f,ink);
            for(int i=-4;i<=4;i++) Panel("Grill",tray,.097f*i,.44f,.592f,.052f,.213f,.04f,slate);
            Panel("Solid edge",tray,0,.723f,0,1.381f,.067f,1.36f,brass);
            Panel("Bench",tray,0,.776f,0,1.316f,.10f,1.33f,ink);
            if(outbound)
            {
                lane.gameObject.SetActive(false);
                tray.gameObject.SetActive(false);
                var rig=Station("Baggage scanner",new Vector3(BeltX,0,-1.265f));
                Panel("Belt support",rig,0,.37f,1.091f,1.372f,.718f,2.783f,enamel);
                for(int i=-1;i<=1;i+=2)
                {
                    Panel("Wall",rig,.668f*i,1.206f,0,.174f,1.025f,1.177f,slate);
                    Panel("Lip",rig,.668f*i,1.223f,.569f,.173f,.833f,.083f,brass);
                    Panel("Foot",rig,.656f*i,.138f,0,.239f,.223f,1.399f,ink);
                    Panel("Rails",rig,.674f*i,.781f,.686f,.065f,.14f,2.913f,alloy);
                }
                Panel("Intake",rig,0,1.715f,0,1.519f,.259f,1.221f,ivory);
                Panel("Gasket",rig,0,1.742f,.629f,1.39f,.104f,.044f,ink);
                alarmRail=Brick(rig,"Intake status",new Vector3(0,1.74f,.657f),new Vector3(.57f,.039f,.028f),signalGreen).GetComponent<Renderer>();
                Panel("Lining",rig,0,1.146f,-.529f,1.256f,.86f,.04f,ink);
                for(int i=0;i<16;i++)
                {
                    Panel("Overhead slats",rig,-.527f+i*.07f,1.518f,.597f,.064f,.173f,.022f,ink);
                    var a=rollers[i]=Roller(rig,"Belt cylinder",new Vector3(0,.776f,.051f+.162f*i),.104f,1.26f,alloy);
                    Panel("Flute",a,0,0,.47f,.163f,1.98f,.062f,slate);
                }
                terminal=Station("X-ray",new Vector3(-.698f,1.516f,.842f),8f);
                Monitor(terminal);
            }
            BuildLeatherCase();
        }

        void BuildLeatherCase()
        {
            caseGrip=Station("Oversize luggage",Vector3.zero);
            var hide=Lit(new Color32(135,61,23,255),.24f,.09f);
            var band=Lit(new Color32(58,33,23,255),.39f,.18f);
            var foam=Lit(new Color32(29,36,39,255),.11f,.02f);
            luggageLid=Station("Hinge",Vector3.zero);
            luggageLid.SetParent(caseGrip,false);
            luggageLid.localPosition=new Vector3(0,-.158f,.026f);
            Panel("Shell",caseGrip,0,-.49f,-.216f,1.085f,.66f,.069f,hide);
            Panel("Inlay",caseGrip,0,-.49f,-.177f,1.029f,.589f,.035f,foam);
            Panel("Leather cap",luggageLid,0,-.333f,.184f,1.087f,.664f,.047f,hide);
            Panel("Velvet",luggageLid,0,-.333f,.152f,1.038f,.611f,.027f,band);
            for(int i=-1;i<=1;i+=2)
            {
                float x=.328f*i;
                Panel("Case side",caseGrip,.522f*i,-.49f,-.094f,.047f,.653f,.241f,hide);
                Panel("Case side",caseGrip,0,-.49f+.307f*i,-.094f,1.05f,.046f,.241f,hide);
                Panel("Corner",caseGrip,.522f*i,-.49f,.011f,.057f,.654f,.027f,band);
                Panel("Cap side",luggageLid,.522f*i,-.333f,.09f,.046f,.657f,.164f,hide);
                Panel("Cap edge",luggageLid,0,-.333f+.306f*i,.087f,1.07f,.049f,.169f,hide);
                Panel("Handle mount",caseGrip,.146f*i,-.091f,-.03f,.042f,.184f,.058f,brass);
                Panel("Band",luggageLid,x,-.333f,.212f,.063f,.667f,.021f,band);
                Panel("Band",caseGrip,x,-.493f,-.253f,.062f,.681f,.026f,band);
                Panel("Strap",caseGrip,x,-.83f,-.11f,.062f,.03f,.268f,band);
                Panel("Clasp",luggageLid,x,-.662f,.076f,.113f,.045f,.105f,brass);
                Panel("Key",luggageLid,x,-.668f,.078f,.043f,.049f,.04f,ink);
                Roller(caseGrip,"Hinge",new Vector3(x,-.167f,.016f),.061f,.147f,brass);
                for(int j=-1;j<=1;j+=2)
                {
                    Panel("Corner",luggageLid,.507f*i,-.332f+.301f*j,.201f,.101f,.081f,.056f,brass);
                    Panel("Corner",caseGrip,.51f*i,-.49f+.306f*j,-.199f,.089f,.092f,.107f,brass);
                }
            }
            Panel("Thumb lock",caseGrip,-.498f,-.322f,.042f,.142f,.166f,.088f,brass);
            Panel("Catch",caseGrip,-.536f,-.32f,.082f,.074f,.115f,.054f,band);
            Panel("Handle",caseGrip,0,0,-.025f,.333f,.063f,.066f,band);
            Panel("Tag",luggageLid,.068f,-.338f,.217f,.203f,.243f,.012f,paper);
            Panel("Label",luggageLid,.068f,-.273f,.225f,.197f,.051f,.012f,enamel);
            for(int i=0;i<7;i++) Panel("Bar code",luggageLid,-.001f+i*.024f,-.389f,.227f,i%2==0?.014f:.007f,.092f,.006f,ink);
            if(!scanning) Package(caseGrip,false);
        }

        // The clerk and the viewer see the same bomb the general travels with.
        void Package(Transform parent,bool image)
        {
            var source=Resources.Load<GameObject>("OpenZ/FX/legacy_nuke");
            var rocket=Instantiate(source,parent,false);
            rocket.name=image?"X-ray negative":"Contraband";
            var holder=rocket.transform;
            holder.localRotation=Quaternion.Euler(0f,90f,0f);
            var skin=Resources.Load<Texture2D>(NukeFinsRes);
            var parts=rocket.GetComponentsInChildren<Renderer>(true);
            Bounds Measure()
            {
                var bb=parts[0].bounds;
                for(int i=1;i<parts.Length;i++) bb.Encapsulate(parts[i].bounds);
                return bb;
            }
            foreach(var r in parts)
            {
                if(image) {r.sharedMaterial=xray; r.shadowCastingMode=ShadowCastingMode.Off;}
                else
                {
                    var ms=r.materials;
                    foreach(var m in ms)
                    {
                        if(!m) continue;
                        if(skin && m.HasProperty("baseColorTexture")) m.SetTexture("baseColorTexture",skin);
                        madeMats.Add(m);
                    }
                }
            }
            var b=Measure();
            holder.localScale*=(image?.776f:.837f)/Mathf.Max(b.size.x,Mathf.Max(b.size.y,b.size.z));
            if(image) holder.localScale=Vector3.Scale(holder.localScale,new Vector3(.08f,1f,1f));
            else holder.localScale=Vector3.Scale(holder.localScale,new Vector3(.724f,.969f,1f));
            b=Measure();
            holder.position+=parent.TransformPoint(image?new Vector3(0,.004f,.055f):new Vector3(0,-.486f,.001f))-b.center;
        }

        // The X-ray uses one hot material for every submesh, including the
        // original printed skin. Put a dark trefoil in the decoded layer,
        // under the moving occluder, so the scan reveals it with the shell.
        void RadiationMark(Transform layer)
        {
            var v=new System.Collections.Generic.List<Vector3>(260);
            var triangles=new System.Collections.Generic.List<int>(600);
            void Sector(float inner,float outer,float start,float width,int count)
            {
                int first=v.Count;
                for(int i=0;i<=count;i++)
                {
                    float a=(start+width*i/count)*Mathf.Deg2Rad;
                    var d=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0f);
                    int k=first+2*i;
                    v.Add(d*inner);
                    v.Add(d*outer);
                    if(i==0) continue;
                    triangles.Add(k-2);triangles.Add(k-1);triangles.Add(k+1);
                    if(inner>0) {triangles.Add(k-2);triangles.Add(k+1);triangles.Add(k);}
                }
            }
            Sector(0f,.0235f,0f,360f,32);
            for(int i=0;i<3;i++) Sector(.034f,.096f,120f*i,60f,14);
            Sector(.107f,.118f,0f,360f,64);
            var print=new Mesh{name="Security | radiation trefoil"};
            print.SetVertices(v);print.SetTriangles(triangles,0);print.RecalculateNormals();
            print.RecalculateBounds();kitMeshes.Add(print);
            var stamp=new GameObject("Radiation");
            stamp.transform.SetParent(layer,false);
            stamp.transform.localPosition=new Vector3(-.036f,-.044f,.084f);
            stamp.AddComponent<MeshFilter>().sharedMesh=print;
            stamp.AddComponent<MeshRenderer>();
            Dress(stamp,Lit(new Color32(9,11,14,255),0f,0f),false);
        }

        void Monitor(Transform hub)
        {
            var dark=Lit(new Color32(14,32,29,255),.08f,.11f);
            var phosphor=Glow(new Color32(45,133,109,255),new Color(.016f,.39f,.298f),1.04f);
            xray=Glow(new Color32(228,107,21,255),new Color(1f,.30f,.032f),1.182f);
            Panel("Stand",hub,0,-.38f,-.118f,.133f,.536f,.109f,alloy);
            Panel("Foot",hub,0,-.626f,-.118f,.486f,.063f,.339f,slate);
            Panel("Display",hub,0,0,-.08f,1.264f,.823f,.17f,enamel);
            Panel("Rubber trim",hub,0,0,.008f,1.165f,.734f,.072f,ink);
            Panel("Cathode",hub,0,0,.042f,1.055f,.633f,.021f,dark);
            for(int i=-4;i<=4;i++) Panel("Grid",hub,i*.106f,0,.055f,.003f,.571f,.004f,phosphor);
            for(int i=-2;i<=2;i++) Panel("Grid",hub,0,i*.101f,.055f,1.015f,.003f,.003f,phosphor);
            for(int i=-1;i<=1;i+=2)
            {
                Panel("Screen index",hub,.491f*i,0,.059f,.009f,.484f,.006f,strip);
                Panel("Screen index",hub,0,.242f*i,.059f,.977f,.01f,.006f,strip);
            }
            for(int i=0;i<3;i++) Panel("Power",hub,.396f+.049f*i,-.378f,.012f,.026f,.017f,.004f,i==0?amber:strip);
            thermalImage=Station("Decoded bag",Vector3.zero);
            thermalImage.SetParent(hub,false);thermalImage.localPosition=new Vector3(0,0,.051f);
            Package(thermalImage,true);
            RadiationMark(thermalImage);
            visor=Brick(hub,"Scan blind",new Vector3(0,0,.143f),new Vector3(.93f,.58f,.005f),dark);
            scanHead=Brick(hub,"Scan pulse",new Vector3(-.48f,0,.152f),new Vector3(.012f,.601f,.008f),signalGreen);
        }
    }
}
