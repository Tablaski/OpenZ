using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        // The formations lean together in the outer ring. Keep their playable faces
        // close to the actual edge of the impassable cells.
        readonly Vector3[] baseRing = new Vector3[16], ringA = new Vector3[16], ringB = new Vector3[16];
        readonly float[] chip = new float[16];
        Color DarkFace => mill ? C(0x41384e) : sulphur ? C(0x615447) : C(0x374458);
        Color Edge => mill ? C(0x9c8996) : sulphur ? C(0xffefcf) : C(0x968471);

        void Shaft(Batch b, Vector3 o, float r, float h, float angle, Vector3 lean, int sides, bool detail, float taper=1f)
        {
            lookout.Shape(o,r,ref h,ref lean);
            float value=R(.76f,1.164f);
            Color face=Tint(DarkFace,value);
            Color heel=Tint(face,.68f);
            Color top=Tint(sulphur ? C(0xead8b8) : mill ? C(0x756278) : C(0x656776),R(.84f,1.23f));
            var slope=Axis(R()*tau)*R(.045f,r>3f?.39f:.232f);
            for (int i=0;i<sides;i++)
            {
                float a=angle+(i+R(-.12f,.12f))*tau/sides;
                var d=Axis(a)*r*R(.87f,1.13f);
                baseRing[i]=d; chip[i]=Vector3.Dot(d,slope) * Mathf.Min(1,taper*.955f) + R(-.067f,.067f)*Mathf.Min(r,2.1f);
                ringA[i]=o+d*1.04f;
            }
            Vector3[] lo=ringA,hi=ringB;
            void Coat(float y, float rad, Color foot, Color head, float scatter=0)
            {
                var off=o+Up(y)+lean*(y/h);
                for (int i=0;i<sides;i++)
                {
                    var q=baseRing[i];
                    hi[i]=off+q*rad+Up(chip[i]*Mathf.Min(1f, 4*y/h)+scatter*r*Mathf.Sin(3.1f*i+angle));
                }
                for (int i=0,j=sides-1;i<sides;j=i++)
                    b.Quad(lo[j],hi[j],hi[i],lo[i],foot,head);
                var x=lo; lo=hi; hi=x;
            }
            float bevel=Mathf.Min(h*.078f,r*R(.024f,.081f));
            if (sulphur)
            {
                // Dark column under a winding sulphur band and a bleached chalk cap.
                float band=R(.56f,.76f);
                float rise=h*band;
                Coat(rise, taper+.018f, heel, Tint(face,1.13f),.03f);
                Coat(rise+h*.115f,taper, Tint(C(0xdd8e19), value), Tint(C(0xffc653),value),.02f);
                Coat(h-bevel,taper,Tint(top,.80f),top);
            }
            else
            {
                if (detail && h>r*1.8f)
                {
                    float seam=h*R(.23f,.69f);
                    float slim=taper*R(.942f,1.11f);
                    Coat(seam,slim,heel,Tint(face,1.05f),.044f);
                    if (r>1.75f || h>4.6f)
                    {
                        Coat(seam+.034f*h,slim*.927f,Tint(face,.48f),Tint(face,.68f),.043f);
                        Coat(seam+.061f*h,slim*.972f,Tint(face,.70f),face,.04f);
                    }
                }
                Coat(h-bevel,taper,detail?face:heel,Tint(face,1.125f));
            }
            Coat(h,taper*.946f,Tint(Edge,value*.73f),Tint(Edge,value*.945f));
            var cap=o+Up(h)+lean;
            for (int i=0,j=sides-1;i<sides;j=i++) b.Tri(cap,lo[i],lo[j],Tint(top,R(.955f,1.055f)));
        }

        void Columns()
        {
            var b=new Batch(); var braces=new Batch();
            for(int by=0;by<map.height;by+=15)
            for(int bx=0;bx<map.width;bx+=15)
            {
                for(int y=by;y<Mathf.Min(map.height,by+15);y++)
                for(int x=bx;x<Mathf.Min(map.width,bx+15);x++)
                {
                    if(!Cliff(x,y)) continue;
                    bool rim=x<3 || y<3 || x>=map.width-3 || y>=map.height-3;
                    int count=(Cliff(x+1,y)?1:0)+(Cliff(x,y+1)?1:0)+(Cliff(x-1,y)?1:0)+(Cliff(x,y-1)?1:0);
                    var centre=P(x*2+1,-.28f,-y*2-1);
                    float group=N(x*.173f,y*.178f);
                    float h=.75f+3.33f*group+.51f*count+R(-.78f,.98f);
                    h=Mathf.Max(h,1.51f); if (rim)
                    {
                        h*=R(1.11f,1.56f);
                        // Preserve the contour of the boundary, clear the view
                        // over the first three rows at a low camera angle.
                        h=Mathf.Min(h,2.52f+1.23f*group);
                    }
                    float a=R()*.38f+.11f, rad=R(1.17f,1.46f);
                    var lift=mill?Vector3.zero:Axis(R()*tau)*R(.02f,.22f);
                    var at=centre+P(R(-.21f,.21f),0,R(-.21f,.21f));
                    Shaft(b,at,rad,h,a,lift,6,count<4);
                    if(count>=4) continue;
                    if(mill && (x+y)%3==0)
                    {
                        // Steel compression collars on the industrial columns.
                        var c=at+Up(h*.48f);
                        braces.Stack(c,.43f,rad*1.086f,rad*1.086f,6,C(0x8c5c44),true,a);
                        braces.Stack(c+Up(.315f),.072f,rad*1.097f,rad*1.097f,6,steel,true,a);
                        for (int k=0;k<6;k++)
                        {
                            var q=Axis(a+(k+.5f)*tau/6);
                            braces.Box(c+Up(.185f)+q*rad*.957f,q*.09f,Up(.083f),Vector3.Cross(q,Vector3.up)*.092f,C(0xafa095));
                        }
                    }
                    for(int i=0;i<4;i++)
                    {
                        var dir=Axis(i*tau*.25f);
                        if(Cliff(x+Mathf.RoundToInt(dir.x),y-Mathf.RoundToInt(dir.z))) continue;
                        if(R()<.51f)
                            Shaft(b,centre+dir*.92f,R(.36f,.59f),R(.38f,.76f)*h,a,dir*.14f,5,false);
                        var left=Vector3.Cross(dir,Vector3.up);
                        for(int k=0;k<(mill?2:6);k++)
                        {
                            var o=centre+dir*R(1.04f,1.86f)+left*R(-1.04f,1.04f)+Up(.225f);
                            float r=R(.11f,.45f);
                            Pebble(b,o,r*1.35f,r*R(.78f,1.85f),Tint(Dust,R(.54f,1.15f)));
                        }
                    }
                }
                string id=bx+"_"+by;
                Flush(b,"Prisms_"+id,stone);Flush(braces,"Bands_"+id,metal);
            }
        }

        void Spire(Batch b, Vector3 o, float r, float h, float angle, Vector3 lean, bool far=false)
        {
            lookout.Shape(o,r,ref h,ref lean);
            int count=far?7:r>6?10:7;
            var tilt=Axis(.91f*Mathf.Sin(o.x*.061f-o.z*.115f)+.47f);
            float slope=R(.35f,.83f);
            float phase=R()*tau;
            float v=R(.69f,1.17f);
            for (int i=0;i<count;i++)
            {
                var d=Axis(angle+(i+R(-.14f,.14f))*tau/count)*R(.75f,1.36f)*r;
                baseRing[i]=d; chip[i]=Mathf.Sin(i*2.19f+phase)*h*.041f+R(-.094f,.083f)*r;
                ringA[i]=o+d;
            }
            var lo=ringA; var hi=ringB;
            void Seam(float y, float rr, int c0, int c1)
            {
                var ctr=o+Up(y*h)+lean*(y*y);
                for (int i=0;i<count;i++)
                    {
                    var offset=baseRing[i]*rr*R(.78f,1.19f);
                    float accent=Mathf.Clamp(Vector3.Dot(offset,tilt)*slope,-.145f*h,.145f*h);
                    hi[i]=ctr+offset+Up(chip[i]*(.7f+y*.3f)+accent);
                    if(mill) hi[i]=ClearCable(hi[i],o);
                }
                var l=Tint(C(c0),v); var hcol=Tint(C(c1),v);
                for(int i=0,j=count-1;i<count;j=i++)
                {
                    float d=R(.81f,1.091f);
                    b.Tri(lo[j],hi[j],hi[i],l,hcol,hcol);
                    b.Tri(lo[j],hi[i],lo[i],Tint(l,d),Tint(hcol,d),Tint(l,d));
                }
                var swap=lo;lo=hi;hi=swap;
            }
            Color cap;
            if (sulphur)
            {
                float band=R(.418f,.612f);
                Seam(.202f,.88f,0x6d5645,0xa78364);
                Seam(.31f,.742f,0xb99f79,0xffefd2);
                Seam(band,.51f,0xd8891a,0xffc235);
                Seam(band+R(.065f,.130f),.438f,0x685448,0x9d8a76);
                Seam(.828f,.285f,0xd69126,0xffc886);
                if (!far) Seam(.865f,.302f,0xe8c58a,0xeae4d7);
                Seam(.991f,R(.086f,.26f),0xe0d4c3,0xfffffb); cap=C(0xfff8ea);
            }
            else if(stratovolcano)
            {
                Seam(.26f,.959f,0x322f2c,0x524b46);
                Seam(.58f,.813f,0x363234,0x564f4b);
                if(!far) Seam(.81f,.629f,0x494543,0x766f64);
                Seam(.973f,R(.24f,.473f),0x43403e,0x696460); cap=C(0x756f65);
            }
            else
            {
                Seam(.31f,.752f,0x592f3a,0x3f334a);
                Seam(.65f,.494f,0x241d37,0x53405a);
                if(!far) Seam(.89f,.258f,0x30243e,0x655578);
                Seam(.986f,R(.052f,.193f),0x43334c,0x826986); cap=C(0x998192);
            }
            var peak=o+lean+Up(h*1.028f);
            if(mill)peak=ClearCable(peak,o);
            for (int i=0,j=count-1;i<count;j=i++) b.Tri(peak,lo[i],lo[j],Tint(cap,v));
        }

        // The lowest moving parts of the outer ladle run hang at y=23.85.
        // Set the upper stone back from its track without flattening the skyline.
        Vector3 ClearCable(Vector3 v,Vector3 centre)
        {
            if (v.y<14f) return v;
            float dx=centre.x-.5f*W, dz=centre.z+.5f*H;
            bool vertical=Mathf.Abs(dx)-.5f*W<Mathf.Abs(dz)-.5f*H;
            float band=vertical?Mathf.Abs(dz)-.5f*H:Mathf.Abs(dx)-.5f*W;
            if (band<15) { v.y=Mathf.Min(v.y,21.5f);return v; }
            float w=Mathf.SmoothStep(0,1,(v.y-14f)/6.7f);
            if(vertical) v.z=Mathf.Lerp(v.z,dz>0?Mathf.Max(v.z,30):Mathf.Min(v.z,-H-30),w);
            else v.x=Mathf.Lerp(v.x,dx>0?Mathf.Max(v.x,W+30):Mathf.Min(v.x,-30),w);
            return v;
        }

        Vector3 Side(int side, float t, float outward, float alt=0)
        {
            switch(side)
            {
                case 0: return P(t,alt,outward);
                case 1: return P(W+outward,alt,-t);
                case 2: return P(W-t,alt,-H-outward);
                default: return P(-outward,alt,-H+t);
            }
        }
        // Three overlapping, non-repeating depth planes. The large volcanic buttes
        // break above the middle curtains. Low saddles open views onto the springs.
        void Rim()
        {
            var b=new Batch();
            for (int side=0;side<4;side++)
            {
                float length=side%2==0?W:H;
                Vector3 sideDir=Side(side,1,0)-Side(side,0,0);
                Vector3 outDir=Side(side,0,1)-Side(side,0,0);
                for (int row=0;row<3;row++)
                {
                    float depth=row==0 ? 9f : row==1 ? (mill ? 35f : 31f) : 71f;
                    float gap=row==0 ? 6.95f : row==1 ? 13f : 23f;
                    for(float t=-depth-gap;t<length+depth+gap;t+=gap*R(.78f,1.25f))
                    {
                        float wave=N(t*.021f,row*1.79f+side*7.9f);
                        float cut=.5f+.5f*Mathf.Sin(t*.105f+side*8.15f);
                        float tooth=Mathf.Pow(1f-Mathf.Repeat(t/(row==2?69f:44f)+side*.33f+.145f*row,1),2.3f);
                        float height=row==0?R(5.1f,9f)+wave*6.4f+cut*4.4f:row==1?R(8f,13.3f)+wave*8.6f+tooth*17.9f:R(11f,17f)+wave*9f+tooth*20f;
                        if(row==1 && R()>.655f)height*=1.31f;
                        if (mill) height*=row==2?1.05f:row==1?.735f+cut*.26f:1.141f;
                        if (sulphur) height*=row==0?.48f+cut*.535f:row==1?.44f+cut*1.08f:.345f;
                        if(sulphur && row==2 && cut<.68f)continue;
                        float r=gap*R(.68f,1.03f);
                        var root=Side(side,t,depth+gap*R(-.27f,.38f),-1.6f);
                        var lean=sideDir*R(-.62f,.62f)*r+outDir*R(.04f,.46f)*r;
                        if(mill && row==0) height=Mathf.Min(height,18.75f);
                        if (style==0)
                        {
                            // Columnar joints fan in the direction of an old lava flow.
                            // The foreground is broken talus. Further back whole groups
                            // step down together into saddles instead of a uniform skyline.
                            float drift=Mathf.Sin(t*.027f+side*2.35f);
                            float shear=Mathf.Cos(.064f*t+side*1.23f+row);
                            float gate=Mathf.SmoothStep(0,1,Mathf.Clamp01(.45f+.55f*shear));
                            float face=R(.035f,.46f);
                            if(row==2)
                            {
                                height=R(5,11)+wave*6+gate*R(8,15);
                                Shaft(b,root,r*.95f,height*.784f,face,lean,7,false,.621f);
                                for(int j=0;j<4;j++)
                                {
                                    var at=root+(sideDir*R(-.88f,.95f)-outDir*.57f)*r;
                                    Shaft(b,at,r*R(.29f,.449f),height*R(.586f,1.28f),face,lean*.71f,6,false,.60f);
                                }
                                continue;
                            }
                            if (row==1)
                            {
                                height=R(11f,14f)+gate*R(15f,22f)+tooth*3;
                                r*=.96f;
                            }
                            else height=R(5.4f,9f)+cut*R(3f,7f);
                            var thrust=sideDir*((drift*.161f+.041f)*height)+outDir*.095f*height;
                            var reverse=R()>.7f?-1:1;
                            float buttress=r*R(.52f,.78f);
                            Shaft(b,root,buttress,height*.747f,face,thrust*.8f,7,false,.705f);
                            int fins=row==0?6:11;
                            float spacing=2*r/fins;
                            for (int k=0;k<fins;k++)
                            {
                                float sweep=(float)k/fins;
                                float stair=1-Mathf.Pow(sweep,.68f);
                                float rise=R(.85f,1.066f)*(.593f+.448f*stair);
                                if(k==0&&R()>.33f)rise*=.78f;
                                var at=root+sideDir*reverse*(k-fins*.47f)*spacing
                                    -outDir*r*(.595f+Mathf.Sin(t*.33f+k*.64f)*.211f+R(-.096f,.121f));
                                if(row==0)at+=outDir*1.77f;
                                float radius=spacing*R(.638f,1.153f);
                                Shaft(b,at,radius,height*rise,face+R(-.17f,.19f),thrust*rise,6,row==1,R(.61f,.99f));
                                if(row==1 || k%2==0)
                                {
                                    var spur=at+(sideDir*.33f-outDir*.76f)*radius;
                                    Shaft(b,spur,radius*R(.33f,.655f),height*rise*R(.48f,.94f),face+.18f,thrust*rise*.72f,5,false,.77f);
                                }
                            }
                        }
                        else
                        {
                            Spire(b,root,r*1.15f,height,R()*tau,lean,row==2);
                            int spurs=row==0?3:row==1?5:1;
                            for(int k=0;k<spurs;k++)
                            {
                                var at=root+(sideDir*R(-.76f,.76f)-outDir*R(.31f,.62f))*r;
                                float profile=R(.368f,.94f);
                                Spire(b,at,r*R(.206f,.58f),height*profile,R()*tau,lean*profile,row==2);
                            }
                        }
                        if (b.v.Count>41000) Flush(b,"Ridge_"+side+"_"+row,stone,row==0);
                    }
                    Flush(b,"Ridge_"+side+"_"+row,stone,row==0);
                }
            }
        }
    }
}
