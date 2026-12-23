using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    // One instance of every control. Switching a group or finding a setting only
    // moves the existing rows, so tips, right clicks and saved bindings stay live.
    public partial class OpenZMainMenu
    {
        const float OptW = 600f, RowW = OptW - 2*OzLayout.OptX, OptHeight = 621f;
        const int OptCapacity = 8; // the difficulty selector uses two row slots
        static readonly string[][] OptionGroups =
        {
            new[] { "PLAY & DISPLAY", "AUDIO" },
            new[] { "CAMERA & HUD", "UNITS & MARKERS", "PLAY & COMFORT" },
            OzGraphicsRows.Groups,
            new[] { "INPUT & STARTUP", "BATTLEFIELD", "MOVEMENT" }
        };

        sealed class Setting
        {
            public RectTransform panel;
            public string name, title, words;
            public int tab, group, order, cost;
            public bool difficulty;
        }
        readonly List<Setting> allSettings = new List<Setting>();
        readonly List<Setting> shownSettings = new List<Setting>();
        readonly List<int> optionPages = new List<int>();
        readonly List<HudButton> optTabBtns = new List<HudButton>();
        readonly HudButton[] optGroups = new HudButton[OzGraphicsRows.Groups.Length];
        readonly int[] activeGroup = new int[4];
        HudButton optPrev, optNext;
        OzText optCount, optPage, optHint, optEmpty, optSaved;
        RectTransform optMainPage;
        int optTab, resultPage;

        RectTransform OptMainPage(RectTransform p) => optMainPage = Hud.Node("TabMain", p);

        void RememberOption(RectTransform row, string label, int tab, int group, int order, string aliases, bool cpu=false)
        {
            string title = FoldOption(label);
            string words = FoldOption(label+" "+OzSettingTips.TabNames[tab]+" "+OptionGroups[tab][group]+" "+aliases);
            allSettings.Add(new Setting{panel=row, name=label, title=title, words=words, tab=tab, group=group, order=order, difficulty=cpu});
        }

        // OzSettingTips owns section membership. A future option still appears
        // in that section, even if its own synonyms haven't been written yet.
        void IndexOption(Toggle t)
        {
            string l=t.label;
            void Row(int group, int order, string aliases="") => RememberOption(t.row.Rt,l,t.tab,group,order,aliases);
            if(l==OzSettings.FullLabel) Row(0,1,"FULL SCREEN WINDOW WINDOWED BORDERLESS");
            else if(l==OzSettings.ResLabel) Row(0,2,"SCREEN SIZE PIXELS 720P 1080P 1440P 2160P 4K UHD");
            else if(l=="HUD SCALE"||l=="UI SCALE") Row(0,3,"HUD INTERFACE UI MENU TEXT FONT SIZE");
            else if(l=="MUSIC · SOUNDTRACK") Row(1,0,"SOUND TRACK ENABLE DISABLE ON OFF");
            else if(l=="ANNOUNCER CHATTER"||l==OzSettingTips.RobotChatterLabel) Row(1,100,"TALK SPEECH VOICE SOUND FREQUENCY");
            else if(l=="EDGE SCROLL"||l==OzCamControls.RightLabel||l==OzCamControls.SpeedLabel||l==OzFreeCam.Label)
                Row(0,OzSettingTips.TabOrder(l),"PAN MOUSE SCROLL ROTATE DRAG TURN VIEW");
            else if(l==OzHudLayout.Label||l==OzSettingTips.MinimalLabel) Row(0,98,"INTERFACE MOVE PANELS LAYOUT MINIMAP UI");
            else if(l=="HEALTH BARS ON EVERY DAMAGED UNIT") Row(1,0,"LIFE HP HUD INTERFACE DAMAGE HEALTHBARS");
            else if(l==OzRangeRingsOption.Label||l==OzGroupedRangeOption.Label) Row(1,1,"HUD INTERFACE CIRCLE RADIUS RANGE");
            else if(l==OzTerritoryBorders.Label) Row(1,2,"HUD TERRITORIES ZONES SECTOR BOUNDARY");
            else if(l==OzVehicleSizeOption.Label) Row(1,3,"TANK JEEP SCALE");
            else if(l==OzRobotSizeOption.Label) Row(1,4,"INFANTRY TROOP SCALE");
            else if(l==OzFlagSizeOption.Label) Row(1,5,"BANNER FLAGS SECTOR SCALE");
            else if(l==OzTacticalPause.Label) Row(2,0,"SPACE ORDERS STOP TIME");
            else if(l=="YOUR TEAM COLOUR · VISUAL ONLY") Row(2,1,"COLOR RED BLUE SIDE SWAP");
            else if(l==OzOverlapOption.Label) Row(2,2,"STACK FRIENDLY FORMATION");
            else if(l==OzSettingTips.CalmLabel) Row(2,3,"REDUCE MOTION ACCESSIBILITY BLINK FLASHES");
            else if(l=="CAMERA SHAKE ON EXPLOSIONS") Row(2,4,"SCREEN MOTION EXPLOSION");
            else if(l=="HIT FLASH ON DAMAGED UNITS") Row(2,5,"DAMAGE BLINK HIT");
            else if(OzGraphicsRows.Find(l,out var group,out var order,out var terms)) Row(group,order,terms);
            else if(l==OzTouch.Label||l==OzTrackpadScroll.Label) Row(0,0,"TOUCH PAD DRAG LAPTOP CAMERA MOUSE");
            else if(l=="PLAY INTRO · ON GAME START") Row(0,1,"MOVIE VIDEO CINEMATIC CUTSCENE SKIP");
            else if(l==OzFogOfWarOption.Label||l==OzFogLookOption.Label) Row(1,0,"FOW VISIBILITY MAP RULES");
            else if(l==OzLavaOption.Label||l==OzHighGroundOption.Label||l==CraterField.Label) Row(1,1,"MAP TERRAIN RULES GROUND");
            else if(l==OzShuttleOption.Label||l==OzShuttleOrdersOption.Label) Row(1,2,"TRANSPORT LANDING SHIP AIR RULES");
            else if(l==OzStrikeGroups.Label) Row(1,3,"AI ENEMY ATTACK GROUPS RULES");
            else if(l==OzSettingTips.PathV3Label||l==OzOvertake.Label||l==MechWalk.Label) Row(2,0,"UNITS MOVE PATHING FORMATION RULES");
            else Row(0,999);
        }

        float BuildOptTabs(RectTransform p)
        {
            const float x=OzLayout.OptX;
            allSettings.Clear();
            // The original CPU controls have panel-relative anchors.
            foreach(RectTransform child in optMainPage)
                child.anchoredPosition+=new Vector2(-x,OzMenuLayout.CpuRowLabelY);
            RememberOption(optMainPage,"DIFFICULTY",0,0,0,"AI CPU HARD EASY MEDIUM MAYHEM ENEMY OPPONENT"+(optAi2026!=null?" 2026":"") ,true);
            foreach(var s in sliders)
                RememberOption(s.panel,s.title,0,1,1+allSettings.Count,"VOLUME SOUND MIX "+s.bus+(s.bus=="Music"?" SOUNDTRACK":""));
            foreach(var t in toggles) IndexOption(t);
            // Stable ties retain the original layout of optional platform rows.
            for(int i=1;i<allSettings.Count;i++)
            {
                Setting v=allSettings[i];
                int Rank(Setting r)=>r.tab*100000+r.group*10000+r.order;
                int j=i;
                while(j>0&&Rank(allSettings[j-1])>Rank(v)){allSettings[j]=allSettings[j-1];j--;}
                allSettings[j]=v;
            }
            BuildOptionSearch(p);
            optTabBtns.Clear();
            float bw=(RowW-18)/4;
            for(int i=0;i<4;i++)
            {
                int id=i;
                var b=SmallButton(p,"Tab"+i,OzSettingTips.TabNames[i],new OzRect(x+i*(bw+6),52,bw,34),View.Main,Side.Options,()=>ShowOptTab(id),12,.13f);
                hots[hots.Count-1].sfx="ui_tab_switch";
                optTabBtns.Add(b);
            }
            for(int i=0;i<optGroups.Length;i++)
            {
                int id=i;
                optGroups[i]=SmallButton(p,"Group"+i," ",new OzRect(x,94,140,30),View.Main,Side.Options,()=>SelectOptGroup(id),11f,.09f);
                hots[hots.Count-1].sfx="ui_tab_switch";
            }
            optCount=Hud.Label(p,"MatchCount","",11,OzUi.Amber,.13f).At(x+1,109,OzH.L,true,350);
            optPrev=SmallButton(p,"Previous","◀",new OzRect(x+RowW-127,94,36,30),View.Main,Side.Options,()=>MoveOptions(-1));
            optNext=SmallButton(p,"Next","▶",new OzRect(x+RowW-36,94,36,30),View.Main,Side.Options,()=>MoveOptions(1));
            optPage=Hud.Label(p,"Page","",11,OzUi.Ink,0f).At(x+RowW-63.5f,109,OzH.C,true,54);
            Hud.Img(p,"TabRule",OzUi.A(OzUi.Amber,.38f)).rectTransform.Place(new OzRect(x,133,RowW,1));
            optEmpty=Hud.Label(p,"NoSettings","NO MATCHES   /   TRY A SHORTER NAME",13,OzUi.Ink,.09f).At(OptW/2,300,OzH.C,true,RowW);
            optHint=Hud.Label(p,"Shortcut","",10,OzUi.Muted,.08f).At(x,596,OzH.L,true,324);
            // Preserve a selected group, query and its page across a resolution change.
            FilterOptions(optionQuery,resultPage);
            return OptHeight;
        }

        void ShowOptTab(int tab)
        {
            optTab=Mathf.Clamp(tab,0,OptionGroups.Length-1);
            ResetOptionSearch();
        }

        void SelectOptGroup(int id)
        {
            activeGroup[optTab]=Mathf.Clamp(id,0,OptionGroups[optTab].Length-1);
            ResetOptionSearch();
        }

        void RevealSetting(Toggle t)
        {
            var e=allSettings.Find(x=>x.panel==t.row.Rt);
            if(e==null)return;
            optTab=e.tab;
            SelectOptGroup(e.group);
            int k=shownSettings.IndexOf(e);
            for(int i=1;i<optionPages.Count&&optionPages[i]<=k;i++)MoveOptions(1);
        }

        void StepOptTab(int dir)
        {
            int to=Mathf.Clamp(optTab+dir,0,optTabBtns.Count-1);
            if(to==optTab){Sfx("ui_disabled");return;}
            ShowOptTab(to);
            Sfx("ui_tab_switch");
        }

        void MoveOptions(int delta)
        {
            int page=Mathf.Clamp(resultPage+delta,0,optionPages.Count-1);
            if(page==resultPage)return;
            resultPage=page;
            ArrangeOptions();
        }

        void EndVolumeDrag()
        {
            if(dragging==null)return;
            PlayerPrefs.SetFloat(dragging.key,dragging.v);
            PlayerPrefs.Save();
            dragging=null;
        }

        void ArrangeOptions()
        {
            EndVolumeDrag();
            proofTipRow=null;
            bool found=optionQuery.Length>0, paging=optionPages.Count>1;
            const float x=OzLayout.OptX;
            for(int i=0;i<optTabBtns.Count;i++)SetSelected(optTabBtns[i],!found && i==optTab);
            string[] groups=OptionGroups[optTab];
            float bw=(RowW-6*(groups.Length-1))/groups.Length;
            for(int i=0;i<optGroups.Length;i++)
            {
                var b=optGroups[i];
                bool show=!found && i<groups.Length;
                b.Rt.gameObject.SetActiveFast(show);
                if(!show)continue;
                b.Rt.Place(new OzRect(x+i*(bw+6),94,bw,30));
                b.Label.Set(groups[i]);
                SetSelected(b,i==activeGroup[optTab]);
            }
            optCount.gameObject.SetActiveFast(found);
            if(found)optCount.Set(shownSettings.Count+(shownSettings.Count==1?" MATCH":" MATCHES")+"   /   ALL SETTINGS");
            optPrev.Rt.gameObject.SetActiveFast(paging);
            optNext.Rt.gameObject.SetActiveFast(paging);
            optPage.gameObject.SetActiveFast(paging);
            if(paging)
            {
                // Future optional controls may fill a group. Keep that group's
                // buttons accessible by putting its navigation in the footer.
                float dy=found?0:484;
                optPrev.Rt.Place(new OzRect(x+RowW-127,94+dy,36,30));
                optNext.Rt.Place(new OzRect(x+RowW-36,94+dy,36,30));
                optPage.At(x+RowW-63.5f,109+dy,OzH.C,true,54);
                optPage.Set((resultPage+1)+" / "+optionPages.Count);
                optPrev.Interactable=resultPage>0; optPrev.Refresh();
                optNext.Interactable=resultPage+1<optionPages.Count; optNext.Refresh();
            }
            optSaved.gameObject.SetActiveFast(!paging||found);
            optEmpty.gameObject.SetActiveFast(shownSettings.Count==0);
            int first=optionPages[resultPage];
            int end=resultPage+1<optionPages.Count?optionPages[resultPage+1]:shownSettings.Count;
            int units=end-first;
            for(int i=first;i<end;i++) if(shownSettings[i].difficulty)units++;
            float y=146f, step=Mathf.Min(72,438f/Mathf.Max(1,units));
            foreach(var e in allSettings)e.panel.gameObject.SetActiveFast(false);
            for(int i=first;i<end;i++)
            {
                var e=shownSettings[i];
                e.panel.Place(new OzRect(x,y,RowW,e.difficulty?92:OzLayout.OptToggleH));
                e.panel.gameObject.SetActiveFast(true);
                y+=step+(e.difficulty?56:0);
            }
            UpdateOptionField();
        }

        public void ProofOptTab(int tab){if(optTabBtns.Count>0)ShowOptTab(tab);}
        public int ProofOptTabOpen=>optTab;
#if UNITY_EDITOR
        public void ProofOptGroup87(int tab,int group)
        {
            ShowOptTab(tab);
            SelectOptGroup(group);
        }
#endif
        public string ProofOptTabRows
        {
            get
            {
                var sb=new System.Text.StringBuilder();
                foreach(var e in shownSettings)
                    if(e.panel.gameObject.activeSelf){if(sb.Length>0)sb.Append(" | ");sb.Append(e.name);}
                return sb.ToString();
            }
        }
        public Vector2 ProofOptTabPoint(int tab)
        {
            if(optTabBtns.Count==0)return default;
            var rt=optTabBtns[Mathf.Clamp(tab,0,optTabBtns.Count-1)].Rt;
            return RectTransformUtility.WorldToScreenPoint(null,rt.TransformPoint(rt.rect.center));
        }
    }
}

