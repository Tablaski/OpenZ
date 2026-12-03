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
            debugButton.OnClick = _ =>
            {
                if (session.Armed) session.Open();
                else session.ToggleArmed();
            };
            debugButton.OnRightClick = _ => { if (session.Armed) session.ToggleArmed(); };
            AddBlocker(debugButton.Rt);
            RefreshDebugButton();
        }

        void RefreshDebugButton()
        {
            if (debugButton == null) return;
            var session = Replay.DebugSession.For(game);
            debugButton.Rt.gameObject.SetActiveFast(session && game.World != null && !game.World.GameOver);
            bool armed = session && session.Armed;
            bool ready = session && (!armed || session.CanOpen);
            string help = armed
                ? "DEBUG REPORT|Click or press Tab twice to review recent gameplay. Right click to disarm."
                : "ARM DEBUG MODE|Click or press Ctrl+Alt+Up to start capturing the last 30 seconds.";
            if (ready == debugButton.Interactable && armed == debugButton.Selected && debugButton.Tooltip == help) return;
            debugButton.Interactable = ready;
            debugButton.Selected = armed;
            debugButton.Tooltip = help;
            debugButton.Refresh();
        }
    }
}
