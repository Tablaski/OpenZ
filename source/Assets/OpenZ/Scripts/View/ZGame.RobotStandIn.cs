using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                         
                                                                                                                                             
                                                                                                                                                  
                                                                                                                                           
                                                                                                                                             
                                                                                                                                      
                                                                                                                        
                  
    public partial class ZGame
    {
                                                                                                                                               
        public static int RobotStandIns;
        static HashSet<string> standInSaid;

        void NoteRobotStandIn(ZObject o, string key, GameObject prefab)
        {
            if (o == null || o.Kind != ZKind.Robot || !prefab || prefab.name == key) return;
            if (prefab.name != "Z_robot" && prefab.name != "Z_tough") return;                 // a robot's own special prefab (Evil Zod, heroes): not a stand-in
            RobotStandIns++;
            if ((standInSaid ??= new HashSet<string>()).Add(key))
                Debug.LogWarning($"[OpenZ] robot view stand-in: {key} is not in the ZGame.unitPrefabs list of scene {gameObject.scene.name}: {o.Type} drawn as the legacy {prefab.name} (add the prefab to that scene's list)");
        }
    }
}
