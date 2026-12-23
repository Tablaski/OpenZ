                                                                                                                                            
using System.Collections;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                         
                                                                                                                                     
       
                                                                                                                                           
                                                                                                                                           
                                                                                                                                       
                                                                                                                                       
       
                                                                                                                                         
                                                                                                                                          
                                                                                                                                     
                                                                                                                                         
                                                                                                                                          
                                                                                                                                      
                                                                                                                      
       
                                                                                                                                        
                                                                                                                                           
                                                                                                                         
                  
    public partial class FortGunView
    {
        /// <summary>Switch: a beaten fort's standing cannon is blown off before the ending's talking scene (on).</summary>
        public static bool OutroBlastOn = true;
        /// <summary>The quiet beat after the blast before the scene's window opens (s); the longest wait for the camera glide (s, only with
        /// no announcer line first); the gap between two cannons on two fallen forts (s).</summary>
        public static float OutroLeadSeconds = 1.0f, OutroGlideWaitMax = 2.2f, OutroStagger = 0.3f;
                                                                                                                                           
                                                                                                                         
        public static int OutroBeats, OutroBlasts, OutroNoneStanding;
        public static float LastOutroBlastAt = -100f, LastOutroLead = -1f;
                                                                                                   
        public static bool OutroBlastOk => OutroBeats > 0 && (OutroBlasts > 0 || OutroNoneStanding > 0) && (OutroBlasts == 0 || LastOutroLead >= OutroLeadSeconds - 0.05f);

        /// <summary>StartToss called by the beat: DeathBlast plays on a fallen fort too (FortGunView.DeathBlast.cs).</summary>
        bool outroBlast;

        static bool StandsOnFallen(FortGunView v) => v && v.Bound && !v.tossed && v.yaw && v.Fort != null && FortFallAtGameOver.Fallen(v.Fort);

        static int StandingOnFallen()
        {
            int n = 0;
            for (int i = 0; i < all.Count; i++) if (StandsOnFallen(all[i])) n++;
            return n;
        }

        /// <summary>OpenZVoiceV3.PlanNuke, on the fort's fall: the seconds the beat will add to the intro (0 = no cannon stands).</summary>
        public static float OutroPlanSeconds(bool rachelFirst)
        {
            if (!OutroBlastOn) return 0f;
            int n = StandingOnFallen();
            if (n == 0) return 0f;
            return OutroLeadSeconds + (rachelFirst ? 0f : OutroGlideWaitMax) + OutroStagger * (n - 1) + 0.1f;
        }

        /// <summary>OpenZVoiceV3.NukeIntro, after the announcer's line, before the talking scene: blow every cannon still standing on a fallen
        /// fort off (the 1.5 megacannon_blast), then the quiet beat.</summary>
        public static IEnumerator OutroBlastBeat(bool rachelFirst)
        {
            OutroBeats++;
            if (!OutroBlastOn) yield break;
            if (StandingOnFallen() == 0) { OutroNoneStanding++; yield break; }
            float t0 = Time.time;
            while (OpenZEnding.Running && OpenZEnding.RealSinceFall < OpenZEnding.GlideSeconds && Time.time - t0 < OutroGlideWaitMax) yield return null;   // the camera on the fort first
            int n = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var v = i < all.Count ? all[i] : null;
                if (!StandsOnFallen(v)) continue;
                if (n > 0) { float s = Time.time; while (Time.time - s < OutroStagger) yield return null; if (!StandsOnFallen(v)) continue; }
                v.outroBlast = true;
                try { v.StartToss(); } finally { v.outroBlast = false; }
                n++; OutroBlasts++; LastOutroBlastAt = Time.time;
                Debug.Log($"[OpenZ] fort #{v.Fort.Id} ({v.Fort.Owner}) fell: its mega cannon blown off before the ending scene (blast {DeathBlasts}, {(rachelFirst ? "after the announcer" : "after the camera glide")})");
            }
            if (n == 0) { OutroNoneStanding++; yield break; }
            float b = Time.time;
            while (Time.time - b < OutroLeadSeconds) yield return null;                                // the boom rings out: the scene's first word never lands on it
            LastOutroLead = Time.time - LastOutroBlastAt;
        }

                                                      
        public static string OutroBlastReport() =>
            $"outro blast: on {OutroBlastOn}, beats {OutroBeats}, cannons blown off {OutroBlasts}, none standing {OutroNoneStanding}, last at t {LastOutroBlastAt:F2}, beat after it {LastOutroLead:F2} s (want {OutroLeadSeconds:F2})";
    }
}
