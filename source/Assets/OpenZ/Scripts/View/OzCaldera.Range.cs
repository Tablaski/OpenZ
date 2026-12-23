using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        // A connected crater wall, visible through the gaps between the foundries.
        // Two irregular ridgelines sit behind the chimneys. Share their endpoints at
        // every corner. The profile uses world coordinates so neither side repeats.
        void DistantCrater()
        {
            var b=new Batch();
            var rock=Surface("slag hills",1.08f);
            for (int side=0;side<4;side++)
            {
                float length=side%2==0?W:H;
                Vector3 inward=Side(side,0,0)-Side(side,0,1);
                for (int row=0;row<2;row++)
                {
                    float depth=117+row*75;
                    int count=Mathf.CeilToInt((length+2*depth)/(row==0?5.7f:7.6f));
                    Vector3 toe=default, crest=default;
                    for (int i=0;i<=count;i++)
                    {
                        float t=Mathf.Lerp(-depth,length+depth,(float)i/count);
                        Vector3 p=Side(side,t,depth);
                        float u=.87f*p.x-.72f*p.z+41*row;
                        float nose=.5f+.5f*Mathf.Sin(p.x*.081f+p.z*.057f);
                        float crown=Mathf.PerlinNoise(p.x*.021f+7,p.z*.021f+39);
                        float f=(i==0 || i==count)?0:1;
                        float y=17+row*8.6f+7*nose+4.3f*Mathf.Sin(u*.041f)+22*crown+R(-2.2f,2.4f)*f;
                        var q=p+Up(y)+inward*(f*R(-4,7));
                        var s=p-Up(6)+inward*(f*R(9,24));
                        if(i>0)
                        {
                            Color foot=C(0x302032), top=Tint(C(0x544158),R(.82f,1.14f));
                            b.Quad(toe,crest,q,s,foot,top);
                        }
                        toe=s; crest=q;
                    }
                }
                Flush(b,"Crater_"+side,rock,false);
            }
        }

        // Old eroded caldera behind the younger needles. Offset each trail
        // of flutes from the next and lose the foothills in atmospheric haze.
        void Highlands()
        {
            var b=new Batch();
            for(int side=0;side<4;side++)
            {
                float length=side%2==0?W:H;
                Vector3 sideDir=Side(side,1,0)-Side(side,0,0);
                Vector3 outDir=Side(side,0,1)-Side(side,0,0);
                if (sulphur)
                {
                    for(float t=-88;t<length+87;t+=R(19,38))
                    {
                        float phase=Mathf.Sin(t*.051f+side*1.14f);
                        var root=Side(side,t,66+phase*13,-.65f);
                        var lean=sideDir*R(-9,7)+outDir*R(-1,5);
                        float h=R(18,34)+6f*phase;
                        float r=R(11,19);
                        Spire(b,root,r,h,.15f,lean,true);
                        Spire(b,root+sideDir*9-outDir*2,r*.81f,h*R(.62f,.98f),.2f,lean*.96f,true);
                    }
                }
                for(int row=0;row<2;row++)
                {
                    float baseZ=(sulphur?136:107)+66*row;
                    float a=R()*tau;
                    for(float t=-baseZ-32;t<length+baseZ+40;t+=R(16,25))
                    {
                        float height=22+R(-2.41f,3.8f)+19*row+Mathf.Sin(t*.051f+a)*7+15*N(t*.0189f,side);
                        if (!sulphur)
                        {
                            float saddle=.5f+.5f*Mathf.Cos(t*.042f+side*2.39f+.55f*row);
                            height=height*(.435f+.37f*saddle)+11*Mathf.Pow(Mathf.Repeat(side*1.21f+t*.017f,1),2.65f);
                        }
                        Vector3 origin=Side(side,t,baseZ+R(-8,8),-1f);
                        var tilt=sideDir*R(-9,3)+outDir*3;
                        float w=R(20,33);
                        if(sulphur)
                        {
                            Spire(b,origin,w,height,.11f,tilt,true);
                            Spire(b,origin-sideDir*12-outDir*9,w*.77f,height*R(.68f,.9f),.13f,tilt,true);
                        }
                        else
                        {
                            Shaft(b,origin,w,height*.74f,.12f,tilt,7,false,.48f);
                            // The large far buttes break into staircases.
                            for(int k=0;k<5;k++)
                            {
                                float decay=.55f+.101f*k;
                                var pos=origin+sideDir*(k-2)*5.45f-outDir*(R(.48f,.8f)*w);
                                Shaft(b,pos,R(4.8f,9f),height*decay*R(.89f,1.08f),.12f,tilt*decay+sideDir*height*.079f,6,false,.773f);
                            }
                        }
                    }
                    Flush(b,"Skyline_"+side+"_"+row,stone,false);
                }
            }
        }
    }
}
