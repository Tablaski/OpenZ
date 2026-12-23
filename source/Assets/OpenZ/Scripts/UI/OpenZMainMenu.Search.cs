using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
    // Match the pause menu's type-to-find gestures without installing a Unity
    // EventSystem or borrowing the binding capture used by CONTROLS.
    public partial class OpenZMainMenu
    {
        Keyboard optionKeyboard;
        HudButton optFind, optClear;
        OzText optText, optShortcut;
        string optionQuery="";
        bool optFocused, optReplace;
        float optRepeat;

        void BuildOptionSearch(RectTransform p)
        {
            const float x=210, w=OptW-OzLayout.OptX-x;
            optFind=SmallButton(p,"SearchSettings",null,new OzRect(x,7,w,32),View.Main,Side.Options,()=>FocusOptions(false));
            optText=Hud.Label(optFind.Content,"Query","",11.5f,OzUi.Ink,.055f,OzStyle.Plain).At(14,16,OzH.L,true,w-56);
            optShortcut=Hud.Label(optFind.Content,"FindKey","CTRL F",10,OzUi.Muted,.10f,OzStyle.Plain).At(w-14,16,OzH.R,true,70);
            optClear=SmallButton(p,"ClearSearch","×",new OzRect(x+w-32,7,32,32),View.Main,Side.Options,ResetOptionSearch,17,0);
        }

        static string FoldOption(string text)
        {
            var result=new StringBuilder(text.Length);
            bool gap=true;
            foreach(char c in text)
            {
                if(char.IsLetterOrDigit(c)){result.Append(char.ToUpperInvariant(c));gap=false;}
                else if(!gap){result.Append(' ');gap=true;}
            }
            return result.ToString().TrimEnd();
        }

        static bool MatchOption(string text,string[] terms)
        {
            foreach(var t in terms)if(text.IndexOf(t,StringComparison.Ordinal)<0)return false;
            return true;
        }

        void FilterOptions(string input,int requestedPage=0)
        {
            optionQuery=input;
            shownSettings.Clear();
            if(input.Length==0)
            {
                foreach(var e in allSettings)if(e.tab==optTab && e.group==activeGroup[optTab])shownSettings.Add(e);
            }
            else
            {
                string query=FoldOption(input);
                string[] words=query.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                // Each title and keyword list is normalized once when the UI is built.
                // Four stable ranks keep exact labels above section-wide matches.
                foreach(var e in allSettings)
                    e.cost=e.title==query?0:e.title.StartsWith(query,StringComparison.Ordinal)?1:
                        MatchOption(e.title,words)?2:MatchOption(e.words,words)?3:4;
                for(int rank=0;rank<4;rank++)
                    foreach(var e in allSettings)if(e.cost==rank)shownSettings.Add(e);
            }
            optionPages.Clear();
            optionPages.Add(0);
            int slots=0;
            for(int i=0;i<shownSettings.Count;i++)
            {
                int need=shownSettings[i].difficulty?2:1;
                if(slots+need>OptCapacity){optionPages.Add(i);slots=0;}
                slots+=need;
            }
            resultPage=Mathf.Clamp(requestedPage,0,optionPages.Count-1);
            ArrangeOptions();
        }

        void UpdateOptionField()
        {
            bool typed=optionQuery.Length>0, pages=optionPages.Count>1;
            SetSelected(optFind,optFocused);
            optText.color=optReplace && typed?OzUi.Amber:typed||optFocused?OzUi.Ink:OzUi.Ink2;
            optClear.Rt.gameObject.SetActiveFast(typed);
            optShortcut.gameObject.SetActiveFast(!typed&&!optFocused);
            string part=optionQuery.Length<=28?optionQuery:"..."+optionQuery.Substring(optionQuery.Length-25);
            optText.Set(typed?part+(optFocused&&!optReplace?"|":""):optFocused?"|  TYPE TO FIND A SETTING":"SEARCH SETTINGS");
            optHint.Set(typed?(pages?"SCROLL FOR MORE     ·     ESC CLEARS SEARCH":"ESC CLEARS SEARCH"):
                pages?"PAGE UP / DOWN FOR MORE":optFocused?"TYPE A SETTING NAME     ·     ESC CANCELS":"TYPE TO SEARCH ALL SETTINGS");
        }

        void FocusOptions(bool replace)
        {
            optFocused=true;
            optReplace=replace&&optionQuery.Length!=0;
            UpdateOptionField();
        }

        void ResetOptionSearch()
        {
            optFocused=optReplace=false;
            FilterOptions("");
        }

        void ListenOptions(Keyboard kb)
        {
            if(optionKeyboard==kb)return;
            if(optionKeyboard!=null)optionKeyboard.onTextInput-=OptionChar;
            optionKeyboard=kb;
            if(kb!=null)kb.onTextInput+=OptionChar;
        }

        bool CanTypeOption=>view==View.Main&&side==Side.Options&&isActiveAndEnabled&&optionsRt&&
            optionsRt.gameObject.activeInHierarchy&&!OzConfirm.Blocks&&!OzControlsTable.Capturing;

        void OnDisable()
        {
            ListenOptions(null);
            EndVolumeDrag();
        }

        void OptionChar(char c)
        {
            if(!CanTypeOption||optionKeyboard==null||optionKeyboard.ctrlKey.isPressed||optionKeyboard.altKey.isPressed)return;
            if(!char.IsLetterOrDigit(c)&&c!=' '&&c!='-'&&c!='.')return;
            string was=optReplace?"":optionQuery;
            if(was.Length>=48||(!char.IsLetterOrDigit(c)&&
                (was.Length==0||!char.IsLetterOrDigit(was[was.Length-1]))))return;
            optFocused=true;
            optReplace=false;
            FilterOptions(was+char.ToUpperInvariant(c));
        }

        void OptionsMouse(Mouse m,Vector2 point,float wheel)
        {
            if(!CanTypeOption)return;
            if(Mathf.Abs(wheel)>.01f && optionPages.Count>1 &&
                RectTransformUtility.RectangleContainsScreenPoint(optionsRt,point,null))
                MoveOptions(wheel>0?-1:1);
            if(optFocused && m.leftButton.wasPressedThisFrame &&
                !RectTransformUtility.RectangleContainsScreenPoint(optFind.Rt,point,null))
            {
                optFocused=optReplace=false;
                UpdateOptionField();
            }
        }

        void OptionErase(bool all)
        {
            string val=optReplace||all||optionQuery.Length==0?"":optionQuery.Substring(0,optionQuery.Length-1);
            optReplace=false;
            optFocused=true;
            FilterOptions(val);
        }
        void OptionEscape()
        {
            if(optionQuery.Length!=0||optFocused)ResetOptionSearch();
            else CloseSide();
        }

        void OptionKeys(Keyboard kb)
        {
            if(kb.escapeKey.wasPressedThisFrame){OptionEscape();return;}
            if(kb.ctrlKey.isPressed&&(kb.fKey.wasPressedThisFrame||kb.aKey.wasPressedThisFrame&&(optFocused||optionQuery.Length>0)))
            {FocusOptions(true);return;}
            bool back=kb.backspaceKey.wasPressedThisFrame;
            if(back&&!optFocused&&optionQuery.Length==0){CloseSide();return;}
            if((optFocused||optionQuery.Length>0)&&(back||kb.backspaceKey.isPressed&&Time.unscaledTime>=optRepeat||kb.deleteKey.wasPressedThisFrame))
            {
                optRepeat=Time.unscaledTime+(back?.38f:.055f);
                OptionErase(kb.ctrlKey.isPressed||kb.deleteKey.wasPressedThisFrame);
                return;
            }
            if(kb.enterKey.wasPressedThisFrame||kb.numpadEnterKey.wasPressedThisFrame)
            {optFocused=optReplace=false;UpdateOptionField();return;}
            if(kb.pageUpKey.wasPressedThisFrame||kb.pageDownKey.wasPressedThisFrame)
            {MoveOptions(kb.pageUpKey.wasPressedThisFrame?-1:1);return;}
            if(kb.ctrlKey.isPressed||kb.altKey.isPressed)return;
            if(optionQuery.Length>0)
            {
                if(kb.leftArrowKey.wasPressedThisFrame)MoveOptions(-1);
                if(kb.rightArrowKey.wasPressedThisFrame)MoveOptions(1);
                return;
            }
            if(optFocused)return;
            if(kb.leftArrowKey.wasPressedThisFrame||kb.aKey.wasPressedThisFrame) StepOptTab(-1);
            else if(kb.rightArrowKey.wasPressedThisFrame||kb.dKey.wasPressedThisFrame) StepOptTab(1);
            else if(kb.tabKey.wasPressedThisFrame||kb.upArrowKey.wasPressedThisFrame||kb.downArrowKey.wasPressedThisFrame)
            {
                int n=OptionGroups[optTab].Length;
                bool previous=kb.upArrowKey.wasPressedThisFrame||kb.tabKey.wasPressedThisFrame&&kb.shiftKey.isPressed;
                SelectOptGroup((activeGroup[optTab]+(previous?-1:1)+n)%n);
                Sfx("ui_tab_switch");
            }
        }
    }
}

