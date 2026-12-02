using UnityEngine;

namespace OpenZ
{
    public partial class OpenZHud
    {
        HudButton debugButton;

        void BuildDebugButton()
        {
            if (!game || game.Replay || OzUnitEditor.Active) return;
            var session = game.gameObject.AddComponent<Replay.DebugSession>();
            session.Initialize(game, this);
            debugButton = HudButton.Make(cmdBar, "DebugReport", "DEBUG", new Vector2(62, OzLayout.KeyH), HudButtonKind.Key);
            debugButton.Rt.Place(new OzRect(OzLayout.CommandBar.w + 52, OzLayout.KeyY, 62, OzLayout.KeyH));
            debugButton.OnClick = _ => session.Open();
            debugButton.Tooltip = "DEBUG REPORT|Click or press Tab twice to pause and review the last 30 seconds.";
            AddBlocker(debugButton.Rt);
            RefreshDebugButton();
        }

        void RefreshDebugButton()
        {
            if (debugButton == null) return;
            var session = Replay.DebugSession.For(game);
            debugButton.Rt.gameObject.SetActiveFast(session && session.Armed);
            bool ready = session && session.CanOpen;
            if (ready == debugButton.Interactable) return;
            debugButton.Interactable = ready;
            debugButton.Refresh();
        }
    }
}
