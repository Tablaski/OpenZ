// OpenZ (GPL-3.0). Dot. An isolated strip of runway behind the little screen.
// No world actors, world lights or live map objects are repurposed for this.
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Transform dotStrip, dotCastle;
        Light dotLight;
        void PrepareDotRun()
        {
            dotStrip=Station("Escape road",Vector3.right*DotOffset);
            dotStrip.SetParent(dotSet,false);
            var art=dotStrip.gameObject.AddComponent<OzFieldArtwork34>();
            var sand=Lit(new Color32(227,211,198,255),.11f,0f);
            sand.SetTexture("_BaseMap",art.Sand());
            sand.SetTextureScale("_BaseMap",new Vector2(7.5f,7.5f));
            var basePlane=Quad("Sand",Vector3.zero,new Vector2(45,45),sand,0f,dotStrip);
            basePlane.transform.localRotation=Quaternion.Euler(90f,0,0);
            // Late afternoon light behind the skyline. A gradient at the
            // horizon anchors the warm backlight on the heroes' armour.
            var sky=new Texture2D(8,128,TextureFormat.RGBA32,false,false) {
                name="Last light",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
            dotAssets.Add(sky);
            for (int j=0;j<128;++j)
            {
                var c=Color.Lerp(new Color(.956f,.646f,.391f),new Color(.213f,.448f,.699f),Rise34(63.5f+(j-63.5f)*2f,30f,86f));
                for (int i=0;i<8;i++) sky.SetPixel(i,j,c);
            }
            sky.Apply(false,true);
            var backdrop=Glow(new Color32(4,4,4,255),Color.white,.935f);
            backdrop.SetTexture("_BaseMap",sky);backdrop.SetTexture("_EmissionMap",sky);
            Quad("Horizon",new Vector3(0,3.8f,-22.178f),new Vector2(168f,64f),backdrop,180f,dotStrip);
            var rock=new[] {Lit(new Color32(113,64,43,255),.14f,0f),
                Lit(new Color32(172,88,51,255),.17f,0f),Lit(new Color32(208,124,73,255),.13f,0f),
                Lit(new Color32(222,141,94,255),.12f,0f)};
            int before=transform.childCount;
            for(int i=-7;i<=7;i++)
                Butte34(rock,new Vector3(i*3.679f,-.175f,-17.84f-.76f*Mathf.Cos(i)),
                    3.734f+1.031f*Mathf.Sin(2.31f*i+.84f)+.435f*Mathf.Cos(1.134f*i),2.69f,i+8);
            Butte34(rock,new Vector3(-7.281f,-.17f,-6.11f),2.846f,2.045f,17);
            Butte34(rock,new Vector3(8.11f,-.112f,-8.86f),3.29f,2.29f,23);
            Plant34("PalmA",-4.525f,-3.22f,3.126f,41);
            Plant34("PalmB",5.021f,-4.175f,3.798f,32);
            Plant34("CactusA",3.494f,-1.778f,1.684f,13);
            Plant34("CactusB",-3.03f,1.988f,1.428f,29);
            Plant34("CactusB",3.53f,6.418f,1.713f,66);
            Plant34("CactusA",-3.634f,8.558f,1.267f,-12);
            for (int i=0;i<18;i++)
            {
                float side=(i&1)==0?1f:-1f;
                float scale=.186f+.0573f*(i%4);
                Plant34(i%3==0?"StoneC":"Shrub",side*(1.847f+.74f*Mathf.Sin(i*2.15f)+.072f*(i%3)),
                    -3.916f+.939f*i,scale,32f*i);
            }
            // Shared biome helpers return stage-local dressing; move just
            // those new roots onto the isolated strip in one pass.
            while(transform.childCount>before) transform.GetChild(before).SetParent(dotStrip,false);
            CopyDotFort();
            var keySun=AddLight("Setting sun",LightType.Spot,new Vector3(-3.48f,7.56f,.743f),
                new Vector3(.971f,1.16f,-5.74f),new Color(1f,.82f,.66f),79.5f,30.16f,115f,false,dotStrip);
            keySun.innerSpotAngle=78f;
            AddLight("Sky",LightType.Point,new Vector3(1.7f,3.81f,2.862f),
                Vector3.zero,new Color(.63f,.78f,1),8.6f,9.872f,60,false,dotStrip);
            AddLight("Track",LightType.Spot,new Vector3(-1.41f,7.17f,10.253f),
                new Vector3(1.27f,.17f,6.152f),new Color(1f,.817f,.63f),67.5f,18.79f,108f,false,dotStrip);
            dotLight=AddLight("Pressure wave",LightType.Point,new Vector3(0,1.51f,-10.65f),
                Vector3.zero,new Color(1f,.286f,.04f),23f,15f,60f,false,dotStrip);
            BuildDotDust();
            foreach(var tr in dotStrip.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer=Layer;
            foreach(var r in dotStrip.GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask=LightMask;
                r.lightProbeUsage=LightProbeUsage.Off;
                r.shadowCastingMode=ShadowCastingMode.Off;
            }

        }

        void CopyDotFort()
        {
            // ZGame.Prefab only holds mobile units on campaign maps. Copy
            // intact render data from a real fort, never its active scripts,
            // colliders, dynamic state, team or world-space transform.
            Transform model=null;
            if(ZGame.I)
            {
                foreach(var pair in ZGame.I.StaticViews)
                {
                    var go=pair.Value;
                    if(!go || !go.name.StartsWith("fort_",System.StringComparison.OrdinalIgnoreCase)) continue;
                    var m=go.transform.Find("Model");
                    if(!m || !m.Find("FortBase")) continue;
                    model=m;
                    if(go.activeInHierarchy && m.GetComponentInChildren<MeshRenderer>()) break;
                }
            }
            if(!model)
            {
                foreach(var filter in FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                    if(filter.name=="FortBase" && filter.sharedMesh)
                    {
                        model=filter.transform.parent; break;
                    }
            }
            if(!model)
            {
                Debug.LogWarning("[BlueDot] No fort geometry present");
                return;
            }
            var goFort=new GameObject("Outpost in retreat");
            goFort.SetActive(false);
            dotCastle=goFort.transform;
            dotCastle.SetParent(dotStrip,false);
            var basePiece=model.Find("FortBase").GetComponent<MeshFilter>();
            Bounds bounds=basePiece.sharedMesh.bounds;
            float size=6.9f/Mathf.Max(.001f,bounds.size.x);
            var floor=new Vector3(-bounds.center.x,-bounds.min.y,-bounds.center.z);
            int sections=0;
            void Copy(Transform source,Transform parent,bool first)
            {
                string id=source.name;
                if(!first && !id.StartsWith("Fort") && !id.StartsWith("gate_")) return;
                var key=new GameObject(id).transform;
                key.SetParent(parent,false);
                key.localScale=first ? Vector3.one : source.localScale;
                key.SetLocalPositionAndRotation(first?floor:source.localPosition,first?Quaternion.identity:source.localRotation);
                var mf=source.GetComponent<MeshFilter>();
                var mr=source.GetComponent<MeshRenderer>();
                if(mf && mf.sharedMesh && mr)
                {
                    key.gameObject.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
                    key.gameObject.AddComponent<MeshRenderer>().sharedMaterials=mr.sharedMaterials;
                    sections++;
                }
                foreach(Transform child in source) Copy(child,key,false);
            }
            Copy(model,dotCastle,true);
            dotCastle.localPosition=new Vector3(1.134f,-.062f,-12.924f);
            dotCastle.localRotation=Quaternion.Euler(0,-14f,0);
            dotCastle.localScale=Vector3.one*size;
            var paint=goFort.AddComponent<TeamPaint>();
            paint.Team=TeamColors.Shown(Team.Blue);
            goFort.SetActive(true);
            Debug.Log($"[BlueDot] {sections} fort meshes, scaled bounds {bounds.size*size}");
        }
    }
}
