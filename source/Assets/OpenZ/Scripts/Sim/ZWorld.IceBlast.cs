using System;

namespace OpenZ.Sim
{


    /// <summary>
    /// A shell's blast (ProcessMissileDamage) that reaches a crossing slab's tile wears that
    /// slab once: damage x <see cref="IceBlastWearPerDamage"/>, at least <see cref="IceBlastWearMin"/>, at most <see cref="IceBlastWearMax"/>
    /// (IceFull 12000: three heavy blasts break a whole slab, one cracks it). The wear joins the vehicles' load in the next IceTick, so the
    /// stages, the path weights, the break (vehicles on it sink) and the healing work exactly as DV213 already does. Whole numbers, missile
    /// order, slab order, no random draw: deterministic. No slab (every other level, or DV213 off): returns at once, nothing changes.
    /// Switch <see cref="IceBlastWear"/>.
    ///
    /// 29 Nov, kit l10_polish_ice: CALM BLAST WEAR (switch <see cref="IceBlastCalm"/>, default on; off = the wear above exactly). The editor
    /// check of 29 Nov showed the wear above breaking a ford with nobody on it: a tank on the bank shooting at a pine 3 tiles from the ford
    /// reached slab tiles within its blast radius (40..80 px) and every blast took 5000 (the cap; every shell's damage x 40 is over it) from
    /// EVERY slab it reached, so three stray shells broke a whole slab and a fight near a ford shattered it. The owner's order was a local
    /// effect. With the switch on:
    ///   - a blast wears a slab only when its CENTRE (the shell's x, y) lies on one of that slab's own tiles: never a neighbour slab, never a
    ///     slab from the bank (so a unit's shots at a pine or a rock never wear the ice unless the shell lands on it);
    ///   - the wear per blast is small against the entry hits (light 4500 .. Mammoth 11000): damage x <see cref="IceBlastCalmPct"/> / 100,
    ///     at least <see cref="IceBlastCalmMin"/>, at most <see cref="IceBlastCalmMax"/> (light tank shell 2083 -> 312, medium 3333 -> 499,
    ///     heavy / Mammoth shell 2500 (each barrel) -> 375, howitzer 4166 -> 624, missile 8378 -> 900, thrown grenade 2203 -> 330); whole ice
    ///     (12000) needs 4 (missiles) to 12 (light tank shells) direct hits to become cracked (8500, stage 2) and 14 to 39 to break;
    ///   - the blasts of one tick never take a slab that is still above cracked (stage 0 or 1) below the cracked stage
    ///     (<see cref="IceBlastCalmFloor"/>): no blast breaks whole or hairline ice in one go, whatever its damage (Unit editor stats);
    ///   - a cracked or critical slab is worn by every blast on it as above and may break (a vehicle on it sinks: the on crack).
    /// The crack MARK the view draws at the blast point (View/OzL10IceBlast.cs, from the MissileExploded event) is not touched.
    /// The pending wear is in the rules fingerprint (ZWorld.Ice.cs IceFingerprint) with the switch on.
    ///
    /// <see cref="IceBlastArms"/> (default on; off = the calm wear above exactly; only with IceBlastCalm on). GRENADES AND ROCKETS wear the
    /// ice by their own size, in a fight as by the Ctrl order (it is the same blast), wherever their blast REACHES a slab:
    ///   - which blasts (<see cref="IceBlastArmsKind"/>): a thrown grenade (a robot squad's, a hero's, a fort defender's: ZMissile.grenade),
    ///     the grenades of a grenade crate that blows up (its debris, the crate's grenades): GRENADE <see cref="IceBlastGrenadeWear"/>;
    ///     a Tough's rocket (a Tough squad, an APC with Toughs aboard, a Tough driver's rocket from a hatch, DV87) and the mech's rocket
    ///     (type "medium": it fires rockets, not shells; check round of 6 Dec): ROCKET <see cref="IceBlastRocketWear"/>; the missile
    ///     launcher's and the missile cannon's missile: MISSILE <see cref="IceBlastMissileWear"/>.
    ///     Every other blast (tank and gun shells, the howitzer's, turret and map item debris, the Unit editor's blasts) keeps
    ///     the calm wear above exactly. A blast aimed at a shuttle up in the air is up there with it (ShuttleAirBlast): the calm wear as before.
    ///   - reach: every slab with a tile whose box lies within the blast's radius (at least 8 px) of the blast's centre wears, each slab once
    ///     a blast, by its nearest tile: wear = W x (4 r^2 - 3 d^2) / (4 r^2), d the distance from the centre to that tile's box (0 on the
    ///     slab): the full W on the slab, 25 % of W at the blast's edge (whole numbers, no square root). A blast whose radius does not touch a
    ///     slab does nothing to the ice.
    ///   - the rest unchanged: the wear joins the load in the next IceTick (IceBlastApply), the stages, the break, the sinking, the refreeze, the
    ///     heal; the calm floor stays (the blasts of one tick never take a whole or hairline slab below the cracked stage); the blast's harm to
    ///     units is not touched (this only reads the missile).
    ///   Numbers (IceFull 12000; V2 borders hairline 11000, cracked 8500, critical 6500; heal 10 a second): grenade 600 on the slab: hairline
    ///   after 2, cracked after 6, critical after 10, broken after 20; Tough rocket 900: 2 / 4 / 7 / 14; missile 1500: 1 / 3 / 4 / 8 (heal
    ///   not counted). A crack shows by the existing stages (OzL10IceView) and every blast on ice
    ///   still leaves its crack star (OzL10IceBlast).
    /// Deterministic: whole numbers, the missile's own fields, the attacker's type (GetAny: alive or in the rules' graveyard), slab order, no
    /// random draw; the state is the calm wear's pending array, already in the fingerprint. Counters below (checks, the look hook; never read).
    /// </summary>
    public sealed partial class ZWorld
    {
        public static bool IceBlastWear = true;
        public const int IceBlastWearPerDamage = 40, IceBlastWearMin = 600, IceBlastWearMax = 5000;
        /// <summary>29 Nov kit l10_polish_ice: calm blast wear (see the summary). Off = the wear of kit l10_owner28 exactly.</summary>
        public static bool IceBlastCalm = true;
        public const int IceBlastCalmPct = 15, IceBlastCalmMin = 150, IceBlastCalmMax = 900;
        /// <summary>Counter (checks): blasts that wore a slab.</summary>
        public int IceBlastHits;
        int[] iceBlastPend;
        readonly int[] iceBlastSeen = new int[16];

