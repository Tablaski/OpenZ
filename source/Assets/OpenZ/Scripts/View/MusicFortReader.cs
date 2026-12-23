using System;
using System.Collections.Generic;
using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                       
                                                                                                                                       
                                                                                                                     
                                                                                                                                      
                                                                                                         
                                                                                                                                   
                                                                                                                                    
                                                                                                                                 
                                                                                 
                                                                                                                                      
                                                                                                                                      
                                                                                            
                                                                                                                                   
                                                                   
                                                                                                                              
                                                                                                            
                  
    public static class MusicFortReader
    {
        [ThreadStatic] static List<ZObject> forts;

        public static FortReading Read(ZWorld w, Team side, MusicCoreConfig c)
        {
            var r = new FortReading { sinceHit = 999f };
            if (w == null) return r;
            var fs = forts ??= new List<ZObject>();
            fs.Clear();
            foreach (var o in w.Objects) if (o.IsFort && o.Owner == side && !o.Destroyed) fs.Add(o);
            if (fs.Count == 0) return r;
            r.alive = true;
            foreach (var f in fs) if (f.LastEnemyHit >= 0) r.sinceHit = Math.Min(r.sinceHit, (float)(w.Time - f.LastEnemyHit));
            bool underFire = r.sinceHit <= c.hitWindow;
            double rIn2 = (double)c.rIn * c.rIn, rOut2 = (double)c.rOut * c.rOut, rCore2 = (double)c.rCore * c.rCore;
            foreach (var o in w.Objects)
            {
                if (!o.IsMobile || o.Destroyed || o.Owner == Team.Neutral || o.Owner == side || o.IsFortDefender) continue;
                float wgt = Weight(o, c); if (wgt <= 0f) continue;
                double d2 = Dist2(o.CenterX, o.CenterY, fs, c.rOut);
                if (d2 > rOut2) continue;
                r.outerScore += wgt;
                if (d2 > rIn2) continue;
                bool engaged = InFortArea(o.AttackObject, side, fs, rCore2) || HeadingAt(w, o, side, fs, rCore2) || (underFire && d2 <= rCore2);
                if (engaged) { r.score += wgt; r.units++; }
            }
            return r;
        }

        public static float Weight(ZObject o, MusicCoreConfig c)
        {
            if (o.IsRobot) return c.wRobot;
            switch (o.Type)
            {
                case "crane": return 0f;
                case "jeep": return c.wJeep;
                case "apc": return c.wApc;
                case "light": return c.wLight;
                case "medium": case ZMTank.Type: return c.wMedium;   // DV145 the medium tank (Sim/ZMTank.cs)
                case "missile_launcher": return c.wMissile;
                case OzBigTanks.Mammoth: case OzBigTanks.Bizon: return c.wHeavy;   // 1.5 DV180 / DV181
                case "heavy": return c.wHeavy;
                default: return c.wOther;
            }
        }

                                                                                                                                          
                                                                                                                                      
                                                                                                                                    
                                                                                                                                     
                                                                                                                    
        static double Dist2(int x, int y, List<ZObject> fs, double within)
        {
            double d2 = double.MaxValue;
            foreach (var f in fs)
            {
                double dx = x - f.CenterX, dy = y - f.CenterY, half = 0.5 * Math.Sqrt((double)f.WidthPix * f.WidthPix + (double)f.HeightPix * f.HeightPix);
                if (dx * dx + dy * dy > (within + half) * (within + half)) continue;
                d2 = Math.Min(d2, f.WallPoint(x, y, out _, out _));
            }
            return d2;
        }

        /// <summary>A live object of that side inside the fort area (the fort, its guns and defender, units at its gate).</summary>
        static bool InFortArea(ZObject t, Team side, List<ZObject> fs, double rCore2) =>
            t != null && !t.Destroyed && t.Owner == side && Dist2(t.CenterX, t.CenterY, fs, Math.Sqrt(rCore2)) <= rCore2;

                                                                                                                                                   
        static bool HeadingAt(ZWorld w, ZObject o, Team side, List<ZObject> fs, double rCore2)
        {
            int n = Math.Min(3, o.Waypoints.Count);
            for (int k = 0; k < n; k++)
            {
                var wp = o.Waypoints[k];
                if (wp.mode == WpMode.None) continue;
                if (wp.mode == WpMode.Attack || wp.mode == WpMode.EnterFort)
                {
                    var t = wp.refId >= 0 ? w.Get(wp.refId) : null;
                    if (InFortArea(t, side, fs, rCore2)) return true;
                    if (t != null) continue;                                                     // attacking something elsewhere
                }
                if (Dist2(wp.x, wp.y, fs, Math.Sqrt(rCore2)) <= rCore2) return true;
            }
            return false;
        }
    }
}
