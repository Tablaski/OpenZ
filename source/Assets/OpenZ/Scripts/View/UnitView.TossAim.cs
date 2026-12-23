                                                                                                                                                                                                                    
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                               
                                                                                                                                            
                                                                                                                                            
                                                                                                                                           
                                                                                                                                              
                                                                                                                                              
                                                                                                                                                  
                                                                                                                                           
                                                                                                                                                 
                                                                                                             
                  
    public partial class UnitView
    {
        public static bool TossAimGround = true, TossSinkFull = true;
        /// <summary>Play check: arcs moved, the last arc's move (m).</summary>
        public static int TossAimed; public static float LastTossAimMove;
        bool tossRestPicked, tossFadeOn; float tossFadeDepth, tossFadeK, tossAimMove;

        /// <summary>Play check: the thrown turret (null before the throw), whether it landed, its flight time (s).</summary>
        public Transform TossedPiece => tossed;
        public bool TossedLanded => tossLanded;
        public float TossFlightSeconds => tossDur;

        /// <summary>TossTurret, once the landing point and the arc are set: the landing pose now, the arc's end at its ground.</summary>
        void TossAimRest()
        {
            tossRestPicked = false; tossAimMove = 0f;
            if (HeadAimRest()) return;                                                                                // 1.6 kit fx16_gun_head_solid (N93): a gun head made solid and laid on its own stable face (View/OzGunHeadRest.cs)
            if (!TossAimGround || !tossed || !OzHeavyLanding.Enabled || !OzHeavyLanding.Turrets) return;
            if (OzWaterLanding.OpenWaterAt(tossTo, out _)) return;
            var rest = Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(0f, 360f), Random.Range(100f, 160f));   // lands on its side (UpdateToss's own draw)
            tossEaseRest = OzTreeCrush.TurretPick(tossed, tossTo, rest, Obj);                                       // item 360: on the trees it fells (as UpdateToss)
            tossRestPicked = true;
            float gap = OzHeavyLanding.AimGap(tossed, tossTo, tossEaseRest, out bool ok);
            if (!ok) return;
            LastTossAimMove = tossAimMove = -OzHeavyLanding.Sink - gap;
            tossTo.y += LastTossAimMove; TossAimed++;
        }

        /// <summary>UpdateToss, the landing frame: where its dust and clang go (TossLanded): the landing point before the arc's end was moved, so
        /// the demolition dust (placed from that point up) stays on the ground as before.</summary>
        Vector3 TossDustAt(Vector3 p) => new Vector3(p.x, p.y - tossAimMove, p.z);

        /// <summary>BeginFade: how far the landed turret goes down while the wreck sinks. A turret still in the air (a flipped hull that gives
        /// way, OzGiveWay, can begin its fade before the turret is down) keeps the old 0.5 m/s, so it is never held in the air.</summary>
        void TossFadeBegin()
        {
            tossFadeOn = false; tossFadeK = 0f;
            if (!tossed || !tossLanded) return;
            var tossFadeFrom = tossed.position;
            float top = float.MinValue;
            foreach (var r in tossed.GetComponentsInChildren<Renderer>())
            {
                if (!r || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                top = Mathf.Max(top, r.bounds.max.y);
            }
            float before = 0.5f * WreckFx.FadeSeconds;                                                               // what it went down before this kit
            float ground = TossFadeGround(tossFadeFrom);                                                             // open_fixes_2nov update 1: the lowest ground under its drawn box (UnitView.TossWhole.cs)
            tossFadeDepth = top > float.MinValue ? Mathf.Max(before, top - ground + 0.15f) : before;
            tossFadeOn = true;
        }

        /// <summary>UpdateFade: the turret on the hull's curve (k 0..1), step by step like the old line (a water, lava or landing move of the same
        /// frame is kept, never overwritten); false = off or still in the air (the old 0.5 m/s).</summary>
        bool TossFadeStep(float k)
        {
            if (!TossSinkFull || !tossed || !tossFadeOn) return false;
            tossed.position += Vector3.down * tossFadeDepth * (k - tossFadeK); tossFadeK = k;
            return true;
        }
    }
}
