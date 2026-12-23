using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
    public partial class OpenZHud
    {
        HudButton unitEye;
        Texture2D eyeInk;
        RawImage eyeMark;
        internal RectTransform UnitEyeRect => unitEye?.Rt;

        void BuildViewTab()
        {
            // Occupy the left end of the card's reserved 38-unit strip.
            // Crew and driver occupy x=330..462. Keep the portrait click intact.
            const float width = 46f, height = 32f, icon = 26f;
            unitEye = HudButton.Make(unitPanel, "UnitEye", null, new Vector2(width, height), HudButtonKind.Small);
            unitEye.Rt.Place(new OzRect(OzLayout.UnitPortrait.x, -OzHudLayout.UnitTabs, width, height));
            var slot = Hud.Node("Eye", unitEye.Content);
            slot.Place(new OzRect((width - icon) * .5f, (height - icon) * .5f, icon, icon));
            eyeInk = OzUeEye.Shape(true);
            eyeMark = slot.gameObject.AddComponent<RawImage>();
            eyeMark.raycastTarget = false;
            eyeMark.texture = eyeInk;
            eyeMark.color = OzUi.Amber;
            unitEye.Tooltip = "FIRST-PERSON VIEW|Press Esc or right-click to return to the map.|ALT+F";
            unitEye.OnClick = click => { if (!click.right && OzFpsView.CanEnter(input)) input.EnterUnitView(); };
            AddBlocker(unitEye.Rt);
            unitEye.Rt.gameObject.SetActive(false);
        }

        void RefreshViewTab()
        {
            bool show = OzFpsView.CanEnter(input);
            unitEye.Rt.gameObject.SetActiveFast(show);
            if (show) eyeMark.color = unitEye.Hovered || unitEye.Pressed ? OzUi.Ink : OzUi.Amber;
        }
    }
}
