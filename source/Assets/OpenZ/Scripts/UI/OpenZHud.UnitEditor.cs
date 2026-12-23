using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                      
                                                                                                                                       
                                                                                                                                           
                                                                                                                                           
                                                                                                                                            
                                                                                                                          
                                                                                
                  
    public partial class OpenZHud
    {
        bool ueHidden;

        /// <summary>One frame of the playground's HUD: the match parts hidden (once), the pixel floor kept.</summary>
        public void UeFrame()
        {
            if (!Canvas || !Root) return;
            if (!ueHidden)
            {
                ueHidden = true;
                if (Minimap) { if (Minimap.Panel) Minimap.Panel.gameObject.SetActive(false); Minimap.enabled = false; }
                if (menuBtn != null && menuBtn.Rt) menuBtn.Rt.gameObject.SetActive(false);
                factoryListOpen = false;
                Debug.Log("[OpenZ HUD] unit editor: match panels hidden (minimal UI forced, minimap and menu button off), the editor's UI on this canvas");
            }
            if (scaler)
            {
                var want = UeReference(Screen.width, Screen.height, OzText.UiScale);
                if ((scaler.referenceResolution - want).sqrMagnitude > 0.01f) scaler.referenceResolution = want;
            }
        }

                                                                                                                                           
                                                                                                                                           
        public static Vector2 UeReference(float w, float h, float uiScale)
        {
            float s = Mathf.Clamp(uiScale, OzText.ScaleMin, OzText.ScaleMax);
            float k = h / OzLayout.RefH;
            if (k >= OzUnitEditor.PixelFloor || h <= 0f) return new Vector2(OzLayout.RefW, OzLayout.RefH) / s;
            float refH = h / (OzUnitEditor.PixelFloor * s);
            return new Vector2(refH * OzLayout.RefW / OzLayout.RefH, refH);
        }
    }
}
