using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Route = OpenZ.OzCampaignRoute;

namespace OpenZ
{
    public partial class OpenZMainMenu
    {
        sealed partial class FlightDeck
        {
            sealed class Station
            {
                public RectTransform rt,flag,ball,lockIcon;
                public Material mat,cloth;
                public OzText title,status,no;
                public Image pad,needle;
                public readonly Image[] lights=new Image[4];
                public bool locked,held;
                public float k=-1;
            }

            OzFlightPlot trail,flight;
            RawImage space;
            Rect sky;
            Material motes;
            Vector2 gaze;
            void BuildChart()
            {
                blueBadge=Crest("blue");
                var v=conquest=Node(bed,"WorldDomination",0,0,w,962);
                Fill(v,"Night",0,0,w,962,new Color32(7,15,23,255));
                space=Photo(v,"StarField",Resources.Load<Texture2D>("OpenZ/Command/Transit"),0,50,w,912);
                space.color=new Color(.69f,.72f,.79f,1);
                sky=space.uvRect;
                var dust=OzFlightPlot.Create(v,"Dust",null);
                motes=Paint(dust,"FlightDust");
                Shadow(v,0,228,w,376,.87f);
                Fill(v,"DeepSpace",0,604,w,358,new Color(.01f,.018f,.021f,.87f));
                Shadow(v,0,76,w,218,.67f,false,true);
                float left=margin+12, span=scanX-left-34;
                Text(v,"Title","WORLD DOMINATION",45,OzUi.Ink,left,139,span*.68f,OzH.L,-.016f);
                Text(v,"Orders","CHOOSE A PLANET",15,OzUi.AmberHi,left+span,137,span*.29f,OzH.R,.15f);
                var arc=new Vector2[5];
                for(int j=0;j<5;j++)arc[j]=new Vector2(left+span*(j+.5f)*.2f, j%2==0?349:284);
                flight=OzFlightPlot.Create(v,"ConquestRoute",arc);
                float cell=span*.2f;
                for(int j=0;j<5;j++)
                    blue[j]=BuildStation(v,j,true,arc[j].x-cell*.5f,arc[j].y-127,cell);
                Hud.Icon(v,"Marker","flag",left,554,22,OzUi.Ink);
                sector=Text(v,"Theatre","",20,OzUi.Ink,left+32,565,span*.59f,OzH.L,.105f);
                secured=Text(v,"Secured","",15,OzUi.Ink2,left+span,565,span*.36f,OzH.R,.10f);
                float len=(span-3*14)*.25f;
                for(int s=0;s<raids.Length;s++)
                    raids[s]=BuildLeg(v,s,true,left+(s%4)*(len+14),596,len);
                BuildIntel(v);
            }

            void Travel(float dt)
            {
                bool still=OzMotion.Reduced;
                float t=still?0:OzMotion.Now;
                Vector2 target=Vector2.zero;
                if(!still && !m.hsOpen && Mouse.current!=null && Application.isFocused)
                {
                    Vector2 point=Mouse.current.position.ReadValue();
                    target=new Vector2(Mathf.Clamp(2f*point.x/Mathf.Max(1,Screen.width)-1,-1,1),
                                       Mathf.Clamp(2f*point.y/Mathf.Max(1,Screen.height)-1,-1,1));
                }
                gaze=still?Vector2.zero:Vector2.Lerp(gaze,target,1-Mathf.Exp(-dt*3.3f));
                if(motes)motes.SetVector("_Travel",new Vector4(-gaze.x*32,-gaze.y*17,t,still?0:1));
                var area=sky;
                area.x+=area.width*(.018f+.005f*gaze.x+.006f*Mathf.Sin(.113f*t));
                area.y+=area.height*(.018f+.004f*gaze.y+.005f*Mathf.Sin(.171f*t));
                area.width*=.964f;area.height*=.964f;
                space.uvRect=area;
            }

            static RectTransform Padlock(RectTransform p,float x,float y,float zoom)
            {
                var rt=Node(p,"Locked",x,y,28,30);
                rt.localScale=Vector3.one*zoom;
                var metal=OzUi.Ink2;
                Hud.Kit(rt,"Shackle","Bits/ring",new OzRect(5,1,18,19),metal,Image.Type.Simple);
                Fill(rt,"Lock",3,11,22,15,metal);
                Fill(rt,"Key",12,15,4,7,OzUi.GM950);
                return rt;
            }

