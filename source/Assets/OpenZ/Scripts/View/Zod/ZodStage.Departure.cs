// OpenZ (GPL-3.0). Beyond the desert. A one-way, eight-second radio link
// from the command seat to an exterior chase, with its own local horizon.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    // Use the very same closed airframe, articulated landing kit, engine
    // lighting and optical plumes as the approach. This cold, manual instance
    // never binds the map, the main lens, weather, the clock or gameplay.
    public sealed partial class OzL01Film
    {
        internal void RigDeparture(Camera feed, int layer)
        {
            enabled=false;
            lens=feed;
            pad=transform.position;
            BuildShip();
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
                child.gameObject.layer=layer;
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
                part.renderingLayerMask=1u<<ZodStage.LightLayerBit;
            foreach (Light lamp in GetComponentsInChildren<Light>(true))
            {
                lamp.cullingMask=1<<layer;
                lamp.renderingLayerMask=1<<ZodStage.LightLayerBit;
                var data=lamp.GetUniversalAdditionalLightData();
                if(data) data.renderingLayers=data.shadowRenderingLayers=1u<<ZodStage.LightLayerBit;
            }
        }

        internal void FlyDeparture(float t,Quaternion bank,float throttle)
        {
            ship.localRotation=bank;
            // Reactivating the ship also reapplies its team livery to index
            // zero. These three effects read per-renderer colours instead.
            // A per-material block left on top would make them blow out white.
            foreach (var optic in filmJets)
            {
                if(optic.iris) optic.iris.SetPropertyBlock(null,0);
                if(optic.halo) optic.halo.SetPropertyBlock(null,0);
                if(optic.renderer) optic.renderer.SetPropertyBlock(null,0);
            }
            PoseFilmJets(t,1f,0f,75f+4f*throttle,throttle);
        }

        internal void UnrigDeparture()
        {
            if (released) return;
            released=true;
            jets?.Dispose();
            if(plumeSkin) Destroy(plumeSkin);
        }
    }

    public sealed partial class ZodStage
    {
        static readonly Vector3 PilotMark=new Vector3(20f,0f,0f);
        static readonly Vector3 LaunchMark=new Vector3(80f,0f,0f);
        Transform outboundRoot, outboundScreen, outboundYoke;
        OzL01Film outboundShip;
        Light outboundKey,outboundFill,outboundSun,outboundRim;
        Material outboundPlanet;
        float outboundFar;

        Light DepartureLamp(string title,Vector3 position,Color color,float energy,float range)
        {
            var l=AddLight(title,LightType.Point,position,position,color,energy,range);
            l.cullingMask=1<<Layer;
            l.transform.SetParent(outboundRoot,true);
            return l;
        }

        void CommandSeat()
        {
            escapeBoxMesh=EscapeCaseMesh();
            var hub=escapeCabin=EscapeRoot("Command seat",outboundRoot,PilotMark);
            escapeHull=Lit(new Color32(42,53,60,255),.52f,.47f);
            escapeGrey=Lit(new Color32(77,81,77,255),.48f,.65f);
            escapeSteel=Lit(new Color32(151,155,147,255),.59f,.72f);
            escapePad=Lit(new Color32(26,30,30,255),.32f,.11f);
            escapeGold=Lit(new Color32(225,141,37,255),.61f,.48f);
            escapeAmber=Glow(new Color32(147,50,5,255),new Color(1f,.25f,.024f),2.71f);
            escapeMint=Glow(new Color32(12,82,74,255),new Color(.066f,.85f,.63f),2.374f);
            escapeFaint=Lit(new Color32(81,22,12,255),.64f,.18f);
            var seat=EscapeRoot("Seat frame",hub,new Vector3(0,0,-.385f));
            EscapePiece(seat,"Frame",new Vector3(0,1.343f,-.2f),new Vector3(.998f,1.601f,.216f),escapeGrey);
            EscapePiece(seat,"Leather",new Vector3(0,1.352f,-.103f),new Vector3(.908f,1.338f,.194f),escapePad);
            EscapePiece(seat,"Headrest",new Vector3(0,1.947f,-.041f),new Vector3(.663f,.34f,.228f),escapePad);
            EscapePiece(seat,"Trim",new Vector3(0,2.066f,-.083f),new Vector3(.596f,.023f,.225f),escapeGold);
            EscapePiece(hub,"Lintel",new Vector3(0,2.791f,-.85f),new Vector3(5.81f,.172f,.313f),escapeGrey);
            EscapePiece(hub,"Window sill",new Vector3(0,1.243f,-.976f),new Vector3(5.6f,.214f,.278f),escapeGrey);
            EscapePiece(hub,"Sill trim",new Vector3(0,1.315f,-.851f),new Vector3(5.6f,.047f,.045f),escapeSteel);
            EscapePiece(hub,"Hull",new Vector3(0,.179f,-1.2f),new Vector3(6f,2.01f,.485f),escapeHull);
            for (int side=-1;side<=1;side+=2)
            {
                float x=.441f*side;
                EscapePiece(seat,"Harness",new Vector3(x,1.42f,-.067f),new Vector3(.121f,.918f,.241f),escapeHull);
                EscapePiece(seat,"Clip",new Vector3(x,1.745f,.047f),new Vector3(.097f,.1f,.036f),escapeSteel);
                EscapePiece(hub,"Glazing strut",new Vector3(side*1.014f,2.063f,-.949f),new Vector3(.114f,2.024f,.183f),escapeHull,side*27f);
                EscapePiece(hub,"Amber trim",new Vector3(side*1.013f,2.062f,-.859f),new Vector3(.033f,1.457f,.031f),escapeAmber,side*27f);
                EscapePiece(hub,"Outboard",new Vector3(side*1.878f,2.027f,-.84f),new Vector3(.313f,2.14f,.326f),escapeGrey,side*18f);
                var panel=EscapeRoot("Flight instruments",hub,new Vector3(side*.724f,1.052f,.643f));
                panel.localRotation=Quaternion.Euler(-14f,3.8f*side,0);
                EscapePiece(panel,"Glare shield",Vector3.zero,new Vector3(.622f,.253f,.386f),escapeHull);
                EscapePiece(panel,"Facing",new Vector3(0,.021f,.179f),new Vector3(.568f,.158f,.085f),escapeGrey);
                for(int row=0;row<3;row++)
                    EscapePiece(panel,"Vent",new Vector3(.051f*side,-.021f+.044f*row,.22f),new Vector3(.332f,.021f,.024f),escapePad);
                for(int i=0;i<6;i++)
                    EscapePiece(panel,"Telltale",new Vector3(.074f*(i-2.5f),.133f,.113f),new Vector3(.053f,.031f,.076f),i==5?escapeAmber:i==4?escapeFaint:escapeMint);
            }
            outboundYoke=EscapeRoot("Flight column",hub,new Vector3(0,1.365f,.523f));
            EscapePiece(outboundYoke,"Crossbar",Vector3.zero,new Vector3(.732f,.059f,.076f),escapeHull);
            EscapePiece(outboundYoke,"Cover",Vector3.zero,new Vector3(.218f,.127f,.103f),escapeGrey);
            EscapePiece(outboundYoke,"Post",new Vector3(0,-.239f,0),new Vector3(.105f,.48f,.112f),escapeSteel);
            for(int i=-1;i<=1;i+=2)
            {
                EscapePiece(outboundYoke,"Control",new Vector3(i*.377f,.034f,0),new Vector3(.078f,.18f,.081f),escapePad,-i*9);
                EscapePiece(outboundYoke,"Button",new Vector3(i*.391f,.124f,0),new Vector3(.057f,.031f,.054f),escapeGold);
            }
        }

        bool BeginDeparture(bool exteriorOnly=false)
        {
            outboundFar=cam.farClipPlane;
            var sky=Resources.Load<Material>("OpenZ/Shaders/OzDescent01");
            var cloud=Resources.Load<Texture2D>("OpenZ/FX/OzCloudShadow");
            if (!sky || !sky.shader || !sky.shader.isSupported || !cloud) return false;
            outboundRoot=EscapeRoot("Desert departure",transform,Vector3.zero);
            try
            {
                if(!exteriorOnly) WinCast(PilotMark,0,new Vector3(-3.4f,0,0),0,new Vector3(-4.3f,0,0),0,false);
                if(!exteriorOnly) CommandSeat();
                outboundKey=DepartureLamp("Dash key",PilotMark+new Vector3(.894f,2.414f,1.903f),new Color(1f,.889f,.704f),7.52f,4.71f);
                outboundFill=DepartureLamp("Console bounce",PilotMark+new Vector3(-.727f,1.575f,1.016f),new Color(.49f,.755f,1f),2.28f,2.945f);
                outboundSun=DepartureLamp("Window",PilotMark+new Vector3(-1.32f,2.556f,-.575f),new Color(1,.677f,.401f),7.21f,4.17f);
                outboundRim=DepartureLamp("Starlight",LaunchMark+new Vector3(3.43f,6.85f,3.56f),new Color(.63f,.797f,1f),112.57f,18.42f);
                outboundPlanet=new Material(sky){ hideFlags=HideFlags.DontSave };
                outboundPlanet.SetTexture("_CloudMask",cloud);
                var screen=GameObject.CreatePrimitive(PrimitiveType.Quad);
                screen.name="Porthole desert horizon"; screen.layer=Layer;
                screen.GetComponent<Collider>().enabled=false;
                outboundScreen=screen.transform;
                outboundScreen.SetParent(outboundRoot,false);
                var face=screen.GetComponent<Renderer>();
                face.sharedMaterial=outboundPlanet; face.shadowCastingMode=ShadowCastingMode.Off;
                face.allowOcclusionWhenDynamic=false; face.receiveShadows=false;
                face.renderingLayerMask=1u<<LightLayerBit;
                outboundShip=EscapeRoot("Outbound flight",outboundRoot,LaunchMark).gameObject.AddComponent<OzL01Film>();
                outboundShip.RigDeparture(cam,Layer);
                outboundShip.gameObject.SetActive(false);
                cam.farClipPlane=82f;
                if(dof!=null) { dof.focalLength.Override(57f); dof.aperture.Override(4.52f); }
                return true;
            }
            catch(System.Exception error)
            {
                Debug.LogError("[Departure] "+error);
                return false;
            }
        }

        void TickDeparture(float t)
        {
            const float launch=4.876f;
            float calm=OzMotion.Reduced ? .145f : 1f;
            // Keep the eye line in the original radio safe area while the
            // planet turns behind him. The first shot never racks off the jaw.
            float settle=Rise34(t,-.53f,.73f);
            float victory=Beat34(t,1.721f,.314f,.67f);
            float turn=Shape34(t,1.97f,2.52f,2.834f,3.223f);
            float denial=Beat34(t,3.245f,.252f,.449f);
            float word=Beat34(t,4.157f,.174f,.406f);
            float ready=Rise34(t,3.812f,4.699f);
            float breath=Mathf.Sin(t*2.186f);
            float move=Rise34(t,2.797f,4.918f);
            bool exterior=t>=launch;
            if(outboundShip.gameObject.activeSelf!=exterior) outboundShip.gameObject.SetActive(exterior);
            if(!exterior)
            {
                float wheel=calm*(-3.27f+2.35f*breath+9.92f*ready);
                outboundYoke.localRotation=Quaternion.AngleAxis(wheel,Vector3.forward);
                rig.drySmile=.45f*victory;
                rig.gazeYaw=9.76f-5.67f*settle-14.14f*turn+4.41f*denial-5.72f*ready+1.41f*breath;
                rig.gazePitch=9.36f*(1-settle)+3.62f*victory-3.23f*turn+4.47f*denial+4.96f*word-2.67f*ready;
                var steer=outboundYoke.localRotation;
                Vector3 r=outboundYoke.localPosition+steer*new Vector3(.384f,.089f,-.062f);
                Vector3 l=outboundYoke.localPosition+steer*new Vector3(-.384f,.089f,-.062f);
                r=Vector3.Lerp(r,new Vector3(.46f,1.662f,.417f),Shape34(t,2.813f,3.219f,3.541f,3.944f));
                WinArms(2.74f*victory+2.38f*denial+3.46f*word-1.42f*ready+.35f*breath,
                    2.71f-4.12f*turn+2.6f*denial,r,l);
                float vibration=calm*ready*(.005f*Mathf.Sin(29.3f*t)+.0023f*Mathf.Sin(64.5f*t));
                Vector3 eye=new Vector3(.391f-.183f*settle-.51f*move,1.935f+.072f*settle-.214f*move+vibration,1.294f-.093f*settle+1.208f*move);
                Vector3 target=new Vector3(.048f-.034f*settle-.096f*move,1.993f-.247f*move+.007f*breath,.102f);
                WinLens(PilotMark+eye,PilotMark+target,35.42f+3.69f*move,.025f-.087f*move,
                    calm*(.341f*breath-1.92f*ready));
                outboundSun.intensity=6.9f+3.3f*move;
                outboundFill.intensity=2.24f+.15f*breath;
                outboundKey.intensity=7.32f-.42f*settle;
                outboundPlanet.SetVector("_PlanetView",new Vector4(-.713f+.041f*t,-1.039f-.062f*settle+.51f*move,1.684f+.427f*move,.413f));
                outboundPlanet.SetVector("_Travel",new Vector4(.39f+.233f*t,cam.aspect,-.12f+.23f*move,1f));
                PlaceDepartureSky(7f);
                return;
            }

            // Track past the nose, bank close to the engine on the whoosh, then fall behind.
            // One fixed focal length. The change in apparent scale comes from the pass.
            float sec=t-launch;
            float u=Mathf.Clamp01(sec/4.864f);
            float swing=Rise34(sec,.051f,2.966f);
            float thrust=Rise34(sec,.422f,1.708f);
            float leave=Rise34(sec,1.687f,5.204f);
            float pass=Beat34(sec,1.644f,1.867f,1.673f);
            float bank=calm*(-9.24f-3.17f*pass+28.71f*swing-6.984f*leave);
            var craft=Quaternion.Euler(-5f-9.88f*thrust+4.12f*leave,-5.17f+11.72f*leave,bank);
            var azimuth=(129.7f-99.8f*swing-11.622f*leave)*Mathf.Deg2Rad;
            float range=18.41f-7.86f*pass+17.67f*leave+16.18f*u*u*u;
            var axis=new Vector3(Mathf.Sin(azimuth),-.052f+.311f*swing+.326f*pass,-Mathf.Cos(azimuth)).normalized;
            var cabin=LaunchMark+craft*new Vector3(0,2.103f,0f);
            var lead=Vector3.Cross(axis,Vector3.up).normalized;
            var aim=cabin+lead*range*(.188f-.256f*swing-.137f*leave)
                  +Vector3.up*range*(.067f-.116f*thrust-.059f*leave);
            if(dof!=null) dof.mode.Override(DepthOfFieldMode.Off);
            WinLens(cabin+range*axis,aim,41.72f,0f,calm*(3.46f-7.78f*swing-2.73f*pass+3.45f*leave));
            outboundShip.FlyDeparture(t,craft,.63f+.37f*thrust);
            outboundSun.transform.localPosition=LaunchMark+new Vector3(4.122f,6.418f,-5.97f);
            outboundSun.intensity=144.61f; outboundSun.range=16.78f;
            outboundKey.transform.localPosition=LaunchMark+new Vector3(-5.238f,6.12f,4.163f);
            outboundKey.intensity=195.27f; outboundKey.range=18.784f;
            outboundPlanet.SetVector("_PlanetView",new Vector4(.167f-.871f*swing-.263f*leave,
                -1.28f+.537f*swing+.532f*leave,1.87f+.397f*swing+1.768f*leave,.382f));
            outboundPlanet.SetVector("_Travel",new Vector4(1.472f-1.42f*u,cam.aspect,.17f-.327f*swing+.079f*leave,1f));
            PlaceDepartureSky(67f);
        }

        void PlaceDepartureSky(float depth)
        {
            outboundScreen.SetPositionAndRotation(cam.transform.position+cam.transform.forward*depth,cam.transform.rotation);
        }

        void EndDeparture()
        {
            if(cam && outboundFar>0) cam.farClipPlane=outboundFar;
            if(outboundShip) outboundShip.UnrigDeparture();
            if(outboundPlanet) Destroy(outboundPlanet);
            if(outboundRoot)
            {
                outboundRoot.gameObject.SetActive(false);
                Destroy(outboundRoot.gameObject);
                if(escapeBoxMesh && winId!="C8") Destroy(escapeBoxMesh);
            }
            outboundRoot=outboundScreen=outboundYoke=null;
            outboundPlanet=null; outboundShip=null; outboundFar=0;
        }
    }
}
