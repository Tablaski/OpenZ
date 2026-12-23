using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                   
                                                                                                                                    
                                                                                                                                           
                                                                                                                                         
                                      
                  
    public partial class OpenZHud
    {
        string heroRegenShown;
        bool heroRegenShort;

                                                                                                                                                          
        void HeroRegenLine(ZObject hu)
        {
            if (uHpLabel == null) return;
            if (RadarHpLabel(hu)) return;                                                                                                                                                                              
            int pct = hu != null && hu.Kind == ZKind.Robot && hu.MaxHealth > 0 && !hu.Destroyed ? ZHeroBoost.RegenPct(hu.Hero) : 0;
            if (pct <= 0)
            {
                if (heroRegenShown != null) { uHpLabel.Set("HEALTH"); uHpLabel.color = OzUi.Muted; heroRegenShown = null; }
                return;
            }
            string full = $"HEALTH · SELF-REPAIR {pct}%/MIN", brief = $"SELF-REPAIR {pct}%/MIN";
            if (heroRegenShown == null || (heroRegenShown != full && heroRegenShown != brief))
            {
                uHpLabel.Set(full);
                heroRegenShort = uHpLabel.preferredWidth > HeroRegenLabelMaxW;                                 // measured once per text: the long one or the short one
                heroRegenShown = heroRegenShort ? brief : full;
            }
            uHpLabel.Set(heroRegenShown);
            uHpLabel.color = hu.HeroRepairing ? (Color)OzUi.Go : (Color)OzUi.Muted;
        }

                                                                                                                                     
        const float HeroRegenLabelMaxW = OzLayout.UnitHpValueRX - 48f - OzLayout.UnitNameX;
    }
}
