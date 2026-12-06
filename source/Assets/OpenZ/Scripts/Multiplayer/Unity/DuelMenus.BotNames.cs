using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        RectTransform botRenameOverlay, botRenamePanel;
        Page botRenamePage;

        void OpenBotRename(MultiplayerRoom lobby, int seat)
        {
            if (botRenameOverlay || lobby == null || lobby.Launched) return;
            bool online = OnlineRoomPage;
            if (online && !OnlineEditing) return;
            var bots = lobby.Bots;
            int index = Array.FindIndex(bots, bot => bot.Position == seat);
            if (index < 0) return;
            int revision = lobby.Revision;
            string draft = bots[index].Name ?? "";
            botRenamePage = page;

            var dim = Hud.Img(canvas.transform, "Rename bot overlay", new Color(0, 0, 0, .66f));
            botRenameOverlay = dim.rectTransform.Fill();
            dim.raycastTarget = true;
            var background = Hud.Img(botRenameOverlay, "Rename bot", OzUi.GM900);
            var center = new Vector2(.5f, .5f);
            botRenamePanel = background.rectTransform.Anchor(center, center, Vector2.zero, new Vector2(560, 244));
            botRenamePanel.localScale = root.localScale;
            Hud.Border(botRenamePanel, OzUi.AmberLo);
            Label(botRenamePanel, "RENAME BOT", 24, 21, 512, 24, OzUi.Amber);
            Label(botRenamePanel, $"Choose a display name for the bot at Fort {seat + 1}. Leave it blank for the default name.",
                24, 57, 512, 16, OzUi.Ink).Body(24, 57, 512);
            var field = Input(botRenamePanel, "", 24, 109, 512, draft, value => draft = value, 32);
            var status = Label(botRenamePanel, "", 24, 162, 512, 14, OzUi.Amber);
            field.onSubmit.AddListener(_ => Save());
            Button(botRenamePanel, "CANCEL", 248, 189, 134, CloseBotRename, height: 34);
            Button(botRenamePanel, "SAVE NAME", 394, 189, 142, Save, true, height: 34);
            EventSystem.current.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();

            void Save()
            {
                if (page != botRenamePage) { CloseBotRename(); return; }
                bool saved;
                try
                {
                    saved = online
                        ? OnlineRoomPage && OnlineEditing && R.RenameRoomBot(lobby, seat, revision, draft)
                        : lobby == localSkirmish && !lobby.Launched && lobby.RenameBot(LocalSkirmishHost, seat, revision, draft);
                }
                catch (ArgumentException)
                {
                    status.Set("Enter up to 32 characters without line breaks.");
                    return;
                }
                if (!saved)
                {
                    status.Set("The lobby changed. Close this window and select the bot again.");
                    return;
                }
                CloseBotRename();
                dirty = true;
            }
        }

        void CloseBotRename()
        {
            if (!botRenameOverlay) return;
            botRenameOverlay.gameObject.SetActive(false);
            Destroy(botRenameOverlay.gameObject);
            botRenameOverlay = botRenamePanel = null;
        }

        static void FitBotName(OzText caption)
        {
            if (caption.graphic is TMPro.TMP_Text tmp) tmp.richText = false;
            else if (caption.graphic is Text legacy) legacy.supportRichText = false;
            FitButtonLabel(caption);
        }
    }
}
