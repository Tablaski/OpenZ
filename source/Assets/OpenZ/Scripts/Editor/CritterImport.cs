using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
                 
                                                                                                                     
                                                                                                                         
                                                                                                                        
                                                                                                                    
                                                                                                                           
                                                                                              
                  
    public class CritterImport : AssetPostprocessor
    {
        static bool Mine(string path) => path.Replace('\\', '/').Contains("/Resources/OpenZ/Critters/");

        void OnPreprocessModel()
        {
            if (!Mine(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true;
            mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false; mi.importVisibility = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.optimizeGameObjects = false;
            mi.importAnimation = true;
            mi.animationCompression = ModelImporterAnimationCompression.Off;
            mi.resampleCurves = true;
            mi.addCollider = false;
        }

        void OnPreprocessTexture()
        {
            if (!Mine(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.None;
            if (assetPath.EndsWith("critter_palette.png")) { ti.mipmapEnabled = false; ti.filterMode = FilterMode.Bilinear; ti.textureCompression = TextureImporterCompression.Uncompressed; }
            else { ti.mipmapEnabled = true; ti.maxTextureSize = assetPath.EndsWith("penguin_tex.png") ? 1024 : 512; }   // 1.6 kit l10_u3: the penguin kit's 1024 picture
        }
    }
}
