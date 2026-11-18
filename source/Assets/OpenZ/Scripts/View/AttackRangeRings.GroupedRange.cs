// OpenZ (GPL-3.0) - version 1.6, kit ui16_grouped_range: one range outline for a selected group (OPTIONS > GAME > GROUPED RANGE).
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// 1.6 kit ui16_grouped_range: OPTIONS GROUPED RANGE ON (the default, UI/OzGroupedRangeOption.cs): a selection of two or more units draws
    /// ONE outline, the outer edge of all its range rings together; the dots that lie inside another ring of the selection are not drawn.
    /// Before this row only rings of the same unit type hid each other's dots (Covered), so a mixed group showed every type's ring whole,
    /// criss-crossing; with ON the rings of all the selected units of one team join, whatever their type and range. Rings of different teams
    /// never join (their own colours). A gun's ring keeps the old rule (it joins only rings of its own gun type, with its blind sectors and grey
    /// dots as before); the gun being placed keeps its own ring; one ring alone is the ring it always was: same dots, spacing, size, colour,
    /// crawl, burst, hold and fade. OFF: Build asks the old per-dot test (Covered) exactly as before and nothing here runs.
    /// <para>How (and why it is cheaper): the old test asks every dot of every ring against every ring each frame and every ring's full mesh is
    /// built and drawn, hidden dots included. With ON, OzRingUnion works out, for every ring, the arcs that lie outside all the others (analytic
    /// circle cuts on a grid; only when the rings changed or moved, see below); a dot asks Visible (a look-up in a few arcs); a ring wholly
    /// inside the outline is neither built nor drawn; a hidden dot of a unit ring is folded to a point without its shape work.</para>
    /// <para>When it is worked out: at once when the rings change (a new selection, a ring added / dropped / its type, team or kind changed, the
    /// row switched on) and every frame while a ring's radius changes (the 0.38 s burst, a high-ground range step); when a ring's middle moved
    /// more than unionMove (0.1 m): every frame below unionBigCount rings, at most 10 times a second from there on; else never. Rings fading
    /// out after leaving the selection take part. No allocations after the first frames (arrays grow with the ring count only). View only:
    /// reads the rings, writes nothing into the rules.</para>
    /// </summary>
    public partial class AttackRangeRings
    {
        [Header("Grouped range (OPTIONS > GAME > GROUPED RANGE)")]
        [Tooltip("The outline is worked out again when a ring's middle moved this far (m)")]
        public float unionMove = 0.1f;
        [Tooltip("From this many rings on, a move works the outline out at most 10 times a second (a new selection and the burst: at once)")]
        public int unionBigCount = 64;
        const float UnionEvery = 0.1f;

        readonly OzRingUnion union = new OzRingUnion();
        Ring[] unionRefs = new Ring[0];
        int[] unionKeys = new int[0];
        readonly List<string> unionKeyType = new List<string>();
        readonly List<Team> unionKeyTeam = new List<Team>();
        float unionAt = -10f;
        bool grouped;                                                                                          // this frame: GROUPED RANGE is ON (read once per frame in UnionSolve)

        /// <summary>How often the outline was worked out since the start (the check's read-out).</summary>
        public int ProofUnionSolves { get; private set; }
        /// <summary>Rings of the selection now: shown (some dots drawn) and hidden whole (inside the outline).</summary>
        public void ProofUnion(out int shown, out int hidden)
        {
            shown = 0; hidden = 0;
            foreach (var r in rings) if (UnionHidden(r)) hidden++; else shown++;
        }

        /// <summary>LateUpdate, after Timing (curR, centre of every ring set), before Draw.</summary>
        void UnionSolve(float now)
        {
            int n = rings.Count;
            grouped = OzGroupedRangeOption.On;
            if (!unionSameType || !grouped || n == 0)
            {   // GROUPED RANGE OFF (or unionSameType off, or no ring): no outline; Build asks Covered as before
                if (union.Count != 0) union.Begin(0);
                for (int i = 0; i < n; i++) rings[i].ui = -1;
                return;
            }
            if (unionKeys.Length < n) { int c = Mathf.NextPowerOfTwo(Mathf.Max(16, n)); unionKeys = new int[c]; System.Array.Resize(ref unionRefs, c); }
            unionKeyType.Clear(); unionKeyTeam.Clear();
            bool changed = n != union.Count, radius = false, moved = false;
            float mv = unionMove * unionMove;
            for (int i = 0; i < n; i++)
            {
                var r = rings[i];
                int k = UnionKey(r); unionKeys[i] = k;
                if (changed) continue;
                if (!ReferenceEquals(unionRefs[i], r) || r.ui != i || union.Key(i) != k) { changed = true; continue; }
                if (Mathf.Abs(r.curR - union.R(i)) > 0.01f) radius = true;
                float dx = r.center.x - union.X(i), dz = r.center.z - union.Z(i);
                if (dx * dx + dz * dz > mv) moved = true;
            }
            bool due = now - unionAt >= UnionEvery || now < unionAt;                                          // (a clock jump back: at once)
            if (!changed && !radius && !(moved && (n < unionBigCount || due))) return;
            union.Begin(n);
            for (int i = 0; i < n; i++)
            {
                var r = rings[i];
                union.Set(i, r.center.x, r.center.z, r.curR, unionKeys[i]);
                r.ui = i; unionRefs[i] = r;
            }
            unionWatch.Restart();
            union.Solve();
            unionWatch.Stop();
            unionAt = now; ProofUnionSolves++;
            if (changed && n >= 2) unionLogNew++;                                                              // ring set changes (new selections) since the last line
            if (changed && n >= 2 && (now >= unionLogAt || now < unionLogAt - UnionLogEvery - 8f))
            {   // the first new selection, then at most one line a minute
                unionLogAt = now + UnionLogEvery;
                int shown = 0, hid = 0;
                for (int i = 0; i < n; i++) if (union.State(i) == OzRingUnion.Hidden) hid++; else shown++;
                Debug.Log("[OpenZ rings] grouped range: " + n + " rings, " + shown + " shown, " + hid + " hidden inside the outline; worked out in "
                          + (unionWatch.Elapsed.TotalMilliseconds * 1000.0).ToString("0") + " us (" + union.PairTests + " ring pairs, " + union.ArcPairs + " cuts); "
                          + unionLogNew + " ring set change(s) since the last line");
                unionLogNew = 0;
            }
        }
        readonly System.Diagnostics.Stopwatch unionWatch = new System.Diagnostics.Stopwatch();
        float unionLogAt = -10f;
        int unionLogNew;
        /// <summary>The grouped range line is written at most once in this many seconds (unscaled).</summary>
        const float UnionLogEvery = 60f;

        /// <summary>The group a ring joins: a unit ring, its team; a gun's ring, its gun type and team (the old rule).</summary>
        int UnionKey(Ring r)
        {
            if (r.units.Count > 0 && r.units[0] != null) r.gun = r.units[0].Kind == ZKind.Cannon;                   // a ring's units are of one type (Rebuild); a fading ring keeps what it was
            if (!r.gun) return (int)r.team;                                                                    // Team: 0..2, below the type keys
            for (int k = 0; k < unionKeyType.Count; k++)
                if (unionKeyTeam[k] == r.team && string.Equals(unionKeyType[k], r.type)) return 16 + k;
            unionKeyType.Add(r.type); unionKeyTeam.Add(r.team);
            return 16 + unionKeyType.Count - 1;
        }

        bool UnionPlaced(Ring r) => r.ui >= 0 && r.ui < union.Count && ReferenceEquals(unionRefs[r.ui], r);

        /// <summary>The ring lies wholly inside the selection's outline: nothing of it is drawn (Draw). Always false with GROUPED RANGE OFF.</summary>
        bool UnionHidden(Ring r) => grouped && unionSameType && UnionPlaced(r) && union.State(r.ui) == OzRingUnion.Hidden;

        /// <summary>The ring's dot at angle ang (rad) lies inside another ring of the outline.</summary>
        bool UnionCut(Ring r, float ang) => UnionPlaced(r) && !union.Visible(r.ui, ang);

        /// <summary>Build's test for one dot (angle ang, place p): GROUPED RANGE ON, the outline's arcs; OFF, the old Covered, as before.</summary>
        bool DotCut(Ring r, float ang, Vector3 p) => unionSameType && (grouped ? UnionCut(r, ang) : Covered(r, p));

        // ------------------------------------------------------------------ the counted check's hook (Editor/OzV16GroupedRangeCheck.cs)
        /// <summary>One ring of the check's hand-set scene: middle (m), range (px, as ZObject.RingRadius), type, team, a gun's ring or not.</summary>
        public struct ProofRingSpec
        {
            public float x, z; public int radiusPx; public string type; public Team team; public bool gun;
            public ProofRingSpec(float x, float z, int radiusPx, string type, Team team, bool gun = false)
            { this.x = x; this.z = z; this.radiusPx = radiusPx; this.type = type; this.team = team; this.gun = gun; }
        }

        /// <summary>The counted check: lays the hand-set rings (settled: full radius, full strength) in place of the selection's rings for this
        /// one call, works the outline out as LateUpdate does (GROUPED RANGE as it is saved now) and asks every dot what Draw and Build ask
        /// (dot d at angle d x 2 PI / n, the crawl at 0): hidden whole, or cut. Per ring: the dots drawn, its dots in all and whether it was
        /// hidden whole; the answer of every dot (true = drawn; ring by ring, dot by dot) when a list is given. The selection's own rings are put
        /// back untouched (their outline is worked out again the next frame). Runs on the level's rings object, else on a hidden one made for
        /// the call. Returns the dots drawn.</summary>
        public static int ProofDots(ProofRingSpec[] set, int[] shownPerRing, int[] dotsPerRing, bool[] hiddenWhole, List<bool> drawn)
        {
            var keepI = I; var z = I; GameObject temp = null;
            if (!z) { temp = new GameObject("OZ_GroupedRangeCheck") { hideFlags = HideFlags.HideAndDontSave }; z = temp.AddComponent<AttackRangeRings>(); }
            try { return z.ProofDotsHere(set, shownPerRing, dotsPerRing, hiddenWhole, drawn); }
            finally { if (temp) { DestroyImmediate(temp); I = keepI; } }
        }

        int ProofDotsHere(ProofRingSpec[] set, int[] shownPerRing, int[] dotsPerRing, bool[] hiddenWhole, List<bool> drawn)
        {
            var keep = new List<Ring>(rings); var made = new List<Ring>();
            float now = Time.unscaledTime; int all = 0;
            rings.Clear();
            try
            {
                foreach (var s in set)
                {
                    var r = new Ring();
                    Begin(r, s.type, s.team, s.radiusPx, now - (expandTime + holdTime));                           // the one set-up of every ring; settled
                    r.gun = s.gun; r.center = new Vector3(s.x, 0f, s.z); r.curR = r.radius; r.a = alpha; r.live = true;
                    rings.Add(r); made.Add(r);
                }
                UnionSolve(now);
                for (int i = 0; i < made.Count; i++)
                {
                    var r = made[i]; bool whole = UnionHidden(r); int cnt = 0;
                    float step = 2f * Mathf.PI / Mathf.Max(1, r.n);
                    for (int d = 0; d < r.n; d++)
                    {
                        float ang = d * step;
                        var p = r.center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r.curR;
                        bool cut = whole || DotCut(r, ang, p);
                        if (!cut) cnt++;
                        if (drawn != null) drawn.Add(!cut);
                    }
                    if (shownPerRing != null && i < shownPerRing.Length) shownPerRing[i] = cnt;
                    if (dotsPerRing != null && i < dotsPerRing.Length) dotsPerRing[i] = r.n;
                    if (hiddenWhole != null && i < hiddenWhole.Length) hiddenWhole[i] = whole;
                    all += cnt;
                }
                return all;
            }
            finally
            {
                foreach (var r in made) if (r.mesh) DestroyImmediate(r.mesh);
                rings.Clear(); rings.AddRange(keep);
                union.Begin(0);                                                                               // the selection's own outline: worked out again the next frame
            }
        }
    }
}
