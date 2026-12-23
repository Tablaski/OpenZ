#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace OpenZ
{


    public sealed class OzGeneralFilmCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -182;
        public void OnPreprocessBuild(BuildReport report)
        {
            // Batch mode can quit before the delayed restoration from the previous build.
            EditorTools.OzMenuVideoBuildFilter.RestoreAll("before menu verification");
            Verify();
        }
        [MenuItem("OpenZ/Campaign/Verify main menu films")]
        public static void Check() { Debug.Log(Verify()); }
        static readonly string[] inventory = {
            "L02_preview_2.mp4 f617709e625c64a8fb260a616d825668cb2d8745caf05da5653855c737bcebb4",
            "L02_preview_2_vp8.webm 7264ea35973837648fa3d983e4e311b3c3103a92f84ea156ae1701303fa4c93d",
            "L02_preview_2_1080p30.mp4 68c8fec78f4a5cc8d9d65b8d6b5cb2204fa8494331d3d59d4360bb94f99f82b8",
            "L02_preview_3.mp4 22d02ec060582a423197732ea0fcc17ef93c67535ccf1a0e23372d09712b03c2",
            "L02_preview_3_vp8.webm bda8de532a0b5d73c46094510fd4e435a75b247bf114f5a6d56cd166be1f53e2",
            "L02_preview_3_1080p30.mp4 46db70193afcd71ba8354d32044c805f55331bd740d8d4f21b3b420d5fac58df",
            "L10_preview_2.mp4 30c361e50af6587f491fcab6d32b0288706a3b30793dad9d85db3d47c6c53165",
            "L10_preview_2_vp8.webm 1a3ce3c13c340dba8fe2674b1c208f6e3d7c7ddfb34b76d346eae3272825825d",
            "L10_preview_2_1080p30.mp4 342185806208b7a3eaad716e0b14b3a8644086656332b25dca3ea53dc649b17b",
            "L10_preview_3.mp4 c7d47fd9d6043b02537655fe04ef740d268d8407f918614d68fa5aecd24144ab",
            "L10_preview_3_vp8.webm ff38be4a0e1dba04d76e04e735f4537b0183eafe789814af9c821591aa26de7f",
            "L10_preview_3_1080p30.mp4 c9d57e8c07f150e1c670117481b0e7dc52c481d95b58adf3f9cb449369198a1d",
            "L10_preview_4.mp4 8bd4ce5f8b60ffbd8af1ceb28ea95e2455fb7cabeb36d0ccae844c745948429a",
            "L10_preview_4_vp8.webm 866466702cf9f3fc66f8cb438d6d2020b089598ffe932dd8ceb5c82fbb844057",
            "L10_preview_4_1080p30.mp4 91afc65a5541dcba41630b038a3d34a06989ed490dd8dde8fe35e49c7dc870cb",
            "L16_preview_2.mp4 89b0d9bf7cbec7894652d85f6806ea062a620a300e47b403bb7deeaaf901ffec",
            "L16_preview_2_vp8.webm efaa85e8e54f0f7dddbbe760a447575194252d40e31377141015658f1735ba8e",
            "L16_preview_2_1080p30.mp4 f0280198d9594b77b94a644245918ef3a49e9322afa9a7d36aaf00cb3073da21",
            "L17_preview_2.mp4 19eb01259ba8e4005428ffe72a373ca693dee5e948e9c124cf3dddda2f1d7a2c",
            "L17_preview_2_vp8.webm 4c05d659b77be840e26c075dc1405a2aa68fb31e473a17646ab3ca6a055a52d1",
            "L17_preview_2_1080p30.mp4 0054bd63050e2b1da448482047e6fd6dd6276da4d208ace786c252c9e556df6b",
            "L17_preview_3.mp4 f8a09cc060e6c0801f82ba30f4393b058dfc8d238d82c03b488ebac53fe8de1a",
            "L17_preview_3_vp8.webm 85f383e17fad92fc4cfb950890b3f9c371ad7b4f8d8576dd086f440573506f4d",
            "L17_preview_3_1080p30.mp4 fc8f382630feb580f5c4a1b31e4bf919f637b59e3550167b16e67ce7e787311f"
        };
        public static string Verify()
        {
            var keys=OzLevelPreview.MenuInventory();
            if(keys.Length!=8 || keys.Distinct().Count()!=8)throw new BuildFailedException("Expected 8 Main films");
            foreach(string item in inventory)
            {
                string[] words=item.Split(' ');
                string asset="Assets/OpenZ/Resources/OpenZ/Menu/"+words[0];
                if(!File.Exists(asset))throw new BuildFailedException("Missing menu file "+words[0]);
                using(var hash=SHA256.Create())
                using(var file=File.OpenRead(asset))
                {
                    if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","").ToLowerInvariant()!=words[1])
                        throw new BuildFailedException("Main menu master changed "+words[0]+". Provide a separate selection cut.");
                }
                string id=words[0].Substring(0,3);
                if(!OzLevelPreview.Approved(id,Path.GetFileNameWithoutExtension(asset)))throw new BuildFailedException(asset);
            }
            int tests=0;
            foreach(var mission in OzLevelDef.All)
            {
                string id=mission.Id;
                if(OzLevelDef.All[OpenZMainMenu.CheckReturn(id)]!=mission)throw new BuildFailedException("Resume index "+id);
                foreach(string side in new[]{"_red_select","_blue_select","_v2_red_select","_v2_blue_select","_preview","_preview_6","_preview_9"})
                foreach(string codec in new[]{"","_1080p30","_vp8"})
                {
                    if(OzLevelPreview.Approved(id,id+side+codec))throw new BuildFailedException("Selection film leaked "+id+side+codec);
                    tests++;
                }
            }
            if(OpenZMainMenu.CheckReturn(null)!=0 || OpenZMainMenu.CheckReturn("L81")!=0)throw new BuildFailedException("Invalid preference fallback");
            return $"Verified {keys.Length} masters, {inventory.Length} encodes. {OzLevelDef.All.Length} returns, invalid IDs and {tests} excluded films.";
        }
    }
}
#endif
