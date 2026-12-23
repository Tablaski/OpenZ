                                                                                                                                               
                                                                                                                                             
                                                                                                                                              
                                                                                                                                          
                                                                                                                                             
                                                                                   
                                                                                                                                      
                                                                                                                                             
                                                                                                                                               
                                                                                                                                           
                                                                                                                                         
                                                                                       
using UnityEngine;

namespace OpenZ
{
    public sealed partial class FlybySky
    {
        /// <summary>Switch (read every frame): level 10's own night sky in the first-person view. false = the dome all night, as before.</summary>
        public static bool FpsAuroraSky = true;
                                                                                                                                                 
                                                                                                                                             
                                                                                         
        public static bool NightSkyAnyMode;
        /// <summary>The night number (OzL10Weather: 0 day .. 1 night) over which the view's dome eases out. At FpsAuroraNightTo it is gone while
        /// the northern lights and the stars are at about 3 % of their strength, so the hand-over to the skybox shows no step.</summary>
        public static float FpsAuroraNightFrom = 0.005f, FpsAuroraNightTo = 0.03f;
        /// <summary>Check: frames the view's dome was eased out or held off for the level's night sky.</summary>
        public static int FpsAuroraFrames { get; private set; }

        static readonly int IdL10Aurora = Shader.PropertyToID("_OzL10Aurora");

                                                                                                                            
        float FpsAuroraTarget(bool on)
        {
            FpsLookAid();
            if (!on) return 0f;
            if (!FpsAuroraSky || !(FpsMode || NightSkyAnyMode) || !OzWinter.HasWeather || !OzL10Weather.On || !OzL10Weather.I) return 1f;
            float night = Shader.GetGlobalVector(IdL10Aurora).y;                                          // OzL10Weather.LateUpdate wrote it this frame (order 0 < 5000)
            float k = 1f - Mathf.InverseLerp(FpsAuroraNightFrom, Mathf.Max(FpsAuroraNightFrom + 1e-4f, FpsAuroraNightTo), night);
            if (k < 1f) FpsAuroraFrames++;
            return k;
        }

        /// <summary>Look files only (kit exelook16 `set FlybySky.FpsLookYaw 0` / `set FlybySky.FpsLookPitch 35`): the first-person look's yaw
        /// (deg: 0 = +z, the top of the map; 90 = +x) and pitch (deg, up positive; the view clamps it to -60 .. 60), applied once per new value
        /// while the view is on, through OzFpsView.LookBy (the Play checks' own call). NaN (the default) = nothing. The game never sets them.</summary>
        public static float FpsLookYaw = float.NaN, FpsLookPitch = float.NaN;
        static float lookYawDone = float.NaN, lookPitchDone = float.NaN;

        static void FpsLookAid()
        {
            if (float.IsNaN(FpsLookYaw) && float.IsNaN(FpsLookPitch)) return;
            var v = OzFpsView.I;
            if (!OzFpsView.On || !v) { lookYawDone = lookPitchDone = float.NaN; return; }                // a new entry takes the values again
            bool yNew = !float.IsNaN(FpsLookYaw) && !LookSame(FpsLookYaw, lookYawDone);
            bool pNew = !float.IsNaN(FpsLookPitch) && !LookSame(FpsLookPitch, lookPitchDone);
            if (!yNew && !pNew) return;
            float k = RtsCamera.FreeLookSpeed; if (k <= 1e-6f) return;
            float dy = yNew ? Mathf.DeltaAngle(v.Yaw, FpsLookYaw) : 0f, dp = pNew ? FpsLookPitch - v.Pitch : 0f;
            v.LookBy(new Vector2(dy / k, dp / k));
            if (yNew) lookYawDone = FpsLookYaw;
            if (pNew) lookPitchDone = FpsLookPitch;
            Debug.Log($"[OpenZ FlybySky] first-person look set: yaw {v.Yaw:0.0}, pitch {v.Pitch:0.0} (dome weight {(I ? I.Weight : 0f):0.00}, aurora sky {(FpsAuroraSky ? "on" : "off")})");
        }

        static bool LookSame(float a, float b) => !float.IsNaN(b) && Mathf.Abs(a - b) < 1e-4f;
    }
}
