using UnityEngine;
using OpenZ.Sim;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        // Small pools are real water cells. Show a worn rim, partly thawed
        // ice and a few splinters rather than a hard polygon in the snow.
        void ThawHoles(Batch flakes,Batch snow)
        {
            uint state=seed;
            Seed(792);
            for(int j=1;j<map.height-1;j++)for(int i=1;i<map.width-1;i++)
            {
                float x=2*i+1,z=-2*j-1;
                if(Field(x,z)>=0 || Field(x+2,z)<0 || Field(x-2,z)<0 ||
                   Field(x,z-2)<0 || Field(x,z+2)<0 || ReserveSpan(x,z,1.88f))continue;
                float bearing=R(0,tau);
                for(int s=0;s<19;s++)
                {
                    float spin=bearing+s*(tau/19f);
                    var dir=Axis(spin);
                    var p=P(x,0,z)+dir*R(.619f,.95f);
                    if(Road(p.x,p.z)||Drive(p.x,p.z,.148f)||Field(p.x,p.z,1)<0)continue;
                    float a=Height(p.x,p.z),r=R(.13f,.325f);
                    p.y=a-.081f;
                    if(s<8||s%3==0)
                        Boulder(snow,p,r,.105f+.21f*r,C(0xc5d5e5));
                    if(s>=11&&s%2!=0)continue;
                    p-=dir*R(.08f,.23f);
                    p.y=Sea-.037f;
                    Boulder(flakes,p,R(.066f,.238f),R(.049f,.103f),C(0xa6cde2));
                }
            }
            seed=state;
        }
        // The wet walls are a line of individual rock faces. Give the trapped
        // snow its own continuous profile over those faces. Never cross a road
        // or a bridge and never attach snow to a destructible map object.
        void WindCornices(Batch b)
        {
            int w=map.width,h=map.height;
            var heights=new float[w*h];
            for(int j=0;j<h;j++)for(int i=0;i<w;i++)
            {
                if(map.ClassAt(i,j)!=ZClass.Impassable)continue;
                float px=2*i+1,pz=-2*j-1;
                float d=Min(Min(px,W-px),Min(-pz,H+pz));
                if(wall)
                {
                    if(d>2.05f)continue;
                    float g=Height(px,pz);
                    if(g>1.3f||g<-.58f)continue;
                    heights[i+j*w]=Max(g,.21f)+.29f*N(px*.26f,pz*.27f);
                }
                else if(d>2.04f)heights[i+j*w]=Max(0,Lip(px,pz));
            }
            // Prefer a long ribbon. Short joins are rolled into the nearest cap.
            var used=new bool[w*h];
            for(int passes=0;passes<2;passes++)for(int front=0;front<2;front++)
            {
                bool east=front==0;
                int lines=east?h:w, total=east?w:h, stride=east?1:w;
                var along=east?Vector3.right:Vector3.back;
                var side=Vector3.Cross(along,Vector3.up);
                for(int line=0;line<lines;line++)
                {
                    int start=east?line*w:line;
                    for(int i=0;i<total;)
                    {
                        int k=start+i*stride,finish=i;
                        while(finish<total&&heights[start+finish*stride]>.1f&&!used[start+finish*stride])finish++;
                        int length=finish-i;
                        if(length<(passes==0?4:2)){i=Max(i+1,finish);continue;}
                        for(int t=i;t<finish;t++)used[start+t*stride]=true;
                        var p=P((k%w)*2+1,0,-1-(k/w)*2);
                        float last=2*(length-1);
                        int slices=length*5+3, cols=8;
                        int index=b.v.Count;
                        for(int s=0;s<=slices;s++)
                        {
                            float t=Lerp(-1.32f,last+1.32f,(float)s/slices);
                            float tip=Max(0,Max(-t,t-last));
                            float blend=Smooth(0,1.42f,tip);
                            int c=Clamp(RoundToInt(.5f*t),0,length-1);
                            float crest=0;
                            for(int l=Max(0,c-1);l<=Min(length-1,c+1);l++)
                            {
                                float dx=Clamp(t,0,last)-2*l;
                                crest=Max(crest,heights[k+l*stride]-.237f*dx*dx);
                            }
                            var o=p+along*t;
                            float puff=N(o.x*.189f,o.z*.201f);
                            float drift=Lerp(-.214f,.184f,N(o.z*.233f,o.x*.217f));
                            float scale=(1-blend*.336f)*(wall?.956f:1.027f)*(.811f+.361f*N(o.x*.39f+2.03f,o.z*.57f));
                            for(int v=0;v<=cols;v++)
                            {
                                float j=(float)v/cols*2-1;
                                float a=Abs(j),f=a*a;
                                var pos=o+side*(drift+j*scale*(1.343f+.25f*puff));
                                if(Road(pos.x,pos.z))pos=o+side*(j*scale*.993f);
                                float r=N(pos.x*.647f,pos.z*.572f);
                                float d=(wall?.351f:.67f)+.431f*puff+.56f*(r-.47f);
                                pos.y=crest+d-(d+.4f)*(.23f*f+.77f*f*f)-blend*(d+.64f);
                                Vector3 normal=(Vector3.up+side*(j*(.32f+1.43f*f)+.44f*(puff-.48f))+along*(blend*Sign(t-last*.5f)+.83f*(r-.456f))).normalized;
                                b.Push(pos,normal,Color.Lerp(C(0x7596b9),C(0xe4f6ff),1-f*f),new Vector2(0,1-f*.47f));
                                if(v>0&&s>0)
                                {
                                    int a0=index+(s-1)*(cols+1)+v-1;
                                    b.QuadIds(a0,a0+1,a0+cols+2,a0+cols+1);
                                }
                            }
                        }
                        i=finish;
                    }
                }
            }
        }
    }
}
