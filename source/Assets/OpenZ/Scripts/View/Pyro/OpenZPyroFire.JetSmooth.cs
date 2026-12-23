using UnityEngine;

namespace OpenZ
{
    /// <summary>fx16_pyro_flame_smooth: the jet's emission with sub-frame placement (OzPyroJetSmooth.On; the old loop in StepJets otherwise).
    /// Every jet of the flame pool comes here: Pyros on foot (CombatView), a Pyro firing from a tank's / APC's open hatch (HatchShot), a
    /// flame at a ford (the ford burn's Ctrl attack goes through the same Cue) and the dragon's breath (j.mouth).</summary>
    public sealed partial class OpenZPyroFire
    {
        /// <summary>`emit` = the sprites today's accumulator gives this frame (400 a second per jet at 1x, at most 12 a frame, less when the
        /// pool is filling). JetRate of them are made; each one is born at its own moment inside the time since this jet's last emission
        /// (`span`), at the muzzle and aim of that moment (interpolated between then and now), and placed where it has flown since. The
        /// pool's Step that follows in this frame moves every sprite by v dt and ages it dt, so a sprite is spawned dt behind that place with
        /// its age dt short of its real age; its splash distance gets the same dt of flight added (measured from its spawn point).</summary>
        void EmitSmooth(Jet j, int emit, float dt, float now, float speed, float life, float sideMax, Vector3 perp, float fa, float fe, float splashAt)
        {
            float rate = OzPyroJetSmooth.StreakNow ? Mathf.Clamp(OzPyroJetSmooth.JetRate, 0.05f, 1f) : 1f;                                                                                  
            j.sAcc += emit * rate;
            int n = Mathf.FloorToInt(j.sAcc); j.sAcc -= n;
            if (n <= 0) return;                                                                 // the interval runs on: the next emission covers it
            bool cont = j.sLast >= 0f && now - j.sLast <= OzPyroJetSmooth.ContinueGap && now > j.sLast;
            float span = cont ? Mathf.Min(Mathf.Max(now - j.sLast, dt), 1f / 30f) : Mathf.Min(dt, 1f / 30f);
            Vector3 at0 = cont ? j.sAt : j.at, dir0 = cont ? j.sDir : j.dir;
            if (dir0.sqrMagnitude < 0.5f) dir0 = j.dir;
            float boost = 1f / rate - 1f;                                                       // the same light per metre of stream as today
            float start = OzPyroJetSmooth.MuzzleStart;
            // Keep the handheld stream continuous during an aim sweep. Store
            // the change in birth direction and the travel of the nozzle.
            // These are only used by display streaks, never by the flight.
            bool hand = j.mouth == null && !j.hatch && j.shooter && !OzFpsView.Viewed(j.shooter);
            float inv = hand && cont && span > .0001f ? 1f/span : 0f;
            Vector3 turning = (dir0 - j.dir) * (speed * inv);
            Vector3 sliding = Vector3.ClampMagnitude((at0 - j.at) * inv, speed * .7f);
            int made = 0;
            for (int i = 0; i < n; i++)
            {
                float f = (i + Rand()) / n;                                                     // 0 = born now, 1 = born at the last emission
                float ago = f * span;
                var mz = Vector3.LerpUnclamped(j.at, at0, f);
                var d = Vector3.Slerp(j.dir, dir0, f);
                if (d.sqrMagnitude < 1e-6f) d = j.dir; else d.Normalize();
                var pp = new Vector3(d.z, 0f, -d.x); pp = pp.sqrMagnitude < 1e-4f ? perp : pp.normalized;
                float side = (Rand() - 0.5f) * 2f * sideMax;
                var v = d * speed + pp * side + Vector3.up * ((Rand() - 0.5f) * 1.1f);
                var p = mz + d * start + v * (ago - dt);                                        // after this frame's Step: mz + d start + v ago
                float splash = Mathf.Max(0.3f, splashAt + v.magnitude * (dt - ago));
                if (pool.Spawn(p, v, life, 0.44f + Rand() * 0.14f, fa, fe, boost, -1f, 0f, null, Rand(), Rand(), Rand(), splash, j.arcH, j.over))
                {
                    pool.AgeLast(ago - dt);
                    if (hand)
                    {
                        // Adjacent parcels swell together and carry that shape
                        // downrange. Do not reroll the shape on every frame.
                        float clock = now - ago;
                        float pulse = .20f*Mathf.Sin(38f*clock+j.phase) + .11f*Mathf.Sin(73f*clock-j.phase);
                        pool.StreamLast(turning, sliding, pulse);
                    }
                    made++;
                }
            }
            j.sAt = j.at; j.sDir = j.dir; j.sLast = now;
            OzPyroJetSmooth.NoteJet(made);
        }
    }
}
