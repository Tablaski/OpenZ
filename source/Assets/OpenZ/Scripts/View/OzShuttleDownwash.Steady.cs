using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                       
                                                                                                                                       
                                                                                                                                     
                                                                                                                                      
                                                                                                                                        
                                                                                                                          
                                                                                                                                         
                                                                                                                                       
                  
    public sealed partial class OzShuttleDownwash
    {
        /// <summary>On: the shader lights each puff by the jets' pool where it is now (the particle colour neutral). Off: the pool light
        /// is baked into the particle colour at its birth (the K256i way).</summary>
        public static bool ShaderPool = true;
        /// <summary>The ground window (x the taps' ring) and the brightest ground a read may count (linear luminance).</summary>
        public static float GroundWinK = 1.4f, GroundTapMaxLum = 1f;
                                                                                                                                         
                                                                                                                                        
                                                                                                                          
        public static float SteadyNightK = 1.12f;
        static readonly int PoolLinId = Shader.PropertyToID("_PoolLin"), PoolCentreId = Shader.PropertyToID("_PoolCentre"),
            PoolShapeId = Shader.PropertyToID("_PoolShape"), WinKId = Shader.PropertyToID("_WinK"), TapMaxLumId = Shader.PropertyToID("_TapMaxLum");

        /// <summary>Every frame with dust (GroundStep, after the light step): the pool's numbers and the window's.</summary>
        void SteadyStep()
        {
            if (!ground || !mat) return;
            mat.SetFloat(WinKId, GroundWinK); mat.SetFloat(TapMaxLumId, GroundTapMaxLum);
            mat.SetFloat(NightLiftId, GroundNightLift * SteadyNightK);
            bool on = ShaderPool && poolOn;
            mat.SetVector(PoolLinId, on ? new Vector4(poolLin.r, poolLin.g, poolLin.b, 1f) : Vector4.zero);
            mat.SetVector(PoolCentreId, new Vector4(poolAt.x, poolAt.y, poolAt.z, root.eulerAngles.y * Mathf.Deg2Rad));
            mat.SetVector(PoolShapeId, new Vector4(PoolAcrossM, PoolAlongM, PoolSoft, PoolDustK));
        }

        /// <summary>The particle colour's multiplier while the shader takes the pool itself: 1 (/ MulScale); srgbAlpha kept.</summary>
        static Color NeutralMul(float srgbAlpha) => new Color(1f / MulScale, 1f / MulScale, 1f / MulScale, srgbAlpha);
    }
}
