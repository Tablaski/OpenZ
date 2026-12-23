                                                                                                                                      
                                                                                                                                     
                                                                                                                                   
                                                                                                                                     
                                                                                                                                  
                                                                                                                                       
                                                                                                                         
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        /// <summary>The light on BS-01's banners and emblem (intensity, range m).</summary>
        public static float BsBackdropLightI = 2.2f, BsBackdropLightRange = 3.6f;

                                                                                          
        void BuildBsBackdrop(Material rodM, Material capM)
        {
            var blueTex = Resources.Load<Texture2D>(SetFolder + "evil_banner");
            var redTex = Resources.Load<Texture2D>(SetFolder + "evil_banner_red");
            var blueM = blueTex ? CutoutTwoSided(blueTex) : Lit(new Color32(36, 70, 150, 255), 0.2f, 0f);
            var redM = redTex ? CutoutTwoSided(redTex) : Lit(new Color32(196, 30, 28, 255), 0.2f, 0f);
            const float standZ = -2.42f, topY = 1.62f, h = 1.30f, w = 0.52f;
            BsStand("BsBannerRed", redM, new Vector3(1.62f, topY, standZ), w, h, rodM, capM, 0.7f);
            BsStand("BsBannerBlue", blueM, new Vector3(3.10f, topY, standZ), w, h, rodM, capM, 2.3f);
            var emTex = Resources.Load<Texture2D>(SetFolder + "evil_emblem");
            if (emTex) Quad("BsConsoleEmblem", new Vector3(2.35f, 0.58f, -2.578f), new Vector2(0.62f, 0.62f), Cutout(emTex));
            AddLight("BsBackdropLight", LightType.Spot, new Vector3(2.36f, 0.15f, -1.55f), new Vector3(2.36f, 1.05f, -2.70f),
                     new Color(1f, 0.82f, 0.62f), BsBackdropLightI, BsBackdropLightRange, 75f);
        }

        /// <summary>A banner on a free-standing pole: the pole and its foot under the rod, the cloth as every other banner (Banner()).</summary>
        void BsStand(string name, Material cloth, Vector3 top, float w, float h, Material rodM, Material capM, float phase)
        {
            Banner(name, cloth, top, w, h, 0f, rodM, capM, phase);
            Box(name + "Pole", new Vector3(top.x, top.y * 0.5f, top.z - 0.035f), new Vector3(0.035f, top.y, 0.035f), rodM);
            Box(name + "Foot", new Vector3(top.x, 0.02f, top.z - 0.035f), new Vector3(0.26f, 0.04f, 0.18f), rodM);
        }
    }
}
