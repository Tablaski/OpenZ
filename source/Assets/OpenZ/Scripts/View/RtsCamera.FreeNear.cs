using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                     
                                                                                                                                       
                                                                                                                                          
                                                                                                                                       
                                                                                                                                       
                                                                                                                                    
                                                                                                                                        
                                                                                                                                      
                                                                                                                                  
                                                       
                  
    public partial class RtsCamera
    {
        /// <summary>Off = the free look keeps the fixed view's distance at every tilt, as before (for a before / after look).</summary>
        public static bool FreeNearOn = true;
        /// <summary>Half the game camera's vertical field of view (deg; the scenes' 32) and the height (m) by which the back-off has
        /// faded out (the standard view, Zod's own framing).</summary>
        public const float FreeNearHalfFov = 16f, FreeNearFadeTo = 70f;
        /// <summary>The Unit editor's closest zoom (m): the one its playground was built with (the match's closest is ZoomClosest).</summary>
        public const float UeClosest = 30f;

        /// <summary>This camera serves the Unit editor's playground (a playground runs, or the camera stands in its scene).</summary>
        bool UnitEditorScene => OzUeHooks.Active || gameObject.scene.name == OzUnitEditor.SceneName;

        /// <summary>The free look's distance (m) to the focus at zoom h and tilt t (deg below the horizon), the fixed view's being d.</summary>
        float FreeNearDistance(float h, float d, float t) => FreeNearOn && !OzUeHooks.Active ? FreeNearDistance(h, d, t, minHeight, pitch) : d;

        /// <summary>The back-off, pure (the checks reckon with it): tilted lower than the pitch, the distance grows by (k - 1) x the
        /// closest zoom's distance x the fade, k = sin(pitch) sin(t + 16) / (sin(pitch + 16) sin(t)) (the fixed view's nearest ground
        /// over this tilt's at one distance: 1 at the pitch), the fade 1 at the closest zoom and 0 from FreeNearFadeTo on. At the
        /// closest zoom the nearest ground on screen is then exactly the fixed view's, zoomed out it is farther, and the distance grows
        /// with the zoom at every tilt the free look allows (k - 1 stays under (70 - closest) / closest).</summary>
        public static float FreeNearDistance(float h, float d, float t, float closest, float pitch)
        {
            if (t >= pitch || t <= 1f || closest <= 0f || FreeNearFadeTo - closest < 1f) return d;
            float a = FreeNearHalfFov * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad, r = t * Mathf.Deg2Rad;
            float k = Mathf.Sin(p) * Mathf.Sin(r + a) / (Mathf.Sin(p + a) * Mathf.Sin(r));
            float fade = Mathf.Clamp01((FreeNearFadeTo - h) / (FreeNearFadeTo - closest));
            return d + Mathf.Max(0f, k - 1f) * (closest / Mathf.Sin(p)) * fade;
        }

        /// <summary>The nearest ground on screen (m: the bottom row's middle ray to the y = 0 plane) of the fixed view at this height.</summary>
        public static float FixedNearest(float height, float pitch) => height / Mathf.Sin((pitch + FreeNearHalfFov) * Mathf.Deg2Rad);
    }
}
