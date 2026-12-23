using System;
using UnityEngine;

namespace OpenZ
{
    // One variant per BS-01 chassis. References are kept apart from the original
    // prefabs, so replacing an appearance never swaps the skeleton or controller.
    public sealed class OzRobotArt : ScriptableObject
    {
        public string actor;
        public string sourceHash;
        public Mesh body, prop, spinner;
        public Material red, blue, neutral;

        [Serializable] public struct Point
        {
            public string name;
            public string parentBone;
            public Vector3 local;
        }
        public Point[] anchors;

        public Material Palette(Team team)
        {
            switch (TeamColors.Shown(team))
            {
                case Team.Blue: return blue;
                case Team.Red: return red;
                default: return neutral;
            }
        }

        public bool Ready => body && prop && red && blue && neutral
            && body.bindposeCount > 0 && (actor != "Electrobot" || spinner);
    }
}
