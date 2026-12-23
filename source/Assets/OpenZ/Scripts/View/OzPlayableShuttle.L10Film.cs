                                                                                                               
                                                                                                                                      
                                                                                                                                         
                                                                                                                                           
                                                                                                                                         
                                                                                                                                       
                                                                                                                                      
                                                                                                                                      
                                                                                                                                
                                                                                                                                   
                                                                                                             
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzPlayableShuttle
    {
        bool filmOn;
        /// <summary>A film moves this ship (FilmBegin .. FilmEnd).</summary>
        public bool FilmOn => filmOn;
                                                                         
        public static int FilmFrames;
                                                                                                                                          
                                                                                                                                          
                                                                                                                                         
                                                                                                                        
        public static bool FilmFlameStreaks = false;
        static float filmFlameRate0 = -1f;
                                                                                                                                          
                                                                                                                                            
                                                                                                                                      
                                                                                                                                        
                                                                       
                                                                                                                                          
                                                                                                                                     
                                                                                                                                      
                                                                                                                                                          
        public static float FilmCoreScale = 2.2f, FilmCoreScaleLow = 2.2f;
        static float filmCore0 = -1f, filmCoreLow0 = -1f;
                                                                                                                                          
                                                                                                                                       
                                                                                                                                     
                                                                                                                                        
                                                                                                                        
                                                                                                                                                                          
                                                                                                                                  
                                                                                          
        public static float FilmMouthDrop = 1.0f, FilmHaloFollow = 0f;
        /// <summary>Round 5: and then this many metres back UP into the nozzle bell (the kit's bell is 0.48 m deep and 0.62 m wide, its
        /// glowing throat disc 0.29 m above the mouth marker): the cone's flat top lies at the throat glow, hidden by the bell's rim.</summary>
        public static float FilmMouthTuckM = 0.26f;
        static bool filmLowHeld; static float fLowBelow0, fLowFade0, fHaloLow0, fHaloLowDrop0, fHaloLowGain0, fDropLow0, fPoolDay0;
                                                                                                                        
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
