using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// time (factory output, a spawned squad) take their prefab from the open scene's own ZGame.unitPrefabs list. Level 10's list had no
    /// Z_bs01_electrobot (the five other levels and the Unit editor have it), so SpawnUnitView fell back to the legacy stand-in Z_robot (the
    /// old "other-bot" soldier with a rifle) and the electrobot built by a fort on level 10 was drawn as that stand-in, firing its bolts. The kit
    /// adds the missing row to L10_TheWall's list; this file only makes such a gap visible from now on: when a robot's own BS-01 prefab is
    /// missing from the scene and the view is drawn as the stand-in Z_robot / Z_tough, one warning per prefab key goes to the player log and
    /// RobotStandIns counts every such view (the look hook reads it with "get ZGame.RobotStandIns"; 0 = every robot drawn as itself).
    /// View only, no per-frame work: it runs once per spawned unit view, and allocates only on the first miss of a key.
    /// </summary>
    public partial class ZGame
    {
        /// <summary>Robot views drawn as the legacy stand-in because the scene's unitPrefabs lacks their own prefab (session total).</summary>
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
