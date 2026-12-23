using OpenZ.Sim;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        public Transform AutumnRoot { get; private set; }

        // Hero and young trees use the same local origin as the simulation tree.
        // Each live crown is a single cuttable mesh, shared until it takes a hit.
        void AutumnGrove(Batch grass,Batch shale)
        {
            uint state=seed;
            Seed(1221);
            AutumnRoot=new GameObject("Thaw woodland"){hideFlags=HideFlags.DontSave}.transform;
            AutumnRoot.SetParent(scenery.transform,false);
            var variants=new Mesh[12];
            var surface=new[]{leaf};
            for(int i=0;i<variants.Length;i++)variants[i]=NeedleLarch(i);
            var set=ZTreeTilesData.L12;
            var cells=new System.Collections.Generic.Dictionary<int,Transform>();
            for(int i=0;i<set.Uids.Length;i++)
            {
                int x=set.Tiles[i*2],y=set.Tiles[i*2+1];
                var pt=At(x*2+1+R(-.244f,.244f),-y*2-1+R(-.244f,.244f),.048f);
                int k=(x>>3)+((y>>3)<<8);
                if(!cells.TryGetValue(k,out var cell))
                {
                    cell=new GameObject("T_"+k){hideFlags=HideFlags.DontSave}.transform;
                    cell.SetParent(AutumnRoot,false);
                    cells.Add(k,cell);
                }
                float h=TreeScreen(pt,i<26?R(4.55f,6.45f):R(3.21f,6.9f));
                float a=h*R(.168f,.220f);
                var shape=variants[FloorToInt(R()*variants.Length)];
                ShowModel(cell,set.Uids[i],shape,surface,pt,Quaternion.Euler(0,R(0,360),0),new Vector3(a,h*.2f,a),true);
                GroundShade(pt,h*.247f,.39f);
                // Coppice and melt gaps stay behind the falling trees.
                for(int j=0;j<7;j++)
                {
                    var q=pt+Axis(R()*tau)*R(.32f,1.66f);
                    if(!Dry(q.x,q.z,.23f)||Drive(q.x,q.z,.49f))continue;
                    q=At(q.x,q.z,.037f);
                    if(R()>.71f)Boulder(shale,q,R(.109f,.27f),R(.049f,.14f),Tint(C(0x706354),R(.67f,1.28f)));
                    else Spray(grass,q,R(.12f,.325f),5,Tint(C(0xc6914c),R(.75f,1.12f)),C(0x523d2d));
                }
            }
            seed=state;
        }
        Mesh NeedleLarch(int index)
        {
            var b=new Batch();
            Color gold=(index%5) switch {0=>C(0xffbf39),1=>C(0xed861c),2=>C(0xe4a337),3=>C(0xf89c20),_=>C(0xdd6631)};
            Color heart=Color.Lerp(gold,C(0x7d3219),.63f);
            Color wood=C(0x553720),dark=C(0x321f18),lit=C(0x88603a);
            Color frost=C(0xfff1de),blue=C(0xbad0d6);
            float wet=index==4?.31f:index==9?.24f:.076f;
            float radius=R(1.09f,1.52f),drift=R(.13f,.367f);
            Vector3 Stem(float t)=>Up(t*5f)+new Vector3(t*t*drift,0,Sin(t*5)*t*.093f);
            // Indexed tapered bark with lighter bark on the sun side.
            int prev=0;
            foreach(float t in new[]{-.055f,.025f,.175f,.40f,.63f,.78f,.92f,1f})
            {
                int start=b.v.Count;
                float r=Lerp(.139f,.008f,Clamp01(t))*(t<0?1.68f:t<.04f?1.22f:1f);
                for(int j=0;j<9;j++)
                {
                    var n=Axis(t*.293f+j*tau/9);
                    b.Push(Stem(t)+n*r*(j%2==1?.94f:1.04f),n,Color.Lerp(dark,lit,.23f+R(0,.39f)+t*.13f),new Vector2(j*.125f,t));
                }
                if(start>0)for(int j=0;j<9;j++)
                {
                    int k=(j+1)%9;
                    b.QuadIds(prev+j,start+j,start+k,prev+k);
                }
                prev=start;
            }
            for(int i=0;i<6;i++)
            {
                Vector3 d=Axis(i*tau/6),s=Vector3.Cross(d,Vector3.up)*.092f;
                Vector3 a=Stem(.073f),q=d*R(.35f,.61f)-Up(.047f);
                b.Tri(a,d*.057f-s,q,wood,dark,dark);
                b.Tri(a,q,d*.057f+s,wood,dark,wood);
            }
            // Uneven whorls with curved bare spurs. Each twig has a folded,
            // serrated edge and a hanging tip instead of a solid skirt.
            float theta=R()*tau;
            for(int ring=0;ring<11;ring++)
            {
                float t=.176f+ring*.077f+R(-.016f,.016f);
                float span=radius*Pow(1-t,.804f)*(ring==0?.66f:1.17f);
                int count=ring<7?5:ring<9?4:3;
                theta+=2.39996f+R(-.23f,.23f);
                for(int j=0;j<count;j++)
                {
                    var d=Axis(theta+tau*j/count+R(-.17f,.17f));
                    var s=Vector3.Cross(d,Vector3.up);
                    float l=span*R(.72f,1.18f);
                    float bend=R(-.19f,.17f)*l;
                    float lift=(.18f+t*.175f)*R(.61f,1.31f);
                    float fall=(1-t)*R(.19f,.53f);
                    var root=Stem(t+R(-.028f,.028f));
                    Vector3 Sprig(float u)=>root+u*l*d+(u*u*bend)*s+Up(lift*u*u-fall*u*(1.55f-u));
                    Vector3 mid=Sprig(.48f),tip=Sprig(1);
                    var arm=s*.029f*(1.19f-t);
                    b.Quad(root-arm,mid-arm*.55f,mid+arm*.55f,root+arm,wood,lit);
                    b.Tri(mid-arm*.55f,tip,mid+arm*.55f,wood,lit,wood);
                    if(ring<2&&R()<.19f)continue;
                    float spread=(.21f+l*.146f)*R(.81f,1.17f);
                    float sun=.788f+R(-.17f,.169f)+t*.205f;
                    var tint=Tint(gold,sun);
                    bool snow=ring>2 && R()<wet;
                    for(int side=-1;side<=1;side+=2)
                    {
                        // Each side is a strip, connected and slightly cupped at the spine.
                        int center=-1,edge=-1;
                        int steps=ring<8?9:6;
                        for(int k=0;k<=steps;k++)
                        {
                            float u=k/(float)steps;
                            float w=spread*(1-u*.61f)*(k==0?.14f:k==steps?.027f:(k%2==0?.523f:1f)*R(.76f,1.15f));
                            var p=Sprig(.097f+u*.997f);
                            var wing=p+w*(side*s+d*.61f)-Up(.32f*w)+(k%2==0?Vector3.zero:Up(R(.018f,.12f)));
                            var normal=(Vector3.up+s*(side*.46f)+d*(.29f-u*.53f)).normalized;
                            var under=Color.Lerp(heart,tint,u*.85f);
                            var light=Tint(tint,R(.86f,1.19f));
                            if(snow && u>.19f && u<.74f)
                            {
                                under=Color.Lerp(blue,frost,u);
                                if(k%2==0)light=frost;
                            }
                            int c=b.Push(p,normal,under,new Vector2(u,0));
                            int e=b.Push(wing,normal,light,new Vector2(u,1));
                            if(k>0)
                            {
                                if(side<0)b.QuadIds(center,c,e,edge);
                                else b.QuadIds(edge,e,c,center);
                            }
                            center=c;edge=e;
                        }
                    }
                    // Little upright tassels interrupt the silhouette at eye height.
                    var end=Sprig(.78f);
                    var tuftTip=tip+d*.087f+Up(.112f);
                    b.Tri(end,tip+s*.07f,tuftTip,heart,tint,Tint(gold,1.18f));
                    b.Tri(tuftTip,tip-s*.072f,end,gold,tint,heart);
                }
            }
            for(int j=0;j<6;j++)
            {
                var d=Axis(j*tau/6);
                b.Tri(Stem(.91f),Stem(.944f)+d*.154f,Stem(1)+Up(.17f),heart,gold,Tint(gold,1.26f));
            }
            var m=Own(new Mesh{name="Larix_"+index});
            m.SetVertices(b.v);m.SetNormals(b.n);m.SetColors(b.c);m.SetUVs(0,b.uv);m.SetTriangles(b.indices,0,true);
            return m;
        }
    }
}
