// Level one only. The HUD owns both pointer capture and placement in canvas units.
using UnityEngine;
using OpenZ.Sim;
using UnityEngine.UI;

namespace OpenZ
{
    public partial class OpenZHud
    {
        const string LearnKey="oz_l01_tips_dismissed_v1";
        const int FactoryHint=1,FlagHint=2,FortHint=4;
        const float HintW=442f,HintH=100f;
        int seenHints=-1,liveHint;
        float hintClock,hintAge,hintWait,fortHeld,flagHeld,hintHidden;
        ZObject hintObject;
        RectTransform hintCard,hintTip;
        CanvasGroup hintAlpha;
        OzText hintTitle,hintFirst,hintSecond;
        Image hintIcon;
        HudButton hintAction;
        readonly Vector3[] hintEdges=new Vector3[4];
        bool openedFactory;
        internal void FactoryOpened01(ZObject b)
        {
            if(!game || game.level!="L01" || b==null || b.IsFort || !b.IsProducer || b.Owner!=Player)return;
            openedFactory=true;
            if(liveHint==FactoryHint) EndHint(false);
        }

        void BuildHint()
        {
            hintCard=Hud.Node("L01_FieldTip",Root);
            hintCard.anchorMin=hintCard.anchorMax=hintCard.pivot=Vector2.zero;
            hintCard.sizeDelta=new Vector2(HintW,HintH);
            hintAlpha=hintCard.gameObject.AddComponent<CanvasGroup>();
            hintAlpha.blocksRaycasts=false;
            Hud.Shadow(hintCard,"Panels/panel_sm_mask");
            var panel=Hud.Kit(hintCard,"Back","Panels/tooltip",new OzRect(0,0,HintW,HintH),null);
            if(!OzKit.Available)panel.color=OzUi.A(OzUi.GM900,.98f);
            Hud.Img(hintCard,"Accent",OzUi.AmberHi).rectTransform.Place(new OzRect(6,10,3,HintH-20));
            hintIcon=Hud.Icon(hintCard,"Topic","flag",21,13,20,OzUi.AmberHi);
            hintTitle=Hud.Label(hintCard,"Title","",15,OzUi.AmberHi,.11f).At(51,23,OzH.L,true,328);
            hintFirst=Hud.Label(hintCard,"Main","",19,OzUi.Ink,0f,OzStyle.Plain).At(22,51,OzH.L,true,HintW-37);
            hintSecond=Hud.Label(hintCard,"Detail","",19,OzUi.Ink,0f,OzStyle.Plain).At(22,76,OzH.L,true,HintW-37);
            // Two thin strokes for the close affordance. The whole surface is clickable.
            for(int i=0;i<2;++i){
                var stroke=Hud.Img(hintCard,"Close",OzUi.Ink2).rectTransform;
                stroke.anchorMin=stroke.anchorMax=Vector2.one; stroke.pivot=Vector2.one*.5f;
                stroke.anchoredPosition=new Vector2(-24,-23);stroke.sizeDelta=new Vector2(15,2);
                stroke.localRotation=Quaternion.Euler(0,0,i==0?45:-45);
            }
            hintTip=Hud.Img(hintCard,"Marker",OzUi.AmberHi).rectTransform;
            hintTip.anchorMin=hintTip.anchorMax=Vector2.zero;hintTip.pivot=Vector2.one*.5f;
            hintTip.sizeDelta=new Vector2(8,8);hintTip.localRotation=Quaternion.Euler(0,0,45);
            hintAction=Hotspot(hintCard,"Dismiss",new OzRect(0,0,HintW,HintH),null);
            hintAction.OnClick=c=>EndHint(true);
            AddBlocker(hintCard);
            hintCard.gameObject.SetActive(false);
        }

        void EndHint(bool clicked)
        {
            if(liveHint==0)return;
            if(clicked){
                // Save explicit dismissals across restarts, separately from one-match timeouts.
                {
                    PlayerPrefs.SetInt(LearnKey,PlayerPrefs.GetInt(LearnKey,0)|liveHint);
                    PlayerPrefs.Save();
                }
            }
            hintCard.gameObject.SetActive(false);
            liveHint=0;hintObject=null;hintWait=clicked?1.5f:.65f;hintAge=hintHidden=fortHeld=flagHeld=0f;
        }

