// OpenZ (GPL-3.0) - version 1.6, kit l10_brief_redo round 4 (30 Nov): a REAL playable shuttle moved by a film.
// The owner (30 Nov, on the level 10 briefing's ship).
// So the film's ship is no stage copy any more: it is a shuttle of the
// rules with the playable shuttle's own view (ZWorld.SpawnShuttle + OzPlayableShuttle.SpawnView, the testing panel's path), and EVERYTHING
// of it runs as in a match: this component's Update and LateUpdate, its jets (OzShuttleJets), downwash, shadow, lights, legs' fold, rear
// door kit. The film only MOVES it: after this component's own pose (Update, order 200) and before its effects (LateUpdate, order 200)
// the film's driver (a LateUpdate under order 200) calls FilmPose: the root's place and rotation, the height and velocity its effects
// read, and each foot's stroke from the film's baked crash. The rules' unit stands where it was made; the film feeds its flight state
// (ZObject.ShuttleState, ShuttleLift), which is what drives the jets' throttle, the engine glow and the legs' fold in the game.
// Switched off for the film (they would fight it): this ship's two engine sound loops (the film has its own mixed loop of the same
// clip). Nothing else. This is a NEW part of the class: no existing file is changed; a match never calls it.
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzPlayableShuttle
    {
        bool filmOn;
        /// <summary>A film moves this ship (FilmBegin .. FilmEnd).</summary>
        public bool FilmOn => filmOn;
        /// <summary>Proof: frames a film posed a real shuttle.</summary>
        public static int FilmFrames;
        /// <summary>
        /// FLAME STREAK particles (OzShuttleJets.FlameRate a second) are left behind by a ship that a film moves fast and hang beside the
        /// cone as two or three bright sausages. false = none are born while a film moves a ship (the cone, its halo, the fire puffs and
        /// the splash stay); true = round 4 exactly. A match is not touched: the rate is put back at FilmEnd.</summary>
        public static bool FilmFlameStreaks = false;
        static float filmFlameRate0 = -1f;
        /// <summary>
        /// the mouth and drawn x OzShuttleJets.CoreScale (4, near the ground CoreScaleLow 5.5): made for the match's high camera, where its
        /// wide top sits hidden in the pod. From a film's low side camera that top stands out of the ring as a flat edge with a sharp
        /// corner. While a film moves a ship the two scales are these (smaller: the top stays inside the mouth; the halo is unchanged);
        /// 0 = leave the match's scale. Put back at FilmEnd.</summary>
        /// Round 5 (seen in three editor takes): hung out of the mouth the WHOLE cone shows, so its length under the mouth is the match's
        /// own (the match shows the lower half of a core of 4: 1.2 to 1.5 m in flight) and its top is as wide as the nozzle's mouth:
        /// 2.2 in flight and near the ground (the cone's top is 0.42 of its length wide: 0.5 to 0.7 m against the bell's 0.62 m; with
        /// 2.7 near the ground the pass over the penguins showed a wide crystal under the bell). The halo and the ground pool still grow near the ground.
        public static float FilmCoreScale = 2.2f, FilmCoreScaleLow = 2.2f;
        static float filmCore0 = -1f, filmCoreLow0 = -1f;
        /// <summary>Round 5 (30 Nov, seen in the editor take: with the smaller core the cone's wide flat top still stood over the nozzle,
        /// beside the ring, from the film's low side cameras): the flame core is a cone mesh CENTRED on the mouth point, so half of it
        /// reaches up past the nozzle bell into the pod. While a film moves a ship both cores hang lower by this share of the cone's
        /// half length (FlameHalfM x the effects' base scale x its mean pulse x the core scale x the throttle): 1 = the flat top at the
        /// mouth point (then FilmMouthTuckM back up into the nozzle), the fire burns DOWN out of it; the hot halo keeps
        /// the game's own place under the mouth (FilmHaloFollow 0: it lies over the cone's top and softens its edge). The game's near-ground look (bigger core, lower and
        /// brighter halo, the day ground pool under 3 m) is kept by the same share of height as in a match. 0 = round 4b exactly.
        /// The jets' statics are put back at FilmEnd; a match never comes here.</summary>
        public static float FilmMouthDrop = 1.0f, FilmHaloFollow = 0f;
        /// <summary>Round 5: and then this many metres back UP into the nozzle bell (the kit's bell is 0.48 m deep and 0.62 m wide, its
        /// glowing throat disc 0.29 m above the mouth marker): the cone's flat top lies at the throat glow, hidden by the bell's rim.</summary>
        public static float FilmMouthTuckM = 0.26f;
        static bool filmLowHeld; static float fLowBelow0, fLowFade0, fHaloLow0, fHaloLowDrop0, fHaloLowGain0, fDropLow0, fPoolDay0;
        /// <summary>Proof: the last frame's metres the cores were hung lower, and the near-ground share used.</summary>
        public static float FilmDropM, FilmLowK;

        /// <summary>One frame of the film's jets look, before the jets' own step: see FilmMouthDrop.</summary>
        void FilmJetsLook()
        {
            if (FilmMouthDrop <= 0f || jets == null) return;
            if (!filmLowHeld)
            {
                filmLowHeld = true; fLowBelow0 = OzShuttleJets.LowBelowM; fLowFade0 = OzShuttleJets.LowFadeM; fHaloLow0 = OzShuttleJets.HaloLowM; fHaloLowDrop0 = OzShuttleJets.HaloLowDrop;
                fHaloLowGain0 = OzShuttleJets.HaloLowGain; fDropLow0 = OzShuttleJets.CoreDropLowM; fPoolDay0 = OzShuttleJets.PoolDayLow;
            }
            // the match's own near-ground share for this height (OzShuttleJets.LowK with the match's numbers)
            float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fLowBelow0, fLowBelow0 + fLowFade0, FeetHeight));
            float coreFlight = FilmCoreScale > 0f ? FilmCoreScale : filmCore0, coreLow = FilmCoreScaleLow > 0f ? FilmCoreScaleLow : filmCoreLow0;
            float core = Mathf.Lerp(coreFlight, coreLow, k);
            bool air = Obj != null && Obj.ShuttleState != ZShuttleState.Landed;
            float T = Mathf.Max(jets.Throttle, air ? 0.7f : 0f);
            float drop = Mathf.Max(0f, FilmMouthDrop * OzShuttleJets.FlameHalfM * OpenZFxCatalog.ExhaustBaseScale * 0.94f * core * T - FilmMouthTuckM);
            // the jets read everything "near the ground" (share 1) and get this frame's own mix of the flight and the near-ground numbers
            OzShuttleJets.LowBelowM = 1e6f; OzShuttleJets.LowFadeM = 1f;
            OzShuttleJets.CoreScaleLow = core;
            OzShuttleJets.HaloLowM = Mathf.Lerp(OzShuttleJets.HaloM, fHaloLow0, k);
            OzShuttleJets.HaloLowDrop = Mathf.Lerp(0.4f, fHaloLowDrop0, k) + drop * FilmHaloFollow;
            OzShuttleJets.HaloLowGain = Mathf.Lerp(1f, fHaloLowGain0, k);
            OzShuttleJets.PoolDayLow = fPoolDay0 * k;
            OzShuttleJets.CoreDropLowM = fDropLow0 * k + drop;
            FilmDropM = drop; FilmLowK = k;
        }

        /// <summary>A bound unit's view is moved by a film from now on. False = not a real unit (no rules object, or a stage copy).</summary>
        public bool FilmBegin()
        {
            if (Obj == null || stageShip || game == null) return false;
            filmOn = true;
            if (filmCore0 < 0f)
            {
                filmCore0 = OzShuttleJets.CoreScale; filmCoreLow0 = OzShuttleJets.CoreScaleLow;
                if (FilmCoreScale > 0f) OzShuttleJets.CoreScale = FilmCoreScale;
                if (FilmCoreScaleLow > 0f) OzShuttleJets.CoreScaleLow = FilmCoreScaleLow;
            }
            if (!FilmFlameStreaks && filmFlameRate0 < 0f) { filmFlameRate0 = OzShuttleJets.FlameRate; OzShuttleJets.FlameRate = 0f; }   // round 4b: no loose flame streaks in a film
            var ad = AudioDirector.I;
            if (ad) { if (loopOn) ad.StopLoop(loopKey, 0.1f); if (jetLoopOn) ad.StopLoop(jetKey, 0.1f); }
            loopOn = jetLoopOn = true;                                                                    // the loops count as running: Loops() never starts them (SetLoop / StopLoop on a key that is not there do nothing)
            return true;
        }

        public void FilmEnd()
        {
            if (!filmOn) return; filmOn = false; loopOn = jetLoopOn = false;
            if (filmCore0 >= 0f) { OzShuttleJets.CoreScale = filmCore0; OzShuttleJets.CoreScaleLow = filmCoreLow0; filmCore0 = filmCoreLow0 = -1f; }
            if (filmFlameRate0 >= 0f) { OzShuttleJets.FlameRate = filmFlameRate0; filmFlameRate0 = -1f; }                                 // the match's own rate again
            if (filmLowHeld)
            {   // round 5: the jets' near-ground numbers as the match has them
                filmLowHeld = false; OzShuttleJets.LowBelowM = fLowBelow0; OzShuttleJets.LowFadeM = fLowFade0; OzShuttleJets.HaloLowM = fHaloLow0; OzShuttleJets.HaloLowDrop = fHaloLowDrop0;
                OzShuttleJets.HaloLowGain = fHaloLowGain0; OzShuttleJets.CoreDropLowM = fDropLow0; OzShuttleJets.PoolDayLow = fPoolDay0;
            }
        }

        /// <summary>The film's pose of this frame: the root, the drawn velocity (m/s) and each foot's place under its parked place along the
        /// ship's up (m; FL FR BL BR; + = hanging out on its piston, - = the strut pushed up into its pod). The legs' FOLD is the game's own
        /// (LegsFoldStep on the rules' state). Call from a LateUpdate that runs before this component's (order under 200).</summary>
        public void FilmPose(Vector3 pos, Quaternion rot, Vector3 vel, float h0, float h1, float h2, float h3)
        {
            if (!filmOn || Obj == null || game == null) return;
            transform.SetPositionAndRotation(pos, rot);
            float gy = game.GroundY(pos.x, pos.z);
            ShownHeight = pos.y - gy; FeetHeight = pos.y - gy; Velocity = vel;
            FilmJetsLook();                                                                               // round 5: the fire in the mouth of the nozzle
            if (susRig != null)
            {
                susX = 0f; susRk = Quaternion.identity;
                susD[0] = h0; susD[1] = h1; susD[2] = h2; susD[3] = h3;
                for (int i = 0; i < 4; i++)
                {
                    if (!legs[i]) continue;
                    SuspLeg(i, legs[i], 0f);
                    LegsFoldLeg(i);
                }
            }
            FilmFrames++;
        }

        /// <summary>The touchdown as the view does it at the rules' Landed note (Landed()): the jets cut, the downwash's burst (1 = a clean
        /// landing, 2.2 = a rough one) and its pressed ring. No landing sound and no voice: the film has its own.</summary>
        public void FilmTouchdown(float burst)
        {
            if (!filmOn || jets == null || wash == null) return;
            jets.Touchdown(); wash.Burst(burst); wash.Pressed();
        }

        /// <summary>One more burst of the downwash's ground dust (a second hit).</summary>
        public void FilmBurst(float burst) { if (filmOn && wash != null) wash.Burst(burst); }

        /// <summary>The legs' fold now (0 down .. 1 folded flat), for the film's status line.</summary>
        public float FilmFold => legsPh;
    }
}
