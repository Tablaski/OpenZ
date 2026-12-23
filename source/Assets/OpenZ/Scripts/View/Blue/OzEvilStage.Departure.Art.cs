// OpenZ, GPL-3.0
// New signs and props are attached to a *fresh* instance of the L01 hall.
// A flip board, outbound corridor and the gate stamp are unique to L04.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using OpenZ.View;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Transform departureFlap, inkTray;
        Transform leftGate, rightGate;
        Light gateBounce;

        internal void PrepareGate()
        {
            if (!passportDesk || !officer || !document || queue==null)
                throw new InvalidOperationException("No customs desk on the departure stage");
            transform.name = "L04 | departure hall";
            BoardLevel = "L04";
            if(!ez.Rig.HasWalk || ez.Rig.WalkSpeed < .66f)
            {
                // Prewarm runs off air. An inactive Animator returns identical
                // foot samples and makes the walk and the steps six times too fast.
                bool active=ez.Go.activeSelf;
                try { ez.SetActive(true); ez.Rig.LoadWalk(Folder,"EvilZod"); }
                finally { ez.SetActive(active); }
            }
            if(!ez.Rig.HasWalk) throw new InvalidOperationException("No departure walk");
            DepartureBoard();
            DepartureStamp();
            DepartureTunnel();
            var lane=transform.Find("Border queue");
            if (lane)
            {
                // Leave room between the first passenger and the aide's head.
                for (int i=0;i<queue.Length;i++)
                {
                    var soldier=lane.Find("Blue traveller "+(i+1));
                    if (soldier) soldier.localPosition+=new Vector3(.387f,0,-.071f);
                }
            }

            foreach (var t in gameObject.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = Layer;
            foreach (var r in gameObject.GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask = LightMask;
                r.lightProbeUsage = LightProbeUsage.Off;
                if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            }
        }

        void DepartureBoard()
        {
            var gate = Station("Departure gate", new Vector3(-.246f,3.151f,-.58f),-90f);
            var night = Lit(new Color32(15,35,61,255),.17f,.27f);
            var ice = Glow(new Color32(185,221,233,255),new Color(.72f,.915f,1f),.88f);
            var orange = Glow(new Color32(226,157,60,255),new Color(1f,.54f,.13f),.86f);
            Panel("Rubber enclosure",gate,0,0,.056f,2.38f,.680f,.098f,ink);
            Panel("Lip",gate,0,0,.003f,2.348f,.653f,.031f,alloy);
            Panel("Panel",gate,0,0,-.021f,2.315f,.622f,.023f,night);
            Panel("Divider",gate,0,-.022f,-.034f,2.18f,.008f,.005f,brass);
            OzBorderType.Print(gate,"DESERT",new Vector3(-.652f,-.161f,-.042f),
                .741f,.146f,ice,kitMeshes);
            OzBorderType.Print(gate,"VOLCANO",new Vector3(.576f,-.161f,-.042f),
                .871f,.146f,orange,kitMeshes);
            Panel("Flight path",gate,-.077f,-.16f,-.044f,.257f,.027f,.009f,ice);
            foreach(float side in new[]{-1f,1f})
                for(int i=1;i<=3;i++)
                    Panel("Arrow",gate,.065f-.026f*i,-.16f+.02f*side*i,-.043f,.028f,.03f,.008f,ice);

            departureFlap=Station("Turnboard",Vector3.zero);
            departureFlap.SetParent(gate,false);
            departureFlap.localPosition = new Vector3(-.199f,.144f,-.173f);
            Panel("Departure leaf",departureFlap,0,0,0,1.568f,.245f,.037f,ink);
            OzBorderType.Print(departureFlap,"ARRIVALS", new Vector3(0,0,-.021f),
                1.069f,.155f,ice,kitMeshes);
            var back=OzBorderType.Print(departureFlap,"DEPARTURES",new Vector3(0,0,.021f),
                1.377f,.155f,orange,kitMeshes);
            back.localRotation=Quaternion.Euler(180f,0f,0f);
            foreach (int i in new[]{-1,1})
            {
                float x=-.199f+i*.802f;
                Panel("Axle",gate,x,.144f,-.173f,.065f,.037f,.037f,brass);
                Panel("Pivot",gate,x+.017f*i,.144f,-.11f,.039f,.161f,.225f,alloy);
                Panel("Stanchion",gate,i*.92f,.595f,.063f,.073f,.565f,.073f,ink);
                Panel("Gasket",gate,i*1.12f,.265f,-.036f,.026f,.026f,.012f,alloy);
                Panel("Gasket",gate,i*1.12f,-.265f,-.036f,.026f,.026f,.012f,alloy);
            }
            OzBorderType.Print(gate,"01",new Vector3(.865f,.144f,-.055f),.230f,.155f,orange,kitMeshes);
        }

        void DepartureStamp()
        {
            seal.SetActive(false);
            seal=new GameObject("Departure clearance");
            seal.transform.SetParent(document,false);
            var scarlet=Lit(new Color32(163,19,23,255),.035f,0);
            foreach (int i in new[]{-1,1})
            {
                Box("Impression",new Vector3(0,PaperH+.0005f,.046f*i),
                    new Vector3(.223f,.0007f,.009f),scarlet,seal.transform,false);
                Box("Impression",new Vector3(.108f*i,PaperH+.0005f,0),
                    new Vector3(.007f,.0007f,.089f),scarlet,seal.transform,false);
            }
            OzBorderType.Print(seal.transform,"DEPARTED",new Vector3(0,PaperH+.0013f,0),
                .189f,.048f,scarlet,kitMeshes).localRotation=Quaternion.Euler(90f,180f,0f);
            seal.SetActive(false);
            inkTray = Station("Ink pad",new Vector3(-.628f,CounterY,.054f),-11f);
            Panel("Weight",inkTray,0,.021f,0,.266f,.042f,.186f,ink);
            Panel("Lip",inkTray,0,.043f,0,.251f,.015f,.169f,brass);
            Panel("Ink",inkTray,0,.054f,0,.231f,.012f,.149f,scarlet);
        }

        void DepartureTunnel(bool arctic=false)
        {
            var south=transform.Find("Departure tubes/South concourse");
            if(south) south.gameObject.SetActive(false);
            // Gate fronts the hall along -Z. The old hall wall is replaced
            // only in this fresh L04 scene. Tunnel continues beyond the cut.
            float z=arctic ? NorthGate : GateZ;
            var gate=Station(arctic ? "Arctic flight" : "Volcano shuttle",new Vector3(.643f,0f,z));
            var coal=Lit(new Color32(33,40,52,255),.34f,.36f);
            var navy=Lit(new Color32(30,57,79,255),.27f,.47f);
            var pearl=Lit(new Color32(170,186,184,255),.34f,.31f);
            var menthol=Glow(new Color32(125,236,166,255),new Color(.225f,1f,.448f),.828f);
            var route=Glow(new Color32(255,172,78,255),new Color(1f,.421f,.119f),.714f);
            Panel("Portal lintel",gate,0,3.546f,.067f,5.786f,1.072f,.261f,enamel);
            Panel("Metal fascia",gate,0,3.436f,-.087f,3.535f,.698f,.14f,alloy);
            Panel("Destination board",gate,0,3.437f,-.169f,3.457f,.602f,.071f,coal);
            Panel("Partition",gate,-.858f,3.436f,-.212f,.017f,.418f,.025f,brass);
            OzBorderType.Print(gate,arctic ? "Z":"01",new Vector3(-1.29f,3.437f,-.211f),.468f,.318f,menthol,kitMeshes);
            OzBorderType.Print(gate,arctic ? "ARCTIC":"VOLCANO",new Vector3(.371f,3.437f,-.211f),1.847f,.318f,route,kitMeshes);
            // Two heavy doors with a visible gap at centre and offset sills.
            foreach(int s in new[]{-1,1})
            {
                var panel=Station("Pressure leaf",Vector3.zero);
                panel.SetParent(gate,false);
                if(s==-1) leftGate=panel; else rightGate=panel;
                Panel("Leaf",panel,0,1.535f,0f,1.511f,3.07f,.082f,navy);
                Panel("Slab",panel,0,1.555f,-.051f,1.356f,2.894f,.052f,alloy);
                Panel("Window gasket",panel,0,2.061f,-.089f,.941f,.679f,.037f,coal);
                Panel("Thick glass",panel,0,2.061f,-.108f,.875f,.614f,.017f,enamel);
                Panel("Heel plate",panel,0,.285f,-.096f,1.353f,.384f,.058f,slate);
                Panel("Seal",panel,-.722f*s,1.502f,-.07f,.046f,2.967f,.026f,coal);
                Panel("Lit rail",panel,-.602f*s,1.582f,-.091f,.035f,.801f,.027f,menthol);
                for(int j=0;j<4;j++)
                    Panel("Vent",panel,0,.744f+.077f*j,-.086f,.625f,.033f,.016f,coal);
                float mid=s<0?-2.732f:5.404f;
                Panel("Terminal wall",gate,mid,2f,-.242f,s<0?2.447f:7.787f,4.118f,.129f,enamel);
                Panel("Gate casing",gate,1.639f*s,1.541f,-.294f,.278f,3.117f,.268f,ink);
                Panel("Reveal",gate,1.653f*s,1.585f,-.431f,.209f,2.883f,.051f,alloy);
                Panel("Route bar",gate,1.657f*s,1.685f,-.469f,.052f,2.284f,.035f,menthol);
                Panel("Gasket",gate,1.869f*s,2.09f,-.327f,.076f,4.169f,.065f,ink);
                Panel("Floor stripe",gate,1.093f*s,.004f,.766f,.078f,.008f,6.576f,brass);
                Panel("Boarding sleeve",gate,1.642f*s,1.521f,2.257f,.276f,3.04f,4.338f,navy);
                for(int j=0;j<5;j++)
                {
                    float d=.539f+.823f*j;
                    Panel("Upright",gate,1.5f*s,1.508f,d,.13f,3.053f,.108f,coal);
                    Panel("Guide",gate,1.419f*s,.416f,d,.031f,.419f,.066f,strip);
                    Panel("Way light",gate,1.411f*s,2.557f,d,.035f,.467f,.034f,route);
                    Panel("Handrail",gate,1.401f*s,1.163f,d,.118f,.084f,.825f,pearl);
                }
            }
            Panel("Sill",gate,0,.018f,-.288f,3f,.034f,.231f,ink);
            Panel("Sill grip",gate,0,.041f,-.327f,2.93f,.012f,.026f,alloy);
            Panel("Shuttle cabin",gate,0,1.531f,4.281f,3.338f,3.132f,.18f,navy);
            for(int j=-2;j<=2;j++)
            {
                Panel("Light panel",gate,j*.534f,1.817f,4.179f,.373f,1.57f,.024f,strip);
                Panel("Louvre",gate,j*.534f,2.25f,4.14f,.484f,.05f,.085f,coal);
            }
            Panel("Threshold",gate,0,-.116f,2.466f,3.437f,.208f,5.105f,slate);
            Panel("Tunnel roof",gate,0,3.15f,2.156f,3.132f,.209f,4.628f,navy);
            for(int j=0;j<5;j++)
            {
                float d=.539f+.823f*j;
                Panel("Hoop",gate,0,2.994f,d,2.986f,.123f,.114f,coal);
                Panel("Strip",gate,0,2.919f,d,1.539f,.03f,.062f,strip);
            }
            gateBounce=AddLight("Boarding light",LightType.Point,new Vector3(.231f,2.864f,5.683f+(z-GateZ)),
                Vector3.zero,new Color(.804f,.915f,1f),.3f,4.464f);
            AddLight("Amber gate wash",LightType.Point,new Vector3(1.945f,3.321f,2.883f+(z-GateZ)),
                Vector3.zero,new Color(1f,.645f,.352f),3.91f,4.322f);
            MoveGate(0f);
        }

        void MoveGate(float open)
        {
            float x=.761f+1.493f*open;
            leftGate.localPosition = new Vector3(-x,0,.019f);
            rightGate.localPosition = new Vector3(x,0,.019f);
            if(gateBounce) gateBounce.intensity=.31f+8.1f*open;
        }
    }
}
