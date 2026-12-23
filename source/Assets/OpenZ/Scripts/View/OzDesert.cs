// OpenZ (GPL-3.0). All four campaign maps share the desert palette and family of props.
namespace OpenZ
{
    public static class OzDesert
    {
        public static bool IsNew(string level) => level == "L03" || level == "L04";
        public static bool Is(string level) => IsNew(level) || level == "L01" || level == "L02";
        public static bool IsNewScene(string scene) => scene == "L03_DeathValley" || scene == "L04_DesertIslands";
        public static string MapName(string level) => level == "L03" ? "DEATH VALLEY" : "DESERT ISLANDS";
        public static string Label(string level) => level + " · " + MapName(level);
    }
}
