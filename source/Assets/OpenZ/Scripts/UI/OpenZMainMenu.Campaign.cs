using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Route = OpenZ.OzCampaignRoute;

namespace OpenZ
{
    public partial class OpenZMainMenu
    {
        FlightDeck deck;

        // Only sample an unambiguous single image. Ignore hidden decoders,
        // Home crossfades, overlays, faction changes and the loading screen.
        internal OzLevelPreview TimingSource(out Texture image, out int route, out bool edge)
        {
            image = null; route = 0; edge = false;
            if (!canvas || !canvas.isActiveAndEnabled || bgLevel < 0 || bgLevel >= previews.Length)
                return null;
            RawImage layer;
            if (view == View.Select && !hsOpen && deck != null && selectCg && selectCg.alpha > .001f)
            {
                if (!deck.TimingLayer(bgLevel, out layer, out edge)) return null;
                route = deck.Blue ? 2 : 1;
            }
            else if (view == View.Main && side == Side.None
                     && (sideClosing == Side.None || OzMotion.Now - sideAt >= .1f)
                     && bgFrom < 0 && selectK <= .001f)
                layer = bgLive[bgLevel];
            else return null;
            if (!layer || !layer.gameObject.activeInHierarchy) return null;
            if (layer.enabled && layer.color.a > .001f &&
                (!blackFade || !blackFade.enabled || blackFade.color.a < .999f))
                image = layer.texture;
            return previews[bgLevel];
        }
        // Belongs to the menu, not to the render tree recreated by a resolution change.
        readonly string[,] savedStop=new string[2,Route.Worlds];
        readonly int[] savedPlanet={-1,-1};

        int ReturnToStop()
        {
            int sideIndex=OzPlayBlue.BoxOn?1:0;
            int last=savedPlanet[sideIndex];
            return last>=0 ? Array.FindIndex(levels,d=>d.Id==savedStop[sideIndex,last]) : focusCard;
        }
        // The greeting uses the same HQ player as a manual call. The seen flag is
        // independent of scores. Merely loading the screen never consumes a line.
        const string WelcomeKey="oz_conquest_welcomed";
        float radioUntil, welcomeAfter;
        bool welcomePending, welcomeLive;
        internal bool CampaignRadio => view==View.Select && !hsOpen && (welcomeLive || radioUntil>OzMotion.Now);
        internal bool FirstConquest => welcomeLive && CampaignRadio && OzPlayBlue.BoxOn;
#if UNITY_EDITOR
        internal static bool testWelcome, testWelcomed;
        static bool Welcomed => !testWelcome || testWelcomed;
#else
        static bool Welcomed => PlayerPrefs.GetInt(WelcomeKey,0)!=0;
#endif
        void ArmWelcome()
        {
            welcomeLive=false;
            welcomePending=OzPlayBlue.BoxOn && !Welcomed && deck!=null && deck.FirstInvasion;
            welcomeAfter=OzMotion.Now+.32f;
        }
        void ClearRadio()
        {
            radioUntil=0;
            welcomePending=welcomeLive=false;
        }
        internal void HeardWelcome()
        {
            if (!FirstConquest) return;
#if UNITY_EDITOR
            testWelcomed=true;
#else
            PlayerPrefs.SetInt(WelcomeKey,1);
            PlayerPrefs.Save();
#endif
        }
        internal void EndWelcome() { welcomeLive=false; }

        OzRect CampaignBackRect => new OzRect(CW - 13 - 150, 21, 150, 40);
        OzRect CampaignMapsRect => new OzRect(CampaignBackRect.x - 8 - 138, CampaignBackRect.y, 138, CampaignBackRect.h);

