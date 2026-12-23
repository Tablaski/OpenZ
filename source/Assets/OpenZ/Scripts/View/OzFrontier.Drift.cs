using UnityEngine;
using OpenZ.Sim;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        // Fill adjacent joints up to the exact shared edge or corner. Separate
        // at the seam, one per destructible pillar. Nothing obstructs a gap in
        // the map or survives the break-up of its own parent.
        void Joint(Batch trimIce,Bounds box,Dictionary<Vector2Int,Bounds> all,Vector2Int key)
        {
            void One(int dx,int dz)
            {
                if(!all.TryGetValue(key+new Vector2Int(dx,dz),out var other))return;
                var p=box.center;
                var dir=other.center-p;dir.y=0;
                bool corner=dx*dz!=0;
                if(corner)
                {
                    if(all.ContainsKey(key+new Vector2Int(dx,0))||all.ContainsKey(key+new Vector2Int(0,dz)))return;
                    // The two silhouettes meet at a single grid point. A thin
                    // tapered rib belonging to each side ends exactly there.
                    dir=2*(P(1+key.x*2+dx,p.y,1+key.y*2+dz)-p);
                }
                float dist=dir.magnitude;
                if(dist<1.6f||dist>(corner?4.13f:2.86f))return;
                float y0=Max(-.55f,box.min.y);
                float y1=Min(box.max.y,other.max.y)-.07f;
                if(y1-y0<.66f)return;
                dir/=dist;
                Vector3 side=Vector3.Cross(Vector3.up,dir);
                Vector3 pos=P(p.x,y0,p.z)+dir*(dist*.5f-.189f);
                float lift=y1-y0;
                Color foot=C(id==12?0x5d493f:0x38435c);
                Color lip=C(corner?0x445265:id==12?0x997e66:0x86abc6);
                Vector3 low=pos+dir*(corner?.217f:.297f),high=low+Up(lift)-dir*(corner?.012f:.033f);
                Vector3 wedge=pos-dir*.57f,lipback=wedge+Up(lift);
                float bottom=corner?.261f:R(.28f,.47f),top=corner?.197f:R(.20f,.422f);
                trimIce.Quad(low+side*bottom,high+side*top,high-side*top,low-side*bottom,foot,lip);
                trimIce.Quad(lipback+side*top,high+side*top,low+side*bottom,wedge+side*bottom,foot,lip);
                trimIce.Quad(high-side*top,lipback-side*top,wedge-side*bottom,low-side*bottom,foot,lip);
                trimIce.Quad(lipback+side*top,lipback-side*top,high-side*top,high+side*top,C(0xd7e9f9));
                trimIce.Quad(wedge-side*bottom,lipback-side*top,lipback+side*top,wedge+side*bottom,foot,lip);
            }
            One(1,0);One(-1,0);One(0,1);One(0,-1);
            if(wall){One(-1,-1);One(-1,1);One(1,-1);One(1,1);}
        }

        // Windward shoulder of the frozen causeways. Backed only by the
        // impassable pieces of bank, never over the front face of a bridge.
        void Cornices(Batch frost,Batch stoneBeds)
        {
            Seed(471);
            for(int y=0;y<map.height;y++)
            for(int x=0;x<map.width;x++)
            {
                if(map.ClassAt(x,y)!=ZClass.Impassable)continue;
                var m=P(x*2+1,0,-2*y-1);
                float margin=Min(Min(m.x,W-m.x),Min(-m.z,H+m.z));
                if(wall)
                {
                    if(margin>2.02f)continue;
                    float h=Height(m.x,m.z);if(h>1.3f)continue;
                    float cap=R(.24f,.75f);
                    // Each slope blends out to a few individual boulders.
                    var wind=Axis(R(0,tau));
                    Boulder(stoneBeds,m-Up(.211f),R(.79f,1.32f),cap+.39f,Tint(C(0x736b65),R(.68f,1.22f)));
                    Boulder(stoneBeds,m+wind*.65f-Up(.211f),R(.51f,.97f),.36f+cap*.43f,C(0x8794a5));
                    for(int i=0;i<5;i++)
                    {
                        var foot=m+Axis(R(0,tau))*R(.88f,1.29f);
                        Boulder(stoneBeds,foot-Up(.278f),R(.27f,.71f),cap*R(.43f,1.13f),Tint(C(0x685f54),R(.51f,1.39f)));
                    }
                    continue;
                }
                float top=Lip(m.x,m.z);
                if(top<.5f||margin<1f)continue;
                float chosen=R();
                if(chosen<.34f && margin<7)continue;
                var c=m+Up(top+.105f);
                int number=chosen>.78f?3:2;
                for(int l=0;l<number;l++)
                {
                    var q=c+Axis(R(0,tau))*R(.13f,.73f);
                    Boulder(stoneBeds,q-Up(.335f),R(.62f,.98f),R(.42f,.77f),Tint(C(0xd4e7f2),R(.89f,1.14f)));
                }
                if(chosen<.29f)continue;
                // The ice face is rougher toward the lake. Stagger its foot and
                // shoulders to avoid the uninterrupted six-sided repeated pattern.
                float angle=R(0,tau);
                for(int j=0;j<4;j++)
                {
                    var axis=Axis(angle+j*PI*.5f);
                    var qm=m+axis*1.76f;
                    if(qm.x<0||qm.z>0||qm.x>=W||qm.z<=-H)continue;
                    if(Field(qm.x,qm.z,1)<-.54f)continue;
                    if(Field(qm.x,qm.z)>.8f&&j>0&&chosen<.8f)continue;
                    var front=m+axis*1.035f;
                    var tangent=Vector3.Cross(Vector3.up,axis);
                    float high=R(.51f,1.07f)*top;
                    for(int b=-1;b<2;b++)
                    {
                        var q=front+tangent*R(.27f,.46f)*b;
                        float width=R(.264f,.475f);
                        Pillar(stoneBeds,q-Up(.54f),.54f+high*R(.78f,1.01f),width,width*.94f,R(0,tau),Tint(C(0x776b64),R(.52f,1.13f)),true);
                    }
                    if(id!=12&&R()<.52f)
                    {
                        for(int k=-2;k<3;k++)
                        {
                            float len=R(.131f,.51f)*Min(1.5f,top);
                            var a=c+axis*1.20f+tangent*.15f*k-Up(.032f);
                            frost.Rail(a-axis*.61f,a,.149f,.107f,C(0x9ecfea));
                            frost.Stack(a-Up(len),len,.014f,R(.047f,.102f),5,C(0x8bc4e3));
                        }
                    }
                }
            }
        }
        // Keep the car tracks and deployment line clear. Cluster brush along
        // gravel spits and in little piles around the old Wall's cliff feet.
        void RockGarden(Batch gravel,Batch thin)
        {
            Seed(4901);
            int clusters=0;
            for(int n=0;n<5943 && clusters<271;n++)
            {
                float x=R(2,W-2), z=R(2-H,-2);
                if(!Dry(x,z,.40f)||Field(x,z,3)<1.9f||ReserveSpan(x,z,1.83f))continue;
                float edge=Min(Field(x,z,2),Field(x,z));
                if(edge>4.9f||N(x*.094f,z*.095f)<.493f||(!Quiet(P(x,0,z),2.44f)))continue;
                if(!ClearNear(P(x,0,z),2.13f))continue;
                float radius=R(.69f,1.26f);
                clusters++;
                var axis=Axis(tau*R());
                for(int k=0;k<8;k++)
                {
                    var q=P(x,0,z)+axis*R(-1.19f,1.19f)+Axis(tau*R())*radius*R(.041f,.63f);
                    if(!Dry(q.x,q.z,.23f))continue;
                    q=At(q.x,q.z,.092f);if(q.y<-.31f)continue;
                    float w=radius*(k<2?R(.34f,.78f):R(.12f,.317f));
                    float h=w*R(.46f,.95f)+.073f;
                    var tone=Tint(C(k<2?0x766b5e:0x4a4741),R(.73f,1.25f));
                    if(k==0||k==1&&R()<.53f)
                    {
                        Pillar(gravel,q,h,w,w*.69f,R(0,tau),tone,true);
                        Spray(thin,q+axis*w,R(.39f,1.09f),7,C(0xb7cfe0),C(0x494538));
                    }
                    else Boulder(gravel,q,w,h,tone);
                }
            }
        }
    }
}