        /// <summary>6 Dec kit l10_ford_blast_wear: grenades and rockets wear every slab their blast reaches, by their own size (see the summary).
        /// Off = the calm wear of 29 Nov exactly.</summary>
        public static bool IceBlastArms = true;
        /// <summary>6 Dec: the wear of one grenade / Tough rocket / missile on the slab (at the blast's edge a quarter of it).</summary>
        public const int IceBlastGrenadeWear = 600, IceBlastRocketWear = 900, IceBlastMissileWear = 1500;
        /// <summary>6 Dec counters (checks, the look hook; never read by the rules): grenade / rocket / missile blasts that reached a slab, slabs
        /// reached by such a blast whose centre was off that slab (the new reach), the wear they added (before the floor), slab hits in all.</summary>
        public int IceBlastArmsGrenades, IceBlastArmsRockets, IceBlastArmsMissiles, IceBlastArmsEdge, IceBlastArmsSlabHits;
        public long IceBlastArmsWearSum;
        /// <summary>6 Dec: static mirrors of the counters above for the exe's look hook (`get ZWorld.IceArmsLook...`; the hook reads static
        /// fields only): written by the rules, NEVER read by them, not in the fingerprint; summed over every world of the session. LastSlab /
        /// LastStrength / LastStage: the slab id the last blast wear went to, its strength after that wear joined the load, its stage then.</summary>
        public static int IceArmsLookGrenades, IceArmsLookRockets, IceArmsLookMissiles, IceArmsLookSlabHits, IceArmsLookEdge, IceArmsLookWear,
                          IceArmsLookLastSlab = -1, IceArmsLookLastStrength = -1, IceArmsLookLastStage = -1;
        readonly int[] iceArmsD2 = new int[16];

        /// <summary>29 Nov: the calm wear of one direct blast of this damage (whole numbers; checks read it for the table).</summary>
        public static int IceBlastCalmWear(int damage) => damage <= 0 ? 0 : (int)Math.Min(IceBlastCalmMax, Math.Max(IceBlastCalmMin, (long)damage * IceBlastCalmPct / 100));