        void BuildSelect()
        {
            ClearRadio();
            var p=selectRoot;
            deck=new FlightDeck(this,p);
            var br = CampaignBackRect;
            backBtn=HudButton.Make(p,"Back","BACK",new Vector2(br.w,br.h),HudButtonKind.Large,13,.16f,HudButtonStyle.Normal,true,OzH.L);
            backBtn.Rt.Place(br);
            Hud.Keycap(backBtn.Content,"Esc","ESC",br.w-10,(br.h-14)*.5f);
            AddHot(backBtn.Rt,View.Select,BackFromSelect,null,backBtn,"ui_menu_back");
            BuildDeployBar(p);
            BuildHighScores(p);
            hsBtn.Rt.Place(new OzRect(CampaignMapsRect.x-HsBtnGap-HsBtnW,41-HsBtnH*.5f,HsBtnW,HsBtnH));
        }

        // A mission is identified by its number. Array indices only identify live scenes.
        // Neither the preview nor deployment ever interpolates over a missing mission.
        sealed partial class FlightDeck
        {
            readonly OpenZMainMenu m;
            readonly float w,margin,scanW,scanX;
            readonly int[] index=new int[Route.Count], slot;
            readonly RectTransform root,bed;
            readonly OzText ticker,callsign;
            readonly HudButton radio;
            Image blueBlackout,redBlackout;
            readonly List<Material> paint=new List<Material>();
            readonly Station[] red=new Station[5], blue=new Station[5];
            readonly Leg[] stops=new Leg[20], raids=new Leg[20];
            RectTransform landing,conquest;
            int side=-1, here=-1, wins, cachedVersion=-1, redWins, blueWins, hotWorld=-1, hotSlot=-1;
            int oldDifficulty=-1;
            bool oldShuttle, oldRadio, oldReduced, gates;
            float lastScroll=-1;
            public FlightDeck(OpenZMainMenu menu,RectTransform parent)
            {
                m=menu;
                w=Mathf.Max(1360,m.CW);
                margin=Mathf.Max(32,(w-2550)*.5f);
                scanW=Mathf.Clamp(w*.22f,360,450);
                scanX=w-margin-scanW;
                for(int s=0;s<index.Length;s++)index[s]=-1;
                slot=new int[m.levels.Length];
                for(int i=0;i<slot.Length;i++)
                {
                    int s=slot[i]=Route.Slot(m.levels[i].Id);
                    if(s<0 || index[s]!=-1)throw new InvalidOperationException(m.levels[i].Id+" has no unique campaign slot");
                    index[s]=i;
                }
                root=Node(parent,"Campaign",0,0,w,962);
                if(w>m.CW)root.localScale=new Vector3(m.CW/w,1,1);
                bed=Node(root,"Views",0,0,w,962);
                // The command strip stays above either presentation. The scoreboard and
                // the standard deploy console stay outside it and own their original hits.
                var head=Node(root,"FlightDeck",0,0,w,80);
                Hud.Plate(head,"md",0,null,null,true,false);
                bool stacked = m.CW < 1660;
                float labelWidth = (m.CW - 805) * w / m.CW - margin - 74;
                callsign=Text(head,"Callsign","",stacked ? Mathf.Clamp(labelWidth/17,11,20) : 22,OzUi.Ink,
                    margin+74,stacked ? 25 : 41,Mathf.Min(390,labelWidth),OzH.L,.085f);
                ticker=Text(head,"Progress","",stacked ? Mathf.Clamp(labelWidth/24,9,14) : 15,OzUi.Ink2,
                    margin+(stacked ? 74 : 484),stacked ? 54 : 41,stacked ? labelWidth : Mathf.Min(610,labelWidth-410),OzH.L,.095f);
                radio=HudButton.Make(parent,"HQ","HQ",new Vector2(94,32),HudButtonKind.Small,13,.12f,HudButtonStyle.Normal,true,OzH.R);
                radio.Rt.Place(new OzRect(m.CW-595,25,94,32));
                radio.Label.FillParent(OzH.R,0,0,17,0);
                Hud.Icon(radio.Content,"Signal","volume",15,7,18,OzUi.Ink2);
                m.AddHot(radio.Rt,View.Select,Contact,null,radio,null);
                var hint=Node(root,"Orders",0,915,w,47);
                Fill(hint,"Shade",0,0,w,47,OzUi.A(OzUi.GM950,.76f));
                Text(hint,"Controls","1 - 5   PLANET     W S   CHANGE PLANET     A D   MISSION     "+m.UnitStatsKeyHint()+"ENTER   DEPLOY",12,OzUi.Ink2,margin,938-915,Mathf.Min(792,w-610),OzH.L,.12f);
            }

