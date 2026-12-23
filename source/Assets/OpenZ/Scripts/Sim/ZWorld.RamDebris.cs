using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                
                                                                                                                                                 
                                                                                                                                                   
                                                                                                                  
                                                                                                                                                  
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                                                        
                                                                                                                                               
                                                                                                                           
                                                                                                                                             
                                                                                                                                           
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV186 (kit ram_throw_fix). ZGame turns it on at every start (off in 'Zod exact'); headless default off.</summary>
        public static bool RamDebrisDeviation = false;
        /// <summary>A rammed hull's turret debris: this far beyond its centre along the ram (5 m), spread +- 2 m.</summary>
        public const int RamDebrisAheadPx = 40, RamDebrisSpreadPx = 16;
        /// <summary>A crushed one's: this far behind its centre (2 m, under the Bizon's passed track), spread +- 1 m.</summary>
        public const int CrushDebrisBackPx = 16, CrushDebrisSpreadPx = 8;

        /// <summary>The parity report and the older counted checks: off while this lives.</summary>
        public static IDisposable RamDebrisOff() => new RamDebrisOffHold();
        sealed class RamDebrisOffHold : IDisposable
        {
            readonly bool was = RamDebrisDeviation;
            public RamDebrisOffHold() { RamDebrisDeviation = false; }
            public void Dispose() { RamDebrisDeviation = was; }
        }

        /// <summary>Statistics (the counted check): debris points moved near a rammed / crushed wreck.</summary>
        public int RamDebrisMoved;

        /// <summary>DeathDebris, right after Zod's draw of `m` for `o` (One(mh, mv, ..)): a ram's / crush's victim gets the same draw scaled
        /// down round a point next to its wreck. No random draw here.</summary>
        void RamDebrisNear(ZObject o, ZMissile m, int mh, int mv)
        {
            if (!RamDebrisDeviation || o == null || m == null || o.RamDoomBy < 0) return;
            bool crush = o.RamCrushed;
            int along = crush ? -CrushDebrisBackPx : RamDebrisAheadPx, h = crush ? CrushDebrisSpreadPx : RamDebrisSpreadPx;
            long ox = m.x - (o.LocX + 16), oy = m.y - (o.LocY + 16);                       // Zod's draw: -mh .. +mh, -mv .. +mv
            int cx = o.CenterX + (int)((long)o.RamDirX * along / 1024), cy = o.CenterY + (int)((long)o.RamDirY * along / 1024);
            m.x = cx + (mh > 0 ? (int)(ox * h / mh) : 0);
            m.y = cy + (mv > 0 ? (int)(oy * h / mv) : 0);
            RamDebrisMoved++;
        }
    }
}
