using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                   
                                                                                                                                         
                                                                                                                                         
                                                                                                                               
                            
                                                                                                                           
                                                                                                                                    
                                                              
                                                                                                                         
                                                                                                        
                                                                                                                                      
                                                     
                                                                                                                                            
                                                                               
                                                                                                                      
               
                                                                                                              
                  
    public sealed partial class OzShuttleShadow
    {
        /// <summary>The strength added while this ship is selected (before the night factor); its ease (s); the share of the radius that
        /// stays fully dark at cruise height (12 m and up; 0.5 at the ground).</summary>
        public static float SelectedAdd = 0.07f, SelectEaseSec = 0.25f, CoreFar = 0.4f;
                                                                  
        public static int SelectedFrames;
        /// <summary>This ship is selected now; the eased selection share (0 .. 1).</summary>
        public bool Selected { get; private set; }
        public float SelectedNow { get; private set; }

        /// <summary>One frame: is this ship selected (not while it is shot down), eased; returns the smoothstepped share.</summary>
        float SelectedStep(ZObject o, float dt)
        {
            var inp = FindInput();
            bool sel = o != null && !downMode && inp && inp.Selection.Contains(o);
            Selected = sel;
            SelectedNow = Mathf.MoveTowards(SelectedNow, sel ? 1f : 0f, dt / Mathf.Max(0.02f, SelectEaseSec));
            if (sel) SelectedFrames++;
            float k = SelectedNow;
            return k * k * (3f - 2f * k);
        }

                                                                                                                                                      
        static float MarkEaseSpan() => Mathf.Max(0.05f, MarkNear + SelectedAdd - MarkDay * MarkFastK);

        /// <summary>The strength the rules ask for (before the ease and the cross-fade): day / near / fast, selected, night (the count check).</summary>
        public static float WantFor(float nearK, float fastK, float selectedK, float night) =>
            (Mathf.Lerp(MarkDay, MarkNear, nearK) * Mathf.Lerp(1f, MarkFastK, fastK) + SelectedAdd * selectedK) * Mathf.Lerp(1f, MarkNightK, night);
    }
}