        /// <summary>29 Nov: the lowest strength the blasts of one tick may leave on a slab that is still above cracked (the cracked stage's lowest
        /// strength: V2 borders IceV2Critical + 1 = 6501; exe g's quarter borders IceFull / 4 = 3000).</summary>
        public static int IceBlastCalmFloor => IceRiskyV2 ? IceV2Critical + 1 : IceFull / 4;

        /// <summary>6 Dec: the kind of blast for the arms wear: 1 grenade, 2 Tough rocket, 3 missile, 0 any other (the calm wear).</summary>
        public int IceBlastArmsKind(ZMissile m)
        {
            if (m == null || m.nuke) return 0;
            if (m.grenade) return 1;                                                         // a thrown grenade (squad, hero, fort defender)
            if (m.driver) return 2;                                                          // DV87: a Tough driver's rocket from the hatch
            var a = m.attackerId >= 0 ? GetAny(m.attackerId) : null;
            if (a == null) return 0;
            if (m.debris) return a.Type == "grenades" ? 1 : 0;                               // a grenade crate's grenades going off; turret / map item debris: calm
            string t = a.Type;
            if (t == "tough") return 2;
            if (a.Kind == ZKind.Vehicle && t == "medium") return 2;                          // check round: the mech fires rockets too (two pods on screen, one rule missile)
            if (a.Kind == ZKind.Vehicle && t == "apc" && a.Drivers.Count > 0 && a.CrewWeaponType == "tough") return 2;   // an APC firing its Toughs' rockets
            if (t == "missile_launcher" || t == "missile_cannon") return 3;
            return 0;
        }

        /// <summary>6 Dec: the arms wear of one blast of `kind` on a slab at squared distance d2 (px) from its centre, radius r (px).</summary>
        public static int IceBlastArmsWear(int kind, int d2, int r)
        {
            int w = kind == 1 ? IceBlastGrenadeWear : kind == 2 ? IceBlastRocketWear : kind == 3 ? IceBlastMissileWear : 0;
            long rr = (long)r * r;
            if (w <= 0 || r <= 0 || d2 >= rr) return 0;
            return (int)((long)w * (4 * rr - 3L * d2) / (4 * rr));
        }

        void IceBlast(ZMissile m)
        {
            if (!IceBlastWear || iceSlabs.Count == 0 || m == null || m.damage <= 0) return;
            using var profile = ZRuleProf.ProfileTerrain(ZRuleProf.Ice);
            if (iceBlastPend == null || iceBlastPend.Length != iceSlabs.Count) iceBlastPend = new int[iceSlabs.Count];
            if (IceBlastCalm)
            {
                if (IceBlastArms && IceBlastArmsReach(m)) return;   // 6 Dec kit l10_ford_blast_wear: a grenade or rocket (handled there)
                // 29 Nov: only the slab under the blast's centre
                int cs = IceSlabIndex(m.x >> 4, m.y >> 4);
                if (cs < 0 || iceSlabs[cs].Broken) return;
                iceBlastPend[cs] = (int)Math.Min(int.MaxValue / 2, (long)iceBlastPend[cs] + IceBlastCalmWear(m.damage));
                IceBlastHits++;
                return;
            }
            int r = Math.Max(m.radius, 8);                                                    // at least 1 m
            int tx0 = (m.x - r) >> 4, ty0 = (m.y - r) >> 4, tx1 = (m.x + r) >> 4, ty1 = (m.y + r) >> 4, seen = 0;
            int wear = Math.Min(IceBlastWearMax, Math.Max(IceBlastWearMin, m.damage * IceBlastWearPerDamage));
            for (int ty = ty0; ty <= ty1; ty++)
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    int s = IceSlabIndex(tx, ty);
                    if (s < 0 || iceSlabs[s].Broken) continue;
                    int dx = Math.Max(0, Math.Abs(m.x - (tx * 16 + 8)) - 8), dy = Math.Max(0, Math.Abs(m.y - (ty * 16 + 8)) - 8);
                    if (dx * dx + dy * dy > r * r) continue;
                    bool dup = false; for (int q = 0; q < seen; q++) if (iceBlastSeen[q] == s) { dup = true; break; }
                    if (dup) continue;
                    if (seen < iceBlastSeen.Length) iceBlastSeen[seen++] = s;
                    iceBlastPend[s] += wear;
                }
            if (seen > 0) IceBlastHits++;
        }

