                                                                                                                                                   
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                
                            
                                                                                                                                             
                                                                                                                                       
                                                                                                                       
                                                                                                                             
                                                                                                                                               
                                                                                                                                               
                                                                                    
                                                                                                                                    
               
                                                                                                            
                                                                                                                          
                  
    public partial class FortGunView
    {
        /// <summary>Switch: the stronger shake of the mega cannon's death blast (on). Off = the kicks of megacannon_blast (12 / 6 px), no tail.</summary>
        public static bool DeathShakeStrongOn = true;
        /// <summary>The kicks before this kit (used when the switch is off).</summary>
        public static float DeathKickPxOld = 12f, DeathAfterKickPxOld = 6f;
                                                                                                                                             
        public static float DeathTailPx = 6f, DeathTailFrom = 0.12f, DeathTailIn = 0.08f, DeathTailOutFrom = 0.35f, DeathTailEnd = 1.05f;
                                                                                                
        public static float DeathFpsKickPx = 6f;

        // ------------------------------------------------------------------ counts (DeathShakeReport)
        public static int DeathTails, DeathTailFrames, DeathTailPaused, DeathFpsKickAsks;
        public static float DeathTailPeakPx, LastDeathKickAskPx, LastDeathAfterKickAskPx;
        const int DeathTailRumbleId = 93000;                                                           // OpenZFxShake rumble ids: the fort shockwave uses 91000-91999

        /// <summary>The px the kick (or the after-kick) asks for now.</summary>
        static float DeathKickFor(float px, bool after)
        {
            float v;
            if (!DeathShakeStrongOn) v = after ? DeathAfterKickPxOld : DeathKickPxOld;                // as megacannon_blast made it
            else if (OzFpsView.On) { v = after ? 0f : Mathf.Min(px, DeathFpsKickPx); if (!after) DeathFpsKickAsks++; }   // the first-person view: one light kick
            else v = px;
            if (after) LastDeathAfterKickAskPx = v; else LastDeathKickAskPx = v;
            return v;
        }

        /// <summary>DeathBlast, after the after-effects runner started: the rumble tail, when the kick played.</summary>
        void DeathShakeTail(Vector3 at)
        {
            if (!DeathShakeStrongOn || !LastDeathBlastKick || OzFpsView.On || !(DeathTailPx > 0f) || OpenZFxShake.I == null || !OzShakeGate.SettingOn) return;
            FxRoot().gameObject.AddComponent<DeathShakeTailRun>().Begin(at, DeathTailRumbleId + ((Fort != null ? Fort.Id : 0) & 0x3FF));
            DeathTails++;
            string line = string.Format("[shake] t={0:0.00} src=fortgun_megablast_tail px={1:0.0} -> TAIL {2:0.00}-{3:0.00} s", Time.unscaledTime, DeathTailPx, DeathTailFrom, DeathTailEnd);
            if (OzShakeGate.Log.Count >= 400) OzShakeGate.Log.RemoveAt(0);
            OzShakeGate.Log.Add(line);
            if (OzShakeGate.LogToConsole) Debug.Log(line);
        }

                                                                                        
        public static string DeathShakeReport() =>
            $"fort gun death shake: on {DeathShakeStrongOn}, kick {DeathKickPx:F0} px (last asked {LastDeathKickAskPx:F1}), after-kick {DeathAfterKickPx:F0} px at {DeathAfterKickAt:F2} s " +
            $"(last asked {LastDeathAfterKickAskPx:F1}), tail {DeathTailPx:F1} px {DeathTailFrom:F2}-{DeathTailEnd:F2} s: tails {DeathTails}, frames {DeathTailFrames}, peak {DeathTailPeakPx:F1} px, " +
            $"paused frames {DeathTailPaused}; first-person light kicks asked {DeathFpsKickAsks} ({DeathFpsKickPx:F0} px); shake setting {(OzShakeGate.SettingOn ? "on" : "off")}; {DeathBlastReport()}";

                                                                                                                                                
        static float DeathShakeDistK(Vector3 at)
        {
            var c = Camera.main; if (!c) return 0f;
            float span = c.orthographic ? 2f * c.orthographicSize : 2f * Vector3.Distance(c.transform.position, at) * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return Mathf.Clamp(OpenZFxCatalog.ShakeKickRefSpan / Mathf.Max(1f, span), OpenZFxCatalog.ShakeKickFarK, 1f);
        }

        // ------------------------------------------------------------------ the rumble tail (game time: it pauses with the game)
        sealed class DeathShakeTailRun : MonoBehaviour
        {
            Vector3 at; float t; int rid; bool set;

            internal void Begin(Vector3 point, int id) { at = point; rid = id; }

            void Clear() { if (!set) return; set = false; OpenZFxShake.I?.SetRumble(rid, at, 0f); }

            void Update()
            {
                var sh = OpenZFxShake.I;
                if (sh == null) { set = false; Destroy(this); return; }
                var g = ZGame.I;
                if (g && g.paused) { if (set) DeathTailPaused++; Clear(); return; }                     // never a shake held over the pause
                t += Time.deltaTime;
                if (t >= DeathTailEnd || !DeathShakeStrongOn || !OzShakeGate.SettingOn || OzFpsView.On) { Clear(); Destroy(this); return; }
                if (t < DeathTailFrom) return;
                float k = Mathf.SmoothStep(0f, 1f, (t - DeathTailFrom) / Mathf.Max(0.01f, DeathTailIn))
                          * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DeathTailOutFrom, DeathTailEnd, t)));
                float px = DeathTailPx * k * DeathShakeDistK(at);
                if (!(px > 0.01f)) { Clear(); return; }
                sh.SetRumble(rid, at, px / OpenZFxCatalog.ShakeRumblePerS); set = true;               // OpenZFxShake: s x ShakeRumblePerS px, only while 'at' is on screen
                DeathTailFrames++; if (px > DeathTailPeakPx) DeathTailPeakPx = px;
            }

            void OnDisable() => Clear();
        }
    }
}
