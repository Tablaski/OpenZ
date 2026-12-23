using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                              
                                                                                                                                  
                                                                                                                                
                                                                                                                                 
                                                                                                                                   
                                          
                  
    public sealed class L16LampPosts : MonoBehaviour
    {
        public const string NamePart = "_L16_";
        public static int Registered { get; private set; }

        void Start()
        {
            Registered = 0;
            var nl = NightLights.I; if (!nl) return;
            foreach (var f in nl.Fixtures)
            {
                if (f == null || !f.IsLamp || f.ObstacleIndex >= 0 || !f.LampGO || f.LampGO.name.IndexOf(NamePart, System.StringComparison.Ordinal) < 0) continue;
                f.ObstacleIndex = UnitView.Obstacles.Count; UnitView.Obstacles.Add(new Vector3(f.Foot.x, f.Foot.z, 0.35f));
                Registered++;
            }
            Debug.Log($"[OpenZ] L16 lamp posts: {Registered} posts are obstacles for robots (night lights: {nl.FixtureCount} fixtures)");
        }
    }
}
