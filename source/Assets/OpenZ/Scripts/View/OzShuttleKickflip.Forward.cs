using System;

namespace OpenZ
{
    /// <summary>K423: a camera's picture for the kickflip's lead (screen px of a world point, y up; false = behind the camera).</summary>
    public interface IOzKickScreen
    {
        bool S(double x, double y, double z, out double sx, out double sy);
    }

                 
                                                                                                                                                          
                                                                                                                                                     
                                                                                                                                     
                            
                                                                                                                                                   
                                                                                                                                                
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                                 
                                    
                                                                                                                                            
                                                                                                                                              
                                                                                                                                            
                                                                                                                                             
                                                                                                                                               
                                                                                                         
                                                                                                                                                 
                                                                                                                                              
                                                                                                                         
               
                  
    public static class OzKickflipForward
    {
        /// <summary>The switch (tests): false = no lead (the round-2 pose exactly).</summary>
        public static bool LeadOn = true;
        /// <summary>The largest lead (m; the game's camera at 70 m needs up to about 5.5 m toward or away from it).</summary>
        public static double LeadMaxM = 9.0;

        /// <summary>The lead (m along the flight's direction (dx, dz), a unit vector across the ground) that keeps the drawn hull's picture level
        /// with the level hull's along the flight's screen line: b = the level hull's middle (world), o = the flip's drawn offset (the hop + the
        /// arc's rise up, the swing to the side; world). Solves (S(b + o + d L) - S(b)) . u = 0, u = the flight's screen direction at b, by
        /// Newton steps (the slope from a 0.5 m step along d). 0 with the switch off, no offset, a picture that cannot be read (behind the
        /// camera) or a flight that does not move on screen.</summary>
        public static double LeadSolve<TS>(ref TS cam, double bx, double by, double bz, double dx, double dz, double ox, double oy, double oz) where TS : struct, IOzKickScreen
        {
            if (!LeadOn || (ox == 0.0 && oy == 0.0 && oz == 0.0)) return 0.0;
            if (!cam.S(bx, by, bz, out double b0x, out double b0y) || !cam.S(bx + dx, by, bz + dz, out double b1x, out double b1y)) return 0.0;
            double ux = b1x - b0x, uy = b1y - b0y, ul = Math.Sqrt(ux * ux + uy * uy);
            if (!(ul > 1e-4)) return 0.0;
            ux /= ul; uy /= ul;
            double L = 0.0;
            for (int it = 0; it < 6; it++)
            {
                double px = bx + ox + dx * L, py = by + oy, pz = bz + oz + dz * L;
                if (!cam.S(px, py, pz, out double sx, out double sy) || !cam.S(px + 0.5 * dx, py, pz + 0.5 * dz, out double tx, out double ty)) break;
                double f = (sx - b0x) * ux + (sy - b0y) * uy, g = ((tx - sx) * ux + (ty - sy) * uy) / 0.5;
                if (!(g > 1e-4)) break;
                double step = f / g; L -= step;
                if (Math.Abs(step) < 1e-6) break;
            }
            return double.IsNaN(L) ? 0.0 : Math.Max(-LeadMaxM, Math.Min(LeadMaxM, L));
        }

        /// <summary>The way left for the start test (m): to the goal, or with a route to the next middle point (which the ship slows for and
        /// turns at), whichever is nearer.</summary>
        public static double WayLeftM(double toGoalM, bool hasNextPoint, double toNextPointM) => hasNextPoint ? Math.Min(toGoalM, Math.Max(0.0, toNextPointM)) : toGoalM;
    }
}
