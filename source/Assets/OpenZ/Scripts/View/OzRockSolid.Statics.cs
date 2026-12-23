using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                         
                                                                                                                                        
                                                                                                                       
                  
    public sealed partial class OzRockSolid
    {
                                                                                                                                 
        public static float TurretStaticFarM = 16f;
                                                                                                          
        public static int TurretStaticFar;

                                                                                                                                                      
        static bool TurretLandingFar(Vector3 from, ref Vector3 to, ref float apex, float r, Vector3 dir, Vector3 drawn, string why)
        {
            if (!OzStaticSolid.On) return false;
            var g = ZGame.I; if (!g || g.World == null) return false;
            for (int k = 0; k <= 2; k++)
            {
                float r2 = Mathf.Max(0.5f, r * (1f - 0.25f * k));
                for (float d = TurretMaxMoveFar + 1f; d <= TurretStaticFarM + 1e-3f; d += 1f)
                    for (int s = 0; s < 12; s++)
                    {
                        int turn = (s + 1) / 2 * ((s & 1) == 0 ? 1 : -1);
                        var q = drawn + Quaternion.Euler(0f, turn * 30f, 0f) * -dir * d;
                        q.y = g.GroundY(q.x, q.z) + 0.35f;
                        if (!PlaceFree(g.World, q, r2, 0.3f)) continue;
                        var f2 = q - from; f2.y = 0f; var dir2 = f2.sqrMagnitude > 0.01f ? f2.normalized : dir;
                        float a2 = apex;
                        string w2 = TurretBlocked(from, q, a2, r2, dir2, out bool lc2);
                        if (!lc2) continue;
                        if (w2 != null) RaiseArc(from, q, r2, dir2, ref a2);
                        to = q; if (a2 > apex) TurretRaised++; apex = a2; TurretMoved++; TurretStaticFar++;
                        LastTurret = $"moved {d:0} m{(k > 0 ? ", its core only" : "")}, farther out past a gun or a building ({why})";
                        return true;
                    }
            }
            return false;
        }
    }
}
