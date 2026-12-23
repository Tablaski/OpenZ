using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                          
                                                               
                                                                                        
                                                                                                                                        
                                                                                                                       
                                                                                                                                     
                                                                                                                                            
                                                                                                                                                
                                                                                                                                               
                                                                                          
                                                                                                                                             
                                                                                                                                            
                                                                                                                                              
                                                                                                                           
                                                                                                                                                    
                                                                                                                                             
                                                                                                                                              
                                 
                  
    public static class OzGun
    {
        /// <summary>THE switch: 2 = gun v2 (the new model), 1 = v1 (the original model). One line to go back.</summary>
        public const int Version = 2;   // k92: back on 2 (the chair gone, the gunner in the box hatch-up, the towers measured)

        public const string Type = "gun", V1Key = "Z_gun", V2Key = "Z_gun_v2", Dir = "OpenZ/GunV2/";
                                                                                                                                      
        public const string FrameNode = "gun_v2_Frame";
                                                                                                                      
        public const string TileV1 = "gun@v1", TileV2 = "gun@v2";
                                                                                                                                               
                                                                                                                                             
                                                                                                                                                     
        public const float PitchMaxV2 = 28f;
                                                                                                                                               
                                                                                                   
        public const float SweepKeepClear = 0.4f;

        /// <summary>The gun's two models (View/OzV2Units.cs). Pictures: icon_gun_v2_&lt;team&gt; (the production card), portrait_gun_v2_&lt;team&gt;
        /// (the crewed unit card), face_gun_v2_&lt;team&gt; (the badge); v1's own pictures (icon_gun_*, portrait_gun_*, face_gun_*) stay as they
        /// are. v1's team roof panel sits on CannonTurretYaw_Surface: v2 takes the team colour on its red block and tag stripes only.</summary>
        public static readonly OzUnitModels Models = new OzUnitModels(Type, V1Key, V2Key, Dir, FrameNode, null, "gun", "gun", "GUN",
                                                                     "gun_v2_", "CannonTurretYaw_Surface", () => Version);

        /// <summary>This sim object is a gun cannon (both models).</summary>
        public static bool Is(ZObject o) => o != null && o.Kind == ZKind.Cannon && o.Type == Type;
        /// <summary>GunNose.Apply (View/ChunkyParts.cs): v1's shooter-project barrel gets its chunky muzzle collar; v2's barrel has its own
        /// octagonal muzzle (the collar would sit 0.1 m in front of it and move the muzzle socket off its bore): none on v2.</summary>
        public static bool NoNose(GameObject unit) => unit && Models.IsV2(unit.transform);

        /// <summary>BoardingView (a gun on a fort tower): v1's tower gunner gets the raised perch over its tall housing (GunnerPerch); v2's gunner
        /// sits in view over its red block on v2's own chair (seen from the RTS camera at any heading), so no perch is built on v2.</summary>
        public static bool NoPerch(UnitView v) => v && Models.IsV2(v.transform);

        static readonly System.Collections.Generic.Dictionary<Mesh, float> sweeps = new System.Collections.Generic.Dictionary<Mesh, float>();
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                                                  
                                                                                                                                              
                                                                                                                                             
        public static float ViewRadius(UnitView v, ZObject o, float radius)
        {
            if (!v || !Is(o) || !Models.IsV2(v.transform)) return radius;
            float keep = KeepClear(v.transform);
            return keep > 0f ? Mathf.Clamp(Mathf.Max(radius, keep), 1.5f, 3f) : radius;
        }
                                                                                                                                               
                                                                                                                                                 
        public static float KeepClear(Transform root)
        {
            if (!root) return 0f;
            Transform yaw = null; MeshFilter turret = null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!yaw && t.name == "CannonTurretYaw") yaw = t;
                else if (!turret && t.name == "CannonTurretYaw_Surface") turret = t.GetComponent<MeshFilter>();
            }
            if (!yaw || !turret || !turret.sharedMesh) return 0f;
            if (!sweeps.TryGetValue(turret.sharedMesh, out float sweep)) sweeps[turret.sharedMesh] = sweep = Sweep(turret.sharedMesh, turret.transform, yaw);   // once per turret mesh
            var off = root.InverseTransformPoint(yaw.position); off.y = 0f;
            return sweep * Mathf.Abs(yaw.lossyScale.x) + off.magnitude * Mathf.Abs(root.lossyScale.x) - SweepKeepClear;   // metres, as UnitView's radius
        }
        /// <summary>The turret mesh's farthest point from the turn axis (in the turret's own units): its vertices when readable, else its box.</summary>
        static float Sweep(Mesh m, Transform mesh, Transform yaw)
        {
            float r = 0f;
            if (m.isReadable)
            {
                foreach (var p in m.vertices) { var l = yaw.InverseTransformPoint(mesh.TransformPoint(p)); r = Mathf.Max(r, new Vector2(l.x, l.z).magnitude); }
                return r;
            }
            var b = m.bounds;
            for (int i = 0; i < 8; i++)
            {
                var l = yaw.InverseTransformPoint(mesh.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                r = Mathf.Max(r, new Vector2(l.x, l.z).magnitude);
            }
            return r;
        }
    }
}
