// OpenZ, GPL-3.0
using UnityEngine;
namespace OpenZ
{
    public sealed partial class ZodStage
    {
        Material discoRust,discoTrim,discoInk,discoIron,discoAlloy,discoRubber,
            discoGold,discoScale,discoLabel,discoLamp;
        Material DiscoLit(byte r, byte g, byte b,float smooth=.27f,float metal=.23f)
        {
            var m=Lit(new Color32(r,g,b,255),smooth,metal);
            discoOwned.Add(m);return m;
        }
        Material DiscoGlow(byte r,byte g,byte b,Color tone,float gain)
        {
            var m=Glow(new Color32(r,g,b,255),tone,gain);
            discoOwned.Add(m);return m;
        }
        void DiscoField()
        {
            discoRust=DiscoLit(125,69,39);
            discoTrim=DiscoLit(113,125,133,.54f,.52f);
            discoInk=DiscoLit(25,27,34);
            discoIron=DiscoLit(58,62,70,.41f,.42f);
            discoAlloy=DiscoLit(189,197,196,.46f,.49f);
            discoRubber=DiscoLit(16,18,24,.24f,.06f);
            discoGold=DiscoLit(252,156,35);
            discoLabel=DiscoLit(236,209,152);
            discoScale=DiscoGlow(96,104,67,new Color(.63f,.78f,.11f),.41f);
            discoLamp=DiscoGlow(241,147,35,new Color(1f,.42f,.035f),1.87f);
            var mesh=new DiscoMesh(this);
            var sky=DiscoGlow(4,5,7,Color.white,.96f);
            var map=new Texture2D(384,192,TextureFormat.RGBA32,false)
                {name="Dry lake at sunset",wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[384*192];
            for(int i=0;i<384;i++)
            {
                float x=i/383f;
                float ridge=.081f+.048f*Mathf.PerlinNoise(x*10,8.2f)+.008f*Mathf.Sin(149*x);
                for(int j=0;j<192;j++)
                {
                    float y=j/191f;
                    var c=Color.Lerp(new Color(1f,.84f,.63f),new Color(.31f,.565f,.83f),
                        Mathf.Clamp01((y-.09f)*1.58f));
                    float haze=Mathf.PerlinNoise(8f*x,36*y);
                    c=Color.Lerp(c,new Color(.95f,.89f,.86f),Mathf.Max(0,haze-.44f)*.51f);
                    if (y<ridge+.041f*Mathf.Sin(x*57f+.6f))c=new Color(.86f,.58f,.39f);
                    if (y<ridge)c=new Color(.61f,.38f,.26f);
                    px[j*384+i]=c;
                }
            }
            map.SetPixels32(px);map.Apply(false,true);discoOwned.Add(map);
            sky.SetTexture("_EmissionMap",map);
            mesh.Wedge(sky,new Vector3(-65,-1,-5),new Vector3(65,-1,-5),new Vector3(-65,75,-5),76f/22f);
            mesh.Block(DiscoLit(141,90,58,.12f,0),0,-.17f,5,65,.332f,27);
            mesh.Block(DiscoLit(75,41,26,.11f,0),0,-.003f,0,2.52f,.009f,1.04f);
            mesh.Finish(discoSet,"Sunset");
            Light Spot(string name,Vector3 p,Vector3 aim,Color col,float power,float range,float angle=64)
            {
                var l=AddLight(name,LightType.Spot,p+DiscoOrigin,aim+DiscoOrigin,col,power,range,angle);
                l.transform.SetParent(discoSet,true);
                return l;
            }
            var warm=new Color(1f,.81f,.65f);
            var cool=new Color(.62f,.76f,1f);
            Spot("Sun",new Vector3(2.26f,3.8f,2.73f),Vector3.up*1.22f,warm,17f,6f);
            Spot("Bounce",new Vector3(-2,1.92f,2.15f),Vector3.up*1.32f,cool,5f,5.3f);
            Spot("Helmet glint",new Vector3(-.69f,3.2f,-1.7f),Vector3.up*1.71f,warm,9f,4f);
            discoLeft=Spot("Stage L",new Vector3(3.21f,7,8),new Vector3(6,4,0),warm,55f,18,79);
            discoRight=Spot("Stage R",new Vector3(-3.1f,7,8),new Vector3(-6,4,0),cool,51f,18,79);
        }
    }
}