            Station BuildStation(RectTransform parent,int j,bool chart,float x,float y,float width)
            {
                var data=Route.Planets[j];
                var q=new Station();
                var rt=q.rt=Node(parent,"P0"+(j+1)+"_"+data.Name,x,y,width,chart?315:151);
                // Keep the entire highlighted dial in its own column. The shader draws
                // the outer tick at 1.184 / 1.37 of the quad radius. Reserve room on
                // both sides even at full selection, including on narrow screens.
                float iconColumn=Mathf.Clamp(width-136f,108f,126f);
                float cx=chart?width*.5f:iconColumn*.5f,cy=chart?127:75.5f;
                float dia=chart?Mathf.Min(width*.98f,255f):iconColumn*.86f;
                if(!chart)
                {
                    q.pad=Hud.Kit(rt,"Throttle","Buttons/btn_l_normal",new OzRect(0,0,width,151),Color.white);
                    q.needle=Hud.Icon(rt,"Point","chevron",width-27,67,16,OzUi.AmberHi);
                    q.needle.rectTransform.pivot=new Vector2(.5f,.5f);
                    q.needle.rectTransform.anchoredPosition=new Vector2(width-21,-cy);
                    q.needle.rectTransform.localRotation=Quaternion.Euler(0,0,-90);
                }
                var ball=Photo(rt,"Globe",Resources.Load<Texture2D>("OpenZ/Command/World"+(j+1)),cx-dia*.5f,cy-dia*.5f,dia,dia);
                // The planet shader expects the entire square. Cover would crop the
                // equirectangular map to its centre half before projecting it.
                ball.uvRect=new Rect(0,0,1,1);
                q.ball=ball.rectTransform;
                q.ball.pivot=new Vector2(.5f,.5f);
                q.ball.anchoredPosition=new Vector2(cx,-cy);
                q.mat=Paint(ball,"PlanetaryDisplay");
                if(q.mat)q.mat.SetVector("_Haze",new Vector4(data.Glow.x,data.Glow.y,data.Glow.z,1));
                float line=chart?cy+dia*.54f+10:cy;
                float tx=chart?cx:iconColumn;
                float tw=chart?width-5:width-tx-36;
                OzH a=chart?OzH.C:OzH.L;
                q.title=Text(rt,"Name",data.Name,chart?26:19,OzUi.Ink,tx,line,tw,a,.04f);
                q.status=Text(rt,"Range","",chart?13:12,OzUi.Ink2,tx,chart?line+46:line-31,tw,a,.105f);
                float px=chart?cx-42:tx;
                for(int k=0;k<4;k++)
                    q.lights[k]=Fill(rt,"Lamp"+k,px+k*22,line+(chart?23:27),18,4,OzUi.Muted);
                if(chart)
                {
                    float lx=cx+.261f*dia,ly=cy-.274f*dia;
                    var number=Hud.Chip(rt,"Index",new OzRect(lx-19,ly-14,38,28),"0"+(j+1),
                        OzUi.GM950,OzUi.Ink,15,.08f,OzUi.A(OzUi.Ink2,.6f));
                    q.no=number.text;
                    q.lockIcon=Padlock(rt,lx-11,ly-12,.8f);
                    float size=Mathf.Min(102,width*.39f);
                    var kit=q.flag=Node(rt,"Occupation",cx+.112f*dia,cy-.566f*dia,size,size);
                    Fill(kit,"PennantShadow",0,14,6,size*1.04f,new Color32(10,18,23,230));
                    Fill(kit,"Mast",1,14,3,size,OzUi.Khaki);
                    var banner=Photo(kit,"EvilZod",Resources.Load<Texture2D>("OpenZ/UI/PortraitsBS01/portrait_evilzod_blue"),3,0,size,size*.94f);
                    banner.uvRect=new Rect(0,0,1,1);
                    q.cloth=Paint(banner,"OccupationFlag");
                    Hud.Kit(kit,"Tip","Bits/dot",new OzRect(-4,7,13,13),OzUi.AmberHi,Image.Type.Simple);
                }
                else q.lockIcon=Padlock(rt,cx+dia*.15f,cy+dia*.13f,.83f);
                Hit(rt,()=>Choose(j),over=>{if(over)hotWorld=j;else if(hotWorld==j)hotWorld=-1;});
                return q;
            }

