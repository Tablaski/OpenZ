using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                             
                                                                                                                                       
                                                        
                  
    internal sealed partial class OzUePlaceDriver
    {
        readonly float[] blastX = new float[RingSamples], blastY = new float[RingSamples];

                                                                                                                                         
        internal static float WordsBlastM;

        /// <summary>The blast ring on the canvas (blastM round the centre on the floor), the points in front of the camera.</summary>
        int BlastPolyline(Camera cam, OpenZHud hud, Vector3 centre, float blastM)
        {
            if (!(blastM > 0.1f) || !cam || !hud) return 0;
            int n = 0;
            for (int k = 0; k < RingSamples; k++)
            {
                float a = k * (2f * Mathf.PI / RingSamples);
                var s = cam.WorldToScreenPoint(new Vector3(centre.x + Mathf.Cos(a) * blastM, centre.y, centre.z + Mathf.Sin(a) * blastM));
                if (s.z <= cam.nearClipPlane) continue;
                var c = hud.ScreenToCanvas(s);
                blastX[n] = c.x; blastY[n] = c.y; n++;
            }
            return n;
        }
    }
}
