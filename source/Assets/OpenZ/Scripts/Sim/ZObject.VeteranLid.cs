namespace OpenZ.Sim
{
                 
                                                                                                                                        
                                                                                                                                          
                                                                                                                                          
                                                                                                                                            
                            
                                                                                                                                        
                                                                                                                                      
                                                                                    
                                                                                                                                        
                                                                                                                             
                                                                                                                                     
                                                           
                                                                                                                                         
                                                                                                                                       
                                                                                                                                       
                                                                                                                                          
                                                                                                                                      
                                                                                                                                           
                                                                                                                                         
                                                                                   
                                                                                                                                        
                                                                                                                                           
                                                                                               
               
                                                                                                                                   
                                                                                                                                       
                                                                                  
                  
    public partial class ZObject
    {
                                                                                                                                        
                                                                                      
        bool btDown; int btVetFights;

                                                                                                                                       
                                                                                                                              
        internal bool VeteranLidRuled => ZWorld.VeteranLidRule && Kind == ZKind.Vehicle && HasLid;

        /// <summary>DV211 + the rule: the big tank's veteran crew is in a down fight now (checks and the view). False for everyone else.</summary>
        public bool BigTankVeteranDown => btDown;
        /// <summary>DV211 + the rule: fights this big tank fought with a veteran crew (checks).</summary>
        public int BigTankVeteranFights => btVetFights;

        /// <summary>SignalLidShouldOpen, with Zod's one draw r = Rng.Next(5) (drawn by the caller exactly as before): true = the lid stays
        /// shut. A normal crew: shut on 0 only (Zod, 80 % open). A veteran crew in a lid tank: open on 0 only (20 %), and never in a
        /// Mammoth's / Bizon's down fight (nor at the start of a fight that will be one).</summary>
        bool LidRollShut(int r)
        {
            if (!VeteranActive || !VeteranLidRuled) return r == 0;
            bool shut = r != 0 || BigTankVetDownNow();
            if (shut) { if (ZWorld.VetLidRollsShut < int.MaxValue) ZWorld.VetLidRollsShut++; }
            else if (ZWorld.VetLidRollsOpen < int.MaxValue) ZWorld.VetLidRollsOpen++;
            return shut;
        }

        /// <summary>The Mammoth / Bizon veteran is down now: the running fight is a down fight, or (no fight running: the lid roll of a
        /// new target comes in the tick before BigTankUpStep sees the fight) the next fight will be one.</summary>
        bool BigTankVetDownNow()
        {
            if (!ZWorld.BigTankUpDeviation || !ZBigTanks.Is(Type) || !VeteranActive || !VeteranLidRuled || World == null) return false;
            bool inFight = btFightAt >= 0 && World.Time < btUntil;
            return inFight ? btDown : btVetFights % ZWorld.VeteranBigTankUpEvery != 0;
        }

        /// <summary>BigTankUpStep: a new fight starts in this tick. Decides up or down for a veteran crew (no draw).</summary>
        void BigTankFightStart()
        {
            btDown = false;
            if (!VeteranLidRuled) return;
            if (!VeteranActive) { btVetFights = 0; return; }
            if (btVetFights < int.MaxValue) btVetFights++;
            btDown = (btVetFights - 1) % ZWorld.VeteranBigTankUpEvery != 0;
            if (btDown) { btHeld = false; if (ZWorld.VetBigFightsDown < int.MaxValue) ZWorld.VetBigFightsDown++; }
            else if (ZWorld.VetBigFightsUp < int.MaxValue) ZWorld.VetBigFightsUp++;
        }

        /// <summary>BigTankUpStep, in a running fight where DV211 would hold the lid open: true = a down fight (the lid is kept shut, no
        /// hold). Also: a crew promoted during an up fight counts it as its first veteran fight (and, check round, in the counter
        /// VetBigFightsUp too, so the counter equals the up fights the player sees).</summary>
        bool BigTankVetDownHold()
        {
            if (!btDown)
            {
                if (btVetFights == 0 && VeteranActive && VeteranLidRuled)
                {
                    btVetFights = 1;
                    if (ZWorld.VetBigFightsUp < int.MaxValue) ZWorld.VetBigFightsUp++;
                }
                return false;
            }
            LidOpen = false; doCloseLid = false;
            return true;
        }
    }

    public sealed partial class ZWorld
    {
                                                                                                                                       
                                                                                                                                          
                                                                                                                                     
        public static bool VeteranLidRule = true;
        /// <summary>DV211 + the rule: a veteran Mammoth / Bizon crew is up in the first of every this many fights.</summary>
        public const int VeteranBigTankUpEvery = 4;
        /// <summary>1.6 counters (all worlds): veteran lid rolls that opened / stayed shut; veteran big-tank fights up / down.</summary>
        public static int VetLidRollsOpen, VetLidRollsShut, VetBigFightsUp, VetBigFightsDown;
    }
}
