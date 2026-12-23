using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        void Basin(Batch rock,Batch shelf,Vector3 centre,Vector3 side,Vector3 away,float rw,float rd,float depth)
        {
            const int count=32;
            var outer=new Vector3[count]; var inner=new Vector3[count];
            float phase=R()*tau;
            // Each pond is a shallow scalloped bowl filled to the inner calcite lip.
            for (int i=0;i<count;i++)
            {
                float t=i*tau/count;
                float r=1f+.153f*Mathf.Sin(3*t+phase)+.098f*Mathf.Sin(7*t+phase*.27f)+R(-.042f,.048f);
                outer[i]=Up((.12f+.054f*rd)*Mathf.Sin(3*t+phase))+(side*(Mathf.Cos(t)*rw)+away*(Mathf.Sin(t)*rd))*r;
            }
            if (Vector3.Cross(outer[0],outer[1]).y>0) System.Array.Reverse(outer);
            float h=Mathf.Max(depth*.05f,.24f);
            for (int i=0,j=count-1;i<count;j=i++)
            {
                void Band(float radius0, float alt0, float radius1, float alt1, Color tint0,Color tint1)
                {
                    rock.Quad(centre+outer[j]*radius0+Up(alt0),centre+outer[j]*radius1+Up(alt1),
                        centre+outer[i]*radius1+Up(alt1),centre+outer[i]*radius0+Up(alt0),tint0,tint1);
                }
                Band(1.18f,-depth,1.11f,-depth*.49f,C(0x926142),C(0xdfae64));
                Band(1.11f,-depth*.49f,1.14f,-depth*.435f,C(0xffd577),C(0xc39556));
                Band(1.14f,-depth*.435f,1.06f,-depth*.411f,C(0xb48852),C(0xe6bb78));
                Band(1.06f,-depth*.411f,1.02f,-h*1.6f,C(0x917560),C(0xe4b14e));
                Band(1.02f,-h*1.6f,1.038f,-h*.8f,C(0xc68a33),C(0xffe6aa));
                Band(1.038f,-h*.8f,1.002f,h*.34f,C(0xb99468),C(0xcea776));
                Band(1.002f,h*.34f,.902f,h*.51f,C(0xc69566),C(0xf3cb8b));
                Band(.902f,h*.51f,.88f,-.41f,C(0xc89251),C(0xaa5924));
                inner[i]=centre+outer[i]*.894f;
            }
            Color crust=C(0xe1a13f),deep=C(0x4c2016);
            var upwind=centre-away*rd*.53f+side*(rw*.38f);
            Plume(upwind,10f+rw*.361f,10f+rw*.21f,.1f,.91f);
            Plume(centre-away*rd*.44f-side*(rw*.56f),rw*.761f,9f,.11f,.86f);
            for (int i=0,j=count-1;i<count;j=i++)
            {
                var a=Vector3.Lerp(centre,inner[i],.78f); var b=Vector3.Lerp(centre,inner[j],.78f);
                a.y=centre.y-.31f+.48f*Mathf.Sin(2*i+phase);
                b.y=centre.y-.31f+.48f*Mathf.Sin(2*j+phase);
                var ember=C(0x551d10);
                shelf.Tri(centre,a,b,deep,ember,ember);
                shelf.Quad(b,a,inner[i],inner[j],ember,crust);
            }
            // Fused black rock breaks up the molten shelf between evaporite ridges.
            for(int n=0;n<14;n++)
            {
                float t=R()*tau;
                var bed=centre+(side*rw*Mathf.Sin(t)+away*rd*Mathf.Cos(t))*R(.26f,.75f);
                float w=R(1.3f,3.8f);
                rock.Stack(bed-Up(1.5f),R(1.78f,3.45f),w,w*R(.31f,.83f),6,Tint(C(0x583f30),R(.84f,1.3f)),true,t);
            }
            for (int n=0;n<6;n++)
            {
                float t=R(); var p=centre+side*R(-.61f,.61f)*rw-away*(rd*(.78f+t*.24f));
                int k=(int)R(2,5);
                for (int i=0;i<k;i++)
                {
                    float lift=R(.17f,1.36f), w=R(.13f,.61f);
                    // Sample the irregular rim itself. A bare ellipse can leave
                    // crystal clusters floating in front of scalloped sections.
                    var test=p+Axis(R()*tau)*R(.0f,1.49f)-centre;
                    float best=float.MaxValue;
                    Vector3 foot=centre;
                    for(int k0=0,k1=count-1;k0<count;k1=k0++)
                    {
                        Vector3 e0=.947f*outer[k0], span=.947f*outer[k1]-e0;
                        Vector3 candidate=e0+span*Mathf.Clamp01(Vector3.Dot(test-e0,span)/Mathf.Max(.001f,span.sqrMagnitude));
                        float gap=(candidate-test).sqrMagnitude;
                        if(gap<best) { foot=centre+candidate+Up(h*.34f-.182f); best=gap; }
                    }
                    rock.Stack(foot,lift,w,.7f*w,5,Tint(C(0xe5bb6e),R(.81f,1.18f)),false);
                    rock.Stack(foot+Up(lift),lift*.41f,w*.69f,w*.14f,5,C(0xfff1d0));
                }
            }
        }

        void Terraces()
        {
            var b=new Batch(); var shelf=new Batch();
            for(int side=0;side<4;side++)
            {
                float length=side%2==0?W:H;
                Vector3 sideDir=Side(side,1,0)-Side(side,0,0);
                Vector3 outDir=Side(side,0,1)-Side(side,0,0);
                for (int row=0;row<3;row++)
                {
                    float width=row==0?21f:row==1?31f:42f;
                    for(float t=-44;t<length+60;t+=width*R(.87f,1.45f))
                    {
                        float rolling=Mathf.Sin(t*.046f+side*2.7f+.6f*row)+.45f*Mathf.Cos(.076f*t+side);
                        float height=row==0?R(3.25f,6.26f):row==1?R(6.7f,10.8f)+rolling*1.56f:R(9.2f,16.9f)+rolling*3.95f;
                        if(row==0)height*=.58f;
                    float where=row==0?19f:row==1?45f:82f;
                        var p=Side(side,t,where+R(-2.2f,3.8f)+row*4.85f*rolling,height);
                        float deep=row==0?R(10f,13.3f):R(18f,26f);
                        Basin(b,shelf,p,sideDir,outDir,width*R(.74f,.99f),deep,height+2.6f);
                        if (row==2 && R()<.67f)
                        {
                            var basin=p+outDir*28f+sideDir*10.8f*rolling+Up(R(2.4f,6.4f));
                            Basin(b,shelf,basin,sideDir,outDir,1.22f*width,18f,basin.y+2);
                        }
                    }
                    Flush(b,"Travertine_"+side+"_"+row,stone,row==0);
                }
                Flush(shelf,"Sulphur caldrons_"+side,sinter,false);
            }
        }
    }
}
