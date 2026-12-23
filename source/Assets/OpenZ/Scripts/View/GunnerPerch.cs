using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                       
                                                                                                                                               
                                                                                                                                        
                                                                                                                         
                                                                                                                                  
                                                                                                                                    
                                                                                                  
                                                                                                              
                  
    public static class GunnerPerch
    {
        public const string NodeName = "OZ_GunnerPerch";
                                                                                                                                          
                                                                                                                                   
                                                                                                                                           
        public static float Raise = 0.32f;
        public const float Foot = 0.45f, BaseSeatY = 1.90f;
        public static Vector3 Seat => new Vector3(0f, BaseSeatY + Raise, 1.56f);
        static Mesh mesh; static Material mat; static bool loaded; static int enabledState = -1;

        public static bool Enabled
        {
            get { if (enabledState < 0) enabledState = PlayerPrefs.GetInt("oz_tower_perch", 1) != 0 ? 1 : 0; return enabledState == 1; }
        }

                                                                                            
        public static bool Build(Transform turret, Component view)
        {
            if (!turret || !Enabled) return false;
            if (turret.Find(NodeName)) return true;
            if (!loaded)
            {
                loaded = true;
                mesh = Resources.Load<Mesh>("OpenZ/GunnerSeats/gun_perch");
                mat = Resources.Load<Material>("OpenZ/GunnerSeats/gun_perch_mat");
                if (!mesh || !mat) Debug.LogWarning("[OpenZ] GunnerPerch: Resources/OpenZ/GunnerSeats/gun_perch(_mat) missing: tower legacy guns keep their chair");
            }
            if (!mesh || !mat) return false;
            var go = new GameObject(NodeName);
            go.transform.SetParent(turret, false);
            float k = 1f + Raise / (BaseSeatY - Foot);                                                     // stretch about the chair foot
            go.transform.localPosition = new Vector3(0f, Foot * (1f - k), 0f); go.transform.localScale = new Vector3(1f, k, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true;
            var tp = view ? view.GetComponent<TeamPaint>() : null;
            if (tp) tp.Apply();                                                                              // team / neutral / fort palette like the gun
            return true;
        }
    }
}
