using UnityEngine;

namespace OpenZ
{
                 
                                                                                                 
                            
                                                                                                                                             
                                                                                                                                       
                                                                                                                                          
                                                                                                                                        
                                                                                                                                          
                                                                                                                                       
                                                                                                                                          
                                                                                                                                          
                                                                                                                                              
                                                                                                                                        
                                                                                                                                           
                                                                                                                       
                                                                        
               
                  
    public sealed partial class OzShuttleBreakup
    {
        /// <summary>Switch: the pieces' paint keeps the team colour over its whole height (on).</summary>
        public static bool PieceBandOn = true;
                                                                                    
        public static int PieceBands;
        /// <summary>The last air blast's own counts: burning pockets burst, column puffs laid (from zero at the blast).</summary>
        public static int LastSecondariesFired, LastColumnPuffs;
        static readonly int AccentLoK419 = Shader.PropertyToID("_AccentLo"), AccentHiK419 = Shader.PropertyToID("_AccentHi");
        static MaterialPropertyBlock bandBlock;

                                                                                                                                                        
        static void PieceBand(Renderer r, int nSub, bool capped)
        {
            if (!PieceBandOn || !r) return;
            bandBlock ??= new MaterialPropertyBlock();
            var mats = r.sharedMaterials;
            for (int i = 0; i < nSub; i++)
            {
                if (capped && i == nSub - 1) continue;
                if (i >= mats.Length || !mats[i] || !mats[i].HasProperty(AccentLoK419)) continue;
                r.GetPropertyBlock(bandBlock, i);
                bandBlock.SetFloat(AccentLoK419, -1e6f); bandBlock.SetFloat(AccentHiK419, 1e6f);
                r.SetPropertyBlock(bandBlock, i);
                PieceBands++;
            }
        }
    }
}
