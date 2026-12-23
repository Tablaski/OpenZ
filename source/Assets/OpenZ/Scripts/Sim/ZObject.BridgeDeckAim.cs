using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                
                                                                                                                                                  
                                                                                                                                             
                                                                                                                                                
                                                                                                                                                  
                                                                                                                                            
                                                                                                                                                
                                                                                                                                                     
                                                                                                                                             
                                                                                                                                               
                                                                                                                                             
                                                                                                                                            
                                                                                                                                            
                                                                                                                                                
                                           
                                                                                                                                            
                                                                                                                                         
                                                                                                                                            
                                                                                                                                              
                                                                                                                                              
                                                                                                                                             
                                                                                                                                               
                                                                                                                                                
                                                                                                             
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV210 switch (static like the others). View/ZGame.cs sets it at every level start (off in 'Zod exact').</summary>
        public static bool BridgeDeckAimDeviation = false;

        /// <summary>DV210: how far past the bridge's near end a shot is aimed (px; 40 = 5 m), never past the middle of the bridge.</summary>
        public const int BridgeAimDepthPx = 40;

        /// <summary>DV210: the spread of that depth from shot to shot (+- px; 8 = 1 m).</summary>
        public const int BridgeAimSpreadPx = 8;

        public static IDisposable BridgeDeckAimOff() => new BridgeDeckAimHold(false);
        public static IDisposable BridgeDeckAimOn() => new BridgeDeckAimHold(true);
        sealed class BridgeDeckAimHold : IDisposable
        {
            readonly bool was = BridgeDeckAimDeviation;
            public BridgeDeckAimHold(bool on) { BridgeDeckAimDeviation = on; }
            public void Dispose() { BridgeDeckAimDeviation = was; }
        }
    }

    public partial class ZObject
    {
        /// <summary>DV210, in DV26's WallAim: where a rocket, shell or grenade of this unit at bridge t is aimed (before Zod's scatter).
        /// False = t is no bridge or the switch is off (DV26's nearest wall point, as before).</summary>
        internal bool BridgeDeckAim(ZObject t, out int tx, out int ty)
        {
            tx = ty = 0;
            if (!ZWorld.BridgeDeckAimDeviation || t == null || !t.IsBridge) return false;
            uint tick = World != null ? unchecked((uint)World.TickIndex) : 0u;
            BridgeDeckPoint(t, CenterX, CenterY, BridgeAimHash(unchecked((uint)Id), unchecked((uint)t.Id), tick), out tx, out ty);
            return true;
        }

        /// <summary>DV210: the aim point on bridge b for a shooter at (fromX, fromY), `roll` choosing the depth inside its spread (any uint).
        /// Along the bridge: the end nearer to the shooter is its near end; depth past it = max(the shooter's own depth, 40 px) +- 8 px, at most
        /// half the bridge's length; a shooter on the deck: its own depth + 40 px +- 8 px, at most 16 px short of the far end. Across: the
        /// deck's centre line. Integers only; the counted check calls it too.</summary>
        public static void BridgeDeckPoint(ZObject b, int fromX, int fromY, uint roll, out int tx, out int ty)
        {
            bool vert = b.Type == "bridge_vert";
            int a0 = vert ? b.LocY : b.LocX, len = vert ? b.HeightPix : b.WidthPix;                 // along the deck (px)
            int c0 = vert ? b.LocX : b.LocY, wid = vert ? b.WidthPix : b.HeightPix;                 // across it
            int s = (vert ? fromY : fromX) - a0, c = (vert ? fromX : fromY) - c0;
            bool fromStart = 2 * s <= len;                                                          // nearer the north / west end
            int p = fromStart ? s : len - s;                                                        // the shooter's own depth past its near end (< 0: before it)
            bool onDeck = p > 0 && c >= 0 && c < wid;                                               // the shooter stands on this bridge
            int centre = onDeck ? p + ZWorld.BridgeAimDepthPx : Math.Max(p, ZWorld.BridgeAimDepthPx);
            int cap = onDeck ? len - 2 * ZWorld.BridgeAimSpreadPx : len / 2;                        // never past the middle (on the deck: never off it)
            int lo = Math.Min(centre - ZWorld.BridgeAimSpreadPx, cap), hi = Math.Min(centre + ZWorld.BridgeAimSpreadPx, cap);
            int depth = lo + (int)(roll % (uint)(hi - lo + 1));
            int along = fromStart ? a0 + depth : a0 + len - depth, across = c0 + (wid >> 1);
            tx = vert ? across : along; ty = vert ? along : across;
        }

        /// <summary>DV210: an integer mix of three numbers (the shooter, the bridge, the tick): the depth's spread without a random draw.</summary>
        internal static uint BridgeAimHash(uint a, uint b, uint c)
        {
            uint h = unchecked(a * 2654435761u ^ b * 40503u ^ c * 374761393u ^ 0x9E3779B9u);
            h ^= h >> 15; h = unchecked(h * 2246822519u); h ^= h >> 13; h = unchecked(h * 3266489917u); h ^= h >> 16;
            return h;
        }
    }
}
