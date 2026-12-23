using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                  
                                                                                                                                
                                                                                                                                  
                                                                                                                        
                  
    public partial class OzFortGunBreakup
    {
        OzFireDesync.Beat fireBeat; uint fireBeatS; bool fireBeatOn;

        float FireBeatGap(bool burning)
        {
            float gap = burning ? 0.28f : 0.6f;
            if (!OzFireDesync.On) return gap;
            float extra = 0f;
            if (!fireBeatOn)
            {
                fireBeatOn = true;
                int idx = grp != null ? grp.pieces.IndexOf(this) : 0, death = grp != null ? Mathf.RoundToInt(grp.wreckAt * 10000f) : 0;
                fireBeatS = OzFireDesync.Seed(death, idx, OzFireDesync.NameHash(PieceName));
                fireBeat = OzFireDesync.Draw(ref fireBeatS);
                extra = fireBeat.start; OzFireDesync.FortPieceStarts++;
            }
            return OzFireDesync.Gap(ref fireBeatS, gap, fireBeat.rate) + extra;
        }
    }
}
