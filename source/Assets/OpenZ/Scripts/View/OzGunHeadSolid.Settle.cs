// OpenZ (GPL-3.0) - 1.6, kit fx16_gun_head_solid_fix5 (tracker N93 round 6: on a ford slab the gatling head leans on its ring and barrel end with
// its big box hanging over the ice; the howitzer balances on one rounded block: valid hull faces, but tall, tippy poses). View only.
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// <para><b>The settled pose</b> (<see cref="SettledOn"/>): of the stable faces of the (body's) hull, the one with the LOWEST centre of mass (least
    /// potential energy: where a heavy piece that bounced and rocked ends). Never a thin one: the centre must stand inside the face by at least
    /// <see cref="MinTipDeg"/> of tip angle (atan(margin / centre height)); never one more than <see cref="MaxCentreK"/> x the lowest firm one's
    /// centre height. Faces within <see cref="TieK"/> of the lowest are ties: of those the larger supports (at least <see cref="TieAreaK"/> of the
    /// largest), then the seed. Variety otherwise only by the turn about the vertical. This replaces the side-first draw (PreferSide) on this path.</para>
    /// <para><b>The bed-in</b> (<see cref="BedIn"/>, the cut types only: <see cref="BodyTypes"/>): a heavy head digs its ring and barrel end in. In
    /// that pose it may lean up to <see cref="BedLeanMaxDeg"/> (steps of <see cref="BedLeanStepDeg"/>, <see cref="BedDirs"/> ways round) and press
    /// <see cref="BedDigM"/> of its body into the ground; the lean whose body touches the ground over the most 10 cm cells seen from above wins, if
    /// its centre of mass stays inside what touches by MinMargin and it touches at least <see cref="BedGainK"/> x as many cells as the pose without
    /// it. The tip-over on uneven ground counts what lies within that dig as touching. The settle's rock and bounce end in exactly this pose
    /// (OzGunHeadRest.Final), and the watch keeps the dig.</para>
    /// </summary>
    public static partial class OzGunHeadSolid
    {
        public static bool SettledOn = true;
        public static float MaxCentreK = 1.25f, MinTipDeg = 6f, TieK = 0.04f, TieAreaK = 0.85f;
        public static bool BedIn = true;
        public static float BedLeanMaxDeg = 12f, BedLeanStepDeg = 3f, BedDigM = 0.15f, BedNearM = 0.10f, BedCellM = 0.10f, BedGainK = 1.15f;
        public static int BedDirs = 12, BedScoreN = 1500;
        /// <summary>Counters (look / log): settled picks, bed-ins taken.</summary>
        public static int SettledPicks, BedIns;
        /// <summary>The dig counted as touching by the tip-over while a plan is made (0 otherwise).</summary>
        static float planDig;

        /// <summary>The settled face of `good` (null = none stable: the draw before this kit decides); `firm` = the firm faces within MaxCentreK.</summary>
        static Hull.Facet SettledFace(List<Hull.Facet> good, out int firm)
        {
            firm = 0;
            var ok = new List<Hull.Facet>(); foreach (var f in good) if (f.margin >= MinMargin && f.h > 1e-4f) ok.Add(f);
            if (ok.Count == 0) return null;
            var fl = new List<Hull.Facet>(); foreach (var f in ok) if (Mathf.Atan2(f.margin, f.h) * Mathf.Rad2Deg >= MinTipDeg) fl.Add(f);
            if (fl.Count == 0) fl = ok;
            float hmin = float.MaxValue; foreach (var f in fl) hmin = Mathf.Min(hmin, f.h);
            var tie = new List<Hull.Facet>(); float amax = 0f;
            foreach (var f in fl)
            {
                if (f.h <= hmin * MaxCentreK) firm++;
                if (f.h <= hmin * (1f + TieK)) { tie.Add(f); amax = Mathf.Max(amax, f.area); }
            }
            var pick = new List<Hull.Facet>(); foreach (var f in tie) if (f.area >= amax * TieAreaK) pick.Add(f);
            SettledPicks++;
            return pick[Random.Range(0, pick.Count)];
        }

        static readonly HashSet<long> bedCells = new HashSet<long>();
        static readonly List<Vector2> bedTouch = new List<Vector2>();

        /// <summary>The bed-in lean (applied after the face-down turn q0, before the turn about the vertical) and its angle (0 = none).</summary>
        static Quaternion BedInLean(Vector3[] hp, List<(Solid s, Matrix4x4 m)> parts, Quaternion inv, Vector3 pp, bool useBody, Vector3 com, Quaternion q0, out float leanDeg)
        {
            leanDeg = 0f;
            int total = 0; foreach (var (s, M) in parts) { var rv = RestVerts(s, useBody); if (rv != null) total += rv.Length; }
            if (total == 0 || hp == null || hp.Length < 3) return Quaternion.identity;
            int stride = Mathf.Max(1, (total + BedScoreN - 1) / BedScoreN), k = 0;
            var sv = new List<Vector3>(total / stride + 4);
            foreach (var (s, M) in parts) { var rv = RestVerts(s, useBody); if (rv == null) continue; foreach (var v in rv) if (k++ % stride == 0) sv.Add(inv * (M.MultiplyPoint3x4(v) - pp)); }
            int s0 = BedScore(hp, sv, com, q0, 0f), best = s0; var bestL = Quaternion.identity; float bestDeg = 0f;
            for (int d = 0; d < BedDirs; d++)
            {
                float az = 2f * Mathf.PI * d / BedDirs; var ax = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                for (float t = BedLeanStepDeg; t <= BedLeanMaxDeg + 1e-3f; t += BedLeanStepDeg)
                {
                    var L = Quaternion.AngleAxis(t, ax); int sc = BedScore(hp, sv, com, L * q0, BedDigM);
                    if (sc > best) { best = sc; bestL = L; bestDeg = t; }
                }
            }
            if (bestDeg <= 0f || best < s0 * BedGainK) return Quaternion.identity;
            leanDeg = bestDeg; BedIns++;
            return bestL;
        }

        /// <summary>On flat ground, the deepest hull point `dig` in: -1 when the centre is not inside what touches (hull points within the dig +
        /// ContactBand) by MinMargin, else the 10 cm cells (seen from above) holding a body vertex within BedNearM of the ground.</summary>
        static int BedScore(Vector3[] hp, List<Vector3> sv, Vector3 com, Quaternion q, float dig)
        {
            float low = float.MaxValue; foreach (var p in hp) low = Mathf.Min(low, (q * p).y);
            bedTouch.Clear();
            foreach (var p in hp) { var w = q * p; if (w.y - low < ContactBand + dig) bedTouch.Add(new Vector2(w.x, w.z)); }
            var c = q * com; var h2 = Hull2(bedTouch);
            if (h2.Count < 3) return -1;
            float dmin = float.MaxValue; var cc = new Vector2(c.x, c.z);
            for (int i = 0; i < h2.Count; i++)
            {
                var a = h2[i]; var e = h2[(i + 1) % h2.Count] - a; float l = e.magnitude; if (l < 1e-6f) continue;
                dmin = Mathf.Min(dmin, (e.x * (cc.y - a.y) - e.y * (cc.x - a.x)) / l);
            }
            if (dmin < MinMargin) return -1;
            bedCells.Clear();
            foreach (var p in sv)
            {
                var w = q * p; if (w.y - low >= BedNearM + dig) continue;
                long cx = Mathf.FloorToInt(w.x / BedCellM), cz = Mathf.FloorToInt(w.z / BedCellM);
                bedCells.Add(cx * 1000003L + cz);
            }
            return bedCells.Count;
        }

        /// <summary>The rest line's words for the pose.</summary>
        static string SettleWords(RestPlan plan) =>
            plan.settled ? $"settled pose: centre {plan.centreH:F2} m over its face (lowest of {plan.firm} firm), bed-in lean {plan.lean:F0} deg, dug {plan.dig:F2} m; "
                         : "pose: the draw before kit fix5; ";
    }
}
