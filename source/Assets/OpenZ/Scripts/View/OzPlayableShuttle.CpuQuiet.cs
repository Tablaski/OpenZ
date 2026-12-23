using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                         
                                                                                                                                         
                                                                                                                                              
                                                                                                                                               
              
                  
    public sealed partial class OzPlayableShuttle
    {
        /// <summary>Crew lines, Rachel's landing line and the error beep left out for this ship (another side's, DV138 on).</summary>
        public int CpuQuietLines { get; private set; }

        /// <summary>This ship belongs to another side than the player's (not the null team) and the computer may fly it: it stays quiet.</summary>
        bool CpuShipQuiet
        {
            get
            {
                if (!ZWorld.CpuShuttleDeviation || game == null || Obj == null || Obj.Owner == Team.Neutral || Obj.Owner == game.player) return false;
                CpuQuietLines++;
                return true;
            }
        }
    }
}
