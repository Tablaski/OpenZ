namespace OpenZ
{
                 
                                                                                                                                             
                                                            
                                                                                          
                                                                                                                    
                                                                                                                            
                                                                                                                                        
                                                                                                                                       
                                                                                                                                 
                                                                                   
                                                                                      
                  
    public static class OzLightTank
    {
        public const int Version = 3;
        public const string TileV3 = "light@v3";
        public const string PreviewDir = "OpenZ/LightV3/";
        public static string SimKey(string tile) => tile == TileV3 || tile == TileV2 || tile == TileV1 ? Type : tile;
        public const string V3Key = "Z_light_v3";
        static UnityEngine.GameObject preview;
        public static UnityEngine.GameObject Preview => preview ? preview : (preview = UnityEngine.Resources.Load<UnityEngine.GameObject>(PreviewDir + V3Key));
        public static UnityEngine.Texture2D PreviewArt(Team team)
        {
            string key = team == Team.Neutral ? "neutral" : TeamColors.Key(team);
            return UnityEngine.Resources.Load<UnityEngine.Texture2D>(PreviewDir + "portrait_light_tank_v3_" + key);
        }

        public const string Type = "light", V1Key = "Z_light", V2Key = "Z_light_v2", Dir = "OpenZ/LightV2/";
        /// <summary>A node only the v2 model has: the frame of its modelled real hatch (RoundHatch uses it; it marks a v2 view).</summary>
        public const string FrameNode = "tank_v2_HatchFrame";
                                                                                                                               
        public const string TileV1 = "light@v1", TileV2 = "light@v2";
        /// <summary>v2's belt material: its own tread picture, scrolled on screen with the ground speed (View/VehicleMotion.Tread.cs).</summary>
        public const string BeltMaterial = "light_tank_v2_track";
                                                                                                                                               
                                                                                                                                           
                                                                                                                                             
                                                                                                                                           
                                                                                                                                          
                              
        public const float V2Size = 1.21f;
                                                                                                                                                     
        public const int V2Wheels = 6;

        /// <summary>The light tank's models (View/OzV2Units.cs).</summary>
        public static readonly OzUnitModels Models = new OzUnitModels(Type, V1Key, V2Key, Dir, FrameNode, "tank_", "light_tank", "light", "LIGHT",
                                                                     "light_tank_v2_", "Tank_turret", () => Version);
    }
}
