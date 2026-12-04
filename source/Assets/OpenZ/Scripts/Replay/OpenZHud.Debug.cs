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
            debugButton = MakeCommandButton("DebugReport", "DEBUG", RecordButtonWidth + CommandButtonGap, DebugButtonWidth);
            debugButton.OnClick = _ =>
            {
                if (session.Armed) session.Open();
                else session.ToggleArmed();
            };
            debugButton.OnRightClick = _ => { if (session.Armed) session.ToggleArmed(); };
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
                ? "DEBUG REPORT|Click or press Tab twice to review recent gameplay. Debug stays armed after closing the report. Right click to disarm."
                : $"ARM DEBUG MODE|Click or press Ctrl+Alt+Up to start keeping the last {Replay.DebugCapture.WindowSeconds} seconds of play.";
            if (ready == debugButton.Interactable && armed == debugButton.Selected && debugButton.Tooltip == help) return;
            debugButton.Interactable = ready;
            debugButton.Selected = armed;
            debugButton.Label.Set(armed ? "REPORT" : "DEBUG");
            debugButton.Tooltip = help;
            debugButton.Refresh();
        }
    }
}