        bool HintRoom(Rect area,float sf)
        {
            var size=CanvasSize;
            if(area.xMin<14 || area.yMin<32 || area.xMax>size.x-14 || area.yMax>size.y-104)return false;
            var px=new Rect((area.x-11)*sf,(area.y-14)*sf,(area.width+22)*sf,(area.height+28)*sf);
            foreach(var t in blockers){
                if(!t || t==hintCard || !t.gameObject.activeInHierarchy || LowerHides(t))continue;
                t.GetWorldCorners(hintEdges);
                if(px.Overlaps(Rect.MinMaxRect(hintEdges[0].x,hintEdges[0].y,hintEdges[2].x,hintEdges[2].y)))return false;
            }
            foreach(var b in OpenZUnitOverlay.BadgeRects.Values)if(px.Overlaps(b))return false;
            return true;
        }

        bool HintSpot(ZObject o,int kind,out Rect area,out float mark)
        {
            var size=CanvasSize;
            float sf=Canvas.scaleFactor;
            area=new Rect(0,0,HintW,HintH);mark=-1;
            if(o==null){
                // A factory reminder must still have a home when no friendly factory is in the view.
                // Keep the five original candidates first, then try lower clear lanes
                // beside the minimap when a large portrait blocks the top of the screen.
                for(int i=0;i<11;i++){
                    int row=i<3?i:(i-3)/2;
                    area.x=i<3?(size.x-HintW)*.5f:(i&1)==1?24:size.x-HintW-24;
                    area.y=size.y-HintH-(128+row*110);
                    if(HintRoom(area,sf))return true;
                }
                return false;
            }
            if(o.Destroyed || OzFogOfWar.Covers(o))return false;
            var cam=Camera.main;
            if(!cam)return false;
            var wp=game.CenterWorld(o);
            var ground=cam.WorldToScreenPoint(wp);
            if(ground.z<=0 || ground.x<25 || ground.x>Screen.width-25 || ground.y<25 || ground.y>Screen.height-60)return false;
            float height=kind==FlagHint ? 4.9f*OzFlagSizeOption.Saved*.01f:kind==FortHint?10f:8f;
            // Use the far roof edge and the near gate, rather than only the centre of the model.
            var away=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up).normalized;
            float radius=kind==FlagHint ? 0f : Mathf.Clamp((Mathf.Abs(away.x)*o.WidthPix+
                Mathf.Abs(away.z)*o.HeightPix)/16f, 3f,kind==FortHint?8.3f:6f);
            var topPoint=cam.WorldToScreenPoint(wp+away*radius+Vector3.up*height);
            var a=ScreenToCanvas(ground);var b=ScreenToCanvas(topPoint);
            area.x=Mathf.Clamp(a.x-HintW*.5f,18,size.x-HintW-18);
            area.y=Mathf.Max(b.y+20,a.y+(kind==FlagHint?50:84));
            // The producer badge already accounts for the model, zoom and neighbours.
            // Close the dead space from projecting an extra eight-metre tower over it.
            if(kind==FactoryHint && sf>0 && OpenZUnitOverlay.BadgeRects.TryGetValue(o.Id,out var tag))
            {
                float high=area.y;
                float aboveTag=tag.yMax/sf+30f;
                // Keep the card anchored to the badge, even in a steep or zoomed view.
                // Never let a badge pushed down by a neighbour move the card below its producer.
                area.y=Mathf.Clamp(aboveTag,a.y+84f,high);
                if(HintRoom(area,sf)){mark=a.x-area.x;return true;}
                area.y=high;
            }
            if(HintRoom(area,sf)){mark=a.x-area.x;return true;}
            var lower=ScreenToCanvas(cam.WorldToScreenPoint(wp-away*radius));
            area.y=Mathf.Min(a.y-(kind==FlagHint?42:88),lower.y-30)-HintH;
            if(HintRoom(area,sf)){mark=-(a.x-area.x)-2;return true;}
            for(int i=0;i<2;i++){
                float gap=kind==FlagHint?52:Mathf.Max(155,
                    Mathf.Abs(ScreenToCanvas(cam.WorldToScreenPoint(wp+cam.transform.right*(o.WidthPix/16f)+Vector3.up*height)).x-a.x)+22);
                area.x=i==0?a.x+gap:a.x-gap-HintW;area.y=a.y-HintH*.35f;
                if(HintRoom(area,sf))return true;
            }
            return false;
        }