            void UpdateStation(Station q,int j)
            {
                bool chart=q.pad==null, on=j==World;
                bool held=q.held=Route.Held(wins,j), locked=q.locked=!Unlocked(j);
                q.lockIcon.SetActiveFast(locked);
                if(q.no!=null)q.no.rectTransform.parent.gameObject.SetActiveFast(!held);
                if(q.no!=null)q.no.Set(locked?"":"0"+(j+1));
                if(q.flag)
                {
                    q.flag.SetActiveFast(held);
                    if(q.cloth)q.cloth.SetVector("_State",new Vector4(j,OzMotion.Reduced?0:1,0,0));
                }
                string label="L"+Route.Number(j*4)+" - "+Route.Number(j*4+3);
                if(held)label=chart?"CONQUERED":"CLEARED";
                if(locked)
                {
                    label="PLANNED";
                    if(gates && j>0 && !Route.Held(wins,j-1))
                    {
                        int last=j*4-1;
                        label=Route.Won(wins,last)?"CLEAR "+Route.Planets[j-1].Name:"WIN L"+Route.Number(last);
                    }
                }
                q.status.Set(label);
                q.status.color=locked?new Color32(175,179,164,255):held?OzUi.Go:on?OzUi.AmberHi:OzUi.Ink2;
                for(int k=0;k<4;k++)
                {
                    int s=j*4+k;
                    q.lights[k].color=Route.Won(wins,s)?OzUi.Go:here==s?OzUi.Amber:Can(index[s])?OzUi.Ink2:OzUi.GM500;
                }
                q.k=-1;
                AnimateStation(q,j,0);
            }

            void AnimateStation(Station q,int j,float dt)
            {
                bool chosen=j==World;
                float target=chosen?1:hotWorld==j && !q.locked ? .45f:0;
                float k=OzMotion.Reduced || q.k<0?target:Mathf.MoveTowards(q.k,target,dt*6.5f);
                if(k==q.k)return;
                q.k=k;
                q.title.color=q.locked?new Color32(178,182,170,255):Color.Lerp(OzUi.Ink,OzUi.Amber,k);
                if(q.mat)q.mat.SetVector("_State",new Vector4((314f+181*j)/1024f,k,q.locked?1:0,OzMotion.Reduced?0:1));
                q.ball.localScale=Vector3.one*(q.pad ? .91f+k*.09f:.816f+.184f*k);
                if(q.pad)
                {
                    q.needle.enabled=chosen;
                    q.pad.color=Color.Lerp(new Color(.79f,.84f,.86f,q.locked ? .42f:.58f),new Color(1f,.88f,.67f,1f),k);
                }
            }

