using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                          
                                                                                                                                             
                                                                                                                                            
                                                                                                                                           
                                                                                                                                         
                                                                                                                                         
                                                                                                                               
                                                                                                                                           
                                                                                                  
                  
    public static class OzMediumTank
    {
        public const string Type = ZMTank.Type;
        public const string Key = "Z_mtank", Dir = "OpenZ/MTank/";
                                                                                                                                                       
        public const string FrameNode = "tank_v2_HatchFrame";
        /// <summary>Its belt material: its own dark tread picture, scrolled on screen with the ground speed in the built game (VehicleMotion.Tread.cs).</summary>
        public const string BeltMaterial = "mtank_v2_track";
        /// <summary>Its materials' name prefix (no team roof panel on them: the team colour is the red block at the turret's back).</summary>
        public const string MatPrefix = "mtank_v2_";
        /// <summary>The barrel's longest slide back into the dome (m): its hidden root stays inside the turret up to this (the model step's
        /// measure); UnitAim's medium tank slide peaks at 1.13 x 0.55 = 0.62 m.</summary>
        public const float SlideMaxM = 0.65f;
                                                                                                                                                           
                                                                                                                                                       
                                                                                                                                               
                                                                               
        public const float ModelScale = 1.087f;

        /// <summary>The weapon a shot is drawn and heard as: the medium tank fires the light tank's gun exactly (its shell, flash, smoke ring,
        /// sparks, launch and flight sounds, impact blast); every other type is itself.</summary>
        public static string Gun(string type) => type == Type ? ZMTank.Gun : OzBigTanks.Gun(type);                                                                                                          

                                                                                                                                                                
        public static readonly OzUnitModels Models = new OzUnitModels(Type, Key, Key, Dir, FrameNode, "tank_", "mtank", "mtank", "MEDIUM TANK",
                                                                      MatPrefix, "Tank_turret", () => 2);
    }
}