        bool StartHint(int kind,ZObject o)
        {
            if(!HintSpot(o,kind,out _,out _))return false;
            if(!hintCard)BuildHint();
            bool flag=kind==FlagHint,fort=kind==FortHint;
            hintTitle.Set(flag?"CAPTURE FLAGS":fort?"WIN THE BATTLE":"FACTORY PRODUCTION");
            hintFirst.Set(flag?"Time is your resource.":fort?"Enter the enemy fort or destroy":"Factories produce units automatically.");
            hintSecond.Set(flag?"More flags mean faster production.":fort?"all enemy units to win.":"Click a factory to change what it builds.");
            Hud.SetIcon(hintIcon,flag?"flag":fort?"star":"wrench",20);
            liveHint=kind;hintObject=o;hintAge=hintHidden=0;seenHints|=kind;
            return true;
        }

        void TickLevelOneHints()
        {
            if(!game || game.level!="L01" || !Canvas || W==null)return;
            if(seenHints<0){
                seenHints=PlayerPrefs.GetInt(LearnKey,0);
            }
            if(liveHint==0 && (seenHints|(openedFactory?FactoryHint:0))==7)return;
            bool play=game.enabled && (input && input.enabled || gatedByUs) && !game.paused && !W.GameOver && !exited && !Modal &&
                Time.timeScale>0 && !OzBlueCameo.BriefingActive && !ZodBriefing.BriefingActive && !OpenZEnding.Running && !CaptureKit.CineActive;
            float dt=Mathf.Min(Time.unscaledDeltaTime,.25f);
            if(play)hintClock+=dt;
            bool hidden=!play || !hudVisible || !introDone || minK<.999f || !input || !input.enabled ||
                BuildMenuShowing || (tipPanel && tipPanel.gameObject.activeInHierarchy) || OzConfirm.Blocks ||
                input.Placing!=null || (Rally && Rally.Armed) || (Minimap && Minimap.Dragging);
            // A press on our own card is intentionally captured by this HUD.
            if(liveHint!=0 && hintCard.gameObject.activeSelf && leftDown==hintAction && play && hudVisible)return;
            if(hidden){
                flagHeld=fortHeld=0;
                if(liveHint!=0)hintCard.gameObject.SetActive(false);
                return;
            }
            hintWait-=dt;
            if(liveHint==0 && hintWait<=0 && hintClock>.35f){
                var h=PointerOverUi?null:input.Hover;
                bool fort=h!=null && h.IsFort && h.Owner!=Player && h.Owner!=Team.Neutral && !h.Destroyed && !OzFogOfWar.Covers(h);
                fortHeld=fort?fortHeld+dt:0;
                if(fortHeld>=.24f && (seenHints&FortHint)==0)StartHint(FortHint,h);
                if(liveHint==0 && !openedFactory && hintClock>=60f && (seenHints&FactoryHint)==0){
                    foreach(var b in W.Objects)
                        if(b.Owner==Player && b.IsProducer && !b.IsFort && !b.Destroyed && StartHint(FactoryHint,b))break;
                    if(liveHint==0)StartHint(FactoryHint,null);
                }
                if(liveHint==0 && (seenHints&FlagHint)==0 && !fort && hintClock>=3f){
                    ZObject best=null;float score=float.MaxValue;
                    foreach(var f in W.Flags){
                        if(!HintSpot(f,FlagHint,out _,out _))continue;
                        float dist=f==h?-1:(game.CenterWorld(f)-rts.focus).sqrMagnitude;
                        if(dist<score){score=dist;best=f;}
                    }
                    flagHeld=best!=null?flagHeld+dt:0;
                    if(best!=null && (flagHeld>=.45f || h==best))StartHint(FlagHint,best);
                }
            }
            if(liveHint==0)return;
            if(!HintSpot(hintObject,liveHint,out var box,out var mark)){
                hintCard.gameObject.SetActive(false);
                hintHidden+=dt;
                if(hintHidden>.5f)EndHint(false);
                return;
            }
            hintHidden=0;
            if(!hintCard.gameObject.activeSelf)hintCard.gameObject.SetActive(true);
            bool hover=Contains(hintCard,Pointer);
            if(!hover || hintAge<.25f)hintAge+=dt;
            if(hintAge>10.25f){EndHint(false);return;}
            hintAlpha.alpha=Mathf.SmoothStep(0,1,Mathf.Min(hintAge/.18f,(10.25f-hintAge)/.25f));
            hintCard.anchoredPosition=box.position;
            hintTip.gameObject.SetActiveFast(mark!=-1);
            if(mark!=-1)hintTip.anchoredPosition=new Vector2(Mathf.Clamp(mark>=0?mark:-mark-2,12,HintW-12),mark>=0?2:HintH-2);
        }
    }
}
