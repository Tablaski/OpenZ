using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                              
                                                                                                                                           
                                                                                                                                     
                                                                                                                                      
                                            
                                                                                                                                        
                                                                                                                                         
                                                                                                                                          
                                                                                                                                   
                                                                                                                                         
                                                                                                                                     
                                                      
                                                                        
                  
    public sealed partial class OzShuttleBreakup
    {
        public static bool TumbleOn = true;
        /// <summary>Spin per (m/s of throw / m of half size), the least spin (rad/s), the mass of an average piece (kg).</summary>
        public static float TumbleK = 0.9f, TumbleMinSpin = 3f, TumbleRefKg = 600f;
        /// <summary>Spin damping in the air and after the first landing contact (the old value).</summary>
        public static float AirAngularDamping = 0.1f, LandAngularDamping = 0.9f;
                                                                                                 
        public static int TumbleRaised, Touchdowns;

        bool tumbleDown, tumbleInit; float tumbleTurned, tumblePeak, tumbleAir; Quaternion tumbleLast;
        /// <summary>The check (View/OzShuttleTumbleWatch.cs): degrees it turned in the air, its fastest spin there (rad/s), its time in the
        /// air (s), down yet.</summary>
        public float AirTurnDeg => tumbleTurned;
        public float AirPeakSpin => tumblePeak;
        public float AirSeconds => tumbleAir;
        public bool Touched => tumbleDown;

        static float TumbleSpin(OzShuttleBreakup pc, Vector3 throwRel, float sp)
        {
            if (!TumbleOn || !pc) return sp;
            float half = Mathf.Max(0.4f, pc.Size * 0.5f);
            float massK = Mathf.Clamp(Mathf.Pow(TumbleRefKg / Mathf.Max(1f, pc.MassKg), 0.1f), 0.8f, 1.2f);
            float w = Mathf.Max(TumbleMinSpin, TumbleK * throwRel.magnitude / half * massK);
            if (w <= sp) return sp;
            TumbleRaised++;
            return Mathf.Min(w, 14f);
        }

        void TumbleAir() { if (TumbleOn && rb && !tumbleDown) rb.angularDamping = AirAngularDamping; }

        void Touchdown()
        {
            if (tumbleDown) return;
            tumbleDown = true; Touchdowns++;
            if (TumbleOn && rb) rb.angularDamping = LandAngularDamping;
            TumbleLetGo();                                                                                      // 1.3 item 15b: its held pairs by the old depth rule now
        }

        /// <summary>A contact: the ground, the water bed, scenery or a piece that is down = it has landed; a piece still flying = not yet.</summary>
        void TumbleContact(Collision c)
        {
            if (tumbleDown || c == null || !c.collider) return;
            var other = c.collider.GetComponentInParent<OzShuttleBreakup>();
            if (other && !other.keeper && !other.tumbleDown && !other.frozen) return;                          // two pieces knocking in the air
            if (!other && c.rigidbody && !c.rigidbody.isKinematic) return;                                                                                                       
            Touchdown();
        }

        // ------------------------------------------------------------------ 1.3 item 15b: no grinding against a neighbour in the air
                                                                                                                                           
                                                                                                                                          
                                                                                                                                             
                                                                                                                                      
                                                                                                                                          
                                                                                                                                            
                                                                                                                                           
                                                                                                                                           
                                                                                                                                          
                                                                                                                                        
                                             
        public static bool TumbleHold = true;
                                                                                                   
        public static float TumbleClearM = 0.1f;
                                                                                                                                                      
        public static int TumbleHeldPairs, TumbleLetGoDown;

        float tumbleReach = -1f;
        /// <summary>The farthest vertex of the piece from its body's origin (m): no turn takes any of it farther out.</summary>
        float TumbleReach()
        {
            if (tumbleReach >= 0f) return tumbleReach;
            World(); var o = transform.position; float r = 0f;
            foreach (var q in wpts) r = Mathf.Max(r, (q - o).sqrMagnitude);
            return tumbleReach = Mathf.Sqrt(r);
        }

        static bool TumbleClear(OzShuttleBreakup a, OzShuttleBreakup b)
        {
            float r = a.TumbleReach() + b.TumbleReach() + TumbleClearM;
            return (a.transform.position - b.transform.position).sqrMagnitude > r * r;
        }

        static bool TumbleAirBreak(Group g) => g != null && (g.how == OzShuttleDeathPlan.Burst || g.how == OzShuttleDeathPlan.Split || g.how == OzShuttleDeathPlan.Crack);

        /// <summary>Break's start hold: in an air break a pair that is not clear is held too (the old rule: only pairs more than 3 cm inside each other).</summary>
        static bool TumbleHoldAtBreak(Group g, OzShuttleBreakup a, OzShuttleBreakup b)
        {
            if (!TumbleOn || !TumbleHold || !TumbleAirBreak(g) || !a || !b || TumbleClear(a, b)) return false;
            TumbleHeldPairs++;
            return true;
        }

        /// <summary>The keeper's check of a held pair (every 0.2 s): in an air break it stays held while both are in the air and not clear.</summary>
        static bool TumbleKeep(OzShuttleBreakup a, OzShuttleBreakup b) => TumbleOn && TumbleHold && a && b && TumbleAirBreak(a.grp) && !a.tumbleDown && !b.tumbleDown && !TumbleClear(a, b);

        /// <summary>Touchdown: this piece is down, so its held pairs go by the old rule at once: no longer more than 3 cm inside each other =
        /// they collide again (a piece still flying lands on it).</summary>
        void TumbleLetGo()
        {
            if (!TumbleOn || !TumbleHold || grp == null || !TumbleAirBreak(grp)) return;
            for (int i = grp.held.Count - 1; i >= 0; i--)
            {
                var q = grp.held[i]; if (q.pa != this && q.pb != this) continue;
                if (!q.a || !q.b || Depth(q.a, q.b) > HoldDepth) continue;
                Physics.IgnoreCollision(q.a, q.b, false); grp.held.RemoveAt(i); ReleasedPairs++; TumbleLetGoDown++;
            }
        }

        void LateUpdate()
        {
            if (keeper || !rb || tumbleDown || retiring) return;
            if (OzWaterLanding.InWater(transform)) { Touchdown(); return; }
            var q = transform.rotation;
            if (tumbleInit) tumbleTurned += Quaternion.Angle(tumbleLast, q);
            tumbleLast = q; tumbleInit = true;
            tumbleAir += Time.deltaTime;
            tumblePeak = Mathf.Max(tumblePeak, rb.angularVelocity.magnitude);
        }
    }
}
