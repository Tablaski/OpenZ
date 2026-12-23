namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                                           
               
                                                                                           
                                                                                                                                          
                                                                                                                                             
                                                                                                                                              
                                                                                                                                           
                                                                                                                         
                                                                                                    
                                                                                                                                          
                                                                                                                                         
                                                                                                                                       
                                                                                                                        
                                                                                                                                           
                                                                                                                                              
                  
    public static class OzMech
    {
        /// <summary>THE switch: 2 = mech v2 (the new model), 1 = v1 (the original model). One line to go back.</summary>
        public const int Version = 2;

        public const string Type = "medium", V1Key = "Z_medium", V2Key = "Z_medium_v2", Dir = "OpenZ/MechV2/";
        /// <summary>A node only the v2 model has: an empty marker under its root (it marks a v2 view; the hatch is v1's, built by RoundHatch).</summary>
        public const string FrameNode = "mech_v2b_Look";
                                                                                                                          
        public const string TileV1 = "medium@v1", TileV2 = "medium@v2";

        /// <summary>The mech's two models (View/OzV2Units.cs). Pictures: icon_medium_mech_v2_&lt;team&gt; (the production card), portrait_medium_mech_v2_&lt;team&gt;
        /// (the crewed unit card), face_medium_v2_&lt;team&gt; (the badge); v1's own pictures (icon_medium_tank_*, portrait_medium_mech_*,
        /// face_medium_*) stay as they are. No modelled hatch on v2 (hatch prefix none): RoundHatch builds v1's round hatch on both models.</summary>
        public static readonly OzUnitModels Models = new OzUnitModels(Type, V1Key, V2Key, Dir, FrameNode, null, "medium_mech", "medium", "MECH",
                                                                     "mech_v2_", "Mech_body", () => Version);
    }
}
