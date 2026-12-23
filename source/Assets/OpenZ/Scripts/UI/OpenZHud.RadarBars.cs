using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                   
                                                                                                                                                  
                                                                                                                                               
                                                                                                                                                  
                                                                                                                                              
                                                                                                                                                 
                                                                                                                                                 
                                                                                                                                                  
                                                                                                                       
                  
    public partial class OpenZHud
    {
        CanvasGroup radarHpCg;
        bool radarLabelOn;
        string radarLabelText;

                                                                                                                                                
                                                                                                                                                        
        void RadarHpFade(ZObject hu)
        {
            OzRadarBars.Tick(game);                                                                       // the HUD runs before the overlay: this frame's state for both
            if (uHealth == null || !uHealth.Root) return;
            float k = OzRadarBars.BarAlpha(hu);
            bool on = k > OzRadarBars.Hidden;
            var root = uHealth.Root.gameObject;
            if (root.activeSelf != on) root.SetActive(on);
            if (k < 1f && !radarHpCg)
            {
                radarHpCg = root.GetComponent<CanvasGroup>();
                if (!radarHpCg) { radarHpCg = root.AddComponent<CanvasGroup>(); radarHpCg.blocksRaycasts = false; radarHpCg.interactable = false; }
            }
            if (radarHpCg && Mathf.Abs(radarHpCg.alpha - k) > 0.001f) radarHpCg.alpha = k;
            if (uHp != null) { uHp.SetActive(on); if (on) uHp.Alpha = k; }                                // the 10 Hz refresh sets the number's colour (alpha 1) earlier in the frame
            if (on == radarLabelOn) HeroRegenLine(hu);                                                    // the label does not match the bar: switch it now (not at the next 10 Hz refresh)
        }

                                                                                                                                                     
                                                                                                                                                      
                                                                                                                                            
        bool RadarHpLabel(ZObject hu)
        {
            OzRadarBars.Tick(game);                                                                       // the refresh runs before AnimateUnit: this frame's state, not the last one's
            if (!OzRadarBars.BarOff(hu))
            {
                if (radarLabelOn) { radarLabelOn = false; uHpLabel.Set(OzRadarBarsRule.LabelHealth); uHpLabel.color = OzUi.Muted; heroRegenShown = null; }
                return false;
            }
            if (radarLabelText == null)                                                                   // measured once: the long label, or the short one where it would reach the health value
            {
                uHpLabel.Set(OzRadarBarsRule.LabelNeedsRadar);
                radarLabelText = uHpLabel.preferredWidth > HeroRegenLabelMaxW ? OzRadarBarsRule.LabelNeedsRadarShort : OzRadarBarsRule.LabelNeedsRadar;
            }
            radarLabelOn = true;
            uHpLabel.Set(radarLabelText);
            uHpLabel.color = OzUi.Muted;
            return true;
        }
    }
}
