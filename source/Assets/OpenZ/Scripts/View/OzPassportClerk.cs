using System;
using UnityEngine;

namespace OpenZ.View
{
    // The local officer is the same BS01 grunt as the passengers, in port colours.
    // The two hands are solved from the bind pose, independent of the RTS animation clock.
    [DefaultExecutionOrder(270)]
    public sealed class OzPassportClerk : MonoBehaviour
    {
        const float HeightScale=.704f;
        Transform head,headDrive,jaw,stamp;
        Vector3 chin;
        Quaternion neutralHead;
        Arm stamping,resting;
        Material green,piping,black,gold,ivory,rubber,optic;
        readonly Transform[] lids = new Transform[2];
        readonly Vector3[] rests = new Vector3[2];
        Mesh top;
        Material wood,padInk,laminate;
        readonly Transform[] whiskers=new Transform[2];
        readonly Vector3[] roots=new Vector3[2];
        readonly Quaternion[] restQ=new Quaternion[2];
        readonly System.Collections.Generic.List<Mesh> owned=new System.Collections.Generic.List<Mesh>();

        static Transform Bone(Transform parent,string name)
        {
            foreach(var node in parent.GetComponentsInChildren<Transform>(true))
                if(node.name==name)return node;
            throw new InvalidOperationException("Missing BS01 joint "+name);
        }
        static Transform Node(Transform parent,string name)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }

        sealed class Arm
        {
            readonly Transform body,upper,lower,hand;
            readonly Quaternion restA,restB,handPose;
            readonly Vector3 elbow;
            readonly float a,b;
            public Arm(Transform body,Transform model,bool right)
            {
                this.body=body;
                string prefix=right?"mixamorigRight":"mixamorigLeft";
                upper=Bone(model,prefix+"Arm");
                lower=Bone(model,prefix+"ForeArm");
                hand=Bone(model,prefix+"Hand");
                restA=upper.localRotation;restB=lower.localRotation;
                a=Vector3.Distance(upper.position,lower.position);
                b=Vector3.Distance(lower.position,hand.position);
                elbow=new Vector3(right?-1:1,-.44f,.56f);
                var hold=Bone(model,right?"Grip":"LeftHandGrip");
                var toward=right?new Vector3(-.042f,-.062f,-.126f):new Vector3(0,-.045f,-.105f);
                handPose=Quaternion.FromToRotation(body.InverseTransformDirection(hold.position-hand.position),toward)*
                    (Quaternion.Inverse(body.rotation)*hand.rotation);
            }
            public void Reach(Vector3 wrist)
            {
                upper.localRotation=restA;
                lower.localRotation=restB;
                Vector3 ray=body.TransformPoint(wrist)-upper.position;
                float d=Mathf.Clamp(ray.magnitude,Mathf.Abs(a-b)+.0001f,a+b-.0001f);
                Vector3 axis=ray.normalized;
                Vector3 side=Vector3.ProjectOnPlane(body.TransformDirection(elbow),axis).normalized;
                float along=(a*a+d*d-b*b)/(2*d);
                Vector3 bend=axis*along+side*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,bend)*upper.rotation;
                lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,upper.position+axis*d-lower.position)*lower.rotation;
                hand.rotation=body.rotation*handPose;
            }
        }

        public static GameObject Create(Transform parent)
        {
            var src=ZGame.I?ZGame.I.Prefab("Z_bs01_grunt"):null;
            if(!src)throw new InvalidOperationException("Missing Z_bs01_grunt in L01");
            var root=Node(parent,"Border Clerk 07").gameObject;
            root.SetActive(false);
            var rig=root.AddComponent<OzPassportClerk>();
            rig.Build(src);
            root.SetActive(true);
            Pose(root,0,0,0);
            return root;
        }

        void Build(GameObject src)
        {
            var g=Instantiate(src,transform,false);
            g.name="Officer | BS01 grunt";
            g.transform.localScale=Vector3.one*HeightScale;
            g.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            foreach(var a in g.GetComponentsInChildren<Animator>(true))a.enabled=false;
            foreach(var c in g.GetComponentsInChildren<Collider>(true))c.enabled=false;
            foreach(var component in g.GetComponentsInChildren<MonoBehaviour>(true))
                if(component)component.enabled=false;
            // Keep the original baked body, type kit, face and their material masks.
            // Remove the carried prop and replace the white helmet shell with the officer cap.
            var block=new MaterialPropertyBlock();
            foreach(var r in g.GetComponentsInChildren<Renderer>(true))
            {
                if(r.name=="BS01_Kit_Grunt_Core_Head" || r.name.StartsWith("BS01_Weapon_",StringComparison.Ordinal)){r.enabled=false;continue;}
                if(r is SkinnedMeshRenderer body)body.updateWhenOffscreen=true;
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                {
                    if(!mats[i] || !mats[i].HasProperty("_TeamColor"))continue;
                    r.GetPropertyBlock(block,i);
                    block.SetColor("_TeamColor",new Color(.15f,.405f,.234f,1));
                    block.SetVector("_OZTeamVivid",new Vector4(.018f,.137f,.044f,1.35f));
                    block.SetVector("_OZTeamGlow",new Vector4(.002f,.011f,.004f,0));
                    r.SetPropertyBlock(block,i);
                }
            }
            head=Bone(g.transform,"mixamorigHead");
            neutralHead=head.localRotation;
            head.localScale*=1.14f;
            var pivot=Node(transform,"Body");
            headDrive=Node(pivot,"Head");
            headDrive.position=head.position;
            stamping=new Arm(transform,g.transform,true);
            resting=new Arm(transform,g.transform,false);
            green=Enamel("Bottle green",26,104,57,.16f);
            piping=Enamel("Braided cord",43,150,84,.34f);
            gold=Enamel("Brass",225,167,63,.51f);
            black=Enamel("Patent peak",19,25,26,.29f);
            rubber=Enamel("Stamp pad",37,33,40,.12f);
            ivory=Enamel("Enamel card",228,217,174,.04f);
            MakeCap();
            // The unlit BS01 eye cores disappear under the peak at counter distance.
            // Seat the lenses on the existing eye bosses, with heavy upper shutters.
            optic=Enamel("Amber lenses",255,174,48,.08f);
            optic.EnableKeyword("_EMISSION");
            optic.SetColor("_EmissionColor",new Color(1.4f,.42f,.055f));
            for(int i=0;i<2;i++)
            {
                float x=.008f+(i==0?-.040f:.040f);
                var center=new Vector3(x,1.574f,-.141f);
                Piece("Goggle",PrimitiveType.Sphere,head,center,new Vector3(.076f,.075f,.058f),black);
                Piece("Eye",PrimitiveType.Sphere,head,center+new Vector3(0,-.002f,-.025f),new Vector3(.051f,.047f,.018f),optic);
                Piece("Iris",PrimitiveType.Sphere,head,center+new Vector3(-.003f,-.004f,-.034f),new Vector3(.014f,.022f,.005f),black);
                var lid=Piece("Lid",PrimitiveType.Cube,head,center+new Vector3(0,.021f,-.031f),new Vector3(.067f,.036f,.024f),black);
                lids[i]=lid;rests[i]=lid.localPosition;
            }
            // The jaw and two independently sprung whiskers articulate below the BS01 eyes.
            jaw=Piece("Mouth",PrimitiveType.Sphere,head,new Vector3(.009f,1.477f,-.176f),new Vector3(.065f,.011f,.013f),black);
            chin=jaw.localPosition;
            for (int i=0;i<2;i++) Whisker(i);

            // The old card was under the convex chest plate. Pin the new one tangent to
            // the brass trim, clear of the dial and facing the desk lens.
            var breast=Bone(g.transform,"mixamorigSpine2");
            var badge=Node(transform,"Officer BOLT / 07");
            badge.localPosition=new Vector3(.149f,1.263f,-.236f);
            badge.localRotation=Quaternion.Euler(10f,-14f,0f);
            // Small embossed port card. Keep the same pin depth against the curved plate.
            badge.localScale=new Vector3(.51f,.54f,1f);
            Local(badge,"Clip",PrimitiveType.Cube,Vector3.zero,new Vector3(.212f,.087f,.022f),black);
            Local(badge,"Bezel",PrimitiveType.Cube,new Vector3(0,0,-.013f),new Vector3(.208f,.081f,.01f),piping);
            Local(badge,"Laminate",PrimitiveType.Cube,new Vector3(0,0,-.019f),new Vector3(.198f,.070f,.004f),laminate=Enamel("Matte card",161,171,142,.045f));
            Local(badge,"Port stripe",PrimitiveType.Cube,new Vector3(-.072f,0,-.022f),new Vector3(.054f,.071f,.004f),green);
            Local(badge,"Pin",PrimitiveType.Cylinder,new Vector3(-.072f,0,-.026f),new Vector3(.021f,.002f,.021f),gold).localRotation=Quaternion.Euler(90f,0f,0f);
            Local(badge,"ID",PrimitiveType.Cube,new Vector3(.024f,.012f,-.022f),new Vector3(.112f,.013f,.003f),piping);
            Local(badge,"Port",PrimitiveType.Cube,new Vector3(.007f,-.012f,-.022f),new Vector3(.078f,.008f,.003f),green);
            badge.SetParent(breast,true);
            MakeSeal();
        }

        Transform Local(Transform parent,string label,PrimitiveType shape,Vector3 p,Vector3 size,Material finish)
        {
            var t=Piece(label,shape,parent,Vector3.zero,Vector3.one,finish);
            t.SetLocalPositionAndRotation(p,Quaternion.identity);
            t.localScale=size;
            return t;
        }

        Transform Surface(Transform parent,string label,Vector3[] vertices,int[] triangles,Material finish)
        {
            var mesh=new Mesh{name=label,vertices=vertices,triangles=triangles,hideFlags=HideFlags.DontSave};
            mesh.RecalculateNormals();mesh.RecalculateBounds();owned.Add(mesh);
            var t=Node(parent,label);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finish;
            return t;
        }

        // Two swept, curled lobes. The taper follows the cheek and turns up at each tip.
        void Whisker(int k)
        {
            float s=k==0?-1f:1f;
            const int len=20,sides=12;
            var verts=new Vector3[(len+1)*sides];var tris=new int[6*len*sides];
            int a=0;
            for(int j=0;j<=len;j++)
            {
                float t=j/(float)len;
                float r=.023f*Mathf.Pow(1f-t,.66f)*(.58f+.71f*Mathf.Sin(Mathf.PI*Mathf.Sqrt(t)));
                float dy=.007f*Mathf.Sin(t*5.9f)-.025f*t*t+.029f*Mathf.Pow(t,7);
                for(int u=0;u<sides;u++)
                {
                    int p=j*sides+u,q=j*sides+(u+1)%sides;
                    float angle=s*u*Mathf.PI*2f/sides;
                    verts[p]=new Vector3(s*(.106f*t-.004f),dy+r*Mathf.Cos(angle),.027f*t*t+.84f*r*Mathf.Sin(angle));
                    if(j==len)continue;
                    tris[a++]=p;tris[a++]=q;tris[a++]=p+sides;
                    tris[a++]=q;tris[a++]=q+sides;tris[a++]=p+sides;
                }
            }
            var blade=Surface(transform,"Moustache "+k,verts,tris,rubber);
            blade.localPosition=new Vector3(.009f,1.498f,-.179f);
            blade.SetParent(head,true);
            whiskers[k]=blade;roots[k]=blade.localPosition;restQ[k]=blade.localRotation;
        }
        // Rounded metal press, replaceable ink cushion and turned walnut grip.
        void MakeSeal()
        {
            stamp=Node(transform,"Hand");
            stamp.localRotation=Quaternion.Euler(0,128f,0); // 7 degrees on the desk, aligned to the passport
            wood=Enamel("Lacquered walnut",120,44,19,.14f);
            padInk=Enamel("Ink",18,64,61,.05f);
            void Plate(string label,float y,float width,float depth,float h,Material finish)
            {
                const int N=24;
                var verts=new Vector3[N*4+2];var tri=new int[N*24];int j=0;
                for(int r=0;r<4;r++)
                    for(int i=0;i<N;i++)
                    {
                        float a=i*2*Mathf.PI/N;
                        float c=Mathf.Cos(a),d=Mathf.Sin(a);
                        int p=i+r*N,q=(i+1)%N+r*N;
                        float bevel=(r==0 || r==3) ? .0034f : 0f;
                        verts[p]=new Vector3(Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),.29f)*(width*.5f-bevel),
                            y+(r<2?0:h)+(r==1?.003f:r==2?-.003f:0),Mathf.Sign(d)*Mathf.Pow(Mathf.Abs(d),.29f)*(depth*.5f-bevel));
                        if(r<3)
                        {
                            tri[j++]=p;tri[j++]=p+N;tri[j++]=q;tri[j++]=q;tri[j++]=p+N;tri[j++]=q+N;
                        }
                        if(r==0 || r==3)
                        {
                            int mid=N*4+(r==0?0:1);verts[mid]=new Vector3(0,verts[p].y,0);
                            tri[j++]=mid;tri[j++]=r==0?p:q;tri[j++]=r==0?q:p;
                        }
                    }
                Surface(stamp,label,verts,tri,finish);
            }
            Plate("Ink cushion",0,.215f,.108f,.012f,padInk);
            Plate("Die",.012f,.218f,.112f,.013f,black);
            Plate("Brass rim",.025f,.223f,.117f,.009f,gold);
            Plate("Lacquer",.034f,.219f,.112f,.023f,wood);
            for (int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                    Local(stamp,"Rivet",PrimitiveType.Sphere,new Vector3(.087f*i,.057f,.033f*j),new Vector3(.013f,.009f,.013f),gold);
            Local(stamp,"Z bezel",PrimitiveType.Cylinder,new Vector3(0,.063f,0),new Vector3(.106f,.009f,.106f),gold);
            Local(stamp,"Grip ferrule",PrimitiveType.Cylinder,new Vector3(0,.081f,0),new Vector3(.082f,.011f,.082f),black);
            Local(stamp,"Handle",PrimitiveType.Cylinder,new Vector3(0,.174f,0),new Vector3(.058f,.093f,.058f),wood);
            foreach(float y in new[]{.096f,.11f,.227f,.243f})
                Local(stamp,"Turned ring",PrimitiveType.Cylinder,new Vector3(0,y,0),new Vector3(.069f,.003f,.069f),gold);
            Local(stamp,"Knob",PrimitiveType.Sphere,new Vector3(0,.269f,0),new Vector3(.108f,.065f,.108f),wood);
            Local(stamp,"Cap rim",PrimitiveType.Cylinder,new Vector3(0,.297f,0),new Vector3(.064f,.004f,.064f),gold);
            Local(stamp,"Crest",PrimitiveType.Cylinder,new Vector3(0,.301f,0),new Vector3(.052f,.002f,.052f),black);
            OzBorderType.Print(stamp,"Z",new Vector3(0,.304f,0),.026f,.031f,ivory,owned).localRotation=Quaternion.Euler(90f,180f,0);
        }

        static Material Enamel(string name,byte r,byte g,byte b,float metal)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,hideFlags=HideFlags.DontSave};
            m.SetColor("_BaseColor",new Color32(r,g,b,255));
            m.SetFloat("_Metallic",metal);
            m.SetFloat("_Smoothness",.38f);
            return m;
        }
        Transform Piece(string title,PrimitiveType shape,Transform owner,Vector3 at,Vector3 size,Material finish)
        {
            var go=GameObject.CreatePrimitive(shape);
            go.name=title;
            var c=go.GetComponent<Collider>();c.enabled=false;Destroy(c);
            var item=go.transform;
            item.SetParent(transform,false);
            item.localPosition=at;
            item.localScale=size;
            item.SetParent(owner,true);
            go.GetComponent<Renderer>().sharedMaterial=finish;
            return item;
        }
        void MakeCap()
        {
            // Elliptical brim, a pitched crown and raised gold braid over the BS01 head.
            var anchor=new Vector3(.008f,1.66f,-.079f);
            Piece("Officer band",PrimitiveType.Cylinder,head,anchor,new Vector3(.298f,.033f,.286f),green);
            Piece("Hat braid",PrimitiveType.Cylinder,head,anchor-Vector3.up*.023f,new Vector3(.303f,.005f,.291f),gold);
            var visor=Piece("Peak",PrimitiveType.Cylinder,head,new Vector3(.008f,1.630f,-.174f),new Vector3(.275f,.007f,.178f),black);
            visor.Rotate(Vector3.right,-7f,Space.Self);
            var crown=Node(transform,"Peaked crown");
            crown.localPosition=anchor;
            const int N=40;
            var rings=new[]{new Vector3(.143f,.019f,.139f),new Vector3(.172f,.058f,.164f),new Vector3(.163f,.085f,.156f),new Vector3(.107f,.096f,.102f),new Vector3(.0001f,.102f,.0001f)};
            var verts=new Vector3[N*rings.Length];
            var tri=new int[N*6*(rings.Length-1)];
            int at=0;
            for(int k=0;k<rings.Length;k++)
                for(int j=0;j<N;j++)
                {
                    float a=2*Mathf.PI*j/N;
                    var r=rings[k];
                    int p=k*N+j,q=k*N+(j+1)%N;
                    verts[p]=new Vector3(Mathf.Cos(a)*r.x,r.y-Mathf.Sin(a)*r.z*.19f,Mathf.Sin(a)*r.z);
                    if(k+1==rings.Length)continue;
                    tri[at++]=p;tri[at++]=p+N;tri[at++]=q;
                    tri[at++]=q;tri[at++]=p+N;tri[at++]=q+N;
                }
            top=new Mesh{name="Officer crown",vertices=verts,triangles=tri};
            top.RecalculateNormals();top.RecalculateBounds();
            crown.gameObject.AddComponent<MeshFilter>().sharedMesh=top;
            crown.gameObject.AddComponent<MeshRenderer>().sharedMaterial=piping;
            crown.SetParent(head,true);
            Piece("Medallion",PrimitiveType.Sphere,head,new Vector3(.008f,1.682f,-.238f),new Vector3(.074f,.075f,.020f),gold);
            Piece("Medallion core",PrimitiveType.Sphere,head,new Vector3(.008f,1.682f,-.249f),new Vector3(.043f,.044f,.009f),green);
            for(int side=-1;side<=1;side+=2)
            {
                var wing=Piece("Wing",PrimitiveType.Cube,head,new Vector3(.008f+.052f*side,1.68f,-.224f),new Vector3(.051f,.016f,.013f),gold);
                wing.Rotate(Vector3.up,-18f*side,Space.Self);
            }
        }
        public static void Pose(GameObject root,float time,float talk,float stamp)
        {
            if(root)root.GetComponent<OzPassportClerk>().Sample(time,talk,stamp);
        }
        void Sample(float t,float talk,float u)
        {
            float down=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.50f,u))*
                (1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.536f,.685f,u)));
            float lift=.055f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(u/.49f));
            float away=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,.69f,u));
            var drift=away*new Vector3(.150f,.027f,.152f);
            float offset=lift-.134f*down;
            stamp.localPosition=new Vector3(-.446f,.70f+offset,-.444f)+drift;
            stamping.Reach(new Vector3(-.404f,.984f+offset,-.303f)+drift);
            resting.Reach(new Vector3(.352f,.868f,-.235f));
            headDrive.localRotation=Quaternion.Euler(-2.2f+.62f*Mathf.Sin(t*.9f)-2.4f*down,1.75f*Mathf.Sin(t*.75f),-1.6f);
            ApplyHead();
            float when = t-1.31f;
            float blink = Mathf.Max(0f,1f-Mathf.Min(Mathf.Abs(when-2.37f),Mathf.Min(Mathf.Abs(when-6.055f),Mathf.Abs(when-12.969f)))/.133f);
            for (int i=0;i<2;i++)
            {
                lids[i].localPosition=rests[i];
                lids[i].position-=transform.up*(.022f*blink);
            }
            float amp=Mathf.Clamp01(talk);
            jaw.localPosition=chin;
            jaw.position-=transform.up*(.009f*amp);
            jaw.localScale=new Vector3(.062f,.009f+.024f*amp,.014f)/Mathf.Max(.01f,head.lossyScale.x);
            for(int i=0;i<2;i++)
            {
                var blade=whiskers[i];
                float s=i==0?-1f:1f;
                float twitch=(i==1?1f:.3f)*Mathf.Sin((when-7.3f)*19f)*Mathf.Exp(-11f*Mathf.Abs(when-7.4f));
                blade.localPosition=roots[i];
                blade.localRotation=restQ[i]*Quaternion.Euler(0,0,s*(-3f+amp*(11f+3f*s)+3f*blink+11f*twitch));
                blade.position+=transform.up*(.006f*amp+.002f*Mathf.Sin(3.2f*t+i));
            }
        }
        void ApplyHead()
        {
            head.localRotation=neutralHead;
            var delta=transform.rotation*headDrive.localRotation*Quaternion.Inverse(transform.rotation);
            head.rotation=delta*head.rotation;
        }
        void LateUpdate(){if(head && headDrive)ApplyHead();}
        void OnDestroy()
        {
            if(top)Destroy(top);
            foreach(var mesh in owned)if(mesh)Destroy(mesh);
            foreach(var m in new[]{green,piping,black,gold,ivory,rubber,optic,wood,padInk,laminate})if(m)Destroy(m);
        }
    }

    // The booth's enamel type is model-space geometry. One mesh per inscription keeps
    // the lettering legible in the small radio feed without relying on an installed font.
    internal static class OzBorderType
    {
        const string Keys = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789- ";
        static readonly string[] Glyphs = {
            "7E1111117E","7F49494936","3E41414122","7F4141221C","7F49494941","7F09090901",
            "3E4149497A","7F0808087F","41417F4141","2040413F01","7F08142241","7F40404040",
            "7F020C027F","7F0408107F","3E4141413E","7F09090906","3E4151215E","7F09192946",
            "4649494931","01017F0101","3F4040403F","1F2040201F","7F2018207F","6314081463",
            "0304780403","6151494543","3E4549513E","00427F4000","6251494946","2141454B31",
            "1814127F10","2745454539","3E49494930","0171090503","3649494936","064949493E",
            "0808080808","0000000000"
        };
        internal static Transform Print(Transform parent, string text, Vector3 at, float width, float height, Material mat,
                                        System.Collections.Generic.List<Mesh> owned)
        {
            var obj = new GameObject(text);
            var t = obj.transform;
            t.SetParent(parent,false); t.localPosition=at;
            int cells=text.Length*6-1;
            float dx=width/cells, dy=height/7f;
            var v=new System.Collections.Generic.List<Vector3>();
            var tri=new System.Collections.Generic.List<int>();
            for(int j=0;j<text.Length;j++)
            {
                string pattern=Glyphs[Keys.IndexOf(text[j])];
                for(int k=0;k<5;k++)
                {
                    int mask=Convert.ToInt32(pattern.Substring(k*2,2),16);
                    for(int row=0;row<7;row++)
                    {
                        if((mask&(1<<row))==0)continue;
                        float x=(6*j+k-.5f*cells)*dx, y=(3.5f-row)*dy;
                        int n=v.Count;
                        while(row<6 && (mask&(2<<row))!=0)row++;
                        float floor=(2.5f-row)*dy;
                        v.Add(new Vector3(x,y));v.Add(new Vector3(x+dx,y));
                        v.Add(new Vector3(x+dx,floor));v.Add(new Vector3(x,floor));
                        tri.Add(n);tri.Add(n+1);tri.Add(n+2);tri.Add(n);tri.Add(n+2);tri.Add(n+3);
                    }
                }
            }
            var m=new Mesh {name="Enamel lettering "+text,hideFlags=HideFlags.DontSave};
            m.SetVertices(v);m.SetTriangles(tri,0);m.RecalculateNormals();
            owned.Add(m);
            obj.AddComponent<MeshFilter>().sharedMesh=m;
            var r=obj.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }
    }
}