        /// <summary>6 Dec kit l10_ford_blast_wear: a grenade / rocket / missile blast wears every unbroken slab its radius reaches (by the nearest
        /// tile of each). True: the blast was of such a kind (handled here, whether it reached a slab or not); false: any other blast, or one
        /// aimed at a shuttle in the air (the calm wear as before).</summary>
        bool IceBlastArmsReach(ZMissile m)
        {
            int kind = IceBlastArmsKind(m);
            if (kind == 0) return false;
            if (shuttlesMade > 0 && m.targetId >= 0) { var t = GetAny(m.targetId); if (t != null && t.IsShuttle && t.ShuttleAirborne) return false; }   // up in the air with the ship
            int r = Math.Max(m.radius, 8);
            int tx0 = (m.x - r) >> 4, ty0 = (m.y - r) >> 4, tx1 = (m.x + r) >> 4, ty1 = (m.y + r) >> 4, seen = 0;
            for (int ty = ty0; ty <= ty1; ty++)
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    int s = IceSlabIndex(tx, ty);
                    if (s < 0 || iceSlabs[s].Broken) continue;
                    int dx = Math.Max(0, Math.Abs(m.x - (tx * 16 + 8)) - 8), dy = Math.Max(0, Math.Abs(m.y - (ty * 16 + 8)) - 8), d2 = dx * dx + dy * dy;
                    if (d2 >= r * r) continue;
                    int q = 0; while (q < seen && iceBlastSeen[q] != s) q++;
                    if (q < seen) { if (d2 < iceArmsD2[q]) iceArmsD2[q] = d2; continue; }
                    if (seen >= iceBlastSeen.Length) continue;
                    iceBlastSeen[seen] = s; iceArmsD2[seen] = d2; seen++;
                }
            if (seen == 0) return true;
            for (int q = 0; q < seen; q++)
            {
                int s = iceBlastSeen[q], w = IceBlastArmsWear(kind, iceArmsD2[q], r);
                if (w <= 0) continue;
                iceBlastPend[s] = (int)Math.Min(int.MaxValue / 2, (long)iceBlastPend[s] + w);
                IceBlastArmsSlabHits++; IceBlastArmsWearSum += w; IceArmsLookSlabHits++; IceArmsLookWear = (int)Math.Min(int.MaxValue, (long)IceArmsLookWear + w);
                if (iceArmsD2[q] > 0) { IceBlastArmsEdge++; IceArmsLookEdge++; }
            }
            IceBlastHits++;
            if (kind == 1) { IceBlastArmsGrenades++; IceArmsLookGrenades++; } else if (kind == 2) { IceBlastArmsRockets++; IceArmsLookRockets++; } else { IceBlastArmsMissiles++; IceArmsLookMissiles++; }
            return true;
        }

        /// <summary>IceTick, after the wear is cleared: the blasts since the last tick join the load.</summary>
        void IceBlastApply()
        {
            IceFordBurnApply();   /* 1.6 kit l10_ford_burn: the Pyros' flame wear joins the load first (Sim/ZWorld.IceFordAttack.cs) */
            if (iceBlastPend == null || iceBlastPend.Length != iceSlabs.Count) return;
            for (int k = 0; k < iceBlastPend.Length; k++)
            {
                if (iceBlastPend[k] <= 0) continue;
                var sl = iceSlabs[k];
                if (!sl.Broken)
                {
                    int add = iceBlastPend[k];
                    if (IceBlastCalm && IceStageOf(sl.Strength) < 2) add = Math.Min(add, Math.Max(0, sl.Strength - IceBlastCalmFloor));   // 29 Nov: never below cracked in one go
                    sl.Wear += add;
                    if (IceBlastArms) { IceArmsLookLastSlab = sl.Id; IceArmsLookLastStrength = Math.Max(0, sl.Strength - sl.Wear); IceArmsLookLastStage = IceStageOf(IceArmsLookLastStrength); }   // 6 Dec: the look hook's mirror (never read by the rules)
                }
                iceBlastPend[k] = 0;
            }
        }

        /// <summary>29 Nov (IceBlastCalm): the pending blast wear for the rules fingerprint (ZWorld.Ice.cs IceFingerprint).</summary>
        ulong IceBlastFingerprint(ulong h)
        {
            if (!IceBlastCalm || iceBlastPend == null) return h;
            h = PerfMix(h, iceBlastPend.Length);
            for (int k = 0; k < iceBlastPend.Length; k++) h = PerfMix(h, iceBlastPend[k]);
            return h;
        }
    }
}