            OzText sector,secured,blueRegion,blueClimate,blueOpposition,blueAim,bluePrize,blueScore,blueFacts,blueMapLabel,blueScale;
            Image[] threat=new Image[5];
            RawImage bluePhoto,blueMini;
            Image arrivalMatte;
            RectTransform blueTransport,blueCommander;
            void BuildIntel(RectTransform v)
            {
                var panel=Node(v,"EnemyIntel",scanX,105,scanW,789);
                Hud.Plate(panel,"lg",51,null,null,true,true);
                float end=scanW-23,bw=scanW-46;
                Hud.Icon(panel,"Antenna","radar",23,14,23,OzUi.Ink);
                Text(panel,"Dispatch","CONQUEST INTEL",17,OzUi.AmberHi,56,26,bw-45,OzH.L,.135f);
                bluePhoto=Photo(panel,"Photo",null,3,52,scanW-6,184);
                Shadow(panel,3,63,scanW-6,174,.94f);
                blueRegion=Text(panel,"World","",37,OzUi.Ink,23,201,bw,OzH.L,.016f);
                blueBlackout=Fill(panel,"Tuned",3,52,scanW-6,184,new Color32(10,14,16,255));
                blueBlackout.enabled=false;
                Text(panel,"Resistance","RESISTANCE",14,OzUi.Ink2,23,272,bw*.5f,OzH.L,.135f);
                blueOpposition=Text(panel,"Opposition","",21,OzUi.AmberHi,end,272,bw*.51f,OzH.R,.04f);
                for(int k=0;k<5;k++)threat[k]=Fill(panel,"Grade",23+k*(bw+5)*.2f,298,(bw-20)*.2f,6,OzUi.GM500);
                Text(panel,"Surface","SURFACE",14,OzUi.Ink2,23,339,bw*.36f,OzH.L,.135f);
                blueClimate=Text(panel,"Climate","",19,OzUi.Ink,end,339,bw*.64f,OzH.R,.025f);
                arrivalMatte=Fill(panel,"FirstCall",3,52,scanW-6,317,new Color32(10,14,16,255));
                arrivalMatte.enabled=false;
                Hud.Icon(panel,"Order","skull",23,382,22,OzUi.BlueText);
                Text(panel,"General","EVILZOD’S ORDERS",14,OzUi.BlueText,55,393,bw-32,OzH.L,.135f);
                blueAim=Text(panel,"Order","",20,OzUi.Ink,23,429,bw);
                bluePrize=Text(panel,"Claim","",18,OzUi.Ink2,23,457,bw);
                var lower=Node(panel,"Survey",13,494,scanW-26,275);
                Hud.Kit(lower,"Well","Panels/well_6",new OzRect(0,0,scanW-26,275));
                blueMapLabel=Text(panel,"MapId","",15,OzUi.AmberHi,30,522,bw-14,OzH.L,.105f);
                blueMini=Scope(panel,31,551,136,148);
                blueFacts=Text(panel,"Defences","",14,OzUi.Ink,184,565,scanW-213,OzH.L,.045f);
                blueScale=Text(panel,"Extent","",14,OzUi.Ink2,184,592,scanW-213,OzH.L,.05f);
                blueCommander=Passenger(panel,183,603,scanW-211,"PortraitsBS01/portrait_evilzod_blue","EVILZOD","SPECIAL CREW",true);
                blueTransport=Passenger(panel,183,655,scanW-211,"PortraitsVehicles/portrait_shuttle_blue","SHUTTLE","ON ARRIVAL",true);
                blueScore=Text(panel,"Best","",14,OzUi.Ink,30,733,bw-14,OzH.L,.04f);
            }

            void Intel(Route.Planet p,OzLevelDef d,int mask)
            {
                var info=m.infos[index[here]];
                flight.Wins(mask);
                sector.Set(p.Name+" MISSIONS");
                secured.Set(Route.CountWins(Route.WinsHere(wins,World))+" OF 4 WON");
                blueRegion.Set(p.Name);
                blueClimate.Set(p.Surface);
                blueAim.Set(p.Order);bluePrize.Set(p.Spoils);
                bool held=Route.Held(wins,World);
                blueOpposition.Set(held?"CRUSHED":p.Opposition);
                for(int j=0;j<5;j++)threat[j].color=held?OzUi.BlueHi:j<p.Resistance?OzUi.Amber:OzUi.GM500;
                var frame=m.previews[index[here]].BluePoster;
                m.SetRaw(bluePhoto,frame,1,(scanW-6)/184f,false,-1,.84f);
                if(frame)bluePhoto.uvRect=m.previews[index[here]].ChartStill(bluePhoto.uvRect);
                blueMapLabel.Set(d.Id+"   /   "+d.Mood);
                Map(blueMini,info,31,551,136,148);
                blueFacts.Set(info.Ok?info.Flags+" FLAGS  /  "+info.Forts+" FORTS":d.FallbackChips[0]);
                bool general=Commander(d.Id);
                blueCommander.SetActiveFast(general);
                blueTransport.SetActiveFast(Shuttle);
                blueTransport.anchoredPosition=new Vector2(183,general?-655:-613);
                blueScale.Set(info.Ok?info.Zones+" ZONES   /   "+info.Width+" × "+info.Height:"");
                blueScore.Set(Record(d,true));
            }
        }
    }
}
