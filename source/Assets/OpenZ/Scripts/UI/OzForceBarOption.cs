using UnityEngine;

namespace OpenZ
{
    public static class OzForceBarOption
    {
        // The first three values are existing saved preferences.
        internal enum Mode { Units, AttackingPower, Both, MilitaryStatus, UnitsStatus, PowerStatus, All }
        internal static bool ShowsUnits(Mode mode) => mode == Mode.Units || mode == Mode.Both || mode == Mode.UnitsStatus || mode == Mode.All;
        internal static bool ShowsPower(Mode mode) => mode == Mode.AttackingPower || mode == Mode.Both || mode == Mode.PowerStatus || mode == Mode.All;
        internal static bool ShowsStatus(Mode mode) => mode >= Mode.MilitaryStatus;

        public const string Label = "FORCE BAR", Pref = "oz_force_bar";
        internal const string Situation = "MILITARY SITUATION";
        internal const string StatusTip =
            "Military situation estimates who leads now. In a duel, 50% is even. It does not predict victory.\n" +
            "Active players share 100 points in proportion to their holdings, even in team games.\n" +
            "50 - Attacking Power: normal build time of surviving offensive mobile units. Each squad counts once. Cannons and cranes are excluded.\n" +
            "25 - Factories and forts still standing, one each.\n" +
            "15 - Flags held.\n" +
            "10 - Fort health. A half-health fort counts as 0.5.\n" +
            "If nobody has a category, its points split equally.";
        internal const string StatusTooltip = Situation + "|" + StatusTip + "|";
        public const string Tip = "FORCE BAR|" + StatusTip +
            "\nUnits shows counts and limits. The Power gap compares armies relative to the smaller one. Select Power + Situation for both or All Three to include units.|";
        internal const string DuelPref = "oz_duel_force_bar";
        static Mode? soloMode, duelMode;

        internal static Mode ForMatch(bool duel) => duel
            ? (duelMode ??= ReadMode(DuelPref))
            : (soloMode ??= ReadMode(Pref));

        static Mode ReadMode(string key)
        {
            const Mode fallback = Mode.MilitaryStatus;
            int value = PlayerPrefs.GetInt(key, (int)fallback);
            return value >= (int)Mode.Units && value <= (int)Mode.All ? (Mode)value : fallback;
        }

        public static string Name => MatchName(false);
        public static string MatchName(bool duel) => ForMatch(duel) switch
        {
            Mode.AttackingPower => "ATTACKING POWER",
            Mode.Both => "UNITS + POWER",
            Mode.MilitaryStatus => Situation,
            Mode.UnitsStatus => "UNITS + SITUATION",
            Mode.PowerStatus => "POWER + SITUATION",
            Mode.All => "ALL THREE",
            _ => "UNITS"
        };

        public static void Step(int direction) => StepMatch(false, direction);

        public static void StepMatch(bool duel, int direction)
        {
            const int count = (int)Mode.All + 1;
            var next = (Mode)(((int)ForMatch(duel) + (direction < 0 ? count - 1 : 1)) % count);
            if (duel) duelMode = next;
            else soloMode = next;
            PlayerPrefs.SetInt(duel ? DuelPref : Pref, (int)next);
            PlayerPrefs.Save();
        }

        public static void Reload() => soloMode = duelMode = null;
    }
}
