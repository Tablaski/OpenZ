// OpenZ-VK (GPL-3.0).
using UnityEngine;

namespace OpenZ.Experimental
{
    // Geometry references only. The original OpenZ kits own all meshes and materials.
    public sealed class OzBiomeV7Assets : ScriptableObject
    {
        public const string Resource = "OpenZ/AiMaps/BiomesV7";

        [System.Serializable]
        public struct Part
        {
            public Mesh mesh;
            public Material material;
            public Vector3 position, scale;
            public Quaternion rotation;
        }

        [System.Serializable]
        public struct Model
        {
            public string key;
            public Part[] parts;
        }

        public Part[] streetLamp, serviceLamp;
        public GameObject[] cityLong;

        internal static GameObject LongBridge(string stage)
        {
            var library = Resources.Load<OzBiomeV7Assets>(Resource);
            if (!library || library.cityLong == null || library.cityLong.Length != 4) return null;
            foreach (var model in library.cityLong) if (!model) return null;
            return System.Array.Find(library.cityLong, model => model.name == "Z_bridge_city_long_" + stage);
        }

        public Material desertWater;
        public Material snowCap, quay, canalWater;
        public Texture2D cityStone, cityTop, cityPanel;
        public Texture2D desertStone, desertTop;
        public Texture2D jungleWall, jungleFloor;
        public Part[] basaltVents;
        public Model[] models;
    }
}
