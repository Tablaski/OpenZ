using TMPro;
using UnityEngine;

namespace OpenZ
{
                                                                                                                                   
                                                                                                                                            
                                                                                                                                       
                         
                                                                                                                                          
                                                                                         
                                                                                                                                           
                                                                                                                                          
                                                                                                                                   
    public partial class OpenZMainMenu
    {
        Material fcHaloMat;

                                                                                                                                          
                                                                                                                                    
        static void FcWake(RectTransform card) { if (card && !card.gameObject.activeSelf) card.gameObject.SetActive(true); }

        /// <summary>FcLabel: a card text is a UI text from its first measure (what its wake-up would set).</summary>
        static void FcUiText(TMP_Text t) { if (t && !t.isOrthographic) t.isOrthographic = true; }

                                                                                                                                                 
        void FcHaloLook()
        {
            if (!fcVsHalo || !fcVsHalo.enabled) return;
            if (!fcHaloMat)
            {
                if (!fcRig || !fcRig.Figure) return;
                fcHaloMat = new Material(fcRig.Figure) { name = "OzPosterFigure (faction VS halo)", hideFlags = HideFlags.DontSave };
                OzFactionLook.SetHalo(fcHaloMat);
            }
            if (fcVsHalo.material != fcHaloMat) fcVsHalo.material = fcHaloMat;
            fcHaloMat.SetColor(FcPaperBehind, FcVsBehind());
        }

        /// <summary>The screen's colour behind the VS sign (sRGB): the backdrop, the mood's even wash and its round glow there.</summary>
        Color FcVsBehind()
        {
            int gs = fcMood < 0f ? OzFaction.Red : OzFaction.Blue;
            var gp = fc[gs];
            if (gp == null) return OzFaction.PaperBehind(fcMood, 0f);
            var vs = fcLayout.vs;
            float dx = (vs.center.x - (gp.x + gp.w * 0.5f)) * fcLayout.scale, dy = (vs.center.y - (gp.y + gp.h * 0.5f)) * fcLayout.scale;
            return OzFaction.PaperBehind(fcMood, OzFaction.GlowAt(dx, dy));
        }

        /// <summary>CloseFactionDeck: the halo's material goes with the screen.</summary>
        void FcHaloLookClose()
        {
            if (fcVsHalo && fcVsHalo.material == fcHaloMat) fcVsHalo.material = null;
            if (fcHaloMat) { Destroy(fcHaloMat); fcHaloMat = null; }
        }

                                                                                                                             
        public Material ProofVsHaloMat => fcHaloMat;
        public Color ProofVsBehind => FcVsBehind();
    }
}
