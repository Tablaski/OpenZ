using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                            
                                                                                                                                                  
                                                                                                                                       
                                                                                               
                                                                                                                                                  
                                                                                                                                           
                                                                                                                                
                                                                
                                                                                                                                                
                                                                                                                                
                                                                                                                                                     
                      
                  
    public partial class OpenZUnitOverlay
    {
        /// <summary>The switch: true = the thermometer art; false = today's rectangles (tube, square bulb, fill bar) exactly.</summary>
        public static bool ThermoArt = true;
        /// <summary>The art's size in canvas units (1 unit = 1 px at 1080p and UI scale 100 %; the overlay never scales with the camera zoom).</summary>
        public static float ThermoArtW = 12f, ThermoArtH = 30f;
        /// <summary>The liquid sprite's vertical fill at 0 % and 100 % (from the art: the bulb's liquid top 9.75 / 30, the column top 26.9 / 30).</summary>
        public static float ThermoArtFill0 = 0.325f, ThermoArtFill1 = 0.8967f;
        /// <summary>Left edge of the art right of the unit rectangle's centre (heat) / of the head's screen point (cold), canvas units: where
        /// today's 8-unit icon had its left edge (28 - 4 and 9 - 4), so the bigger art grows to the right and up, never over the health bar.</summary>
        public static float ThermoArtLavaLeft = 24f, ThermoArtColdLeft = 5f;
        /// <summary>Liquid tints: cold from icy light blue (a little cold) to deep ice blue (about to freeze); heat a red thermometer at every
        /// level, orange-red (a little hot) to deep red (about to melt; today's look went amber to red).</summary>
        public static Color ColdArtLow = new Color(0.45f, 0.82f, 1f), ColdArtHigh = new Color(0.13f, 0.5f, 1f);
        public static Color LavaArtLow = new Color(1f, 0.42f, 0.1f), LavaArtHigh = new Color(0.92f, 0.06f, 0.04f);

        const string ThermoBodyRel = "Bits/thermo_body", ThermoLiquidRel = "Bits/thermo_liquid", ThermoFrontRel = "Bits/thermo_front";
        static Sprite thermoBodyS, thermoLiquidS, thermoFrontS;
        static bool thermoArtLooked, thermoArtOk;

        static bool ThermoArtReady()
        {
            if (!thermoArtLooked)
            {
                thermoArtLooked = true;
                thermoBodyS = OzKit.GetSprite(ThermoBodyRel); thermoLiquidS = OzKit.GetSprite(ThermoLiquidRel); thermoFrontS = OzKit.GetSprite(ThermoFrontRel);
                thermoArtOk = thermoBodyS != null && thermoLiquidS != null && thermoFrontS != null;
                if (!thermoArtOk) Debug.LogWarning("[OpenZ] overlay thermometer art missing (Kit/Bits/thermo_*): the old thermometer look is drawn");
            }
            return thermoArtOk;
        }

        static Image ThermoArtImg(RectTransform parent, string name, Sprite s, Image.Type type)
        {
            var i = Hud.Img(parent, name, Color.white); i.raycastTarget = false;
            i.sprite = s; i.type = type; i.preserveAspect = false;
            var rt = i.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(ThermoArtW, ThermoArtH);
            return i;
        }

                                                                                                                                           
                                                                                                             
        static bool ThermoArtUse(Thermo t)
        {
            bool want = ThermoArt && ThermoArtReady();
            if (want && t.body == null)
            {
                t.body = ThermoArtImg(t.rt, "ThermoBody", thermoBodyS, Image.Type.Simple);
                t.liquid = ThermoArtImg(t.rt, "ThermoLiquid", thermoLiquidS, Image.Type.Filled);
                t.liquid.fillMethod = Image.FillMethod.Vertical; t.liquid.fillOrigin = (int)Image.OriginVertical.Bottom; t.liquid.fillAmount = ThermoArtFill0;
                t.front = ThermoArtImg(t.rt, "ThermoFront", thermoFrontS, Image.Type.Simple);
            }
            if (!t.artSet || t.art != want)
            {
                t.artSet = true; t.art = want;
                if (t.tube) t.tube.enabled = !want;
                t.bulb.enabled = !want; t.fillImg.enabled = !want;
                if (t.body != null) { t.body.enabled = want; t.liquid.enabled = want; t.front.enabled = want; }
                t.rt.sizeDelta = want ? new Vector2(ThermoArtW, ThermoArtH) : new Vector2(ThermoBulb, ThermoH + ThermoBulb);
            }
            return want;
        }

        /// <summary>The level (0..1, the same share the old fill bar showed) and the liquid's colour. Unity's Image setters only mark the mesh
        /// dirty when the value changed.</summary>
        static void ThermoArtSet(Thermo t, float h, Color c)
        {
            t.liquid.fillAmount = Mathf.Lerp(ThermoArtFill0, ThermoArtFill1, h);
            t.liquid.color = c;
        }
    }
}
