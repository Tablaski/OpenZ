using UnityEngine;
using OpenZ.Sim;
using System.Collections.Generic;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        byte[] dressing, circulation;
        readonly List<Vector3> downlights = new List<Vector3>();
        readonly List<Vector3> rubbleBases = new List<Vector3>();
        float Channel(Vector3 p,int ch)
        {
            int k=Mathf.Clamp((int)(4*p.x),0,W*4-1)+Mathf.Clamp((int)(-4*p.z),0,H*4-1)*W*4;
            return dressing[k*4+ch]*(1f/255);
        }
        float Paving(Vector3 p)
        {
            int k=Mathf.Clamp((int)(p.x*8),0,W*8-1)+Mathf.Clamp((int)(-p.z*8),0,H*8-1)*W*8;
            return circulation[k*4]*(1f/255);
        }
        bool Service(Vector3 p) => Channel(p,0)>.083f;
        bool FreeForScenery(Vector3 p)
        {
            int x=(int)(p.x*.5f),y=(int)(-p.z*.5f);
            return x>0&&y>0&&x<map.width-1&&y<map.height-1&&map.ClassAt(x,y)==ZClass.Ground&&!Lava(x,y)&&!NearRamp(x,y)&&!Service(p);
        }
        bool ClearLamp(Vector3 p,bool post)
        {
            foreach(var o in map.objects)
            {
                bool stone=o.kind=="map_item:rock";
                bool squad=o.kind.StartsWith("robot:");
                bool big=o.kind.StartsWith("vehicle:")||o.kind.StartsWith("cannon:");
                Vector3 where=P(o.x*2+(big?2:1),0,-o.y*2-(stone?5:big?2:1));
                float reach=stone?(post?2.54f:1.98f):squad?(post?14.23f:3.85f):big?(post?5.8f:3.74f):(post?3.77f:2.22f);
                if((p-where).sqrMagnitude<reach*reach)return false;
                // Keep the tall heads out of the doorway and the camera's reverse reading of it.
                if(post && o.kind.StartsWith("building:fort") &&
                    (p-P(o.x*2+10,0,-o.y*2-(o.kind.EndsWith("front")?24:0))).sqrMagnitude<27.84f*27.84f)return false;
            }
            foreach(var q in streetLights) if((q-p).sqrMagnitude<(post?21f:23f))return false;
            return true;
        }

        // Windward lip and ropy crust on the little basalt island in the main channel.
        // Leave the original flat, collision-free top and all liquid cells untouched.
        void Islet()
        {
            var b=new Batch();
            for(int j=0;j<4;j++)
            for(int i=0;i<2;i++)if(Lava(31+i,63+j))return;
            for(int k=0;k<36;k++)
            {
                float t=k*24/36f;
                Vector3 a=t<4?P(62+t,0,-126):t<12?P(66,0,-122-t):t<16?P(78-t,0,-134):P(62,0,-150+t);
                a+=Axis(R(0,tau))*R(.07f,.393f);
                float tall=R(.18f,.625f);
                Pebble(b,a-Up(.33f),R(.625f,1.43f),.34f+tall,Tint(C(0x463c3f),R(.71f,1.31f)));
                for(int i=0;i<3;i++)
                    Pebble(b,a+Axis(R(0,tau))*R(.2f,.993f)-Up(.19f),R(.286f,.668f),R(.26f,.669f),Tint(C(0x372d2b),R(.68f,1.37f)));
            }
            // Break the rectangular remnant across its long axis. Low fingers project
            // only into the lava to the east and west, clear of the two short gaps.
            for(int j=0;j<20;j++)
            {
                bool east=j>11;
                var origin=east?P(66.22f,-.46f,-128.14f):P(61.91f,-.44f,-131.37f);
                var edge=origin+P((east?1:-1)*R(.0f,1.14f),0,R(-1.24f,.75f));
                Pebble(b,edge,R(.42f,1.12f),R(.57f,1.15f),Tint(C(0x47424b),R(.78f,1.24f)));
            }
            for(int i=0;i<9;i++)
            {
                float t=i/8f;
                var p=P(65.48f-3.04f*t,-.33f,-127.3f-4.36f*t);
                Pebble(b,p,R(.82f,1.39f),R(.55f,1.21f),Tint(C(0x5b5355),R(.73f,1.26f)));
            }
            Flush(b,"Basalt breaker",stone,false);
            var rim=new Batch();
            Vector3 a1=Vector3.zero,b1=Vector3.zero;
            for(int j=0;j<=32;j++)
            {
                float t=j/32f;
                float z=-134.82f-.11f*Mathf.Sin(6*t)+R(-.15f,.12f);
                float size=(.26f+.064f*Mathf.Sin(35*t))*Mathf.Sin(Mathf.PI*t);
                var a2=P(60.916f+6.283f*t,-.15f,z-size);
                var b2=P(a2.x,-.165f,z+size);
                if(j>0)rim.Quad(a1,a2,b2,b1,C(0xff9a0a),C(0xe83e02));
                a1=a2;b1=b2;
            }
            Flush(rim,"Undercut lip",Surface("Thin melt",6),false);
        }

        void Districts()
        {
            // Reserve every loading door, pickup, flag, spawn and bridge approach.
            int width=map.width,height=map.height;
            var skip=new bool[width*height];
            foreach(var o in map.objects)
            {
                if(o.kind=="map_item:rock") { int r=o.x+width*(o.y+2); if(r>=0&&r<skip.Length)skip[r]=true;continue; }
                int x=o.x,y=o.y,w=1,h=1,s=1;
                switch(o.kind)
                {
                    case "building:fort_back": case "building:fort_front":w=10;h=12;s=2;break;
                    case "building:robot_factory":case "building:vehicle_factory":w=4;h=5;break;
                    case "building:radar":w=4;h=3;break;
                    case "building:repair":w=5;h=4;break;
                    case "map_item:flag":s=2;break;
                }
                for(int j=Mathf.Max(0,y-s);j<Mathf.Min(height,y+h+s);j++)
                for(int i=Mathf.Max(0,x-s);i<Mathf.Min(width,x+w+s);i++) skip[j*width+i]=true;
            }
            if(mill) Illumination(skip);
            // Aprons of broken clinkers collect under the actual outcrops.
            // Keep fragments in compact clusters with substantial clearings.
            var b=new Batch();
            for(int y=1;y<height-1;y++)
            for(int x=1;x<width-1;x++)
            {
                if(skip[y*width+x])continue;
                Vector3 p=P(x*2+1,0,-y*2-1);
                if(!FreeForScenery(p))continue;
                float basal=Channel(p,1),ore=Channel(p,2);
                float stony=Mathf.Clamp01((basal-.141f)*1.03f+Mathf.Max(0,.29f-ore)*1.79f);
                if(mill && ore>.53f)continue;
                if(R()>.003f+(stratovolcano?.139f:.211f)*stony*stony)continue;
                Vector3 fall=Axis(R()*tau);
                var side=Vector3.Cross(fall,Vector3.up);
                float size=R(.282f,.66f)*(.72f+.47f*stony);
                int count=(int)R(8,18);
                for(int q=0;q<count;q++)
                {
                    float t=(float)q/count;
                    var pt=p+fall*(R(-1,1)*t*2.85f)+side*R(-1,1)*t*1.12f;
                    if(!FreeForScenery(pt))continue;
                    float r=(q==0?size:Mathf.Lerp(size,.035f,t)*R(.24f,.78f));
                    float tall=r*R(.438f,.936f);
                    var col=mill ? C(0x484350) : sulphur ? R()<.18f?C(0xca902a):C(0x968769) :
                             stratovolcano ? C(0x554634): C(0x484858);
                    Pebble(b,pt-Up(.035f+tall*.085f),r,tall,Tint(col,R(.68f,1.43f)));
                    if(q==0)rubbleBases.Add(pt);
                }
            }
            Flush(b,"Wind deposits",stone,false);
            dressing=null;circulation=null;
        }

        void Illumination(bool[] skip)
        {
            var tower=new Batch();var lens=new Batch();
            var chosen=new List<Vector3>();
            // Work from the two main haul roads towards the crucibles.
            // Junctions get first choice. No lights or markers in door tracks.
            for(int pass=0;pass<3;pass++)
            for(int y=3;y<map.height-3;y++)
            for(int x=3;x<map.width-3 && chosen.Count<26;x++)
            {
                if(skip[y*map.width+x])continue;
                var p=P(x*2+1,0,-y*2-1);
                if(!FreeForScenery(p)||Paving(p)>.405f||Channel(p,1)>.523f)continue;
                if(pass==0&&(y>24&&y<75))continue;
                if(pass==1&&(y<=25||y>=75))continue;
                var head=Vector3.zero;
                for(int a=0;a<4;a++)
                {
                    var v=Axis(a*tau*.25f);
                    if(Paving(p+v*2.84f)<.724f) continue;
                    head=v;break;
                }
                if(head==Vector3.zero || !ClearLamp(p,true) || !ClearLamp(p+head*1.93f,true)) continue;
                float gap=pass==0?22:pass==1?28:20;
                if(pass==2 && (x+y)%11!=5)continue;
                bool taken=false;
                foreach(var q in chosen)if((p-q).sqrMagnitude<gap*gap){taken=true;break;}
                if(taken)continue;

                chosen.Add(p);
                Overhang(tower,lens,p,head,chosen.Count%4==0);
                downlights.Add(p+head*1.92f);
                if(chosen.Count>=26)break;
            }
            #if UNITY_EDITOR
            Debug.Log("[District] streetlamps="+chosen.Count+" guide lights="+streetLights.Count);
            #endif
            Flush(tower,"Sodium standards",metal);
            Flush(lens,"Canopied lights",lamp,false);
        }

        void Overhang(Batch body,Batch lens,Vector3 p,Vector3 forward,bool cantilever)
        {
            Color baseGray=C(0x4c4545),charcoal=C(0x262633),brass=C(0xcb892d),edge=C(0x968580);
            var side=Vector3.Cross(forward,Vector3.up);
            body.Box(p+Up(.104f),.81f,.275f,.81f,baseGray);
            for(int k=0;k<4;k++)
                body.Stack(p+Axis(tau*(.125f+k*.25f))*.39f+Up(.232f),.086f,.061f,.063f,6,edge);
            body.Stack(p+Up(.234f),.146f,.34f,.286f,8,charcoal);
            body.Stack(p+Up(.342f),.722f,.236f,.184f,8,baseGray);
            for(int k=0;k<2;k++)body.Stack(p+Up(.481f+.27f*k),.126f,.241f-k*.014f,.234f-k*.014f,8,brass);
            body.Stack(p+Up(1.038f),3.138f,.144f,.083f,8,edge);
            body.Stack(p+Up(1.021f),.168f,.196f,.195f,8,charcoal);
            body.Stack(p+Up(1.43f),.193f,.153f,.153f,8,brass);
            var a=p+Up(4.12f);var b=a+forward*1.0f+Up(.48f);
            var c=b+forward*.744f;
            body.Rail(a,b,.145f,.216f,baseGray);
            body.Rail(b-forward*.063f,c,.151f,.175f,brass);
            body.Rail(a-Up(.64f),b-forward*.09f,.116f,.105f,charcoal);
            body.Box(a,.284f,.264f,.281f,charcoal);
            body.Box(c+forward*.208f,forward*.584f,Up(.094f),side*.288f,charcoal);
            body.Box(c+forward*.18f-Up(.094f),forward*.534f,Up(.068f),side*.252f,edge);
            body.Box(c+forward*.196f+Up(.099f),forward*.425f,Up(.071f),side*.181f,baseGray);
            lens.Box(c+forward*.192f-Up(.19f),forward*.497f,Up(.098f),side*.218f,C(0xffde9d));
            for(int k=-1;k<=1;k++)body.Box(c+forward*(.20f+k*.327f)-Up(.24f),forward*.022f,Up(.053f),side*.24f,baseGray);
            // The opal guards wrap the side and rear. Their gold band stays
            // visible to the RTS camera without lighting the entire fixture.
            var bezel=c+forward*.193f;
            for(int k=-1;k<=1;k+=2)
                lens.Box(bezel+side*k*.257f+Up(.096f),forward*.426f,Up(.041f),side*.046f,C(0xffc15d));
            lens.Box(bezel+forward*.55f+Up(.012f),forward*.054f,Up(.113f),side*.259f,C(0xffda73));
            lens.Box(bezel+Up(.17f),forward*.257f,Up(.015f),side*.064f,C(0xffb255));
            if(!cantilever)return;
            body.Box(p-forward*.197f+Up(2.44f),.37f,.87f,.49f,charcoal);
            lens.Box(p-forward*.379f+Up(2.44f),forward*.071f,Up(.24f),side*.126f,C(0xe88731));
        }

        void YardLights(Color32[] px,int w,int h,int q)
        {
            foreach(var b in rubbleBases)
            {
                int i=(int)(b.x*q),j=(int)(-b.z*q);
                for(int y=Mathf.Max(0,j-5);y<=Mathf.Min(j+5,h-1);y++)
                for(int x=Mathf.Max(0,i-5);x<=Mathf.Min(i+5,w-1);x++)
                {
                    float u=(x+.5f)/q-b.x,v=(y+.5f)/q+b.z;
                    var shade=Mathf.Clamp01(1-(u*u+v*v)*.62f);
                    int k=y*w+x;px[k].r=(byte)Mathf.Max(px[k].r,152*shade*shade);
                }
            }
            foreach(var b in downlights)
            {
                int i=(int)(b.x*q),j=(int)(-b.z*q);
                for(int y=Mathf.Max(0,j-21);y<=Mathf.Min(j+21,h-1);y++)
                for(int x=Mathf.Max(0,i-21);x<=Mathf.Min(i+21,w-1);x++)
                {
                    float u=(x+.5f)/q-b.x,v=(y+.5f)/q+b.z;
                    float d=u*u+v*v;
                    float spot=Mathf.Clamp01(1-d/45.23f);
                    int k=y*w+x;
                    px[k].a=(byte)Mathf.Max(px[k].a,147*spot*spot/(1+.092f*d));
                }
            }
            rubbleBases.Clear();
        }
    }
}
