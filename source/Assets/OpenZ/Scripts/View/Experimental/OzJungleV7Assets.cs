// OpenZ-VK (GPL-3.0).
using UnityEngine;

namespace OpenZ.Experimental
{
    // References only. Geometry and materials belong to the installed L16 kit.
    public sealed class OzJungleV7Assets : ScriptableObject
    {
        [System.Serializable]
        public struct Plant
        {
            public Mesh mesh;
            public Material[] materials;
            public Quaternion rotation;
            public Vector3 scale;
        }

        public Plant[] plants;
    }
}
