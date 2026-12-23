// OpenZ (GPL-3.0) - 1.3, open_fixes_2nov wreck_toss_landing update 1 (the residual rows of the counted check): a thrown turret turns into its landing pose over its whole flight, and sinks under the ground everywhere before it is removed.
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                              
                                                                                                                                             
                                                                                                                                           
                                                                                                                                       
                                                                                                                                                 
                                                                                                                                              
                                                                                                                                               
                                                                                                                                                   
                                                                                                                                                
                                                                                                                                             
                                                                                                                                  
                                                       
                  
    public partial class UnitView
    {
        public static bool TossWholePath = true, TossSinkUnderAll = true;
        /// <summary>Play check: whole-flight turns planned, the last plan's correction (deg), the last sink's extra depth over the pivot's ground (m).</summary>
        public static int TossWholePlanned; public static float LastTossWholeFixDeg, LastTossSinkExtra;
        bool tossWholeOn; Quaternion tossWholeStart = Quaternion.identity, tossWholeFix = Quaternion.identity; float tossWholeEaseAt, tossWholeSpan;

        /// <summary>TossTurret, right after TossAimRest: the whole flight's turn, once the landing pose is known.</summary>
        void TossWholePlan()
        {
            tossWholeOn = false;
            if (!TossWholePath || !tossRestPicked || !tossed || tossDur <= 0f) return;
            tossWholeSpan = Mathf.Max(0.001f, Mathf.Min(TossEaseSeconds, tossDur * TossEaseShare));        // row 25's ease span
            tossWholeEaseAt = Mathf.Max(0f, tossDur - tossWholeSpan);
            tossWholeStart = tossed.rotation;
            var spinEnd = Quaternion.AngleAxis(TossWholeSpinDeg(tossDur), tossAxis) * tossWholeStart;
            tossWholeFix = tossEaseRest * Quaternion.Inverse(spinEnd);
            LastTossWholeFixDeg = Quaternion.Angle(Quaternion.identity, tossWholeFix); TossWholePlanned++;
            tossWholeOn = true;
        }

        /// <summary>The spin turned so far (deg) at flight time t: full speed, then row 25's slow-down to nothing on the landing frame.</summary>
        float TossWholeSpinDeg(float t)
        {
            t = Mathf.Clamp(t, 0f, tossDur);
            if (t <= tossWholeEaseAt) return tossSpin * t;
            float u = Mathf.Clamp01((t - tossWholeEaseAt) / tossWholeSpan), un = 1f - u;
            return tossSpin * tossWholeEaseAt + tossSpin * tossWholeSpan * (1f - un * un * un) / 3f;
        }

        /// <summary>UpdateToss: the turn drawn at flight share k (exactly the landing pose at k = 1); false = not planned (row 25's ease as before).</summary>
        bool TossWholeStep(float k)
        {
            if (!tossWholeOn || !TossWholePath || !tossed) return false;
            tossed.rotation = k >= 1f ? tossEaseRest
                : Quaternion.Slerp(Quaternion.identity, tossWholeFix, Mathf.SmoothStep(0f, 1f, k)) * Quaternion.AngleAxis(TossWholeSpinDeg(tossT), tossAxis) * tossWholeStart;
            return true;
        }

        /// <summary>TossFadeBegin: the ground its top must go under: the lowest under its drawn box (3 x 3 points over the footprint) and its pivot.</summary>
        float TossFadeGround(Vector3 pivot)
        {
            float atPivot = game ? game.GroundY(pivot.x, pivot.z) : pivot.y, low = atPivot;
            if (!TossSinkUnderAll || !game || !tossed) return atPivot;
            bool any = false; var b = new Bounds();
            foreach (var r in tossed.GetComponentsInChildren<Renderer>())
            {
                if (!r || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
            }
            if (any)
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                        low = Mathf.Min(low, game.GroundY(Mathf.Lerp(b.min.x, b.max.x, i * 0.5f), Mathf.Lerp(b.min.z, b.max.z, j * 0.5f)));
            LastTossSinkExtra = atPivot - low;
            return low;
        }
    }
}
