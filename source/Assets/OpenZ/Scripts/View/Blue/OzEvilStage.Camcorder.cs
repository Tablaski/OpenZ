// OpenZ, GPL-3.0
// Portable video camera on the actual HQ stage. The optics, display and
// controls share the same rigid frame as the operator's two contact points.
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Transform retakeSet, handycam, tallyLamp, camDisplay;
        Material standbyMat, recordingMat, emptyMat;
        readonly List<Object> retakeArt = new List<Object>();

        // Rounded metal pressings. A bevel at each edge catches the stage rim
        // light, including on the LCD insert. Keep flat areas truly planar.
        void CamShell(string label, Transform parent, Vector3 pos, Vector3 size, float radius, Material paint)
        {
            Vector3 half = size*.5f;
            float b = Mathf.Min(radius, .95f*Mathf.Min(half.x,Mathf.Min(half.y,half.z)));
            Vector3 inner = half-Vector3.one*b;
            var v = new List<Vector3>(96);
            var n = new List<Vector3>(96);
            var tris = new List<int>(324);
            for (int face=0;face<6;face++)
            {
                int z=face/2, x=(z+1)%3, y=(z+2)%3;
                int first=v.Count;
                float s = (face&1)==0 ? 1f : -1f;
                for (int j=0;j<4;j++) for(int i=0;i<4;i++)
                {
                    Vector3 p = Vector3.zero;
                    p[z]=s*half[z];
                    p[x]=s*(i==0?-half[x]:i==1?-inner[x]:i==2?inner[x]:half[x]);
                    p[y]=j==0?-half[y]:j==1?-inner[y]:j==2?inner[y]:half[y];
                    Vector3 core=Vector3.Max(-inner,Vector3.Min(inner,p));
                    Vector3 normal=(p-core).normalized;
                    v.Add(core+b*normal); n.Add(normal);
                    if (i==3 || j==3) continue;
                    int a=first+j*4+i;
                    tris.Add(a);tris.Add(a+1);tris.Add(a+5);
                    tris.Add(a);tris.Add(a+5);tris.Add(a+4);
                }
            }
            var mesh=new Mesh {name=label,hideFlags=HideFlags.DontSave};
            retakeArt.Add(mesh);
            mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetTriangles(tris,0);
            var go=new GameObject(label);
            go.transform.SetParent(parent,false);go.transform.localPosition=pos;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>();
            Dress(go,paint,true);
        }

        // A backlit status display printed in the field camera's own housing.
        // Fixed pixel type avoids font fallbacks on Mac and Linux players.
        Material SlateLCD(int state)
        {
            const int w=360,h=200;
            var bg=new Color32(9,27,34,255);
            var mint=new Color32(187,255,234,255);
            var fine=new Color32(70,147,153,255);
            var amber=new Color32(255,195,55,255);
            var red=new Color32(255,62,41,255);
            var px=new Color32[w*h];
            void Rect(int x,int y,int width,int height,Color32 ink)
            {
                for(int j=y;j<y+height;j++)
                    for(int i=x;i<x+width;i++) px[(h-1-j)*w+i]=ink;
            }
            void Digit(string rows,int x,int y,int step,Color32 ink)
            {
                for(int j=0;j<7;j++)
                {
                    int bits=System.Convert.ToInt32(rows.Substring(j*2,2),16);
                    for(int i=0;i<5;i++)
                        if((bits&(16>>i))!=0) Rect(x+step*i,y+step*j,step,step,ink);
                }
            }
            void Word(string str,int x,int y,int step,Color32 ink)
            {
                foreach(char ch in str)
                {
                    string bits=ch switch {
                        'S'=>"0F10100E01011E",'T'=>"1F040404040404",'B'=>"1E11111E11111E",
                        'Y'=>"11110A04040404",'R'=>"1E11111E141211",'E'=>"1F10101E10101F",
                        'C'=>"0F10101010100F",'A'=>"0E11111F111111",'L'=>"1010101010101F",
                        'O'=>"0E11111111110E",'W'=>"1111111515150A",'0'=>"0E11111111110E",
                        _=>null };
                    if(bits!=null)Digit(bits,x,y,step,ink);
                    x+=6*step;
                }
            }
            Rect(0,0,w,h,bg);
            for(int j=0;j<h;j+=4)Rect(0,j,w,1,new Color32(15,35,42,255));
            Rect(17,72,326,2,fine);
            Rect(17,168,326,2,fine);
            if(state==0) Word("STBY",20,13,7,amber);
            else if(state==1)
            {
                Rect(22,25,26,26,red);
                Word("REC",65,13,7,red);
            }
            else Word("LOW",20,13,7,red);
            Rect(257,16,76,41,state==2?red:mint); Rect(333,27,8,19,state==2?red:mint);
            Rect(262,21,66,31,bg);
            if(state!=2)Rect(267,26,13,21,red);
            if(state==2) Word("BATTERY",17,92,8,amber);
            else
            {
                int x=20;
                for(int i=0;i<8;i++)
                {
                    if(i==2 || i==5)
                    {
                        Rect(x+2,104,10,10,mint); Rect(x+2,132,10,10,mint); x+=23;
                    }
                    else { Word("0",x,88,8,mint); x+=46; }
                }
            }
            for(int j=0;j<32;j++) Rect(21+10*j,180,7,5,j<(state==1?16:4)?mint:fine);
            var lcd=new Texture2D(w,h,TextureFormat.RGBA32,true)
                { name="Camera status "+state,wrapMode=TextureWrapMode.Clamp,
                  filterMode=FilterMode.Trilinear,anisoLevel=4,hideFlags=HideFlags.DontSave };
            lcd.SetPixels32(px);lcd.Apply(true,true);retakeArt.Add(lcd);
            var m=Glow(new Color32(82,90,98,255),Color.white,1.56f);
            m.SetTexture("_BaseMap",lcd);m.SetTexture("_EmissionMap",lcd);m.SetFloat("_Smoothness",.27f);
            return m;
        }

        void PrepareRetake()
        {
            CalibratePass34();
            if(retakeSet) return;
            retakeSet=Station("Second unit",Vector3.zero);
            retakeSet.gameObject.SetActive(false);
            handycam=Station("News camera",Vector3.zero);
            handycam.SetParent(retakeSet,false);
            var body=Lit(new Color32(48,64,78,255),.54f,.56f);
            var rubber=Lit(new Color32(22,25,31,255),.2f,.09f);
            var steel=Lit(new Color32(145,153,159,255),.59f,.65f);
            var badge=Glow(new Color32(221,148,34,255),new Color(.44f,.14f,.011f),.61f);
            var blue=Lit(new Color32(32,79,158,255),.46f,.49f);
            var signal=Glow(new Color32(199,14,9,255),new Color(1f,.021f,.005f),3.7f);
            var key=Lit(new Color32(194,43,25,255),.39f,.21f);
            var lens=Glow(new Color32(6,23,41,255),new Color(.01f,.091f,.138f),1.2f);
            var reflection=Glow(new Color32(162,213,225,255),new Color(.44f,.8f,1f),1.2f);
            var glass=Lit(new Color32(10,16,25,255),.9f,.62f);
            // BS-01 has to stand on his hard case to film at the general's eyeline.
            var stage=Station("Flight case",OperatorMark-Vector3.up*.326f,-17f);
            stage.SetParent(retakeSet,false);
            CamShell("Road case",stage,Vector3.zero,new Vector3(1.043f,.628f,.854f),.054f,body);
            foreach(float sign in new[]{-1f,1f})
            {
                Box("Lid edge",new Vector3(0,sign*.285f,0),new Vector3(1.056f,.032f,.87f),steel,stage);
                Box("Reinforcement",new Vector3(.471f*sign,0,.423f),new Vector3(.058f,.589f,.022f),steel,stage);
                Box("Fastener",new Vector3(.322f*sign,.153f,.425f),new Vector3(.102f,.147f,.019f),rubber,stage);
                Box("Latch",new Vector3(.322f*sign,.156f,.44f),new Vector3(.06f,.087f,.015f),steel,stage);
            }
            Box("Tread",new Vector3(0,.313f,0),new Vector3(.972f,.025f,.805f),rubber,stage);
            void Shell(string name,Vector3 centre,Vector3 size,float bevel, Material m)
                =>CamShell(name,handycam,centre,size,bevel,m);
            void Band(string name,float z,float diameter,float depth,Material m)
            {
                var ring=Shape34(name,PrimitiveType.Cylinder,handycam,new Vector3(0,.009f,z),
                    new Vector3(diameter,depth*.5f,diameter),m);
                ring.localRotation=Quaternion.Euler(90f,0f,0f);
            }
            Shell("Rear pack",new Vector3(0,.004f,-.132f),new Vector3(.222f,.192f,.103f),.019f,rubber);
            Shell("Camera body",Vector3.zero,new Vector3(.266f,.222f,.312f),.028f,body);
            Shell("Enamel cover",new Vector3(0,.025f,-.016f),new Vector3(.277f,.123f,.229f),.015f,blue);
            Shell("Cold shoe",new Vector3(0,.117f,.01f),new Vector3(.13f,.032f,.174f),.009f,steel);
            Shell("Handle",new Vector3(0,.178f,-.008f),new Vector3(.056f,.039f,.249f),.016f,rubber);
            for(int s=-1;s<=1;s+=2)
            {
                Shell("Handle bracket",new Vector3(0,.142f,.088f*s),new Vector3(.045f,.084f,.036f),.01f,body);
                Shell("Reflective strip",new Vector3(.139f*s,.049f,-.002f),new Vector3(.006f,.014f,.19f),.002f,badge);
                for(int j=0;j<5;j++)
                    Box("Vent",new Vector3(.139f*s,.003f,.072f-.019f*j),new Vector3(.007f,.046f,.008f),rubber,handycam,false);
            }
            Band("Mount",.154f,.208f,.069f,steel);
            Band("Focus",.208f,.195f,.095f,rubber);
            for(int j=0;j<4;j++) Band("Knurl",.195f+.014f*j,.202f,.009f,body);
            Band("Brass index",.252f,.198f,.014f,badge);
            Band("Shade",.287f,.232f,.056f,rubber);
            Band("Lip",.317f,.238f,.008f,steel);
            Band("Baffle",.323f,.211f,.008f,rubber);
            Band("Coating",.329f,.172f,.007f,lens);
            Band("Iris",.334f,.12f,.005f,glass);
            Shape34("Catch light",PrimitiveType.Sphere,handycam,new Vector3(.035f,.055f,.337f),
                new Vector3(.05f,.015f,.005f),reflection,false).localRotation=Quaternion.Euler(0,0,-37);
            Shell("Viewfinder",new Vector3(-.085f,.074f,-.154f),new Vector3(.119f,.094f,.137f),.022f,rubber);
            Shell("Rubber cup",new Vector3(-.085f,.074f,-.225f),new Vector3(.14f,.112f,.035f),.013f,body);
            Shell("Finder",new Vector3(-.085f,.074f,-.245f),new Vector3(.104f,.072f,.011f),.005f,glass);
            Shell("Tally hood",new Vector3(-.101f,.081f,.157f),new Vector3(.071f,.04f,.035f),.006f,rubber);
            tallyLamp=Shape34("On air",PrimitiveType.Sphere,handycam,new Vector3(-.101f,.081f,.175f),
                new Vector3(.044f,.021f,.014f),signal,false);
            tallyLamp.gameObject.SetActive(false);
            Shell("Right grip",new Vector3(.142f,-.082f,-.021f),new Vector3(.065f,.168f,.088f),.016f,rubber);
            Shell("Front grip",new Vector3(-.106f,-.117f,.123f),new Vector3(.057f,.138f,.058f),.012f,rubber);
            Shell("Trigger",new Vector3(.14f,-.004f,-.067f),new Vector3(.042f,.037f,.024f),.009f,key);
            Shell("Hinge",new Vector3(.132f,.032f,-.135f),new Vector3(.042f,.16f,.068f),.012f,steel);
            Shell("Monitor arm",new Vector3(.178f,.037f,-.132f),new Vector3(.098f,.104f,.032f),.006f,body);
            Shell("Monitor pivot",new Vector3(.219f,.037f,-.136f),new Vector3(.033f,.14f,.049f),.007f,steel);
            Shell("Display case",new Vector3(.377f,.041f,-.142f),new Vector3(.324f,.192f,.042f),.012f,rubber);
            // The lid faces the audience when the operator lowers his camera.
            Shell("Fold-out cover",new Vector3(.377f,.041f,-.12f),new Vector3(.304f,.17f,.015f),.006f,body);
            Shell("Lid inset",new Vector3(.377f,.041f,-.111f),new Vector3(.272f,.12f,.006f),.002f,blue);
            Box("Gold stripe",new Vector3(.377f,.012f,-.107f),new Vector3(.268f,.012f,.004f),badge,handycam,false);
            for (int j=0;j<3;j++)
            {
                var mark=Shape34("HQ stripe",PrimitiveType.Cube,handycam,new Vector3(.279f+.035f*j,.066f,-.106f),
                    new Vector3(.018f,.052f,.005f),steel,false);
                mark.localRotation=Quaternion.Euler(0,0,-24f);
            }
            for(int j=0;j<4;j++)
                Box("Speaker slit",new Vector3(.469f-.018f*j,.062f,-.106f),new Vector3(.009f,.041f,.005f),rubber,handycam,false);
            Shell("Aluminium surround",new Vector3(.377f,.041f,-.161f),new Vector3(.305f,.174f,.009f),.004f,steel);
            Shell("Bezel",new Vector3(.377f,.041f,-.166f),new Vector3(.299f,.168f,.005f),.002f,body);
            standbyMat=SlateLCD(0);recordingMat=SlateLCD(1);emptyMat=SlateLCD(2);
            camDisplay=Quad("LCD",new Vector3(.377f,.041f,-.17f),new Vector2(.2835f,.1575f),
                standbyMat,0f,handycam).transform;
            // Group static details by paint once. Moving lamp and display are independent.
            BatchRig(stage);
            BatchRig(handycam);
        }

        void BatchRig(Transform part)
        {
            var groups=new Dictionary<Material,List<CombineInstance>>();
            foreach(var r in part.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(r.transform==camDisplay || r.transform==tallyLamp || !r.sharedMaterial) continue;
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                if(!mesh || !mesh.isReadable) continue;
                if(!groups.TryGetValue(r.sharedMaterial,out var items))
                    groups[r.sharedMaterial]=items=new List<CombineInstance>();
                items.Add(new CombineInstance { mesh=mesh, transform=part.worldToLocalMatrix*r.transform.localToWorldMatrix });
                r.gameObject.SetActive(false);
                Destroy(r.gameObject);
            }
            foreach(var g in groups)
            {
                var shape=new Mesh { name=part.name+" trim", hideFlags=HideFlags.DontSave };
                retakeArt.Add(shape);shape.CombineMeshes(g.Value.ToArray(),true,true);
                var go=new GameObject(shape.name);
                go.transform.SetParent(part,false);
                go.AddComponent<MeshFilter>().sharedMesh=shape;
                go.AddComponent<MeshRenderer>();Dress(go,g.Key,true);
            }
        }

        void ReleaseRetakeArt()
        {
            foreach(var asset in retakeArt) if(asset) Destroy(asset);
            retakeArt.Clear();
        }
    }
}
