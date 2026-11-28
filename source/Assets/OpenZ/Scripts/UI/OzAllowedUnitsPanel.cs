using System;
using System.Linq;
using OpenZ.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
    /// <summary>The same unit catalogue and controls for solo selection and lobby rules.</summary>
    public static class OzAllowedUnitsPanel
    {
        public static void Build(RectTransform panel,DuelRules rules,bool editable,Action changed,float scrollPosition,Action<float> scrolled,bool solo)
        {
            int index=0;
            foreach(DuelUnitPreset preset in Enum.GetValues(typeof(DuelUnitPreset)))
            {
                var selected=preset;
                Button(panel,DuelUnitRoster.Name(preset),24+index++*340,92,320,46,()=>{rules.SetUnitPreset(selected);changed();},rules.UnitPreset==preset,editable,solo);
            }
            Label(panel,editable ? "Starting armies, neutral map units and production. Pick either missile launcher within any preset. Other unit changes select Custom. Original tech requirements still apply." :
                "Starting armies, neutral map units and production. Original tech requirements still apply.",24,146,1410,16,OzUi.Ink);
            var roster = DuelUnitRoster.Tiles;
            Label(panel,roster.Count(rules.AllowsTile)+"/"+(roster.Length-1)+" allowed · Mammoth and Bizon are map units on Bridge Game.",24,173,1410,14,OzUi.Muted);
            var viewport=Hud.Node("Allowed units viewport",panel);viewport.TL(24,205,1432,560);viewport.gameObject.AddComponent<RectMask2D>();
            var background=viewport.gameObject.AddComponent<Image>();background.color=OzUi.GM950;
            var content=Hud.Node("Allowed units",viewport);content.TL(0,0,1432,((roster.Length+5)/6)*140);
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=40;
            scroll.verticalNormalizedPosition=scrollPosition;scroll.onValueChanged.AddListener(p=>scrolled(p.y));
            for(index=0;index<roster.Length;index++)
            {
                string type=roster[index];bool allowed=rules.AllowsTile(type);
                var tile=Button(content,DuelMenus.UnitName(type),index%6*238,index/6*140,224,130,()=>{rules.ToggleUnitTile(type);changed();},false,editable,solo);
                tile.name="ALLOWED UNIT "+type;DuelMenus.Portrait(tile,type,77,28,70,useMatchVariant:false);
                Label(tile,allowed?"ALLOWED":"EXCLUDED",10,8,204,13,allowed?(Color)OzUi.Go:OzUi.Muted);
            }
        }
        static void Label(Transform parent,string text,float x,float y,float width,float size,Color color)=>Hud.Label(parent,text,text,size,color).At(x,y,OzH.L,false,width);
        static RectTransform Button(Transform parent,string text,float x,float y,float width,float height,Action action,bool selected,bool editable,bool solo)
        {
            var kit=HudButton.Make(parent,text,text,new Vector2(width,height),HudButtonKind.Large,17,.08f,selected?HudButtonStyle.Primary:HudButtonStyle.Normal);
            kit.Rt.TL(x,y,width,height);kit.Interactable=editable||selected;kit.LabelColor=solo?OzForkOptions.Accent:OzUi.Ink;kit.Refresh();kit.Bg.raycastTarget=true;
            if(kit.Label?.graphic is TMPro.TMP_Text fitted){fitted.enableAutoSizing=true;fitted.fontSizeMin=10;fitted.fontSizeMax=17;}
            if(height>70&&kit.Label!=null)kit.Label.rectTransform.TL(3,height-28,width-6,26);
            if(solo)OzForkOptions.Highlight(kit,OzSoloAllowedUnits.Label);
            if(selected){kit.LabelColor=OzUi.GM950;kit.Refresh();}
            var button=kit.Rt.gameObject.AddComponent<Button>();button.targetGraphic=kit.Bg;button.interactable=editable;button.onClick.AddListener(()=>action());
            return kit.Rt;
        }
    }
}
