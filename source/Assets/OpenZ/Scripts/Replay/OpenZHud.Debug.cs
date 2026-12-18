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
            if (Multiplayer.DuelRuntime.Active) return;
            debugButton = MakeCommandButton("DebugReport", "DEBUG MODE", RecordButtonWidth + CommandButtonGap, DebugButtonWidth);
            debugButton.OnClick = _ => session.ToggleArmed();
            RefreshDebugButton();
        }

        void RefreshDebugButton()
        {
            if (debugButton == null) return;
            var session = Replay.DebugSession.For(game);
            debugButton.Rt.gameObject.SetActiveFast(session && game.World != null && !game.World.GameOver);
            bool armed = session && session.Armed;
            bool ready = session && !Replay.DebugSession.ControlsInput(game);
            string help = armed
                ? "DEBUG ARMED|Press Tab twice quickly to open a report. Click DEBUG MODE to stop recording and queue it for delivery from a local menu."
                : "ARM DEBUG MODE|Click to record this match and send it automatically from a local menu.";
            if (ready == debugButton.Interactable && armed == debugButton.Selected && debugButton.Tooltip == help) return;
            debugButton.Interactable = ready;
            debugButton.Selected = armed;
            debugButton.Tooltip = help;
            debugButton.Refresh();
        }
    }
}
