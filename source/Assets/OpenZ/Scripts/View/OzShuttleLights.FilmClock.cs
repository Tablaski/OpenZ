// OpenZ (GPL-3.0) - version 1.6, kit l10_brief_redo round 4 (30 Nov): the shuttle's lights on a RUNNING clock while the rules' clock stands.
// The owner (30 Nov, the side circle booster of the film's ship).
// The lights of a shuttle (the engine mouths' pulse at the ends of the side pods, the
// position lamps, the window band, the neon strips) are drawn by OzShuttleLights on the GAME clock (ZWorld.Time). In a level-start briefing
// the rules wait (ZodBriefing switches ZGame off: nobody gets a head start), so that clock stands and every light froze at one phase: the
// engine mouth's pulse stood at whatever level it had (0.28 of its picture at the low point: a pale flat disc), the lamps never blinked.
// This NEW part of the class (no existing file is changed) writes one frame of the SAME levels by the SAME functions (LampLevel,
// SteadyLevel, EngineLevel, NeonRunLevel, NeonBlinkLevel, Write) for a clock the caller gives: the film feeds the rules' clock plus the
// film's own seconds. A match never calls it.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzShuttleLights
    {
        /// <summary>Proof: frames written by a film's clock.</summary>
        public static int FilmFrames;

        /// <summary>
        /// In daylight the engine mouth's emission (0.5 +- 0.22 x gain 1.2) stays under the bloom's day threshold
        /// (1.63), so the ring was lit but had no glow; his picture is the night match, where it blooms. In a FILM only, the same light is
        /// written stronger so it blooms by day as it does at night: x FilmEngineBoost on the engine mouths, x FilmNeonBoost on the ring's
        /// neon strips. 1 / 1 = round 4 exactly. A match never comes here.</summary>
        public static float FilmEngineBoost = 2.2f, FilmNeonBoost = 1.5f;
        /// <summary>Round 4b, his second word the same hour, on the LANDED ring ("again not glowing ... always glowing in intro!"): landed, the
        /// ship's own gain is the low one and the crew power may fall, so the mouth went pale again. In a film the engine mouths never write
        /// less than this emission (x the emission picture, linear; the day bloom starts at 1.63), in flight and landed, whatever the power;
        /// the pulse rides on top of it. 0 = off.</summary>
        public static float FilmEngineMin = 2.0f;
        /// <summary>Round 5 (30 Nov, seen in the editor take): landed, without the jets' fire beside it, the ring's halo was thinner than
        /// in flight. The floor of the engine mouths' emission for a ship that stands (the caller gives the landed share 0..1).</summary>
        public static float FilmEngineMinLanded = 3.6f;

        /// <summary>One frame of the lights at clock t (seconds), exactly as Update writes them at the game clock (mode 0; a dark or damaged
        /// ship is left to Update). Call it after this component's Update (any LateUpdate).</summary>
        public void FilmTick(double t, float landed = 0f)
        {
            if (!Application.isPlaying || Mode != 0 || !isActiveAndEnabled) return;
            Night = Mathf.Clamp01(Shader.GetGlobalFloat(NightId));
            float a = LampLevel(t, 0f), b = LampLevel(t, 0.5f), s = SteadyLevel(t), e = EngineLevel(t);
            float n0 = NeonRunLevel(t, 0), n1 = NeonRunLevel(t, 1), n2 = NeonRunLevel(t, 2), nb = NeonBlinkLevel(t);
            float pw = power;
            float eb = Mathf.Max(0f, FilmEngineBoost), nk = Mathf.Max(0f, FilmNeonBoost);                 // round 4b: the ring glows (blooms) in the film, in flight and landed
            float g = Mathf.Max(0.01f, Mathf.Lerp(engineGain.x, engineGain.y, Night));                    // Write multiplies the engine level by this
            float ef = e * eb + Mathf.Max(0f, Mathf.Lerp(FilmEngineMin, Mathf.Max(FilmEngineMin, FilmEngineMinLanded), Mathf.Clamp01(landed))) / g;                                         // never under FilmEngineMin of emission, the pulse on top; not x power
            float np = Mathf.Max(pw, 1f) * nk;                                                            // the ring's neon strips keep full power in a film
            Write(a * pw, b * pw, s * pw, ef, n0 * np, n1 * np, n2 * np, nb * pw);
            FilmFrames++;
        }
    }
}
