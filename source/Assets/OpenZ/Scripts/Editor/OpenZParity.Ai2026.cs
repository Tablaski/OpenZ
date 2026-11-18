#if !OPENZ_HARNESS
using System;
using System.Collections.Generic;
using OpenZ.Sim;

namespace OpenZ.EditorTools
{
    /// <summary>1.6 kit ai16_2026: the Deviations row DV214 "the 2026 AI difficulty" (Sim/ZBot26*.cs, Sim/ZBot.Bot2026.cs, View/OpenZDifficulty.cs),
    /// measured by the short form of the counted check (Editor/OzAi16Check.cs without its self-match, which the full check runs).</summary>
    public static partial class OpenZParity
    {
        static void AddAi2026Deviation(List<Deviation> list)
        {
            try { list.Add(DevAi2026()); }
            catch (Exception ex) { list.Add(new Deviation { id = "DV214", change = "DevAi2026", zod = "-", openz = "-", measured = "probe threw " + ex.GetType().Name + ": " + ex.Message, toggle = "-", status = DevCheck }); }
        }

        static Deviation DevAi2026()
        {
            string report = OzAi16Check.Run(false);
            string measured = OzV11Kit.VerdictCell(report, out bool pass);
            return new Deviation
            {
                id = "DV214", change = "The 2026 AI difficulty: a fifth choice between MEDIUM and HARD (EASY, MEDIUM, 2026 AI, HARD, MAYHEM) with MEDIUM's rules and a new computer player",
                zod = "Zod has one computer player (zbot.cpp); OpenZ's EASY / MEDIUM / HARD / MAYHEM all play it (EASY with a handicap)",
                openz = "Sim/ZBot26*.cs, our own code from the ideas of a hand-written skirmish bot: it weighs every fight with whole-number odds before it takes it, falls back and comes " +
                        "again with friends, kites with longer-range units, times group attacks on weak forts with a decoy, rushes an open unguarded gate, races the player to empty vehicles " +
                        "(deny or guard when it loses the race), drops a bridge under enemies, builds and places guns (howitzer towers, frontier gatlings), and knows every 1.6 unit and level rule " +
                        "(Mammoth, Bizon, Electrobot, crane, APC, shuttles via DV138, lava, bridges, river water, the level 10 ice queue). No cheats: it sees what the player sees (enemy health only " +
                        "with a radar), 80 clicks a minute, no build bonus. MEDIUM's rules (+2 tech levels for the player, no fort door guns, no fog). Its own high-score table \"2026 AI\" with a 1:30 head start. " +
                        "Deterministic: whole numbers, tick counts, its own integer hash; EASY to MAYHEM untouched (ZBot.Tick's first line is false for them; fingerprints before and after: Editor/OzAi16Print.cs)",
                measured = measured,
                toggle = "the difficulty itself (PlayerPrefs oz_difficulty 2 + oz_ai2026 1; the menus' 2026 AI button); 'Zod exact' does not turn it off (the player chose it); a computer-only match always plays the classic computer",
                status = pass ? DevActive : DevCheck,
            };
        }
    }
}
#endif
