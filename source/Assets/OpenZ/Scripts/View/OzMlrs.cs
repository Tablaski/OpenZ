using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                        
                                                                                                     
                                                                                                                                         
                                                                                                                                            
                                                                                                                                              
                                                                                                                                           
                                                                                                                                          
                                                                                                                                               
                                                                                                                                      
                                                                                                                                                           
                                                                                                                                              
                                                                                                                                        
                                                                                                                                                    
                                                                                                                                          
                                              
                                                                                                                                          
                                                                                                                                              
                  
    public static class OzMlrs
    {
        /// <summary>THE switch: 2 = MLRS v2 (the new model), 1 = v1 (the original model). One line to go back.</summary>
        public const int Version = 2;

        public const string Type = "missile_launcher", V1Key = "Z_missile_launcher", V2Key = "Z_missile_launcher_v2", Dir = "OpenZ/MlrsV2/";
        /// <summary>A node only the v2 model has: an empty marker under its root (it marks a v2 view; the MLRS has no RoundHatch, so no hatch prefix).</summary>
        public const string FrameNode = "mlrs_v2b_Look";
        /// <summary>The first v2 model's launcher box: a view with it takes that model's launcher limits, kick sizes and spacing measure.</summary>
        public const string BoxNode = "MLRS_v2_box";
                                                                                                                                    
        public const string TileV1 = "missile_launcher@v1", TileV2 = "missile_launcher@v2";
        /// <summary>v2's belt material: its own slightly dark grey tread picture along the belt, scrolled on screen with the ground speed
        /// (View/VehicleMotion.Tread.cs).</summary>
        public const string BeltMaterial = "mlrs_v2b_track";

                                                                                                                                                   
                                                                                                
        public static bool BoxModel(Transform root)
        {
            if (!root) return false;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == BoxNode) return true;
            return false;
        }

                                                                                                                                             
                                                                                                                                              
                                                                                                                                               
                                                                                                                                           
                                                                                                                                                 
                                                                                                                                                 
                                                                                                                                                         
        public const float PitchMinV2 = 0f - OzMlrsLauncher.RestRaiseV2, PitchMaxV2 = 41.5f - OzMlrsLauncher.RestRaiseV2;   // items 151b / 184: the limits of k93 kept over the ground, the rest raised to v1's tilt (View/OzMlrs.Launcher.cs)
        /// <summary>v2's launcher kick per rocket (MlrsSideKick): no slide back (v1 0.22 m: the box is hinged at its rear-top, 7 cm in front of
        /// the red block, so a back slide would push it 0.19 m into the block) and a 2.5 deg roll toward the firing side (v1 6 deg: the 2.7 m
        /// wide box would dip its rear corners into the side decks); the tip-up (MlrsSideKick.UpDeg 5 deg about the hinge) as v1.</summary>
        public const float KickBackV2 = 0f, KickRollV2 = 2.5f;

        /// <summary>The MLRS's two models (View/OzV2Units.cs).</summary>
        public static readonly OzUnitModels Models = new OzUnitModels(Type, V1Key, V2Key, Dir, FrameNode, null, "missile_launcher", "missile_launcher", "MLRS",
                                                                     "mlrs_v2_", "MLRS_rack", () => Version);

                                                                                                                                           
                                                                                                                                           
                                                                                                                                             
        public static float ViewRadius(UnitView v, ZObject o, float radius)
        {
            if (!v || o == null || o.Type != Type || !BoxModel(v.transform)) return radius;                     // the first v2 model only; v1's model keeps its radius
            var root = v.transform; float along = 0f, across = 0f; bool any = false;
            foreach (var mf in v.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (!r || !mf.sharedMesh || mf.name.Contains("Antenna")) continue;
                bool belt = mf.name.StartsWith("MLRS_RegularTread", System.StringComparison.Ordinal);
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = root.InverseTransformPoint(mf.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                    across = Mathf.Max(across, Mathf.Abs(c.x)); if (belt) along = Mathf.Max(along, Mathf.Abs(c.z));
                    any = true;
                }
            }
            if (!any || along <= 0f) return radius;
            float s = Mathf.Abs(root.lossyScale.x);
            return Mathf.Clamp(Mathf.Max(along, across) * s * 0.8f, 1.95f, 3f);
        }
    }
}
