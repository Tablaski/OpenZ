using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                                  
                                                                                                                                             
                                                                                                                                                  
                                                                 
                                                                                                                                           
                                                             
                  
    public partial class OpenZUnitOverlay
    {
        readonly List<Thermo> coldThermos = new List<Thermo>();
        int coldThermoUsed;
        const float ColdThermoUp = 1.55f;   // m over the robot's feet (its head's height), where the tube's foot sits
        static readonly Color ColdThermoCool = new Color(0.35f, 0.72f, 1f), ColdThermoFull = new Color(0.9f, 0.98f, 1f);
        /// <summary>Checks: cold thermometers drawn in the last frame, and the highest fill among them.</summary>
        public static int ColdThermoShown; public static float ColdThermoTop;

        Thermo NextColdThermo()
        {
            if (coldThermoUsed >= coldThermos.Count)
            {
                var t = new Thermo { rt = Hud.Node("ColdThermo", root) };
                t.rt.anchorMin = t.rt.anchorMax = Vector2.zero; t.rt.pivot = new Vector2(0.5f, 0f); t.rt.sizeDelta = new Vector2(ThermoBulb, ThermoH + ThermoBulb);
                var tube = t.tube = Hud.Img(t.rt, "Tube", OzUi.A(Color.black, 0.8f)); tube.raycastTarget = false;
                tube.rectTransform.anchorMin = tube.rectTransform.anchorMax = new Vector2(0.5f, 0f); tube.rectTransform.pivot = new Vector2(0.5f, 0f);
                tube.rectTransform.anchoredPosition = new Vector2(0f, ThermoBulb - 2f); tube.rectTransform.sizeDelta = new Vector2(ThermoW, ThermoH);
                t.bulb = Hud.Img(t.rt, "Bulb", ColdThermoCool); t.bulb.raycastTarget = false;
                t.bulb.rectTransform.anchorMin = t.bulb.rectTransform.anchorMax = new Vector2(0.5f, 0f); t.bulb.rectTransform.pivot = new Vector2(0.5f, 0f);
                t.bulb.rectTransform.anchoredPosition = Vector2.zero; t.bulb.rectTransform.sizeDelta = new Vector2(ThermoBulb, ThermoBulb);
                t.fillImg = Hud.Img(t.rt, "Fill", ColdThermoCool); t.fillImg.raycastTarget = false; t.fill = t.fillImg.rectTransform;
                t.fill.anchorMin = t.fill.anchorMax = new Vector2(0.5f, 0f); t.fill.pivot = new Vector2(0.5f, 0f); t.fill.anchoredPosition = new Vector2(0f, ThermoBulb - 2f);
                coldThermos.Add(t);
            }
            var r = coldThermos[coldThermoUsed++]; r.rt.gameObject.SetActiveFast(true); return r;
        }

        void DrawColdThermos(Camera cam, float sf, ZWorld W)
        {
            coldThermoUsed = 0; ColdThermoShown = 0; ColdThermoTop = 0f;
            if (W.ColdSwimLive)
                foreach (var o in OzViewLoops.MinimapUnits ? W.UnitObjects : W.Objects)
                {
                    if (!o.IsRobot || o.Destroyed || o.KillAt >= 0 || o.ColdTicks <= 0) continue;
                    if (OzFogOfWar.Covers(o) || !BoardingView.FigureShown(o) || OzRadarBars.BarAlpha(o) <= OzRadarBars.Hidden) continue;
                    var sp = cam.WorldToScreenPoint(ViewPos(o) + Vector3.up * ColdThermoUp);
                    if (sp.z <= 0f) continue;
                    var t = NextColdThermo();
                    float h = Mathf.Clamp01((float)o.ColdShare);
                    if (ThermoArtUse(t))
                    {   // kit hud16_thermo_icons: the art's left edge where today's tube had it (9 - ThermoBulb / 2 right of the head's point)
                        t.rt.anchoredPosition = SnapU(new Vector2(sp.x / sf + ThermoArtColdLeft + ThermoArtW * 0.5f, sp.y / sf), sf);
                        ThermoArtSet(t, h, Color.Lerp(ColdArtLow, ColdArtHigh, h));
                    }
                    else
                    {
                        var c = Color.Lerp(ColdThermoCool, ColdThermoFull, h);
                        t.rt.anchoredPosition = SnapU(new Vector2(sp.x / sf + 9f, sp.y / sf), sf);
                        t.fill.sizeDelta = new Vector2(ThermoW - 2f, Mathf.Max(1f, (ThermoH - 1f) * h));
                        t.fillImg.color = c; t.bulb.color = c;
                    }
                    ColdThermoShown++; if (h > ColdThermoTop) ColdThermoTop = h;
                }
            for (int i = coldThermoUsed; i < coldThermos.Count; i++) coldThermos[i].rt.gameObject.SetActiveFast(false);
        }
    }
}
