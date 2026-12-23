using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
    // One instance of each control. Searching and changing sections simply lay out
    // the same rows, preserving their value bindings, tips and click handlers.
    public partial class OpenZPauseMenu
    {
        const float FieldW = OzLayout.PauseW - OzLayout.OptX * 2f, Left = OzLayout.OptX;
        const int PageSize = 8;
        static readonly string[] Sections = {"MAIN", "GAME", "GRAPHICS", "RULES"};
        static readonly string[][] Buckets = {
            new[] { "PLAY & DISPLAY", "AUDIO", "COMFORT" },
            new[] { "CAMERA", "INTERFACE", "UNIT SIZES" },
            OzGraphicsRows.Groups,
            new[] { "BATTLEFIELD", "MOVEMENT" }
        };
        sealed class Entry
        {
            public RectTransform panel;
            public string name, search;
            public int main, group, order;
            public bool speed;
        }
        readonly List<Entry> options = new List<Entry>();
        readonly List<Entry> matches = new List<Entry>();
        readonly HudButton[] chips = new HudButton[OzGraphicsRows.Groups.Length];
        readonly int[] lastGroup = new int[4];
        HudButton search, clear, nextPage, previousPage;
        OzText count, hint, query, empty, pageText;
        int resultPage;
        Keyboard optionKeyboard;
        bool searchFocus, selectAll;
        string searchText = "";
        static string Fold(string input)
        {
            var b = new StringBuilder(input.Length);
            bool gap = true;
            foreach(char x in input)
            {
                if(char.IsLetterOrDigit(x)){b.Append(char.ToUpperInvariant(x)); gap = false;}
                else if(!gap){b.Append(' ');gap=true;}
            }
            return b.ToString().Trim();
        }
        static bool Match(string phrase, string[] words)
        {
            foreach(var word in words) if(phrase.IndexOf(word,StringComparison.Ordinal)<0) return false;
            return true;
        }
        void AddEntry(RectTransform r,string label,int tab,int group,int order,string aliases,bool speed=false)
        {
            options.Add(new Entry{panel=r,name=label,main=tab,group=group,order=order,speed=speed,
                search=Fold(label+" "+Sections[tab]+" "+Buckets[tab][group]+" "+aliases)});
        }
        void Index(Toggle t)
        {
            string l=t.label;
            void Row(int tab,int group,int order,string aliases=""){AddEntry(t.row.Rt,l,tab,group,order,aliases);}
            if(l==OzSettings.FullLabel) Row(0,0,2,"FULL SCREEN WINDOW WINDOWED BORDERLESS");
            else if(l==OzSettings.ResLabel) Row(0,0,3,"DISPLAY SCREEN SIZE PIXELS 720P 1080P 1440P 2160P 4K UHD");
            else if(l=="HUD SCALE"||l=="UI SCALE") Row(0,0,4,"HUD INTERFACE UI MENU TEXT FONT SIZE");
            else if(l==OzTacticalPause.Label) Row(0,0,1,"SPACE PAUSE ORDERS");
            else if(l=="ANNOUNCER CHATTER" || l==OzSettingTips.RobotChatterLabel) Row(0,1,6,"TALK SPEECH VOICE SOUND FREQUENCY");
            else if(l==OzSettingTips.CalmLabel) Row(0,2,0,"REDUCE MOTION ACCESSIBILITY BLINK FLASHES");
            else if(l=="CAMERA SHAKE ON EXPLOSIONS") Row(0,2,1,"SCREEN MOTION EXPLOSION");
            else if(l=="HIT FLASH ON DAMAGED UNITS") Row(0,2,2,"DAMAGE BLINK HIT");
            else if(l=="EDGE SCROLL"||l==OzCamControls.RightLabel||l==OzCamControls.SpeedLabel||l==OzFreeCam.Label)
                Row(1,0,OzSettingTips.TabOrder(l),"PAN MOUSE SCROLL ROTATE DRAG TURN VIEW");
            else if(l==OzTouch.Label||l==OzTrackpadScroll.Label) Row(1,0,500,"INPUT DRAG TOUCH PAD LAPTOP");
            else if(l==OzHudLayout.Label||l==OzSettingTips.MinimalLabel) Row(1,1,0,"MOVE PANELS ARRANGE LAYOUT UI HUD MINIMAP");
            else if(l==OzRangeRingsOption.Label||l==OzGroupedRangeOption.Label) Row(1,1,2,"HUD UI CIRCLE RADIUS RANGE");
            else if(l==OzTerritoryBorders.Label) Row(1,1,3,"HUD TERRITORIES ZONES SECTOR BOUNDARY");
            else if(l=="HEALTH BARS ON EVERY DAMAGED UNIT") Row(1,1,1,"LIFE HP HUD DAMAGE");
            else if(l==OzFlagSizeOption.Label||l==OzRobotSizeOption.Label||l==OzVehicleSizeOption.Label)
                Row(1,2,1,"SCALE SIZE "+(l==OzFlagSizeOption.Label?"BANNER SECTOR":l==OzRobotSizeOption.Label?"INFANTRY TROOP":"TANK JEEP"));
            else if(OzGraphicsRows.Find(l,out var group,out var order,out var terms)) Row(2,group,order,terms);
            else if(l==CraterField.Label) Row(2,2,5,"MAP DETAIL TERRAIN SCENERY GROUND");
            else if(l==OzFogOfWarOption.Label||l==OzFogLookOption.Label) Row(3,0,0,"FOW VISIBILITY MAP");
            else if(l==OzLavaOption.Label||l==OzHighGroundOption.Label) Row(3,0,1,"MAP TERRAIN");
            else if(l==OzShuttleOption.Label||l==OzShuttleOrdersOption.Label) Row(3,0,2,"TRANSPORT LANDING SHIP AIR");
            else if(l==OzSettingTips.PathV3Label||l==OzOvertake.Label||l==OzOverlapOption.Label||
                    l==MechWalk.Label||l==OzStrikeGroups.Label) Row(3,1,0,"UNITS MOVE PATHING FORMATION GROUPS");
            else Row(t.tab==2?2:3,t.tab==2?1:0,100);
        }

        void BuildOptTabs(RectTransform p)
        {
            AddEntry(optMainPage, "GAME SPEED",0,0,0,"TIME FAST SLOW PAUSE",true);
            for(int j=0;j<sliders.Count;j++)
            {
                var s=sliders[j];
                AddEntry(s.panel,s.title,0,1,j,"VOLUME SOUND MIX "+s.bus+(s.bus=="Music"?" SOUNDTRACK":""));
            }
            foreach(var t in toggles) Index(t);
            // Stable order, including optional settings inserted by each platform.
            for(int i=1;i<options.Count;i++)
            {
                Entry x=options[i]; int j=i;
                int Rank(Entry e)=>100000*e.main+10000*e.group+Math.Min(9999,e.order);
                while(j>0 && Rank(options[j-1])>Rank(x)){options[j]=options[j-1];j--;}
                options[j]=x;
            }
            HudButton Button(string name,string label,float x,float y,float w,float h,float size=11f)
            {
                var b=HudButton.Make(p,name,label,new Vector2(w,h),HudButtonKind.Small,size,.08f);
                b.Rt.Place(new OzRect(x,y,w,h)); b.Priority=105;
                return b;
            }
            search=Button("SearchSettings",null,Left+114,7,FieldW-114,30);
            search.OnClick=c=>{searchFocus=true; selectAll=false; UpdateBox();};
            query=Hud.Label(search.Content,"Query","",11,OzUi.Ink,.055f,OzStyle.Plain).At(14,15,OzH.L,true,240);
            clear=Button("ClearSearch","×",Left+FieldW-30,7,30,30,16);
            clear.Priority=110; clear.OnClick=c=>ResetSearch();
            for(int i=0;i<Sections.Length;i++)
            {
                int id=i;
                float bw=(FieldW-15f)/4f;
                var b=Button("Section"+i,Sections[i],Left+i*(bw+5),52,bw,32,11.5f);
                b.OnClick=c=>{if(optTab!=id) OzSfx.Ui("ui_tab_switch");ShowOptTab(id);};
                optTabBtns.Add(b);
            }
            for(int i=0;i<chips.Length;i++)
            {
                int id=i;
                var b=chips[i]=Button("Group"+i," ",Left,93,136,28,10.5f);
                b.OnClick=c=>{if(lastGroup[optTab]!=id)OzSfx.Ui("ui_tab_switch");lastGroup[optTab]=id;ShowOptTab(optTab);};
            }
            count=Hud.Label(p,"MatchCount","",11,OzUi.Amber,.14f).At(Left+1,107,OzH.L,true,270);
            previousPage=Button("Previous","◀",Left+FieldW-111,92,32,28);
            nextPage=Button("Next","▶",Left+FieldW-32,92,32,28);
            pageText=Hud.Label(p,"SearchPage","",11,OzUi.Ink,0f).At(Left+FieldW-55,106,OzH.C,true,44);
            previousPage.OnClick=c=>PageResult(-1);
            nextPage.OnClick=c=>PageResult(1);
            Hud.Img(p,"Divider",OzUi.A(OzUi.Amber,.38f)).rectTransform.Place(new OzRect(Left,130,FieldW,1));
            empty=Hud.Label(p,"NoSettings","NO MATCHES",13,OzUi.Ink,.08f).At(230,232,OzH.C,true,FieldW);
            hint=Hud.Label(p,"Shortcut","",10,OzUi.Muted,.08f).At(230,573,OzH.C,true,FieldW);
            ShowOptTab(0);
        }

        void ShowOptTab(int tab)
        {
            optTab=Mathf.Clamp(tab,0,Sections.Length-1);
            ResetSearch();
        }
        void ResetSearch()
        {
            searchFocus=selectAll=false;
            FilterSettings("");
        }
        void FilterSettings(string text)
        {
            searchText=text;
            matches.Clear();
            bool searchMode=searchText.Length>0;
            string term=Fold(text);
            string[] words=term.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            for(int i=0;i<options.Count;i++)
            {
                var e=options[i];
                if(searchMode ? Match(e.search,words) : (e.main==optTab && e.group==lastGroup[optTab]))
                    matches.Add(e);
            }
            if(searchMode)
            {
                // Exact label first, then prefixes, then keywords. Stable ties follow the menu.
                int Cost(Entry e)
                {
                    string label=Fold(e.name);
                    if(label==term)return 0;
                    if(label.StartsWith(term,StringComparison.Ordinal))return 1;
                    if(Match(label,words))return 2;
                    return 3;
                }
                matches.Sort((a,b)=>{int d=Cost(a)-Cost(b);return d!=0?d:options.IndexOf(a)-options.IndexOf(b);});
            }
            resultPage=0;
            ArrangeOptions();
        }
        void PageResult(int step)
        {
            int target=Mathf.Clamp(resultPage+step,0,Math.Max(0,matches.Count-1)/PageSize);
            if(target==resultPage)return;
            resultPage=target;ArrangeOptions();OzSfx.Ui("ui_tab_switch");
        }
        void ReleaseVolume()
        {
            if(dragging==null)return;
            PlayerPrefs.SetFloat(dragging.key,dragging.v); dragging=null;
        }
        void ArrangeOptions()
        {
            ReleaseVolume();
            bool found=searchText.Length>0;
            for(int i=0;i<optTabBtns.Count;i++)
            {
                var b=optTabBtns[i];b.Selected=!found && i==optTab;b.Refresh();
            }
            var sub= Buckets[optTab];
            float bw=(FieldW-6*(sub.Length-1))/sub.Length;
            for(int i=0;i<chips.Length;i++)
            {
                var b=chips[i]; bool visible=!found&&i<sub.Length;
                b.Rt.gameObject.SetActiveFast(visible); if(!visible)continue;
                b.Rt.Place(new OzRect(Left+i*(bw+6),93,bw,28));
                b.Label.Set(sub[i]);b.Selected=lastGroup[optTab]==i;b.Refresh();
            }
            int pages=(matches.Count+PageSize-1)/PageSize;
            count.gameObject.SetActiveFast(found);
            if(found)count.Set(matches.Count+" "+(matches.Count==1?"MATCH":"MATCHES")+"   /   ALL SETTINGS");
            previousPage.Rt.gameObject.SetActiveFast(pages>1);
            nextPage.Rt.gameObject.SetActiveFast(pages>1);
            pageText.gameObject.SetActiveFast(pages>1);
            if(pages>1)
            {
                pageText.Set((resultPage+1)+" / "+pages);
                previousPage.Interactable=resultPage!=0; previousPage.Refresh();
                nextPage.Interactable=resultPage+1<pages; nextPage.Refresh();
            }
            empty.gameObject.SetActiveFast(matches.Count==0);
            if(matches.Count==0)empty.Set("NO MATCHES   /   TRY A SHORTER NAME");
            foreach(var e in options)e.panel.gameObject.SetActiveFast(false);
            int start=resultPage*PageSize, end=Math.Min(start+PageSize,matches.Count);
            bool hasSpeed=false;
            for(int i=start;i<end;i++) if(matches[i].speed)hasSpeed=true;
            float y=144, step=end-start>=8?(hasSpeed?49:52):end-start>=7?55:60;
            for(int i=start;i<end;i++)
            {
                Entry e=matches[i];
                e.panel.gameObject.SetActiveFast(true);
                e.panel.Place(new OzRect(Left,y,FieldW,e.speed?68:44));
                y+=step+(e.speed?25:0);
            }
            hint.Set(found?(pages>1?"SCROLL FOR MORE     ·     ESC CLEARS SEARCH":"ESC CLEARS SEARCH"):
                (searchFocus?"TYPE A SETTING NAME     ·     ESC CANCELS":"TYPE TO SEARCH ALL SETTINGS"));
            UpdateBox();
        }
        void UpdateBox()
        {
            bool typed=searchText.Length!=0;
            clear.Rt.gameObject.SetActiveFast(typed);
            search.Selected=searchFocus; search.Refresh();
            query.color=selectAll && typed ? OzUi.Amber : (typed||searchFocus?OzUi.Ink:OzUi.Ink2);
            string part=searchText.Length<28?searchText:"..."+searchText.Substring(searchText.Length-25);
            query.Set(typed?part+(searchFocus&&!selectAll?"|":""):searchFocus?"|  TYPE TO FIND A SETTING":"SEARCH SETTINGS                  CTRL F");
        }
        void ListenForOptions(Keyboard kb)
        {
            if(optionKeyboard==kb)return;
            if(optionKeyboard!=null)optionKeyboard.onTextInput-=OptionChar;
            optionKeyboard=kb;
            if(kb!=null)kb.onTextInput+=OptionChar;
        }
        bool CanSearch => IsOpen && !showControls && !OzConfirm.Blocks && root && root.gameObject.activeInHierarchy;
        void OptionChar(char c)
        {
            if(!CanSearch || optionKeyboard==null || optionKeyboard.ctrlKey.isPressed || optionKeyboard.altKey.isPressed)return;
            if(!char.IsLetterOrDigit(c) && c!=' ' && c!='-' && c!='.')return;
            if(c==' ' && (!searchFocus||searchText.Length==0||searchText.EndsWith(" ",StringComparison.Ordinal)))return;
            if(searchText.Length>=48&&!selectAll)return;
            searchFocus=true; string was=selectAll?"":searchText;
            selectAll=false;
            FilterSettings(was+char.ToUpperInvariant(c));
        }
        float backRepeat;
        void OptionsInput(Keyboard kb, Mouse m, ref bool esc)
        {
            ListenForOptions(kb);
            if(!CanSearch)return;
            if(esc&&(searchFocus||searchText.Length>0)){esc=false;ResetSearch();return;}
            if(m!=null)
            {
                float dy=m.scroll.ReadValue().y;
                if(Mathf.Abs(dy)>.01f && matches.Count>PageSize &&
                    RectTransformUtility.RectangleContainsScreenPoint(sidePanel,m.position.ReadValue(),null)) PageResult(dy>0?-1:1);
                if(searchFocus&&m.leftButton.wasPressedThisFrame &&
                    !RectTransformUtility.RectangleContainsScreenPoint(search.Rt,m.position.ReadValue(),null))
                {searchFocus=selectAll=false; UpdateBox();}
            }
            if(kb==null)return;
            if(kb.ctrlKey.isPressed&&(kb.fKey.wasPressedThisFrame||kb.aKey.wasPressedThisFrame&&searchFocus))
            {searchFocus=true; selectAll=searchText.Length>0;UpdateBox();return;}
            if(kb.pageUpKey.wasPressedThisFrame)PageResult(-1);
            else if(kb.pageDownKey.wasPressedThisFrame)PageResult(1);
            if(kb.enterKey.wasPressedThisFrame||kb.numpadEnterKey.wasPressedThisFrame)
            {searchFocus=selectAll=false; UpdateBox();}
            bool back=kb.backspaceKey.wasPressedThisFrame;
            if(searchText.Length>0&&(back || kb.backspaceKey.isPressed&&Time.unscaledTime>=backRepeat||kb.deleteKey.wasPressedThisFrame))
            {
                backRepeat=Time.unscaledTime+(back ? .38f : .055f);
                string val=selectAll||kb.ctrlKey.isPressed||kb.deleteKey.wasPressedThisFrame?"":searchText.Substring(0,searchText.Length-1);
                selectAll=false; searchFocus=true; FilterSettings(val);
            }
        }
        public void ProofGroup(int tab,int group)
        {
            showControls=false;
            lastGroup[tab]=group;
            ShowOptTab(tab);
        }
        public void ProofSearch(string text)
        {
            showControls=false;searchFocus=true;selectAll=false; FilterSettings(text.ToUpperInvariant());
        }
        public int ProofOptionCount => options.Count;
        public int ProofMatchCount => matches.Count;
        public int ProofGroupCount(int tab)=>Buckets[tab].Length;
        public string ProofCurrentRows
        {
            get {
                var b=new StringBuilder();
                foreach(var e in matches) if(e.panel.gameObject.activeInHierarchy){if(b.Length!=0)b.Append(" | ");b.Append(e.name);}
                return b.ToString();
            }
        }
    }
}
