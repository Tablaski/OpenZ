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
        public static void Build(RectTransform panel,DuelRules rules,bool editable,Action changed,bool solo,string[] unavailable = null)
        {
            int index=0;
            foreach(DuelUnitPreset preset in Enum.GetValues(typeof(DuelUnitPreset)))
            {
                var selected=preset;
                Button(panel,DuelUnitRoster.Name(preset),24+index++*340,92,320,46,()=>{rules.SetUnitPreset(selected);changed();},rules.UnitPreset==preset,editable,solo);
            }
            Label(panel,editable ? "Starting armies, neutral map units and production. Pick either Heavy or missile launcher variant within any preset. Other unit changes select Custom. Original tech requirements still apply." :
                "Starting armies, neutral map units and production. Original tech requirements still apply.",24,146,1410,16,OzUi.Ink);
            var roster = DuelUnitRoster.Tiles;
            Label(panel,roster.Count(type => rules.AllowsTile(type) && unavailable?.Contains(type) != true)+"/"+(DuelUnitRoster.Lobby.Length)+" allowed · Mammoth and Bizon are map units on Bridge Game.",24,173,1410,14,OzUi.Muted);
            const int rows = 4;
            const float width = 1432, rowPitch = 140, gap = 10, portraitSize = 70;
            int columns = (roster.Length + rows - 1) / rows;
            float columnPitch = (width + gap) / columns;
            float tileWidth = columnPitch - gap;
            var grid = Hud.Img(panel, "Allowed units grid", OzUi.GM950).rectTransform;
            grid.TL(24, 205, width, rows * rowPitch);
            for (index = 0; index < roster.Length; index++)
            {
                string type = roster[index];
                bool allowed = rules.AllowsTile(type);
                bool compatible = unavailable?.Contains(type) != true;
                var tile = Button(grid, DuelMenus.UnitName(type), index % columns * columnPitch, index / columns * rowPitch,
                    tileWidth, rowPitch - gap, () => { rules.ToggleUnitTile(type); changed(); }, false, editable && compatible, solo);
                tile.name = "ALLOWED UNIT " + type;
                DuelMenus.Portrait(tile, type, (tileWidth - portraitSize) / 2, 28, portraitSize, useMatchVariant: false);
                Label(tile, !compatible ? "UNAVAILABLE IN THIS MATCH" : allowed ? "ALLOWED" : "EXCLUDED", 10, 8, tileWidth - 20,
                    13, !compatible ? (Color)OzUi.Amber : allowed ? OzUi.Go : OzUi.Muted);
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
