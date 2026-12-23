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
            RawImage landPoster,landLive,redMini;
            Image landSeek;
            OzText redWorld,redMood,redGoal,redId,redBest,redSize,redFacts,redClimate,redHazard,redReport,redRecord;
            RectTransform duo,commander,transport;
            float crewX;
            float landingCopyWidth;
            bool narrowThaw;
            const float ScanPanelW=272, ScopeW=238, ScopeH=263;
            static bool Commander(string id) => (id=="L01" || id=="L20") && PlayerPrefs.GetInt("oz_zod_exact",0)==0;
            // Use the full landing feed up to 21:9. Extra desktop width belongs to
            // the instrument wings. Matching the two apertures avoids a jump on fade.
            float LandingWidth => Mathf.Min(w,2520f);
            void BuildLanding()
            {
                redBadge=Crest("red");
                var v=landing=Node(bed,"LandingFeed",0,0,w,962);
                Fill(v,"Night",0,0,w,962,OzUi.GM950);
                float width=LandingWidth, edge=(w-width)*.5f;
                landPoster=Photo(v,"Landing",null,edge,0,width,915);
                landLive=Photo(v,"Flyby",null,edge,0,width,915);
                if (edge>0f)
                {
                    float fade=Mathf.Min(250f,4f+edge*2);
                    var leftWing=Shadow(v,edge-1f,0,fade,915,1,true);
                    var rightWing=Shadow(v,w-edge+1f-fade,0,fade,915,1,true);
                    rightWing.uvRect=new Rect(1,0,-1,1);
                    leftWing.color=rightWing.color=OzUi.GM950;
                }
                Shadow(v,0,72,w,486,.86f,false,true);
                // Bias the upper fade toward the mission copy, then feather to clear sky.
                Shadow(v,0,76,w,392,.66f,false,true);
                Shadow(v,0,67,w*.61f,848,.56f,true);
                Shadow(v,0,525,w,390,.99f);
                Shadow(v,0,738,w,177,.79f);
                float sx=margin-12,rx=Mathf.Clamp(w*.153f,253,297);
                var nav=Node(v,"SolarIndex",sx,96,rx,804);
                Hud.Plate(nav,"lg",43,null,null,true,true);
                Hud.Icon(nav,"Guide","compass",23,12,19,OzUi.Ink);
                Text(nav,"Planets","PLANETS",15,OzUi.AmberHi,53,22,rx-77,OzH.L,.19f);
                for(int j=0;j<red.Length;j++)red[j]=BuildStation(nav,j,false,5,45+j*151,rx-10);
                float redScanX=w-margin-ScanPanelW;
                float left=rx+sx+42,mainW=redScanX-left-25;
                landingCopyWidth=mainW;
                narrowThaw=false;
                redId=Hud.Chip(v,"Mission",new OzRect(left,133,78,33),"",OzUi.GM950,OzUi.Ink,17,.115f,OzUi.A(OzUi.Ink2,.66f)).text;
                redMood=Text(v,"Conditions","",16,OzUi.AmberHi,left+98,150,mainW-104,OzH.L,.145f);
                redWorld=Text(v,"Region","",73,OzUi.Ink,left,227,mainW,OzH.L,-.012f);
                redGoal=Text(v,"Goal","",25,OzUi.Ink,left,294,mainW);
                var intel=Node(v,"Approach",redScanX,110,ScanPanelW,509);
                Hud.Plate(intel,"lg",48,null,null,true,true);
                const float end=ScanPanelW-17;
                Hud.Icon(intel,"Radar","radar",17,14,20,OzUi.Ink);
                Text(intel,"Scan","SECTOR SCAN",15,OzUi.AmberHi,44,25,127,OzH.L,.067f);
                redSize=Text(intel,"MapSize","",13,OzUi.Ink2,end,25,80,OzH.R,.055f);
                redMini=Scope(intel,17,54,ScopeW,ScopeH);
                redBlackout=Fill(intel,"Tuned",16,53,ScopeW+2,ScopeH+2,new Color32(10,14,16,255));
                redBlackout.enabled=false;
                redFacts=Text(intel,"Facts","",12,OzUi.Ink,ScanPanelW*.5f,334,ScopeW,OzH.C,.035f);
                Text(intel,"Surface","SURFACE",12,OzUi.Ink2,17,366,74,OzH.L,.08f);
                redClimate=Text(intel,"Temp","",16,OzUi.Ink,end,366,160,OzH.R);
                Text(intel,"Risk","HAZARDS",12,OzUi.Ink2,17,393,74,OzH.L,.08f);
                redHazard=Text(intel,"Hazards","",15,OzUi.Ink,end,393,160,OzH.R);
                Hud.Icon(intel,"News","alert",17,420,15,OzUi.Amber);
                Text(intel,"Bulletin","LANDING ADVISORY",13,OzUi.AmberHi,41,428,ScopeW-24,OzH.L,.08f);
                redReport=Hud.Label(intel,"Notes","",15,OzUi.Ink).Body(17,444,ScopeW);

                var record=Node(v,"Record",redScanX,635,ScanPanelW,78);
                Hud.Plate(record,"md");
                Hud.Icon(record,"Best","star",17,15,18,OzUi.Amber);
                redBest=Text(record,"Difficulty","",14,OzUi.AmberHi,43,25,end-43,OzH.L,.07f);
                redRecord=Text(record,"Record","",16,OzUi.Ink,17,54,ScopeW);
                crewX=left;
                commander=Passenger(v,left,635,184,null,"ZOD","SPECIAL CREW",false);
                duo=Passenger(v,left,635,226,"PortraitsHero/portrait_alanbrad_red","ALAN & BRAD","SPECIAL CREW",false);
                transport=Passenger(v,left,635,186,"PortraitsVehicles/portrait_shuttle_red","SHUTTLE","ON ARRIVAL",false);

                float span=w-margin-left,len=span*.25f;
                Vector2[] knots=new Vector2[4];
                for(int j=0;j<4;j++)knots[j]=new Vector2(left+len*(j+.5f),771);
                trail=OzFlightPlot.Create(v,"FlightPlan",knots,true);
                for(int s=0;s<stops.Length;s++)stops[s]=BuildLeg(v,s,false,left+s%4*len,731,len);
                landSeek=Seek(v,left,904,span);
            }

            static RectTransform Passenger(RectTransform p,float x,float y,float width,string path,string name,string role,bool mini)
            {
                float h=mini?48:78;
                var rt=Node(p,name,x,y,width,h);
                if(!mini)Hud.Plate(rt,"md");
                float inset=mini?0:10;
                float size=mini?Mathf.Min(width*.33f,46):58;
                var image=Photo(rt,"Identity",path==null ? OzGeneralBikeView.Portrait : Resources.Load<Texture2D>("OpenZ/UI/"+path),inset,(h-size)*.5f,size,size);
                image.uvRect=new Rect(0,0,1,1);
                float l=inset+size+(mini?9:13),box=width-l-(mini?1:10);
                Text(rt,"Name",name,mini?14:18,OzUi.Ink,l,h*.37f,box,OzH.L,.06f);
                Text(rt,"Role",role,mini?10:12,mini?OzUi.BlueText:OzUi.AmberHi,l,h*.68f,box,OzH.L,.09f);
                return rt;
            }

            static RawImage Scope(RectTransform p,float x,float y,float width,float height)
            {
                Hud.Kit(p,"Well","Panels/well_6",new OzRect(x,y,width,height));
                var plane=Photo(p,"Terrain",null,x,y,width,height);
                Hud.Kit(p,"Glass","Minimap/mm_screen_overlay",new OzRect(x+4,y+4,width-8,height-8),null,Image.Type.Simple);
                return plane;
            }
            static void Map(RawImage img,OzLevelInfo data,float x,float y,float width,float height,float inset=8f)
            {
                img.texture=data.Mini;
                img.enabled=data.Mini!=null;
                if(!img.enabled)return;
                float f=Mathf.Min((width-2*inset)/data.Width,(height-2*inset)/data.Height);
                float a=f*data.Width,b=f*data.Height;
                img.rectTransform.Place(new OzRect(x+(width-a)*.5f,y+(height-b)*.5f,a,b));
                img.uvRect=new Rect(0,0,1,1);
            }

            static string Record(OzLevelDef d,bool shortForm)
            {
                var best=OzHighScores.Best(d.Id,OpenZDifficulty.Choice);
                if(best==null)return shortForm?"NO RECORD   /   "+OpenZDifficulty.Label(OpenZDifficulty.Choice):"No score recorded";
                return (shortForm?OpenZDifficulty.Label(OpenZDifficulty.Choice)+" BEST   ":"")+OzHighScores.Group(best.score)+"   /   "+OzScoreSides.TagOf(best)+"   /   "+OzHighScores.Rank(best.score);
            }

            void Report(Route.Planet p,OzLevelDef d)
            {
                int i=index[here];var info=m.infos[i];
                trail.Wins(Route.WinsHere(wins,World));
                redId.Set(d.Id);
                redMood.Set(p.Name+"    /    "+(d.Id=="L20"?"CANAL DISTRICT":d.Mood));
                // The west squad is at x783 on the 1360-unit L12 feed.
                // Keep both lines clear, using the normal fit and team wording.
                bool fitThaw=d.Id=="L12" && w<1536f;
                if(fitThaw!=narrowThaw)
                {
                    narrowThaw=fitThaw;
                    float left=redGoal.rectTransform.anchoredPosition.x;
                    float width=fitThaw ? 450f+.835f*(w-1360f) : landingCopyWidth;
                    redWorld.At(left,227,OzH.L,true,width);
                    redGoal.At(left,294,OzH.L,true,width);
                }
                redGoal.Set(OzPlayBlue.CardWords(d.Goal));
                redWorld.Set(d.Name);
                redSize.Set(info.Ok?info.Width+" × "+info.Height:"");
                redFacts.Set(info.Ok?info.Flags+" FLAGS  /  "+info.Forts+" FORTS  /  "+info.Zones+" ZONES":d.FallbackChips[0]);
                redClimate.Set(p.Surface);redHazard.Set(p.Risk);redReport.Set(p.Dispatch);
                redBest.Set("BEST    /    "+OpenZDifficulty.Label(OpenZDifficulty.Choice));
                redRecord.Set(Record(d,false));
                Map(redMini,info,17,54,ScopeW,ScopeH);
                m.SetRaw(landPoster,m.previews[i].LandingPoster,1,LandingWidth/915f,false,-1,1);
                if (landPoster.enabled)
                    landPoster.uvRect=m.previews[i].LandingCrop(landPoster.uvRect);
                bool crew=info.HasCrew && PlayerPrefs.GetInt("oz_zod_exact",0)==0;
                float x=crewX;
                ShowPassenger(commander,Commander(d.Id),ref x);
                ShowPassenger(duo,crew,ref x);
                ShowPassenger(transport,Shuttle,ref x);
            }

            static void ShowPassenger(RectTransform card,bool visible,ref float x)
            {
                card.SetActiveFast(visible);
                if(!visible)return;
                card.anchoredPosition=new Vector2(x,-635);
                x+=card.sizeDelta.x+10;
            }

            sealed class Leg
            {
                public Card proof;
                public RectTransform rt,lockIcon;
                public RawImage live,poster;
                public Image well,mark,seal,seek,shine;
                public OzText title,state,metric;
                public float aspect,k=-1,top,frameWidth;
                public bool accessible;
            }

            Leg BuildLeg(RectTransform parent,int s,bool chart,float x,float y,float width)
            {
                int i=index[s];
                bool playable=i>=0;
                string title=playable?m.levels[i].Name:Route.FutureName(s);
                string id="L"+Route.Number(s);
                var q=new Leg{top=y};
                var a=q.rt=Node(parent,id,x,y,width,chart?298:165);
                float cx=width*.5f;
                if(chart)
                {
                    q.well=Hud.Plate(a,"md",0,null,null,false,true);
                    const float h=181;
                    // Keep the scope on quiet terrain through both the freeze and the cut.
                    // A long enough card has room for a dedicated map gutter.
                    bool highMap=id=="L01" || id=="L03" || id=="L06" || id=="L09";
                bool lowerMap=(id=="L02" && width<=290) || (id=="L03" && width<=270);
                bool smallMap=highMap || id=="L11" || id=="L16" || id=="L17" || id=="L18" || id=="L20" || lowerMap;
                bool ridge=playable && (highMap || id=="L02" || (id=="L07" && m.previews[i].HasMissionStill) || id=="L08" || id=="L09");
                    bool beside=ridge && width-12>h*(id=="L09" ? 2.02f : 2.36f);
                    float photoWidth=width-12-(beside?96:0);
                    q.aspect=photoWidth/h;
                    q.frameWidth=Mathf.Max(photoWidth,h*(16f/9f));
                    if(playable)
                    {
                        // Build every chart slot, but upload only the visible planet's four stills.
                        q.poster=Photo(a,"Still",null,6,6,photoWidth,h);
                        q.live=Photo(a,"Reel",null,6,6,photoWidth,h);
                        q.seek=Seek(a,6,h+4,photoWidth);
                        var info=m.infos[i];
                        // Leave the far walker visible under the inlet on both the still and the reel.
                        bool inlet=id=="L10" && m.previews[i].HasMissionStill;
                        // Keep the harbor fort, crossing and crane clear in all card widths.
                        bool harbor=id=="L19";
                        float box=Mathf.Min(harbor ? 60 : smallMap || inlet ? 63 : ridge ? 76 : 86,width*.29f);
                        float mapX=((id=="L06" && !beside) || id=="L12" || id=="L14" || id=="L16" || id=="L17" || lowerMap)?14:width-box-(beside?16:14);
                        float mapY=harbor?13:beside?6+(h-box)*.5f:ridge && !lowerMap?16:h-box-4;
                        if(inlet) mapY=16;
                        // Put the scope in the trees above the dish.
                        if(id=="L13" && m.previews[i].HasMissionStill) mapY=16;
                        // Let the rear Jeep clear the glass on the factory road.
                        // Remove the spare bezel and keep the terrain scale.
                        // Let the Red sniper clear the lower rim before the hit.
                        if(id=="L17" && playable && photoWidth<400f) mapY+=5f;
                        float mapInset=8;
                        if(id=="L18" || id=="L20")
                        {
                            mapInset=4;
                            box-=8;
                            mapX+=8;
                            mapY+=11;
                        }
                        var mini=Scope(a,mapX,mapY,box,box);
                        Map(mini,info,mapX,mapY,box,box,mapInset);
                    }
                    else
                    {
                        Hud.Kit(a,"NoUplink","Panels/well_6",new OzRect(6,6,width-12,h));
                        Hud.Kit(a,"Grid","Minimap/mm_graticule",new OzRect(8,8,width-16,h-4),OzUi.A(OzUi.Ink2,.28f),Image.Type.Simple);
                        Hud.Icon(a,"Survey","radar",cx-25,58,50,OzUi.Muted);
                        Text(a,"Pending","AWAITING SCAN",13,OzUi.Muted,cx,136,width-24,OzH.C,.14f);
                    }
                    q.shine=Hud.Kit(a,"Target","Bits/sel_brackets_sm",new OzRect(11,11,width-22,h-10),OzUi.AmberHi);
                    float codeY=id=="L06" && playable && !beside ? 145 : 21;
                    // Clear the island gunner on narrow cards and both tanks on wide ones.
                    if(id=="L09" && playable)
                        codeY=photoWidth<245f ? 157 : photoWidth>353f ? 74 : 21;
                    // The rear walker sweeps through the top left on the narrower bridge cards.
                    float codeX=id=="L17" && playable && photoWidth<448f ? width-108f : 20f;
                    var tag=Hud.Chip(a,"Code",new OzRect(codeX,codeY,59,25),id,OzUi.GM950,OzUi.Ink,14,.10f);
                    q.seal=tag.bg;
                    q.title=Text(a,"Name",title,22,OzUi.Ink,17,219,width-34,OzH.L,.005f);
                    q.state=Text(a,"State","",14,OzUi.Ink2,width-17,264,width*.46f,OzH.R,.095f);
                    q.metric=Text(a,"Zones","",13,OzUi.Ink2,17,264,width*.48f,OzH.L,.085f);
                    q.lockIcon=Padlock(a,width-42,ridge && !beside?h-32:18,.84f);
                }
                else
                {
                    q.seal=Hud.Kit(a,"Disc","Bits/dot",new OzRect(cx-29,11,58,58),OzUi.GM950,Image.Type.Simple);
                    q.mark=Hud.Icon(a,"Flag","flag",cx-12,28,24,OzUi.Ink);
                    q.shine=Hud.Kit(a,"Sight","Bits/ring",new OzRect(cx-32,8,64,64),OzUi.AmberHi,Image.Type.Simple);
                    q.lockIcon=Padlock(a,cx-12,27,.91f);
                    q.state=Text(a,"State","",14,OzUi.Ink2,cx,92,width-12,OzH.C,.10f);
                    q.title=Text(a,"Name",title,23,OzUi.Ink,cx,125,width-12,OzH.C,.01f);
                    q.metric=Text(a,"Record","",13,OzUi.Ink2,cx,151,width-12,OzH.C,.085f);
                }
                if(playable)
                {
                    q.proof=new Card{rt=a,live=chart?q.live:landLive};
                    Hit(a,()=>{if(Can(i))m.ClickCard(i);else m.Sfx("ui_disabled");},
                          over=>{if(over)hotSlot=s;else if(hotSlot==s)hotSlot=-1;});
                }
                return q;
            }

            void UpdateLeg(Leg q,int s)
            {
                int i=index[s];
                bool on=s==here,play=i>=0,allowed=q.accessible=Can(i),locked=play&&!allowed,won=Route.Won(wins,s);
                q.lockIcon.SetActiveFast(locked);
                if(Blue && play && q.poster && !q.poster.texture)
                {
                    var tape=m.previews[i];
                    var still=tape.BluePoster;
                    if(still)
                    {
                        q.poster.texture=still;
                        q.poster.uvRect=tape.ChartStill(OzLevelPreview.Cover(still.width/(float)still.height,q.aspect));
                        q.poster.enabled=true;
                    }
                }
                if(q.live && !on){q.live.enabled=false;q.seek.enabled=false;}
                if(q.mark)q.mark.enabled=!locked;
                string label=!play?"PLANNED":locked?"LOCKED":won?"WON":on?"SELECTED":"OPEN";
                q.state.Set((Blue?"":"L"+Route.Number(s)+"   /   ")+label);
                q.state.color=!allowed?OzUi.Muted:won?OzUi.Go:on?OzUi.AmberHi:OzUi.Ink2;
                string metric="";
                if(allowed)
                {
                    var best=OzHighScores.Best(m.levels[i].Id,OpenZDifficulty.Choice);
                    metric=best!=null?"BEST  "+OzHighScores.Group(best.score):
                        m.infos[i].Ok?m.infos[i].Zones+" ZONES":m.levels[i].FallbackChips[0];
                }
                else if(locked)metric="WIN L"+Route.Number(s-1);
                q.metric.Set(metric);
                q.k=-1;AnimateLeg(q,s,0);
            }
            void AnimateLeg(Leg q,int s,float dt)
            {
                float target=here==s?1:hotSlot==s && q.accessible ? .58f:0;
                float k=q.k<0 || OzMotion.Reduced?target:Mathf.MoveTowards(q.k,target,dt*7);
                if(q.k==k)return;
                q.k=k;
                q.title.color=q.accessible?Color.Lerp(OzUi.Ink,OzUi.AmberHi,k):OzUi.Muted;
                q.shine.color=OzUi.A(OzUi.AmberHi,(Blue?0:.22f)+k*(Blue?1:.78f));
                if(Blue)
                {
                    q.well.color=Color.Lerp(Color.white,new Color(1f,.88f,.66f),k);
                    if(q.poster)
                    {
                        float f=q.accessible ? .81f+.19f*k:.34f;
                        q.poster.color=new Color(f,f,f,1);
                    }
                    var r=q.rt.anchoredPosition;
                    r.y=-q.top+(OzMotion.Reduced?0:5*k);q.rt.anchoredPosition=r;
                    q.seal.color=k>.87f?OzUi.AmberLo:OzUi.GM950;
                }
                else
                {
                    q.seal.color=Color.Lerp(OzUi.GM850,OzUi.Amber,k);
                    q.mark.color=k>.54f?OzUi.GM950:Route.Won(wins,s)?OzUi.Go:q.accessible?OzUi.Ink:OzUi.Dim;
                }
            }
        }
    }
}
