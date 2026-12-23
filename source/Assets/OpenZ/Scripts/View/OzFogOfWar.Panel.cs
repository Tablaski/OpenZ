// OpenZ (GPL-3.0) - version 1.4, FOG OF WAR: its row on the testing panel (Alt+P): on / off for this match, the three styles, the planet, cover again.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                                
                                                                                                                                           
                                                                                                                                           
                                                                                                                                          
                                                                                                                         
                  
    public sealed partial class OzFogOfWar
    {
        RectTransform panel; OzText panelState, panelCost; float panelNextText;
        readonly List<RectTransform> panelBtns = new List<RectTransform>(6);
        readonly List<Image> panelBgs = new List<Image>(6);
        readonly List<OzText> panelLabels = new List<OzText>(6);
        const float BtnW = 96f, BtnH = 30f, BtnGap = 8f, PPad = 12f, PHead = 22f;
        static readonly string[] BtnNames = { "FOG ON", "CLOUD SEA", "CLOUD BANKS", "MIST LAYERS", "PLANET AUTO", "COVER AGAIN", "COLOUR TODAY", "COVER 100 %" };

                                                                                                                                                        
                                                                                                                                                  
                                                                         
        public static bool PanelDrawn = false;

        void PanelStep()
        {
            bool want = PanelDrawn && OzCheatSpawner.Visible && !OzUeHooks.NoCheatPanel;
            if (!want) { if (panel && panel.gameObject.activeSelf) panel.gameObject.SetActive(false); return; }
            if (!panel && !PanelBuild()) return;
            if (!panel.gameObject.activeSelf) { panel.gameObject.SetActive(true); panelNextText = 0f; }
            if (Time.unscaledTime >= panelNextText) { panelNextText = Time.unscaledTime + 0.5f; PanelText(); }
            var hud = OpenZHud.I; var m = Mouse.current;
            if (hud == null || m == null || hud.Modal || !m.leftButton.wasPressedThisFrame) return;
            Vector2 mp = m.position.ReadValue();
            for (int i = 0; i < panelBtns.Count; i++)
                if (OpenZHud.Contains(panelBtns[i], mp)) { PanelAct(i); panelNextText = 0f; break; }
        }

        bool PanelBuild()
        {
            var hud = OpenZHud.I; if (hud == null || !hud.Root) return false;
            panelBtns.Clear(); panelBgs.Clear(); panelLabels.Clear();                                       // a rebuilt HUD: the old plate went with it
            float w = PPad * 2f + BtnNames.Length * BtnW + (BtnNames.Length - 1) * BtnGap, h = PPad + PHead + BtnH + 8f + 14f + PPad * 0.5f;
            panel = Hud.Node("CheatFogOfWar", hud.Root);
            panel.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(w, h));                                                   
            Hud.Plate(panel, "md", PHead + 6f, OzUi.Amber);
            Hud.Label(panel, "Title", "FOG OF WAR · TESTING", 12, OzUi.Ink, 0.16f).At(PPad, 8);
            panelState = Hud.Label(panel, "State", "", 10, OzUi.AmberHi, 0.1f, OzStyle.Plain).At(w - PPad, 10, OzH.R, false, 260);
            for (int i = 0; i < BtnNames.Length; i++)
            {
                var cell = Hud.Node("Fow_" + i, panel).TL(PPad + i * (BtnW + BtnGap), PPad + PHead, BtnW, BtnH);
                var bg = Hud.Img(cell, "Bg", OzUi.A(OzUi.GM950, 0.75f)); bg.rectTransform.TL(0, 0, BtnW, BtnH);
                Hud.Border(bg.transform, OzUi.A(OzUi.Amber, 0.55f));
                var lb = Hud.Label(cell, "Name", BtnNames[i], 10, OzUi.Ink, 0.08f).At(BtnW * 0.5f, BtnH * 0.5f, OzH.C, true, BtnW - 6f);
                panelBtns.Add(cell); panelBgs.Add(bg); panelLabels.Add(lb);
            }
            panelCost = Hud.Label(panel, "Cost", "", 9, OzUi.Muted, 0.06f, OzStyle.Plain).At(PPad, PPad + PHead + BtnH + 6f, OzH.L, false, w - 2f * PPad);
            hud.AddBlocker(panel);
            return true;
        }

                                                                                                                                        
                                                                                                                                                   
        public const string PanelUnranked = "TESTING OVERLAY USED · NOT IN THE TABLE";
                                                                                                                                        
                                                                                                                                         
                                                                                                                                             
        static bool panelSession;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void PanelSessionReset() => panelSession = false;

        void PanelAct(int i)
        {
            AudioDirector.UI("ui_click");
            if (game && game.IsMayhem && i != 5) OzHighScores.Unranked = PanelUnranked;                                                                                                 
            if (i != 0 && i != 5) panelSession = true;                                                                                                                                                                              
            if (i == 0)
            {
                if (!SetForced(!wanted, out var refused) && OpenZHud.I) OpenZHud.I.Toast("FOG OF WAR IS NEVER ON HERE: " + refused.ToUpperInvariant(), HudStyle.Danger);
                return;
            }
            if (i >= 1 && i <= 3) { SessionLook = i - 1; return; }                                                                                                                              
            if (i == 4) { PlanetOverride = planetOverride >= Palettes.Length - 1 ? -1 : planetOverride + 1; return; }      // AUTO, DESERT, JUNGLE, CITY, VOLCANO, ARCTIC (1.4 fog_biome_looks)
            if (i == 5) CoverAgain();
            if (i == 6) { panelColour = true; ColourIdea = colourIdea + 1; }                                                                                                                
            if (i == 7) { panelCover = true; Cover = CoverLevels[(CoverStep() + 1) % CoverLevels.Length]; }                                                                                  
        }

        /// <summary>The see-through level nearest the cover on screen.</summary>
        static int CoverStep()
        {
            int b = 0;
            for (int i = 1; i < CoverLevels.Length; i++) if (Mathf.Abs(CoverLevels[i] - cover) < Mathf.Abs(CoverLevels[b] - cover)) b = i;
            return b;
        }

        void PanelText()
        {
            if (!panel) return;
            panelLabels[0].Set(wanted ? "FOG OFF" : "FOG ON");
            for (int i = 0; i < 3; i++) panelBgs[i + 1].color = OzUi.A(i == look ? OzUi.AmberLo : OzUi.GM950, 0.75f);
            panelLabels[4].Set(planetOverride < 0 ? "PLANET AUTO" : PlanetNames[planetOverride]);
            panelBgs[4].color = OzUi.A(planetOverride >= 0 ? OzUi.AmberLo : OzUi.GM950, 0.75f);
            panelLabels[6].Set("COLOUR " + ColourNames[ColourNow]);
            panelBgs[6].color = OzUi.A(colourIdea != ColourToday ? OzUi.AmberLo : OzUi.GM950, 0.75f);
            panelLabels[7].Set($"COVER {CoverNow * 100f:0} %");
            panelBgs[7].color = OzUi.A(cover < 0.999f ? OzUi.AmberLo : OzUi.GM950, 0.75f);
            string src = forceSession > 0 ? "testing panel" : forceSession < 0 ? "testing panel" : "MAYHEM";                                            
            panelState.Set(wanted ? $"ON ({src}) · {LookName} · {PlanetName.Replace(" (testing panel)", "")}" : "OFF · " + (why ?? ""));
            panelCost.Set(wanted ? $"cost {CostMs()[5]:0.000} ms a frame · explored {(mask != null ? mask.ExploredShare() * 100f : 0f):0} % · hidden units {HiddenViews} · colour {ColourNames[ColourNow]} · cover {CoverNow * 100f:0} %{(BiomeEases ? $" (now {CoverNow * 100f:0.0} %) easing {BiomeLook.CoverMin * 100f:0}-{BiomeLook.CoverMax * 100f:0} ({BiomeLook.Biome})" : "")}"
                                   + (GpuTiming ? $" · GPU {GpuMsField:0.00} + {GpuMsCloud:0.00} + {GpuMsComposite:0.00} ms" : "") : "the reveal map is not running in this match");
        }
    }
}
