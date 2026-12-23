using UnityEngine;

namespace OpenZ
{

    /// <summary>
    /// The jet of the flame pool (OpenZPyroFire / OpenZPyroFlamePool / OpenZ/PyroFlame) was ~155 round flipbook sprites per jet that each
    /// jump 0.62 m a frame at 60 fps (1.25 m at 30 fps) while only 0.24-0.32 m wide near the muzzle, each with its own spin, mirroring and
    /// speckled noise erosion, so the pattern of the stream changed completely from frame to frame (lumps, grain, separate puffs).
    /// With <see cref="On"/>:
    /// <list type="bullet">
    /// <item>every jet sprite is drawn as a motion-blurred STREAK trailing behind it: the quad runs along its own velocity as seen on
    /// screen, (size + streak) long, from the sprite back along the way it came (never longer than the way it has flown since its birth, so
    /// nothing is drawn behind the muzzle); the shader averages the sprite over the streak (taps every <see cref="TapSpacing"/> of its size, at most <see cref="MaxTaps"/>),
    /// so the light it adds is the same, only smeared along its travel. Streak = speed x <see cref="Shutter"/> (0.78 m at 60 fps, 1.04 m at
    /// 30 fps), at most <see cref="StretchMaxSizes"/> sizes and <see cref="StretchMaxM"/> m: near the muzzle a thin fast streak, at the
    /// tip (sprites 1.5-2 m wide) a short smear, so the tip keeps its billows</item>
    /// <item>the erosion noise is held still along the streak (streaked, not speckled) and calmed toward the muzzle by
    /// <see cref="NoiseCalm"/> (x (1 - life): the tip keeps its turbulence), its edge band widened by <see cref="EdgeSoft"/> round the same
    /// middle (softer edges, the same light)</item>
    /// <item>the flipbook always blends to the next frame for jet sprites (no 20-a-second frame pops)</item>
    /// <item>sub-frame emission (OpenZPyroFire.JetSmooth.cs): each new sprite gets its own birth time inside the time since the last
    /// emission, starts at the muzzle and aim of that moment (interpolated), and is placed where it has flown since: the stream starts AT the
    /// muzzle (before: the newest sprites were already one frame of flight, 0.62-1.25 m, out) and bends smoothly when the gunner turns</item>
    /// <item><see cref="JetRate"/> of today's sprites (each one covers ~2-4x more of the stream now), the light of each raised by
    /// 1 / JetRate (the HDR boost): the stream adds the same light as today, by day and at night</item>
    /// </list>
    /// Off (<see cref="On"/> false, live): today's jet exactly (the old emission loop, streak 0 in the vertex stream = the old shader path).
    /// Sticky licks on burning things, the burning ground, lights, sounds, damage and timing are not touched. View only.
    /// </summary>
    public static class OzPyroJetSmooth
    {
        /// <summary>The switch (default on). False = today's jet, at once.</summary>
        public static bool On = true;
        /// <summary>Checker 6 Dec: the streaks (the motion blur proper: streak, blended flipbook, fewer brighter sprites) follow the game's MOTION BLUR
        /// option (OzFxSmooth.On, default on) like every other effect smoothing of the game. With the option off
        /// the jet keeps only the sub-frame emission (base on the muzzle, smooth bend) at today's sprite count and light. False = streaks whatever
        /// the option says.</summary>
        public static bool FollowOption = true;
        /// <summary>True when jet sprites are drawn as streaks this frame (On, and the MOTION BLUR option unless FollowOption is false).</summary>
        public static bool StreakNow => On && (!FollowOption || OzFxSmooth.On);

        // ---- the streak (motion blur)
        /// <summary>Shutter = ShutterFrames x the frame time, kept between MinShutter and MaxShutter (s): at 60 fps 1/48 s (0.78 m at the jet's
        /// 37.5 m/s, more than its 0.62 m a frame), at 30 fps 1/36 s (1.04 m of its 1.25 m a frame; the next sprites, 0.13 m apart at birth,
        /// close the rest).</summary>
        public static float ShutterFrames = 1f, MinShutter = 1f / 48f, MaxShutter = 1f / 36f;
        /// <summary>Longest streak in sprite sizes and in metres.</summary>
        public static float StretchMaxSizes = 4f, StretchMaxM = 2f;
        /// <summary>Shader: the sprite is averaged at taps this share of its size apart along the streak, at most MaxTaps (1..16). Checker 6 Dec:
        /// 8 -> 11, so even the longest streak (StretchMaxSizes 4 sizes, a newborn sprite near the muzzle) keeps taps 0.4 of a size apart (with 8
        /// they were 0.57 apart: beads); only those small newborn sprites use more than 3-4 taps, so the cost hardly moves (cost.py: 3.86x -> 3.86x
        /// at 60 fps, 6.09x -> 6.16x at 30 fps).</summary>
        public static float TapSpacing = 0.4f;
        public static int MaxTaps = 11;
        /// <summary>Shader: the erosion noise pulled toward its middle by NoiseCalm x (1 - life) (0 = today's ragged edges everywhere), and the
        /// erosion band (today 0.46 wide) widened by EdgeSoft round the same middle: softer edges near the muzzle, ragged billows at the tip.</summary>
        public static float NoiseCalm = 0.35f, EdgeSoft = 0.25f;

