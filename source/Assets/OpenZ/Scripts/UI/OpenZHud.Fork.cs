using System.Collections.Generic;
using OpenZ.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
    public partial class OpenZHud
    {
        const float CommandButtonGap = 4f, CommandButtonTextSize = 10f;
        const float RecordButtonWidth = 26f, ChatButtonWidth = 54f;
        RectTransform forkWordmark, commandButtons;
        internal RectTransform PvPAnchor => hudVisible && Canvas && Canvas.isActiveAndEnabled &&
            (!Modal || EndScreen && EndScreen.PvPReady) && !IsGhostViewer ? forkWordmark : null;

        internal void PvPObstacles(List<RectTransform> panels)
        {
            panels.Add(forkWordmark);
            panels.Add(top);
            panels.Add(terr);
            panels.Add(menuBtn?.Rt);
            panels.Add(cmdBar);
            panels.Add(commandButtons);
            panels.Add(factoryPanel);
            panels.Add(unitPanel);
            panels.Add(alertTab);
            panels.Add(ZodBriefing.PvPTransmission);
            if (Minimap) panels.Add(Minimap.Panel);
            if (Production && Production.IsOpen) panels.Add(Production.WindowRect);
            foreach (var cannon in cannonPlates) panels.Add(cannon.btn.Rt);
        }

        internal void DebugPlaybackObstacles(List<Rect> obstacles, float scale, out Rect command, out Rect factories)
        {
            command = ScreenBox(cmdBar);
            factories = ScreenBox(factoryPanel);
            Add(cmdBar);
            Add(commandButtons);
            Add(factoryPanel);
            Add(unitPanel);
            Add(alertTab);
            if (Minimap) Add(Minimap.Panel);
            if (Production && Production.IsOpen) Add(Production.WindowRect);
            Add(top);
            Add(terr);
            Add(menuBtn?.Rt);

            void Add(RectTransform panel)
            {
                if (Canvas && Canvas.isActiveAndEnabled && panel && panel.gameObject.activeInHierarchy)
                    obstacles.Add(ScreenBox(panel));
            }

            Rect ScreenBox(RectTransform panel)
            {
                if (!panel) return default;
                var rect = panel.rect;
                var bottomLeft = panel.TransformPoint(rect.xMin, rect.yMin, 0);
                var topRight = panel.TransformPoint(rect.xMax, rect.yMax, 0);
                return Rect.MinMaxRect(bottomLeft.x / scale, (Screen.height - topRight.y) / scale,
                    topRight.x / scale, (Screen.height - bottomLeft.y) / scale);
            }
        }

        void PlaceCommandButtons()
        {
            if (!commandButtons) return;
            OzHudLayout.CanvasSize(out float width, out float height);
            var bar = OzHudLayout.BoxNow(OzPanel.Command);
            var unit = OzHudLayout.BoxNow(OzPanel.Unit);
            var minimap = OzHudLayout.BoxNow(OzPanel.Minimap);
            float rowWidth = RecordButtonWidth + (DuelRuntime.Active ? CommandButtonGap + ChatButtonWidth : 0f);

            var row = new Rect(bar.xMax + CommandButtonGap, bar.y + OzLayout.KeyY, rowWidth, OzLayout.KeyH);
            if (row.xMax > width || row.Overlaps(unit) || row.Overlaps(minimap))
            {
                row.x = bar.x + OzLayout.KeyGX0 + 9 * OzLayout.KeyGStep + OzLayout.KeyGW - rowWidth;
                row.y = bar.y >= OzLayout.KeyH + CommandButtonGap
                    ? bar.y - OzLayout.KeyH - CommandButtonGap : bar.yMax + CommandButtonGap;
                if (row.Overlaps(unit)) row.x = unit.xMin - rowWidth - CommandButtonGap;
                if (row.Overlaps(minimap)) row.x = minimap.xMin - rowWidth - CommandButtonGap;
                row.x = Mathf.Clamp(row.x, 0f, Mathf.Max(0f, width - rowWidth));
                row.y = Mathf.Clamp(row.y, 0f, Mathf.Max(0f, height - row.height));
            }
            commandButtons.TL(row.x - bar.x, row.y - bar.y, row.width, row.height);
        }

        HudButton MakeCommandButton(string name, string label, float x, float width)
        {
            var button = HudButton.Make(commandButtons, name, label, new Vector2(width, OzLayout.KeyH), HudButtonKind.Key, CommandButtonTextSize, 0f);
            button.Rt.TL(x, 0, width, OzLayout.KeyH);
            if (button.Label != null) BoundCommandLabel(button.Label, 5);
            AddBlocker(button.Rt);
            return button;
        }

        static void BoundCommandLabel(OzText label, float bottom)
        {
            label.FillParent(OzH.C, 2, bottom, 2, 1);
            if (label.graphic is TMPro.TextMeshProUGUI tmp)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 8;
                tmp.fontSizeMax = CommandButtonTextSize;
                tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                tmp.overflowMode = TMPro.TextOverflowModes.Truncate;
            }
            else if (label.graphic is Text legacy)
            {
                legacy.horizontalOverflow = HorizontalWrapMode.Wrap;
                legacy.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        void BuildForkHud()
        {
            var badge = forkWordmark = Hud.Node("OpenZ-VK", Root); badge.TL(16, 10, 112, 40);
            DrawForkWordmark(badge, 112, 40);
            TickForkHud();
            if (!DuelRuntime.Active) return;
            var chat = MakeCommandButton("Chat", "CHAT", RecordButtonWidth + CommandButtonGap, ChatButtonWidth);
            chat.OnClick = c => DuelRuntime.I.Menus.OpenChat();
            chat.Tooltip = "CHAT|Open text chat. Set its shortcut in OPTIONS > GAME.|";
        }
        internal static void DrawForkWordmark(RectTransform badge, float width, float height)
        {
            var wordmark = Hud.Kit(badge, "Wordmark", "Wordmarks/wm_openz_vk_menu", new OzRect(0, 0, width, height), null, Image.Type.Simple);
            wordmark.preserveAspect = true;
            wordmark.raycastTarget = false;
            wordmark.enabled = wordmark.sprite != null;
            if (!wordmark.sprite) Hud.Label(badge, "WordmarkFallback", "OpenZ-VK", height * .525f, OzForkOptions.Brand, .08f).FillParent();
        }

        void TickForkHud()
        {
            if (forkWordmark) forkWordmark.gameObject.SetActiveFast(!IsGhostViewer);
        }
    }
}
