using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// 1.6 kit ue16_snowset_explosions (View/OzUeSnowset.cs): the four winter test explosions exp_v3_snowset_1..4 of the Unit editor.
    /// Unlike the seven, the fire and smoke of each is ONE simulated body (View/OzSnowsetBody.cs: a baked gas simulation played as a
    /// relit flipbook with motion vectors), not a heap of puffs. Round the body, on the game's own channels and five of the set's:
    /// the flash in its stages (white-out of the neighbourhood by a white-hot blast light, an opaque white-yellow dome that shrinks,
    /// dark debris specks over it, a pink-white haze), debris needles, STARBURST's star of needles rooted in its centre, thrown
    /// pieces on grey-white trails, white specks of falling snow, the flame that stays (tongues in front of the smoke's foot, burning
    /// on after the column has gone, with its flickering light), embers, the scorch (on the Arctic floor level 10's snow mark and
    /// hollow), the fringe of thrown snow on the ground (a ground card of its own simulation, from 0.8 s), the cloud's soft shadow,
    /// blast lights that follow the body's fire, the camera kick. Every beat and every visible action has its sound from the game's
    /// own library. The seven of OzUeBlastFx.Types.cs, their channels, shader and flipbooks are not touched.
    /// Second round (critics, 7 Dec): flash stages, rooted needles, real staying flame, fringe as thrown snow, BILLOW's snow answer.
    /// </summary>
    public sealed partial class OzUeBlastFx
    {
        OzSnowsetBody snowBody, snowFringe, snowShade;
        readonly List<OzSnowsetBody> snowMore = new List<OzSnowsetBody>(4);
        float sc0, sc1, sc2, sc3, snowEnd = 6f, fringeScale; bool sf0, sf1, sfFringe; Vector3 footAt;
        const float Cos55 = 0.5736f, FringeAt = 0.8f, FlameOn = 9f, SkirtAt = 0.9f;
        /// <summary>STARBURST's cluster of small fire heads (lead, 8 Dec): BudCount small cards that play MUSHROOM's simulated fire from BudBook0 s at BudRate x
        /// for BudDur s each (blazing, then crusting dark), about a quarter of the star's width (BudScale x the baked size), started 0.03 to 0.12 s apart from
        /// BudFirst s, in the middle and up to one side; the dust column's own smooth ball is dimmed to BudMainFire under them.</summary>
        public static float BudDur = 0.6f, BudBook0 = 0.2f, BudRate = 3.0f, BudScale = 0.27f, BudMainFire = 0.2f, BudFirst = 0.33f; public static int BudCount = 7;
        const int BudMax = 8;
        readonly OzSnowsetBody[] budCard = new OzSnowsetBody[BudMax]; readonly Vector3[] budAt = new Vector3[BudMax]; readonly float[] budT0 = new float[BudMax], budScale = new float[BudMax]; readonly bool[] budDone = new bool[BudMax]; int budN;
        static readonly float[] BudSide = { 0f, 1.9f, -1.6f, 2.8f, 0.9f, -0.6f, 3.4f, -2.4f }, BudUp = { 0.1f, 1.2f, 0.6f, 2.7f, 3.6f, 2.2f, 1.5f, 1.8f };
        // the soot's and the thrown earth's own colour as the game's colours are written (sRGB: Material.SetColor turns them linear; soot = linear 0.06, 0.052, 0.048)
        static readonly Color SnowSoot = new Color(0.272f, 0.253f, 0.243f), SnowEarth = new Color(0.42f, 0.39f, 0.36f), WhiteHot = new Color(1f, 0.95f, 0.85f), HotPink = new Color(1f, 0.55f, 0.36f),
            DomeWhite = new Color(1f, 0.98f, 0.88f), HotOrange = new Color(1f, 0.42f, 0.14f);

        /// <summary>While a winter tile is aimed: its flipbook, the fringe's and the set's channels are made ready before the first drop.</summary>
        public static void SnowWarm(int type)
        {
            if (!OzUeSnowset.IsType(type)) return;
            var z = OpenZFxPlayer.I;
            if (!z || !z.isActiveAndEnabled) return;
            OzSnowsetBody.Warm(type - OzUeSnowset.First);
            if (type == OzUeSnowset.Starburst) OzSnowsetBody.Warm(0);                                     // its small fire heads play MUSHROOM's fire
            OzSnowsetBody.Warm(OzSnowsetBody.Fringe);
            SnowChannels(z);
        }

        /// <summary>The five channels of the set: dark debris needles (drawn over the flash dome), white specks of falling snow, the
        /// flash dome (an additive disc that fades softly into the ground: no straight cut where its card meets the snow), the
        /// rooted needles of STARBURST (long additive streaks that barely move), the fire's halo (a soft glow without a white core).</summary>
        public static FxChannelDef[] SnowDefs()
        {
            var needle = new FxChannelDef { name = "ues_needle", shape = FxShape.Streak, capacity = 400, queue = 3045, opaqueness = 1f, tint = Color.white, intensity = 1f, lit = 1f, wrap = 0.4f,
                squareness = 0.3f, stretch = true, lengthScale = 12f, gravity = 6f, minWidth = 0.08f, sizeCurve = FxSizeCurve.Constant, alphaCurve = FxAlphaCurve.PopFade };
            var speck = new FxChannelDef { name = "ues_speck", shape = FxShape.Streak, capacity = 900, queue = 3016, opaqueness = 1f, tint = Color.white, intensity = 1f, lit = 1f, wrap = 0.6f,
                squareness = 0.5f, stretch = true, lengthScale = 1.6f, gravity = 2.5f, drag = 0.96f, minWidth = 0.05f, sizeCurve = FxSizeCurve.Constant, alphaCurve = FxAlphaCurve.PopFade };
            var dome = new FxChannelDef { name = "ues_dome", shape = FxShape.Glow, capacity = 24, queue = 3040, opaqueness = 0f, tint = Color.white, intensity = 16f, coreColor = Color.white, coreMix = 0.95f,
                softFade = 4f, sizeCurve = FxSizeCurve.SinShrink, alphaCurve = FxAlphaCurve.One, colorFade = 0.3f };
            var ray = new FxChannelDef { name = "ues_ray", shape = FxShape.Streak, capacity = 500, queue = 3046, opaqueness = 0f, tint = Color.white, intensity = 8f, coreColor = new Color(1f, 0.97f, 0.85f), coreMix = 0.5f,
                squareness = 0.3f, stretch = true, lengthScale = 46f, gravity = 0f, drag = 0.9f, minWidth = 0.07f, sizeCurve = FxSizeCurve.Constant, alphaCurve = FxAlphaCurve.PopFade };
            var halo = new FxChannelDef { name = "ues_halo", shape = FxShape.Glow, capacity = 96, queue = 3039, opaqueness = 0f, tint = Color.white, intensity = 3f, coreColor = new Color(1f, 0.5f, 0.2f), coreMix = 0f,
                softFade = 3f, sizeCurve = FxSizeCurve.SinShrink, alphaCurve = FxAlphaCurve.One, colorFade = 0.7f };
            return new[] { needle, speck, dome, ray, halo };
        }

        static bool SnowChannels(OpenZFxPlayer z)
        {
            if (z.HasChannel("ues_halo")) return true;
            bool ok = true;
            foreach (var d in SnowDefs()) ok &= z.UeAddChannel(d);
            return ok;
        }

        void SnowKick(Vector3 at, float px, bool always = true)
        {
            var sh = OpenZFxShake.I;
            if (sh != null && px > 0f && sh.Kick(at, px, "ue_blast_" + OzUeSnowset.IdOf(type), always)) OzUeBlasts.Kicks++;
        }

        /// <summary>The snow under the blast (the Arctic floor's hollow and snow mark without a burn decal), when that floor's kit is in.</summary>
        static System.Reflection.MethodInfo snowDent; static bool snowDentLooked;
        static void SnowDent(Vector3 at, float strength)
        {
            if (!snowDentLooked)
            {
                snowDentLooked = true;
                var ty = System.Type.GetType("OpenZ.OzUeArctic");
                snowDent = ty?.GetMethod("BlastOnSnow", new[] { typeof(Vector3), typeof(float) });
            }
            try { snowDent?.Invoke(null, new object[] { at, strength }); } catch (System.Exception) { snowDent = null; }
        }

        /// <summary>The flash in its stages: the neighbourhood whites out for a few frames (a white-hot blast light: the snow within
        /// 15 m and the vehicles clip to white), an opaque white-yellow dome `wide` m across shrinks to `dome` m over `shrink` s with
        /// dark debris specks over it (the needle channel draws after it), a glow of colour `rim` on its upper rim, then a
        /// pink-white haze to about 0.25 s. The discs fade softly into the ground (no straight edge on the snow).</summary>
        void SnowFlash(float wide, float dome, float shrink, Color rim)
        {
            AddL(O + Up * 3f, new Color(1f, 0.97f, 0.92f), 900f, 46f, 0.09f, 2.2f, 0f, true);
            AddL(O + Up * 2f, new Color(1f, 0.9f, 0.75f), 260f, 24f, 0.24f, 2.2f, 0f, false);
            P("ues_dome", O + Up * (wide * 0.22f), Vector3.zero, 0.06f, wide, DomeWhite, 1f);
            P("ues_dome", O + Up * (dome * 0.3f), Vector3.zero, shrink * 2f, dome * 1.9f, DomeWhite, 1f, 0.03f);          // (the size curve shrinks it: about `dome` across at `shrink` s)
            Glow(O + Up * (dome * 0.55f), Vector3.zero, dome * 1.25f, shrink + 0.06f, rim, 0.55f, 0.04f);
            P("ues_halo", O + Up * 1.8f, Up * 1.5f, 0.22f, dome * 0.9f, new Color(1f, 0.84f, 0.8f), 0.4f, shrink);
            GroundL(O, dome * 0.45f, false, true);
        }

        /// <summary>The one body, its shadow, and (from 0.8 s) the fringe of thrown snow round its foot.</summary>
        void SnowBody(int book, Color albedo, float fringe)
        {
            Color bounce = Dust(0f) * 0.9f; bounce.a = 1f;
            snowBody = OzSnowsetBody.Spawn(book, O, 1f, 0f, 3013, albedo, bounce);
            if (snowBody)
            {
                if (root) snowBody.transform.SetParent(root.transform, true);
                snowShade = OzSnowsetBody.SpawnShadow(snowBody, 3001);
                if (snowShade && root) snowShade.transform.SetParent(root.transform, true);
                snowEnd = snowBody.Life;
            }
            else snowEnd = 6f;
            end = snowEnd;
            fringeScale = fringe;
        }

        /// <summary>A card of thrown snow on the ground at p (its own clock starts now): bright white on snow floors, the floor's dust elsewhere.</summary>
        OzSnowsetBody SnowFringe(Vector3 p, float scale)
        {
            Color bounce = Dust(0f) * 0.9f; bounce.a = 1f;
            Color snow = Color.Lerp(Dust(0f), Color.white, 0.6f); snow.a = 1f;
            var f = OzSnowsetBody.Spawn(OzSnowsetBody.Fringe, p, scale, R(0f, 360f), 3008, snow, bounce);
            if (f && root) f.transform.SetParent(root.transform, true);
            return f;
        }

        void SnowNeedles(int n, float sp0, float sp1, float delay)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Sphere(); d.y = Mathf.Abs(d.y) * 0.8f + 0.05f; d.Normalize();
                P("ues_needle", O + Up * 1.4f + d * R(0.4f, 1.2f), d * R(sp0, sp1), R(0.22f, 0.45f), R(0.10f, 0.17f), Earth(R(0.7f, 1f)), 1f, delay + R(0f, 0.04f));
            }
            for (int i = 0; i < n / 3; i++) EmitL("m12_stone", O + Up * 1.2f, Ring() * R(4f, 11f) + Up * R(5f, 12f), R(1.2f, 2f), R(0.18f, 0.34f), Color.white, 1f, delay);
        }

        /// <summary>Pieces thrown high that fall back on thin grey-white trails.</summary>
        void SnowTrails(int n, float sp0, float sp1)
        {
            for (int i = 0; i < n; i++)
            {
                float el = R(0.75f, 1.2f), sp = R(sp0, sp1);
                Launch(O + Up * 2f, Ring() * (Mathf.Cos(el) * sp) + Up * (Mathf.Sin(el) * sp), 9.81f, 3.2f, "m12_stone", 0.26f, Color.white, "ueb_trail", 0.035f, 0.5f, 1.0f,
                       Color.Lerp(Dust(0f), Grey(0f), 0.35f), 0.5f, 1);
            }
        }

        /// <summary>The flame that stays stands in FRONT of the smoke's foot (toward the camera) and a little to one side.</summary>
        Vector3 FootPoint(float front, float side)
        {
            var cam = Camera.main;
            Vector3 f = cam ? cam.transform.forward : Vector3.forward, r = cam ? cam.transform.right : Vector3.right;
            f.y = 0f; r.y = 0f; f.Normalize(); r.Normalize();
            return O - f * front + r * side;
        }

        // ================================================================================================ the beats
        void SnowBeat(int stage, Vector3 at)
        {
            SnowChannels(z);
            switch (type)
            {
                case OzUeSnowset.Mushroom: MushroomBeat(stage, at); break;
                case OzUeSnowset.Starburst: StarburstBeat(stage, at); break;
                case OzUeSnowset.Splash: SplashBeat(stage, at); break;
                case OzUeSnowset.Billow: BillowBeat(stage, at); break;
            }
        }

        void MushroomBeat(int stage, Vector3 at)
        {
            if (stage > 0)
            {   // the fireball burns on as it climbs (two different sounds: one event's own cooldown would drop the second)
                float h = snowBody ? snowBody.FireHeight / Cos55 : 4f + 3f * stage;
                AddL(O + Up * h, FireGlow, 46f, 18f, 0.5f, 2.2f, 0.4f);
                if (stage == 1) Snd("wpn_pyro_flame_start", O + Up * h, 0.55f, R(0.62f, 0.72f)); else Snd("dst_fire_ignite", O + Up * h, 0.7f, R(0.6f, 0.7f));
                return;
            }
            SnowFlash(20f, 8.5f, 0.13f, new Color(1f, 0.6f, 0.3f));
            SnowBody(0, SnowSoot, 1.7f);                                                                  // run mush_f5: a stem 6 m wide, the ball 9 m at 1 s: the thrown snow lies out to 7 m
            ScorchL(O, 3.8f, 2);
            SnowKick(O, 10f);
            SnowNeedles(26, 26f, 46f, 0.03f);
            Embers(O + Up * 2.5f, 50, 3f, 10f, 1.5f, 3f);
            footAt = FootPoint(3.4f, 1.6f);                                                               // in front of the 6 m stem, not inside it
            end = snowEnd + FlameOn;
            Snd("exp_cannon_death", O, 1f, 0.9f);                                                         // the crack of the flash
            Bank("heavy", O, LegacyMatch.GainHeavy * 0.9f, 0.7f, LegacyMatch.BankHeavy, 0.05f);          // its deep boom
            Snd("shuttle_hull_hit_flame", O, 0.9f, 0.8f, 0.12f);                                          // the fireball's roar
            Snd("l10_pine_snow_puff", O, 1f, 0.8f, 0.8f);                                                 // the thrown snow
            Snd("exp_debris_rain", O, 0.7f, 1.1f, 0.9f);                                                  // the pieces coming down
            Snd("nuke_rumble_tail", O, 0.45f, 1.25f, 1.2f);                                               // the column's low rumble
        }

        void StarburstBeat(int stage, Vector3 at)
        {
            if (stage > 0)
            {   // a needle strikes the ground
                Sparks(at + Up * 0.15f, 5, 3f, 8f, 0.2f, 0.4f);
                P("ueb_skirt", at + Up * 0.3f, Ring() * R(0.5f, 1.5f) + Up * R(0.5f, 1.2f), R(0.7f, 1.1f), R(0.6f, 0.9f), Dust(R(0f, 0.5f)), 0.7f);
                ScorchL(at, 0.5f, 0);
                Snd("imp_shrapnel_tink", at, 1.2f, R(0.9f, 1.25f), 0.03f * stage);
                return;
            }
            SnowFlash(22f, 12f, 0.18f, new Color(1f, 0.55f, 0.2f));
            SnowBody(1, SnowEarth, 1.0f);
            if (snowBody) snowBody.FireGain(BudMainFire);
            {   // the cluster of small fire heads: in the middle and up to one side (the camera's right), each a little later than the last
                var cm = Camera.main; Vector3 rt = cm ? cm.transform.right : Vector3.right; rt.y = 0f; rt.Normalize();
                budN = Mathf.Clamp(BudCount, 0, BudMax); float t0 = BudFirst;
                for (int i = 0; i < budN; i++)
                {
                    budAt[i] = O + rt * (BudSide[i] + R(-0.25f, 0.25f)) + Up * (BudUp[i] + R(-0.2f, 0.2f));
                    budScale[i] = BudScale * R(0.8f, 1.2f); budT0[i] = t0; t0 += R(0.03f, 0.12f); budDone[i] = false; budCard[i] = null;
                }
            }
            ScorchL(O, 2.6f, 2);
            SnowKick(O, 9f);
            var cam = Camera.main; Vector3 toCam = cam ? -cam.transform.forward : Vector3.back; toCam.y = 0f; toCam.Normalize();
            for (int i = 0; i < 70; i++)
            {   // the star of needles, ROOTED in the centre: each a streak that barely moves, white-hot at the root, pink in the middle, orange at
                // the tip; fanned sideways and upward, flat along the ground (about 2.2 to 1), few toward the camera
                float az = R(0f, TAU), el = R(0.02f, 0.42f) * R(0.3f, 1f);
                var d = Az(az) * Mathf.Cos(el) + Up * Mathf.Sin(el);
                if (Vector3.Dot(d, toCam) > 0.55f && i % 3 != 0) continue;
                float len = R(3.5f, 6f), dl = 0.19f + R(0f, 0.04f), life = R(0.2f, 0.34f), w = R(0.06f, 0.1f);
                var o = O + Up * 0.8f;
                P("ues_ray", o + d * (len * 0.22f), d * 4.5f, life, w * 1.3f, WhiteHot, 1f, dl);
                P("ues_ray", o + d * (len * 0.55f), d * 5.5f, life, w, HotPink, 0.9f, dl);
                P("ues_ray", o + d * (len * 0.88f), d * 6.5f, life * 0.9f, w * 0.8f, HotOrange, 0.8f, dl);
                if (i % 3 == 0) P("ues_speck", o + d * (len * 0.5f), d * 3f, life + 0.5f, 0.05f, Color.white, 0.5f, dl + life * 0.8f);      // the thin white thread it leaves
            }
            for (int i = 0; i < 12; i++) { var d = Ring(); P("ueb_haze", O + d * R(1f, 4f) + Up * R(0.4f, 0.9f), d * R(3f, 7f), R(0.5f, 0.9f), R(2.6f, 3.6f), Dust(R(0f, 0.3f)), 0.32f, 0.16f); }
            SnowNeedles(16, 18f, 34f, 0.07f);
            Snd("imp_rocket_armor", O, 1f, 1.1f);                                                         // the sharp crack
            Snd("exp_medium", O, 1f, 1.12f);
            Snd("lava_bomb_whoosh", O, 0.7f, 1.3f, 0.2f);                                                 // the needles
            Snd("l10_pine_snow_puff", O, 0.9f, 1f, 0.8f);
            Snd("dst_rock_chunks", O, 0.8f, 1f, 0.5f);                                                    // earth thrown up
            Snd("dst_rock_settle", O, 0.7f, 1f, 1.6f);                                                    // and coming down
        }

        void SplashBeat(int stage, Vector3 at)
        {
            if (stage >= 9)
            {   // the foot flares up again
                for (int i = 0; i < 6; i++) P("ueb_fire", footAt + Ball(0.5f) + Up * 0.4f, Up * R(2.2f, 4.2f), R(0.5f, 0.8f), R(1.4f, 2.2f), Color.white, 1f, i * 0.05f);
                AddL(footAt + Up, FireGlow, 40f, 12f, 0.5f, 2.2f, 0.5f);
                Snd("dst_fire_ignite", O, 0.6f, R(1.05f, 1.2f));
                return;
            }
            if (stage > 0)
            {   // thrown fuel lands in the crown: a small flame, a burn mark
                for (int i = 0; i < 4; i++) P("ueb_fire", at + Ball(0.3f) + Up * 0.3f, Up * R(1.2f, 2.6f), R(0.4f, 0.7f), R(0.8f, 1.3f), Color.white, 1f, i * 0.1f);
                P("ueb_trail", at + Up * 0.5f, Up * R(0.8f, 1.6f) + lean, R(1.2f, 1.9f), R(0.7f, 1.0f), Soot(R(0.1f, 0.7f)), 0.6f, 0.3f);
                ScorchL(at, 0.6f, 0);
                if (stage % 2 == 1) Snd("imp_flame_ground", at, 0.8f, R(0.9f, 1.15f));
                return;
            }
            SnowFlash(18f, 9f, 0.17f, new Color(1f, 0.62f, 0.25f));
            SnowBody(2, SnowSoot, 0.9f);
            ScorchL(O, 3.0f, 2);
            SnowKick(O, 8f);
            SnowNeedles(12, 16f, 30f, 0.05f);
            Embers(O + Up * 1.5f, 40, 4f, 12f, 1.2f, 2.6f);
            footAt = FootPoint(1.1f, 0f);
            end = snowEnd + FlameOn;
            Snd("wpn_pyro_flame_start", O, 1f, 0.75f);                                                    // the fuel going up
            Bank("explosion", O, LegacyMatch.GainExplosion, 0.85f, LegacyMatch.BankExplosion);
            Snd("shuttle_hull_hit_flame", O, 0.8f, 1.1f, 0.1f);
            Snd("l10_pine_snow_puff", O, 0.7f, 1.1f, 0.8f);
            Snd("volcano_rumble", O, 0.4f, 1.3f, 1.4f);                                                   // the pillar
        }

        void BillowBeat(int stage, Vector3 at)
        {
            if (stage > 0)
            {   // the second heave
                SnowKick(O, 3f, false);
                Snd("l10_pine_land", O, 0.8f, 0.7f);
                return;
            }
            Color powder = Color.Lerp(Dust(0f), Color.white, 0.7f); powder.a = 1f;                        // powder snow: whiter than the floor it was thrown from
            SnowBody(3, powder, 0f);
            SnowDent(O, 1f);
            SnowKick(O, 6f);
            var along = Camera.main ? Camera.main.transform.right : Vector3.right; along.y = 0f; along.Normalize();
            var toCam = Vector3.Cross(Up, along);
            for (int i = 0; i < 3; i++)
            {   // the thrown-snow skirt on the ground under and in front of the bank
                var f = SnowFringe(O + along * (-7f + 7f * i) - toCam * 0.5f, R(1.1f, 1.4f));
                if (f) snowMore.Add(f);
            }
            for (int i = 0; i < 7; i++)
            {   // each head: powder streaked ahead of it in the first half second, its own soft thud
                var hp = O + along * (-8.4f + 2.8f * i);
                float dl = R(0f, 0.3f);
                for (int j = 0; j < 16; j++) P("ues_speck", hp + Ball(0.6f) + Up * 0.5f, (Up * R(0.4f, 1f) + Ring() * R(0f, 0.9f) + along * R(-0.5f, 0.5f)).normalized * R(10f, 20f), R(0.35f, 0.75f), R(0.10f, 0.2f), Color.white, 1f, dl);
                if (i % 2 == 0) Snd("l10_pine_snow_puff", hp, 1f, R(0.7f, 0.95f), dl);
            }
            for (int i = 0; i < 2; i++)
            {   // leading wisps at the bank's two ends, streaked along the ground
                var ep = O + along * (i == 0 ? -10.5f : 10.5f) + Up * 0.6f; var dir = along * (i == 0 ? -1f : 1f);
                for (int j = 0; j < 10; j++) P("ues_speck", ep + Ball(0.8f), (dir + Up * R(0f, 0.25f)).normalized * R(8f, 15f), R(0.3f, 0.6f), R(0.12f, 0.22f), Color.white, 0.9f, R(0.05f, 0.3f));
            }
            Snd("l10_pine_land", O, 1.2f, 0.55f);                                                         // the dull thump under the snow
            Bank("heavy", O, LegacyMatch.GainHeavy * 0.6f, 0.45f, LegacyMatch.BankHeavy);
            Snd("amb_l10_wind_gust", O, 0.5f, 1.1f, 0.4f);                                                // the bank rolling out
            Snd("l10_pine_snow_puff", O, 0.6f, 0.6f, 1.6f);                                               // snow falling back
            Snd("l10_pine_snow_puff", O, 0.45f, 0.55f, 2.7f);
        }

        // ================================================================================================ the clock
        void SnowTick(float dt)
        {
            if (snowBody) snowBody.SetTime(t);
            if (snowShade) snowShade.SetTime(t);
            if (!sfFringe && fringeScale > 0f && t >= FringeAt)
            {   // the thrown snow reaches the ground round the foot: a white ring with a torn edge that spreads and lies
                sfFringe = true;
                snowFringe = SnowFringe(O, fringeScale);
            }
            for (int i = 0; i < budN; i++)
            {
                float bt = t - budT0[i];
                if (bt < 0f || budDone[i]) continue;
                if (!budCard[i])
                {
                    Color bounce = Dust(0f) * 0.9f; bounce.a = 1f;
                    budCard[i] = OzSnowsetBody.Spawn(0, budAt[i], budScale[i], 0f, 3014 + i, SnowSoot, bounce);
                    if (!budCard[i]) { budDone[i] = true; continue; }
                    if (root) budCard[i].transform.SetParent(root.transform, true);
                    AddL(budAt[i] + Up * 1.2f, FireGlow, 60f, 16f, 0.35f, 2.2f, 0.3f);
                }
                budCard[i].Erode = Mathf.Max(0.001f, Mathf.Clamp01((bt - (BudDur - 0.18f)) / 0.18f));
                budCard[i].SetTime(BudBook0 + bt * BudRate);
                if (bt >= BudDur) { Destroy(budCard[i].gameObject); budCard[i] = null; budDone[i] = true; }
            }
            if (snowFringe) { snowFringe.SetTime(t - FringeAt); if (snowFringe.Done) { Destroy(snowFringe.gameObject); snowFringe = null; } }
            for (int i = snowMore.Count - 1; i >= 0; i--)
            {
                var f = snowMore[i];
                if (!f) { snowMore.RemoveAt(i); continue; }
                f.SetTime(t - SkirtAt);                                                                  // BILLOW's skirt of thrown snow shows once the bank has rolled out (at the burst the three rings read as grey donuts: seen, 8 Dec)
                if (f.Done) { Destroy(f.gameObject); snowMore.RemoveAt(i); }
            }
            bool burns = type == OzUeSnowset.Mushroom || type == OzUeSnowset.Splash;
            float fire = snowBody && t < snowEnd ? snowBody.FireNow : 0f;
            if (fire > 0.02f && Ticks(ref sc0, dt, 0.2f) > 0)
            {   // the fire lights the smoke, the snow and the vehicles round it; MUSHROOM and SPLASH wear a soft halo (no white core: the body's own texture shows)
                var fp = O + Up * (1f + snowBody.FireHeight / Cos55);
                AddL(fp, FireGlow, 110f * Mathf.Sqrt(fire), 34f, 0.4f, 2.2f, 0.4f);
                if (burns) P("ues_halo", fp, Up * 2f, 0.45f, 7f + 9f * Mathf.Sqrt(fire), fire > 0.3f ? FireGlow : FireDeep, 0.34f * Mathf.Sqrt(fire));
            }
            if (burns && t > (type == OzUeSnowset.Splash ? 1.2f : 0.9f) && t < end - 0.8f)
            {   // the flame that stays: tongues 2 to 2.5 m tall in front of the smoke's foot; it burns on after the column has gone and dies down at the end
                float k = Mathf.Clamp01((end - 0.8f - t) / 2.5f);
                for (int i = Ticks(ref sc1, dt, 0.05f); i > 0; i--)
                    P("ueb_fire", footAt + Ball(0.45f) + Up * 0.4f, Up * R(3.0f, 5.4f) * (0.5f + 0.5f * k), R(0.5f, 0.8f), R(1.6f, 2.6f) * (0.45f + 0.55f * k), Color.white, 1f);
                if (Ticks(ref sc2, dt, 0.3f) > 0)
                {
                    AddL(footAt + Up * 1.2f, FireDeep, 40f * (0.4f + 0.6f * k), 10f, 0.5f, 2.2f, 0.7f);                    // its own flickering light on the snow and on the smoke's foot
                    if (n0++ % 2 == 0) Snd("lava_burn_tick", footAt, 0.6f, R(0.9f, 1.25f));
                }
            }
            if (type == OzUeSnowset.Splash && t > 0.55f && t < 1.7f && Ticks(ref sc3, dt, 0.17f) > 0)     // the crust crackles as it cools
                Snd("lava_burn_tick", O + Up * 2f, 0.7f, R(1.1f, 1.5f));
            if (!sf0 && t > (type == OzUeSnowset.Splash ? 0.95f : 0.55f) && type != OzUeSnowset.Billow)
            {   // pieces thrown high come down on thin grey-white trails
                sf0 = true;
                SnowTrails(type == OzUeSnowset.Mushroom ? 5 : 3, 13f, 21f);
            }
            float s0 = type == OzUeSnowset.Billow ? 0.4f : 1.4f;
            if (t > s0 && t < snowEnd - 1.2f)
                for (int i = Ticks(ref c4, dt, type == OzUeSnowset.Billow ? 0.025f : 0.11f); i > 0; i--)
                {   // white specks of snow falling through the smoke / falling back out of the bank
                    float wide = type == OzUeSnowset.Billow ? 11f : 4f;
                    var p = O + Ring() * R(0f, wide) + Up * R(2.5f, type == OzUeSnowset.Billow ? 6.5f : 15f);
                    P("ues_speck", p, new Vector3(lean.x, -R(1f, 2.8f), lean.z), R(1.2f, 1.9f), R(0.06f, 0.11f), Color.white, 1f);
                }
            if (!sf1 && t >= snowEnd - 0.03f)
            {   // the body's life is over: its cards go (the flipbooks stay loaded while the editor is open); the flame may burn on
                sf1 = true;
                if (snowBody) Destroy(snowBody.gameObject);
                if (snowShade) Destroy(snowShade.gameObject);
            }
        }
    }
}
