// OpenZ-VK (GPL-3.0).
using UnityEngine;

namespace OpenZ.Experimental
{
    public sealed class OzArcticV6Assets : ScriptableObject
    {
        public const string Resource = "OpenZ/AiMaps/ArcticV6";
        public Material basalt, iceWater, tallMaterial, tallBMaterial, smallMaterial, iglooMaterial, boulderMaterial;
        public Texture snowDetail;
        public GameObject pineTall, pineTallB, pineSmall, igloo;
        public Mesh rimTall, rimSmall, rimBoulder;

        public bool Complete => basalt && iceWater && snowDetail && pineTall && pineTallB && pineSmall && igloo &&
            tallMaterial && tallBMaterial && smallMaterial && iglooMaterial && boulderMaterial && rimTall && rimSmall && rimBoulder;
    }
}