            public void Release()
            {
                foreach(var mat in paint)if(mat)UnityEngine.Object.Destroy(mat);
                paint.Clear();
            }
            public int World => here<0 ? 0 : here/4;
            public bool Blue => side==1;
            bool seamFade;
            public bool TimingLayer(int level, out RawImage layer, out bool edge)
            {
                layer = null; edge = false;
                if (here < 0 || here >= index.Length || index[here] != level) return false;
                layer = Blue ? raids[here].live : landLive;
                edge = seamFade;
                return true;
            }
            public bool FirstInvasion => Blue && wins==0;
            public bool Can(int i) => i>=0 && i<slot.Length && Route.Open(wins,slot[i],gates);
            bool Unlocked(int planet)
            {
                for(int a=planet*4;a<planet*4+4;a++)if(Can(index[a]))return true;
                return false;
            }
            void RefreshFlags()
            {
                if(cachedVersion!=OzHighScores.Version)
                {
                    Route.ReadWins(out redWins,out blueWins);
                    cachedVersion=OzHighScores.Version;
                }
                wins=Blue?blueWins:redWins;
                gates=false;
            }
            int Pick(int planet)
            {
                int stop=Route.Slot(m.savedStop[side,planet]);
                if(stop>=0 && Can(index[stop]))return index[stop];
                int first=-1;
                for(int s=planet*4;s<planet*4+4;s++)
                {
                    int i=index[s];
                    if(!Can(i))continue;
                    if(first<0)first=i;
                    if(!Route.Won(wins,s))return i;
                }
                return first;
            }
            public int Reveal(int i,bool force)
            {
                int faction=OzPlayBlue.BoxOn?1:0;
                bool changed=side!=faction;
                if(changed)
                {
                    side=faction;
                    if(Blue && !conquest)BuildChart();
                    if(!Blue && !landing)BuildLanding();
                    if(conquest)conquest.SetActiveFast(Blue);
                    if(landing)landing.SetActiveFast(!Blue);
                    if(badge)badge.SetActiveFast(false);
                    badge=Blue?blueBadge:redBadge;
                    badge.SetActiveFast(true);
                    callsign.Set(Blue?"BLUE    /    EVILZOD HQ":"RED    /    LANDING FEED");
                    callsign.color=Blue?OzUi.BlueText:OzUi.RedText;
                    for(int n=0;n<slot.Length;n++)m.cards[n]=(Blue?raids:stops)[slot[n]].proof;
                }
                RefreshFlags();
                if(!Can(i))
                {
                    int preferred=i>=0 && i<slot.Length ? slot[i]/4 : 0;
                    i=Pick(preferred);
                    for(int world=0;i<0 && world<Route.Worlds;world++) i=Pick(world);
                    if(i<0)throw new System.InvalidOperationException("No campaign entry available");
                }
                int s=slot[i];
                if(force || changed || s!=here)
                {
                    if(force || changed || s/4!=World){hotSlot=hotWorld=-1;m.lastCardClick=-1;}
                    if(m.welcomeLive || (here>=0 && s!=here))m.ClearRadio(); else m.radioUntil=0;
                    here=s; m.savedStop[side,World]=m.levels[i].Id; m.savedPlanet[side]=World;
                    UpdateStatic();
                    m.cardLiveK[i]=0;
                }
                return i;
            }
            Image badge,redBadge,blueBadge;
            Image Crest(string team)
            {
                var b=Hud.Kit(root,"Crest"+team,"Bits/emblem_"+team+"_lg",new OzRect(margin,11,60,60),null,Image.Type.Simple);
                b.preserveAspect=true;
                return b;
            }
            void Contact()
            {
                bool close=m.CampaignRadio;
                m.ClearRadio();
                if(!close)m.radioUntil=OzMotion.Now+8;
                if(!close)ZodBriefing.CallHeadquarters(m.levels[m.focusCard].Id);
                m.Sfx(close?"ui_toggle_off":"ui_toggle_on");
            }
            void Hit(RectTransform rt,Action pressed,Action<bool> hover)
            {
                // Both views are built on demand. Place hits behind overlays even on a
                // second faction visit, where the modal already exists.
                m.hots.Insert(0,new Hot{rt=rt,view=View.Select,click=pressed,hover=hover});
            }
            void Choose(int j)
            {
                int i=Pick(j);
                if(!Can(i)){m.Sfx("ui_disabled");return;}
                m.lastCardClick=-1;
                if(m.focusCard!=i){m.Sfx("ui_level_select");m.FocusCard(i,false,true);}
            }
            void Advance(int dir,bool planet)
            {
                int max=planet?5:slot.Length;
                for(int i=(planet?World:m.focusCard)+dir;i>=0 && i<max;i+=dir)
                {
                    if(planet && Unlocked(i)){Choose(i);return;}
                    if(!planet && Can(i)){m.lastCardClick=-1;m.FocusCard(i,false);return;}
                }
                m.Sfx("ui_disabled");
            }
            public void Keys(Keyboard k,bool left,bool right,bool up,bool down)
            {
                if(k.altKey.isPressed||k.ctrlKey.isPressed)return;
                for(int i=0;i<5;i++)
                    if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){m.kbMode=true;Choose(i);return;}
                if(up || down)Advance(up?-1:1,true);
                else if(left || right)Advance(left?-1:1,false);
            }
            public void Wheel(float wheel,Vector2 point)
            {
                if(m.hsOpen || OzMotion.Now-lastScroll<.13f || point.y*1080f/Mathf.Max(1,Screen.height)<165)return;
                lastScroll=OzMotion.Now;
                Advance(wheel>0?-1:1,false);
            }
            bool Shuttle => !OzPlayBlue.LocksShuttle(m.levels[index[here]].Id) && OzShuttleStart.Offered(m.levels[index[here]].Id, OpenZDifficulty.Choice) && OzShuttleStart.On;
            void UpdateStatic()
            {
                oldDifficulty=(int)OpenZDifficulty.Choice;
                oldShuttle=Shuttle;
                oldReduced=OzMotion.Reduced;
                int complete=0,mask=0;
                for(int j=0;j<5;j++)if(Route.Held(wins,j)){complete++;mask|=1<<j;}
                ticker.Set(complete+" / 5   "+(Blue?"CONQUERED":"CLEARED")+"      ·      "+Route.CountWins(wins)+" / 20   WON");
                var worlds=Blue?blue:red;
                for(int j=0;j<5;j++)UpdateStation(worlds[j],j);
                for(int s=0;s<Route.Count;s++)
                {
                    var leg=(Blue?raids:stops)[s];
                    leg.rt.SetActiveFast(s/4==World);
                    if(s/4==World)UpdateLeg(leg,s);
                }
                var d=m.levels[index[here]];
                var p=Route.Planets[World];
                if(Blue)Intel(p,d,mask); else Report(p,d);
            }
            public void Tick(float dt)
            {
                if(here<0 || Blue!=OzPlayBlue.BoxOn)
                    m.FocusCard(m.focusCard,true,true);
                if(cachedVersion!=OzHighScores.Version || oldDifficulty!=(int)OpenZDifficulty.Choice || oldShuttle!=Shuttle || oldReduced!=OzMotion.Reduced)
                {
                    RefreshFlags();
                    UpdateStatic();
                }
                bool available=ZodBriefing.ChannelAvailable;
                radio.Rt.SetActiveFast(available);
                if(m.hsOpen || !available || !FirstInvasion && (m.welcomePending || m.welcomeLive))
                    m.ClearRadio();
                else if(m.welcomePending && OzMotion.Now>=m.welcomeAfter && !Welcomed)
                {
                    m.welcomePending=false;
                    m.welcomeLive=true;
                }
                if(oldRadio!=m.CampaignRadio)
                {
                    oldRadio=m.CampaignRadio;
                    SetSelected(radio,oldRadio);
                }
                bool dock=ZodBriefing.CampaignLive;
                if(redBlackout)redBlackout.enabled= !Blue && dock;
                if(blueBlackout)blueBlackout.enabled=Blue && dock;
                if(arrivalMatte)arrivalMatte.enabled=Blue && ZodBriefing.WelcomeVisible;
                if(Blue)Travel(dt);
                var stations=Blue?blue:red;
                for(int j=0;j<5;j++)AnimateStation(stations[j],j,dt);
                int i=index[here]; var clip=m.previews[i];
                bool playing=clip.ShowingVideo && m.bgLevel==i;
                m.cardLiveK[i]=Mathf.MoveTowards(m.cardLiveK[i],playing?1:0,dt/.22f);
                var leg=(Blue?raids:stops)[here];
                var img=Blue?leg.live:landLive;
                // Taper both sides of the reset over this mission's own still.
                // Keep the focus transition independent of decoding and seek.
                float opacity=m.cardLiveK[i]; seamFade=false;
                if(playing && clip.OnCardClip && clip.Player.isLooping && clip.Length>.85)
                {
                    float remaining=(float)Math.Min(clip.Player.time,clip.TimeLeft);
                    {
                        seamFade=remaining<.255f;
                        opacity=Mathf.Min(opacity,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.035f,.255f,remaining)));
                    }
                }
                m.SetRaw(img,clip.VideoOk?(Blue?clip.CardFrame(leg.frameWidth*m.canvas.scaleFactor):clip.Frame):null,opacity,Blue?leg.aspect:LandingWidth/915f,false,i,1f);
                var seek=Blue?leg.seek:landSeek;
                seek.enabled=playing;
                if(playing)seek.fillAmount=clip.Progress;
                for(int s=World*4;s<World*4+4;s++)AnimateLeg((Blue?raids:stops)[s],s,dt);
            }

            static RectTransform Node(RectTransform p,string name,float x,float y,float width,float height)
                => Hud.Node(name,p).Place(new OzRect(x,y,width,height));
            static OzText Text(RectTransform p,string name,string text,float size,Color color,float x,float y,float width,OzH align=OzH.L,float track=0)
                => Hud.Label(p,name,text,size,color,track).At(x,y,align,true,width);
            static Image Fill(RectTransform p,string name,float x,float y,float width,float height,Color c)
            {
                var a=Hud.Img(p,name,c);
                a.rectTransform.Place(new OzRect(x,y,width,height));
                return a;
            }
            static RawImage Photo(RectTransform p,string name,Texture t,float x,float y,float width,float height)
            {
                var a=Raw(p,name);
                a.rectTransform.Place(new OzRect(x,y,width,height));
                a.texture=t;a.enabled=t;a.color=Color.white;
                if(t)a.uvRect=OzLevelPreview.Cover(t.width/(float)t.height,width/height);
                return a;
            }
            static RawImage Shadow(RectTransform p,float x,float y,float width,float height,float a,bool horizontal=false,bool invert=false)
            {
                var r=Photo(p,"Gobo",Gradient(horizontal),x,y,width,height);
                r.uvRect=new Rect(0,invert?1:0,1,invert?-1:1);
                r.color=new Color(.01f,.018f,.021f,a);
                return r;
            }
            Material Paint(Graphic g,string name)
            {
                var shader=Resources.Load<Shader>("OpenZ/Command/"+name);
                if(!shader || !shader.isSupported){g.enabled=false;return null;}
                var mat=new Material(shader){hideFlags=HideFlags.DontSave};
                g.material=mat;paint.Add(mat);
                return mat;
            }
            static Image Seek(RectTransform p,float x,float y,float width)
            {
                var a=Fill(p,"Reel",x,y,width,2.5f,OzUi.AmberHi);
                a.sprite=OzKit.GetSprite("Bars/bar_fill_white");
                a.type=Image.Type.Filled;a.fillMethod=Image.FillMethod.Horizontal;
                a.enabled=false;
                return a;
            }
        }
    }
}
