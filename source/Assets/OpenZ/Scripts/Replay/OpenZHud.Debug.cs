namespace OpenZ
{
    public partial class OpenZHud
    {
        void InitializeDebugSession()
        {
            if (!game || game.Replay || OzUnitEditor.Active) return;
            var session = game.gameObject.AddComponent<Replay.DebugSession>();
            session.Initialize(game, this);
        }
    }
}
