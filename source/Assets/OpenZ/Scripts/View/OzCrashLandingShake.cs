using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                           
                                                                                                                                            
                                                                                                                                             
                                                                                                                                         
                                                                                                                                         
                                                                              
                            
                                                                                                                                      
                                                                                                                                      
                                     
                                                                                                                                       
                                                                                                                                       
                                 
               
                                                                                                                              
                  
    public static class OzCrashLandingShake
    {
                                                                                                                                          
                                                                                                            
        public static float SlamPx = 7f, BouncePx = 3f, EdgeK = 0.6f;
                                                                                                                                              
                                                                                                                                               
                                                                                                    
        public static float BigSlamPx = 10f, BigBouncePx = 4.5f, BigKickK = 1.4f;
                                                                                                                                             
                                                                                                                          
        public static int Asked, Kicks, Refused, OffScreen, Slams, Bounces, BigSlams, BigBounces;
        public static float LastScreenK, LastZoomK, LastPx;
        public static string LastVerdict = "none";
        public static bool LogToConsole;
        public static readonly List<string> Log = new List<string>();
        static bool slamKicked;

        /// <summary>The screen factor for a point at viewport position vp (z = its depth): 1 at the screen centre, falling straight to EdgeK
        /// at the screen edge (by the distance from the centre, the half screen = 1), EdgeK in the ShakeKickEdge margin outside the edge,
        /// 0 beyond it or behind the camera (off screen: no shake).</summary>
        public static float ScreenK(Vector3 vp, float near, float far)
        {
            float e = OpenZFxCatalog.ShakeKickEdge;
            if (vp.z <= near || vp.z >= far || vp.x < -e || vp.x > 1f + e || vp.y < -e || vp.y > 1f + e) return 0f;
            float dx = (vp.x - 0.5f) * 2f, dy = (vp.y - 0.5f) * 2f;
            return Mathf.Lerp(1f, EdgeK, Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy)));
        }

        /// <summary>The kick's distance factor as OpenZFxShake.Kick applies it (ShakeKickRefSpan m of ground across the view height or
        /// nearer = 1, further = less, never under ShakeKickFarK).</summary>
        public static float ZoomK(Camera c, Vector3 at)
        {
            float span = c.orthographic ? 2f * c.orthographicSize : 2f * Vector3.Distance(c.transform.position, at) * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return Mathf.Clamp(OpenZFxCatalog.ShakeKickRefSpan / Mathf.Max(1f, span), OpenZFxCatalog.ShakeKickFarK, 1f);
        }

        /// <summary>The crash's first ground contact (the hull's middle, the slam point for the camera's own jitter); big = the 1.3 big crash
        /// (BigSlamPx and the jitter x BigKickK, the same gate).</summary>
        public static bool Slam(Vector3 hull, Vector3 slamPoint, bool big = false)
        {
            Slams++; if (big) BigSlams++;
            float kickK = big ? BigKickK : 1f;
            var rc = Object.FindFirstObjectByType<RtsCamera>();
            if (OpenZFxShake.I == null)
            {   // no effect shake in this scene: the crash's old camera kick alone (the gate still decides)
                slamKicked = rc && rc.Shake(OzShuttleTouchdown.Kick * kickK, slamPoint, "wreck_slam");
                Note(big ? "big slam" : "slam", "no effect shake: the camera's own kick only -> " + (slamKicked ? "KICK" : "refused"));
                return slamKicked;
            }
            slamKicked = Ask(hull, big ? BigSlamPx : SlamPx, "crash_landing", false, big ? "big slam" : "slam");
            if (slamKicked && rc) rc.Shake(OzShuttleTouchdown.Kick * LastScreenK * kickK, slamPoint, "wreck_slam", true, true);   // the camera's own short jitter: the second part of this kick
            return slamKicked;
        }

        /// <summary>The bounce: the hull's other side bangs down after the slam (a smaller kick, the second part of the slam's); big = the 1.3
        /// big crash (BigBouncePx).</summary>
        public static bool Bounce(Vector3 hull, bool big = false)
        {
            Bounces++; if (big) BigBounces++;
            if (OpenZFxShake.I == null) { Note(big ? "big bounce" : "bounce", "no effect shake: none"); return false; }
            return Ask(hull, big ? BigBouncePx : BouncePx, "crash_bounce", slamKicked, big ? "big bounce" : "bounce");
        }

        static bool Ask(Vector3 at, float px0, string src, bool always, string what)
        {
            Asked++;
            var sh = OpenZFxShake.I; var c = Camera.main;
            LastScreenK = 0f; LastZoomK = 0f; LastPx = 0f;
            if (!c) { LastVerdict = "no camera"; Refused++; Note(what, LastVerdict); return false; }
            var vp = c.WorldToViewportPoint(at);
            LastScreenK = ScreenK(vp, c.nearClipPlane, c.farClipPlane);
            if (LastScreenK <= 0f)
            {
                OffScreen++; OzShakeGate.OffScreen++; LastVerdict = "off-screen";
                Note(what, string.Format("at view {0:0.00}, {1:0.00} -> off-screen, no shake", vp.x, vp.y));
                return false;
            }
            LastZoomK = ZoomK(c, at);
            bool ok = sh.Kick(at, px0 * LastScreenK, src, always);
            if (ok) { Kicks++; LastPx = px0 * LastScreenK * LastZoomK; LastVerdict = "KICK"; }
            else
            {
                Refused++;
                LastVerdict = sh.scale <= 0f ? "effect shake scaled to 0" : !OzShakeGate.SettingOn ? (OzMotion.Reduced ? "calm mode" : "shake off") : "held (the pause between kicks)";
            }
            Note(what, string.Format("at view {0:0.00}, {1:0.00}: screen k {2:0.00} x zoom k {3:0.00} x {4:0.0} px = {5:0.0} px{6} -> {7}",
                vp.x, vp.y, LastScreenK, LastZoomK, px0, px0 * LastScreenK * LastZoomK, always ? " (second part)" : "", LastVerdict));
            return ok;
        }

        static void Note(string what, string text)
        {
            string line = string.Format("[crash shake] t={0:0.00} {1}: {2}", Time.unscaledTime, what, text);
            if (Log.Count >= 200) Log.RemoveAt(0);
            Log.Add(line);
            if (LogToConsole) Debug.Log(line);
        }

        public static void ResetCounts() { Asked = Kicks = Refused = OffScreen = Slams = Bounces = BigSlams = BigBounces = 0; LastScreenK = LastZoomK = LastPx = 0f; LastVerdict = "none"; Log.Clear(); }
    }
}
