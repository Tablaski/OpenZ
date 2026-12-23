using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                            
                                                                                                                                         
                                                                                                                                        
                                                                                                                                        
                                                                                                       
                  
    internal sealed partial class OzUeMarks
    {
                                                                                                                                          
                                                                                                                    
        internal static int ObstacleWords, FlagWords, EmptyWords;
        internal static string LastObstacleTop, LastFlagTop, LastEmptyTop, LastUnitLabel;

        /// <summary>One line (top alone, hint null) at `up` u over the point; two lines: the hint there, the top line 16 u over it.</summary>
        void Words(Vector3 at, string top, string hint, Color c, float up)
        {
            if (hint == null) { OzUeDraw.Label(at, top, c, OzUePlan.WordsSize, up); ObjectLabels++; return; }
            OzUeDraw.Label(at, hint, OzUi.A(c, 0.82f), OzUePlan.WordsSize, up);
            OzUeDraw.Label(at, top, c, OzUePlan.WordsSize, up + OzUePlan.WordsLine);
            ObjectLabels += 2;
        }
    }
}
