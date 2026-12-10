namespace OpenZ
{
    static class OzSelect16
    {
        internal static bool MenuOwnsRight(OpenZHud hud) =>
            hud && hud.input && hud.Rally && !hud.Modal &&
            hud.input.Placing == null && hud.Rally.Building != null;
    }
}
