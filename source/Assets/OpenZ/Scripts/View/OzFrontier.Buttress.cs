using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        void FillBank(Batch b,Vector3 start,Vector3 u,Vector3 n,float length)
        {
            // Match the exact half-metre samples of the terrain edge before
            // bending the subsoil beneath the curtain of roots.
            const int strips=16;
            int first=b.v.Count;
            bool continueBed=id==14 || id==15;
            for(int i=0;i<=(int)length*2;i++)
            {
                float t=.5f*i;
                var origin=start+u*t;
                if(i==0||i==length*2)
                    origin=P(Round(origin.x),0,Round(origin.z));
                float a=Field(origin.x,origin.z);
                for(int v=0;v<=strips;v++)
                {
                    float d=v<8?v*.5f:4+(v-8)*1.47f;
                    Vector3 p=origin+n*d;
                    float swale=N(p.x*.232f+.73f,p.z*.202f);
                    float chop=N(p.x*.69f,p.z*.54f);
                    float bow=Smooth(0,3.68f,d)*((swale-.51f)*7.08f+(chop-.47f)*1.22f);
                    // Curl the river around the next root instead of projecting
                    // the last land cells straight out into the scenery.
                    bow+=Smooth(0,2.13f,d)*1.13f*Sin(t*.376f+.74f*d+chop*1.51f);
                    Vector3 f=origin+u*bow;
                    float deep=Field(f.x,f.z);
                    float foot=Skin(origin.x,origin.z,a);
                    float high=.043f+.346f*swale+.146f*chop;
                    float outside=Smooth(.08f,1.88f,d);
                    float islands=deep+1.62f*(chop-.418f)-.774f*outside;
                    float y=Lerp(foot,high-1.11f*Smooth(1.46f,-1.7f,islands),outside);
                    p.y=Lerp(y,1.43f+1.92f*swale,Smooth(5.1f,13.31f,d+swale*4.4f));
                    var tint=Color.Lerp(C(0x463d2b),C(0x6a813a),.16f+.57f*swale+.23f*chop);
                    // Mark only the outside mesh. Keep its old camera clearance.
                    int k=b.Push(p,Vector3.up,tint,new Vector2(continueBed?-2:0,swale));
                    if(i==0||v==0)continue;
                    b.QuadIds(k-strips-2,k-strips-1,k,k-1);
                }
            }
            if(!continueBed)return;
            // Match the half-metre terrain lattice exactly along the boundary,
            // then let the same surface roll out onto the uneven bank.
            const int stride=strips+1;
            for(int q=first;q<b.v.Count;q++)
            {
                var point=b.v[q];
                if((q-first)%stride==0)
                {
                    float x=Round(point.x*2)*.5f,z=Round(point.z*2)*.5f;
                    float left=Height(Max(0,x-.5f),z),right=Height(Min(W,x+.5f),z);
                    float back=Height(x,Max(-H,z-.5f)),front=Height(x,Min(0,z+.5f));
                    b.n[q]=P(left-right,1f,back-front).normalized;
                }
                else
                {
                    var across=b.v[q+stride<b.v.Count?q+stride:q]-b.v[q-stride<first?q:q-stride];
                    var outwards=b.v[(q-first)%stride<strips?q+1:q]-b.v[q-1];
                    b.n[q]=Vector3.Cross(outwards,across).normalized;
                }
            }
        }

        // A broken border of stones anchors the old shoulder to the new
        // bank. Group only by water. Stay outside all playable cells.
        void WildMargin(Batch stone,Batch low)
        {
            uint state=seed;
            Seed(805);
            for(int k=0;k<4;k++)
            {
                var north=Axis((1-k)*PI*.5f);
                var along=Axis(-k*PI*.5f);
                var start=k==0?Vector3.zero:k==1?P(W,0,0):k==2?P(W,0,-H):P(0,0,-H);
                float lastWet=-12f,lastDry=-12f;
                for(float s=.3f;s<(k%2==0?W:H);s+=.49f)
                {
                    var p=start+along*s;
                    float edge=Field(p.x,p.z);
                    if(edge<0)lastWet=s;else lastDry=s;
                    if(Abs(edge)>1.21f && Max(s-lastDry,s-lastWet)>1.89f)continue;
                    if(R()>.52f)continue;
                    for(int i=0;i<4;i++)
                    {
                        float r=R(.29f,.916f);
                        var v=p+along*R(-.66f,1.1f)+north*(r+R(-.06f,1.03f));
                        float h=R(.42f,.79f);v.y=-.428f;
                        Boulder(stone,v,r,h,Tint(C(id==15?0x506651:0x555427),R(.67f,1.22f)));
                        if(h<.56f||R()>.75f)continue;
                        var q=v+Up(h*.63f);
                        Spray(low,q,R(.51f,1.31f),10,C(id==15?0x479978:0x96a635),C(0x293f20));
                    }
                }
            }
            seed=state;
        }
        // Break up straight source-tile banks with the same fine plant
        // families on each side of the border. The existing collision and
        // waterfield are untouched. Pad clusters sit flat on the water.
        void SiltFans(Batch rubble,Batch leaves,Batch vines)
        {
            uint state=seed;
            Seed(907);
            for(int k=0;k<4;k++)
            {
                var outDir=Axis((1-k)*PI*.5f);
                var along=Axis(-k*PI*.5f);
                var start=k==0?Vector3.zero:k==1?P(W,0,0):k==2?P(W,0,-H):P(0,0,-H);
                for(float s=4;s<(k%2==0?W:H)-4;s+=1.17f)
                {
                    var p=start+along*s;
                    float a=Field(p.x,p.z);
                    if(a<-2.37f||a>2.16f)continue;
                    float roughness=N(p.x*.27f,p.z*.27f);
                    var root=p+outDir*R(.31f,1.12f);
                    if(Abs(a)<1.02f)
                    {
                        var ledge=P(root.x,-.77f,root.z);
                        float h=.88f+roughness*.68f;
                        Boulder(rubble,ledge,R(.84f,1.46f),h,C(0x5f6233));
                        Spray(leaves,ledge+Up(h*.69f),R(1.03f,1.7f),12,C(0x75a735),C(0x203515));
                    }
                    if(R()<.22f)
                    {
                        // Roots pierce the vertical bank, branch and submerge
                        // at different offsets instead of dangling over a void.
                        var top=p+outDir*5.91f+Up(R(3.21f,5.15f));
                        var crotch=p+outDir*1.71f+Up(1.55f);
                        vines.Rail(top,crotch,.336f,.244f,C(0x3f301d));
                        for(int j=0;j<4;j++)
                        {
                            var q=root+along*R(-1.37f,1.04f)-Up(.92f);
                            vines.Rail(crotch,q,.143f,R(.054f,.117f),C(0x62502e));
                        }
                        Spray(leaves,crotch,.95f,9,C(0x85ae57),C(0x1d3e2e));
                    }
                    // Pair the fringe with the nearest wet sections of the
                    // inner bank. The old cliffs hide most of its dry side.
                    for(int i=0;i<8;i++)
                    {
                        var q=p+along*R(-.66f,.66f)-outDir*R(.18f,4.27f);
                        float e=Field(q.x,q.z);
                        if(Abs(e)>.61f||Road(q.x,q.z)||Field(q.x,q.z,3)<1.28f||
                           Field(q.x,q.z,1)<-.22f||ReserveSpan(q.x,q.z,2))continue;
                        float t=Max(Sea,Height(q.x,q.z));
                        var stone=P(q.x,t-.181f,q.z);
                        float h=R(.202f,.409f);
                        Boulder(rubble,stone,R(.195f,.607f),h,C(0x456040));
                        if(R()>.39f)Spray(leaves,stone+Up(h*.66f),R(.282f,.734f),7,C(0x93b648),C(0x253919));
                        if(e<-.317f&&R()<.41f)
                            Model(R()<.6f?"liliesA":"liliesB",P(q.x,Sea+.039f,q.z),R(.49f,1.09f),R(0,360),false);
                    }
                }
            }
            seed=state;
        }
        // Tree pivots are in the centre of the canopy bounds. A leaning tree
        // puts its root collar off that axis. Average the low band once per mesh.
        readonly System.Collections.Generic.Dictionary<string, Vector3> heelOffsets =
            new System.Collections.Generic.Dictionary<string, Vector3>();
        Vector3 Heel(string species)
        {
            if(heelOffsets.TryGetValue(species,out var delta))return delta;
            var m=kit[species];
            int count=0;
            if(m.mesh.isReadable)
            {
                float extent=Max(.01f,m.bounds.size.y);
                foreach(var vertex in m.mesh.vertices)
                {
                    Vector3 q=(m.offset+m.rotation*Vector3.Scale(m.factor,vertex))/extent;
                    if(q.y>.057f)continue;
                    delta+=q;
                    count++;
                }
            }
            if(count>0)delta/=count;
            delta.y=0f;
            return heelOffsets[species]=delta;
        }
        void GroveFoot(Batch bank,Batch bark,Batch green,string species,Vector3 foot,
                       float bearing,float height,Vector3 north,Vector3 u)
        {
            uint state=seed;
            Vector3 p=foot+Quaternion.Euler(0,bearing,0)*(height*Heel(species));
            float w=Clamp(height*.075f,1.25f,2.77f);
            var col=Tint(C(0x655b42),R(.74f,1.05f));
            var basePos=P(p.x,-2.36f,p.z);
            Pillar(bank,basePos,p.y+2.99f,w*1.41f,w*1.24f,R(0,tau),col,false);
            var shoulder=p+Up(.48f);
            // Low skirt binds the outlying model roots into the rock.
            bark.Stack(p-Up(.57f),height*.186f+.67f,w*.69f,w*.28f,7,C(0x433021),true,R(0,tau));
            for(int j=-1;j<2;j++)
            {
                Vector3 edge=shoulder+(u*(j*.92f)-north*(j==0?.97f:.58f))*w;
                bark.Rail(p+Up(R(1.3f,2.34f)),edge-Up(.27f),w*.138f,w*.216f,C(0x412c19));
                Spray(green,edge-Up(.15f),w*R(.7f,1.27f),6,C(0x7d994d),C(0x213619));
            }
            seed=state;
        }
        // Reinforce the hollow buttresses in the foliage meshes. A tapered
        // trunk and flared roots connect every foreground crown to its bank.
        void Buttress(Batch wood,Batch green,Vector3 p,float height,Vector3 north,Vector3 u)
        {
            uint state=seed;
            float w=height*.058f;
            if(p.y>2.6f)
            {
                // Screen the lower edge of the root crown with trailing ferns.
                var collar=p-north*(w*1.71f)-Up(.36f);
                for(int side=-1;side<=1;side++)
                {
                    var q=collar+u*w*side*.66f;
                    Spray(green,q,w*R(.85f,1.21f),8,C(0x859e49),C(0x1b3017));
                    var tip=q-Up(R(.57f,1.35f))-north*(w*.16f);
                    green.Rail(q+Up(.24f),tip,.063f,.026f,C(0x334724));
                    Spray(green,tip,w*.55f,5,C(0x5c7637),C(0x253819));
                    if(side!=0)
                    {
                        var knot=tip-north*(.72f*w)+u*side*.51f*w-Up(w*.84f);
                        green.Rail(tip,knot,.066f,.052f,C(0x3c421c));
                        Spray(green,knot,w*1.05f,8,C(0x789641),C(0x283711));
                    }
                }
                seed=state;
            }
            float a=R(0,tau);
            var bark=C(0x493523);var deep=C(0x291e16);
            var stem=p-Up(.55f);
            // The limb is only a fraction of the root diameter. Taper the
            // buttress into the stem, with a higher ridge up the shady side.
            var shoulder=p+Up(height*.236f);
            var head=p+Up(height*.472f);
            var sideLight=C(0x714632);
            Vector3 foot0=stem,rim0=shoulder,neck0=head;
            for(int j=0;j<=10;j++)
            {
                float angle=a+(j%10)*tau*.1f;
                Vector3 dir=Axis(angle);
                float ripple=Sin(angle*3.0f+a);
                Vector3 foot1=stem+dir*w*(1.54f+.12f*ripple);
                Vector3 rim1=shoulder+dir*w*(.932f+.06f*ripple)+Up(.38f*ripple);
                Vector3 neck1=head+dir*w*.459f;
                Vector3 end=p+Up(height*.653f);
                if(j>0)
                {
                    wood.Quad(foot0,rim0,rim1,foot1,deep,bark);
                    wood.Quad(rim0,neck0,neck1,rim1,bark,sideLight);
                    wood.Tri(neck0,end,neck1,sideLight);
                }
                foot0=foot1;rim0=rim1;neck0=neck1;
            }
            uint local=seed;
            for(int j=-1;j<2;j++)
            {
                float at=height*R(.397f,.516f);
                var knot=p+Up(at)-north*(.45f*w)+u*(j*.38f*w);
                Spray(green,knot,w*R(.82f,1.31f),8,C(0x719440),C(0x19331d));
            }
            seed=local;
            // The broad butt belongs on silt. Above a ledge draw the buried
            // core behind the lip, leaving the separate roots against the face.
            float ledge=SmoothStep(0f,1f,InverseLerp(1.7f,5.3f,p.y));
            Vector3 core=P(p.x,-2.16f,p.z)+north*(w*.61f*ledge);
            wood.Stack(core,Max(2.33f,p.y+2.86f),w*Lerp(2.013f,.74f,ledge),
                       w*Lerp(1.48f,.86f,ledge),11,deep,true,a);
            for(int i=0;i<8;i++)
            {
                Vector3 v=Axis(a+i*PI*.25f);
                Vector3 side=Vector3.Cross(v,Vector3.up);
                float span=w*R(1.48f,2.72f);
                var target=p+v*span;
                if(target.x>.051f&&target.x<W-.051f&&target.z<-.051f&&target.z>.051f-H)span=w;
                Vector3 root=p+v*span;
                float floor=Min(p.y-.52f,-1.67f);
                var tip=P(root.x,floor,root.z);
                var last=p+v*w*.36f+Up(height*R(.25f,.42f));
                float radius=w*R(.141f,.321f);
                Color shade=Color.Lerp(deep,bark,R(.39f,1f));
                for(int k=1;k<=5;k++)
                {
                    float t=k*.2f;
                    var point=Vector3.Lerp(p,tip,t*t)+Up(height*.244f*(1-t)*(1-t))+v*w*(.64f-.51f*t)+side*(Sin(t*5f+i)*w*.116f);
                    wood.Rail(last,point,radius,radius*(.63f+.54f*t),shade);
                    last=point;
                    radius*=1.057f;
                }
                if(i%2==0)
                {
                    var q=p+v*w*.99f;
                    Spray(green,q+Up(.31f),w*R(1.23f,1.88f),11,C(0x72923e),C(0x173013));
                    if(p.y<1.6f)
                    {
                        q.y=.019f;
                        Boulder(wood,q-Up(.41f),w*1.09f,R(.51f,1.01f),C(0x52452e));
                        Spray(green,q,R(.94f,1.69f),13,C(0x93aa4c),C(0x263e20));
                    }
                }
            }
            seed=state;
        }
    }
}
