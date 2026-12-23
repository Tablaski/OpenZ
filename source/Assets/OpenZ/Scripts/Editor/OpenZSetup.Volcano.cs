using UnityEditor;
using UnityEngine;
using System.IO;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        public static string CreateVolcanoKit()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)throw new System.InvalidOperationException("Needs idle editor");
            const string dst="Assets/OpenZ/Resources/OpenZ/Maps/VolcanoV2.prefab";
            OzCampaignMapGuard.Require("L07");
            if (File.Exists(dst)) throw new IOException("Kit already exists");
            var root=new GameObject("Volcano V2");
            try
            {
                root.SetActive(false);
                var world=root.AddComponent<OzCaldera>();
                world.level="L07";
                world.chart=RequireCaldera<TextAsset>("Resources/OpenZ/Maps/L07_grid.json");
                world.plumeShader=RequireCaldera<Shader>("Shaders/CalderaSteam.shader");
                world.terrainShader=RequireCaldera<Shader>("Shaders/Caldera.shader");
                world.skyShader=RequireCaldera<Shader>("Shaders/CalderaSky.shader");
                world.basalt=RequireCaldera<Texture2D>("Textures/L10/Wall/L10_Basalt_albedo.png");
                world.grain=RequireCaldera<Texture2D>("Textures/Detail/oz_ground_detail.png");
                world.ash=RequireCaldera<Texture2D>("Textures/L07_cliff_rock.png");
                if(!PrefabUtility.SaveAsPrefabAsset(root,dst))throw new IOException("Failed to save inactive overlay");
                return dst;
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
