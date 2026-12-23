                                                                                                                               
                                                                                   
                                                                                                                                     
                                                                                                                                    
                                                                                                            
                                                                                                                                  
                                                                                                                             
                                                                                                    
namespace OpenZ
{
    public static class OzCamFeel
    {
        /// <summary>Less scroll than this (notches) in one frame is noise (a touchpad finger resting): no zoom.</summary>
        public const float DeadNotch = 0.02f;
        /// <summary>The scroll of one frame in wheel notches, clamped to +-maxNotches; 0 under DeadNotch. perNotch: how much scroll one
        /// notch is (OzTrackpadScroll.PerNotch: 1, or 120 where the raw Windows range is kept).</summary>
        public static float WheelNotches(float wheel, float perNotch, float maxNotches)
        {
            float n = wheel / (perNotch > 0f ? perNotch : 1f);
            if (n > maxNotches) n = maxNotches; else if (n < -maxNotches) n = -maxNotches;
            return System.Math.Abs(n) < DeadNotch ? 0f : n;
        }

        /// <summary>The mean of the last `frames` frame times (1 = the frame time itself, as before).</summary>
        public sealed class PanClock
        {
            readonly float[] dts = new float[16]; int count, at;
            public float Step(float dt, int frames)
            {
                if (frames < 1) frames = 1; else if (frames > dts.Length) frames = dts.Length;
                dts[at] = dt; at = (at + 1) % dts.Length; if (count < dts.Length) count++;
                int n = count < frames ? count : frames; float sum = 0f;
                n = OzCamResponse.PanFrames(dts, at, n);   // 1.4 camera_response: when those frames took over 0.09 s, the last 2 only (View/OzCamResponse.cs)
                for (int i = 1; i <= n; i++) sum += dts[(at - i + dts.Length) % dts.Length];
                return sum / n;
            }
            public void Reset() { count = 0; at = 0; }
        }
    }
}