        // ---- emission
        /// <summary>Share of today's jet sprites emitted (today 400 a second per jet at 1x). Their light is raised by 1 / JetRate.</summary>
        public static float JetRate = 0.7f;
        /// <summary>The first sprite's start ahead of the muzzle (m, today's 0.05).</summary>
        public static float MuzzleStart = 0.05f;
        /// <summary>Longest gap (s) between two emissions that still counts as one continuous stream (sub-frame placement between them).</summary>
        public static float ContinueGap = 0.1f;

        // ---- proof (the look hook reads these with `get`)
        /// <summary>Jet sprites emitted on this path since the start; jets that emitted in the last frame; jet sprites drawn as streaks in the
        /// last frame (all jets); sprites alive in the pool (jets + sticky licks); the longest streak (m) of the last frame; peak streaked
        /// sprites per emitting jet.</summary>
        public static int Emitted, JetsLast, StreakedLast, PoolAlive;
        public static float LongestStreakLast, PerJetLast, PeakPerJet;
        static int jetsThis, jetsStepped, streakedThis; static float longestThis;

        static readonly int SmoothId = Shader.PropertyToID("_OzJetSmooth");

        /// <summary>Seconds of travel the streak covers this frame (see ShutterFrames). The frame time is the game's effect shutter's
        /// (OzFxSmooth.FrameTimeOverride when a proof fixes it, else the unscaled frame time clamped 1/120 .. 1/30 s).</summary>
        public static float Shutter
        {
            get
            {
                float lo = Mathf.Max(0.001f, MinShutter), hi = Mathf.Max(lo, MaxShutter);
                float ft = OzFxSmooth.FrameTimeOverride > 0f ? OzFxSmooth.FrameTimeOverride : Mathf.Clamp(Time.unscaledDeltaTime, 1f / 120f, 1f / 30f);
                return Mathf.Clamp(ShutterFrames * ft, lo, hi);
            }
        }

        /// <summary>The streak length (m) of a jet sprite of this size, velocity and age: the way it flew during the shutter, never more than
        /// it has flown since its birth (the streak TRAILS the sprite: the shader draws it from the sprite back along its travel, so nothing is
        /// drawn behind the muzzle).</summary>
        public static float Streak(Vector3 v, float size, float shutter, float age)
        {
            float l = Mathf.Min(Mathf.Min(v.magnitude * Mathf.Clamp(age, 0f, shutter), Mathf.Max(0f, StretchMaxSizes) * size), Mathf.Max(0f, StretchMaxM));
            streakedThis++; if (l > longestThis) longestThis = l;
            return l;
        }

        /// <summary>OpenZPyroFire.EmitSmooth: one jet emitted n sprites this frame.</summary>
        public static void NoteJet(int n) { jetsThis++; Emitted += n; }

        /// <summary>OpenZPyroFlamePool.Step, first thing: publishes the last frame's counters and hands the shader its numbers.</summary>
        public static void BeginFrame(int alive)
        {
            // the streaks counted by the previous Step belong to the jets that emitted before it (jetsStepped)
            JetsLast = jetsStepped; StreakedLast = streakedThis; LongestStreakLast = longestThis; PoolAlive = alive;
            PerJetLast = jetsStepped > 0 ? streakedThis / (float)jetsStepped : 0f;
            if (PerJetLast > PeakPerJet) PeakPerJet = PerJetLast;
            jetsStepped = jetsThis; jetsThis = 0; streakedThis = 0; longestThis = 0f;
            if (alive > 0) Shader.SetGlobalVector(SmoothId, new Vector4(Mathf.Clamp01(NoiseCalm), Mathf.Max(0f, EdgeSoft), Mathf.Max(0.1f, TapSpacing), Mathf.Clamp(MaxTaps, 1, 16)));
        }
    }
}
