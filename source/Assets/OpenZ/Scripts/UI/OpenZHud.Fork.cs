using OpenZ.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
    public partial class OpenZHud
    {
        RectTransform forkWordmark;
        void BuildForkHud()
        {
            var badge = forkWordmark = Hud.Node("OpenZ-VK", Root); badge.TL(16, 10, 112, 40);
            DrawForkWordmark(badge, 112, 40);
            TickForkHud();
            if (!DuelRuntime.Active) return;
            var chat = HudButton.Make(cmdBar, "Chat", "CHAT", new Vector2(62, 48), HudButtonKind.Small, 11);
            chat.Rt.TL(718, 6, 62, 48); chat.OnClick = c => DuelRuntime.I.Menus.OpenChat();
            chat.Tooltip = "CHAT|Open text chat. Set its shortcut in OPTIONS > GAME.|";
            AddBlocker(chat.Rt);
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
