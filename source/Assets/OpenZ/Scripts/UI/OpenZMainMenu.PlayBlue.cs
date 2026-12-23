using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
                                                                                                                                   
                                                                                                                                          
                                                                                                                                        
                                                                                                                                          
                                                                                                                                     
                                                                                                                                    
                                                                                           
                                                                          
                                                                                                       
                                                                                                          
                                                                                                                                           
                         
                                                                                                                   
                                                                                                                                             
                                        
                                                                                                                                   
    public partial class OpenZMainMenu
    {
                                                                                                                                           
        public const Key PlayBlueKey = Key.B;
        /// <summary>The least room between the card's tag OBJECTIVE and the side's name (canvas units).</summary>
        const float PbGapTag = 8f;

        RectTransform pbRoot, pbHot, pbTip; OzText pbLabel; OzText shuttleLockRow;
        float pbLabelW, pbGap; int pbShownState = -1;
        /// <summary>Checks: toggles by click or key, key presses where the box is not offered.</summary>
        public static int PlayBlueToggles { get; private set; }
        public static int PlayBlueKeyRefused { get; private set; }

                                                                                                                                             
                                                                         
        float PlayBlueNeed()
        {
            if (!PbLabelLive) pbLabel = Hud.Label(cardRt, "PlayBlueLabel", OzFaction.SideName(false), 10, OzUi.Ink2, 0.2f, OzStyle.Plain);   // one per build (a new screen size builds the bar again)
            float lw = 0f;
            for (int b = 0; b < 2; b++) { pbLabel.Set(OzFaction.SideName(b == 1)); lw = Mathf.Max(lw, pbLabel.preferredWidth); }
            pbLabelW = lw;
            cardTag.Set(OzDeployBar.CardTag);
            return cardTag.preferredWidth + PbGapTag + pbLabelW;
        }

                                                                                                                   
        bool PbLabelLive => pbLabel != null && pbLabel.rectTransform && cardRt && pbLabel.rectTransform.IsChildOf(cardRt);

                                                                                                                                           
                                                              
        void BuildPlayBlue(RectTransform p, OzDeployBar.Layout L, float tx, float w)
        {
            if (!PbLabelLive) PlayBlueNeed();
            float right = w - OzDeployBar.CardBoxPadR, ty = OzDeployBar.LabelY - OzDeployBar.CardY;
            pbRoot = Hud.Node("PlayBlue", cardRt).Place(new OzRect(0, 0, w, OzDeployBar.CardH));
            pbLabel.rectTransform.SetParent(pbRoot, false);
            pbLabel.At(right, ty, OzH.R, false, pbLabelW + 4f);
            cardTag.Set(OzDeployBar.CardTag);
            pbGap = right - pbLabelW - (tx + cardTag.preferredWidth);                                          // the room between OBJECTIVE and the name (a check: at least 6 u)
            pbHot = null; pbTip = null;                                                                                                                                              
            pbShownState = -1;
            ShowPlayBlue();
        }

        /// <summary>RefreshDeployConsole, every frame on the battlefield screen: the side's name.</summary>
        void RefreshPlayBlue()
        {
            if (!pbRoot) return;
            ShowPlayBlue();
        }

        /// <summary>The name as the side stands: GENERAL ZOD in red text, GENERAL EVILZOD in blue; hidden where the blue side is not offered
        /// ('Zod exact': always red).</summary>
        void ShowPlayBlue()
        {
            bool offered = OzPlayBlue.Offered(), on = OzPlayBlue.BoxOn;
            if (pbRoot.gameObject.activeSelf != offered) pbRoot.gameObject.SetActive(offered);
            if (!offered) return;
            string name = OzFaction.SideName(on);
            if (pbLabel.text != name) pbLabel.Set(name);
            pbLabel.color = on ? (Color)OzUi.BlueText : (Color)OzUi.RedText;
            int st = on ? 1 : 0;
            if (st != pbShownState) { pbShownState = st; cardFor = -1; }                                    // the card's words follow at once (RefreshObjectiveCard)
        }

        /// <summary>A click on the line or the key (where the box is not offered: ui_disabled).</summary>
        void TogglePlayBlue(bool byKey)
        {
            if (!OzPlayBlue.Offered()) { if (byKey) { PlayBlueKeyRefused++; Sfx("ui_disabled"); } return; }
            bool on = !OzPlayBlue.Box;
            OzPlayBlue.Box = on;                                                                              // saved at once
            PlayBlueToggles++;
            Sfx(on ? "ui_toggle_on" : "ui_toggle_off");
            if (pbRoot) ShowPlayBlue();
            RefreshObjectiveCard(true);
            Debug.Log($"[OpenZ Menu] PLAY AS BLUE box: {(on ? "ON (experimental: you command blue, the CPU red)" : "OFF")} ({OzPlayBlue.Pref} {(on ? 1 : 0)}, saved)");
        }

                                                                                                                                         
                                                                                                                                           
                                                                                             
        bool pbByPlayer;
        void DeployByPlayer() { pbByPlayer = true; try { Deploy(); } finally { pbByPlayer = false; } }

        /// <summary>RefreshObjectiveCard: the card shows blue's objective while the box is on.</summary>
        bool PlayBlueCard => OzPlayBlue.BoxOn;
        string PlayBlueCardWords(string headline) => OzPlayBlue.CardWords(headline);

        /// <summary>The SHUTTLE block (UI/OpenZMainMenu.ShuttleStart.cs): locked while the box is on (levels 16 and 17).</summary>
        bool PlayBlueLocksShuttle() => OzPlayBlue.LocksShuttle(levels[focusCard].Id);

                                                                                                                                       
        void PlayBlueShuttleWords()
        {
            bool blue = PlayBlueLocksShuttle() && OpenZDifficulty.Level != GameDifficulty.Hard;
            string row = blue ? OzPlayBlue.ShuttleLockedRow : OzShuttleStart.LockedRowFor(OpenZDifficulty.Choice), hint = blue ? OzPlayBlue.ShuttleLockedHint : OzShuttleStart.LockedHint;
            if (shuttleLockRow != null && shuttleLockRow.text != row) shuttleLockRow.Set(row);
            if (shuttleLockHint != null && shuttleLockHint.text != hint) shuttleLockHint.Set(hint);
        }

                                                                                                                    
        public RectTransform ProofPlayBlueHot => pbHot;
        public RectTransform ProofPlayBlueLine => pbRoot;
        public RectTransform ProofPlayBlueTip => pbTip;
        /// <summary>The room between the card's tag OBJECTIVE and the PLAY AS BLUE label (canvas units).</summary>
        public float ProofPlayBlueGap => pbGap;
        public void ProofPlayBlueTipHover(bool on) { }                                                                                                                                    
        public void ProofTogglePlayBlue(bool byKey) => TogglePlayBlue(byKey);
        public void ProofDeploy() => DeployByPlayer();                                                                                                                       
                                                                                                                                                 
        public string ProofPlayBlueText => (cardHead != null ? cardHead.text : "") + " | " + (cardSub != null ? cardSub.text : "") + " | "
                                           + (shuttleLockK > 0.5f ? (shuttleLockRow != null ? shuttleLockRow.text : "") + " / " + (shuttleLockHint != null ? shuttleLockHint.text : "") : "LIVE");
    }
}
