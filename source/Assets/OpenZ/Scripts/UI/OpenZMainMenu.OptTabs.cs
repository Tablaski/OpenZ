using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    // ============================================================================================================================
    // OPTIONS tabs (main menu). The modal had every setting in one tall column. Now a tab strip sits under the title
    // (shared settings followed by the main-menu-only REPLAYS page) and every row carries the tab of its label (OzSettingTips.TabOf,
    // one table for this menu and the pause menu). Only the open tab's rows are active and they are placed from the top. MAIN
    // also holds the volume sliders (the TabMain page). The modal is OptW wide (was OzLayout.PauseW)
    // and as tall as its tallest tab.
    // Hooks in the other parts: BuildOptions -> OptMainPage, ExeOptions -> BuildOptTabs, Keys -> StepOptTab, DragSliders (MAIN
    // only), AddToggle / AddCycle (Toggle.tab).
    // ============================================================================================================================
    public partial class OpenZMainMenu
    {
        /// <summary>v1.3: the most rows a tab shows at the roomy spacing (OzLayout.OptToggleStep); a longer tab is spaced closer.</summary>
        const int RoomyRows = 9;
        const float OptW = 600f;                                                                              // panel units; x optionsScale on the canvas
        const float MainOptionsVolumeOffset = OzLayout.OptSliderY0 + OzLayout.OptTabShift - OzLayout.OptTabRowY0;
        int optTab; RectTransform optMainPage, analysisPage;
        System.Action refreshAnalysis;
        OzGraphicsQualityButtons graphicsQuality;
        OzHoverSounds hoverSounds;
        OzMusicMode musicMode;
        readonly List<HudButton> optTabBtns = new List<HudButton>();

        /// <summary>BuildOptions: the page for MAIN's volume sliders.</summary>
        RectTransform OptMainPage(RectTransform p)
        {
            optMainPage = Hud.Node("TabMain", p); optMainPage.Fill(0f, -OzLayout.OptTabShift, 0f, OzLayout.OptTabShift);
            return optMainPage;
        }

        /// <summary>ExeOptions, after the last row: the tab strip, then every tab's rows from the top in the table's order.
        /// Returns the plate height: the tallest tab.</summary>
        float BuildOptTabs(RectTransform p)
        {
            float x = OzLayout.OptX, w = OptW - 2 * OzLayout.OptX, tallest = 530f; int n = OzSettingTips.TabNames.Length + 1;
            const float analysisWidth = 136;
            float bw = (w - analysisWidth) / (n - 1) - OzLayout.OptTabGap;
            optTabBtns.Clear();
            for (int i = 0; i < n; i++)
            {
                int id = i;
                bool analysis = i == n - 1;
                string label = analysis ? OzBattleOptions.AnalysisTab : OzSettingTips.TabNames[i];
                float width = analysis ? analysisWidth : bw;
                var b = HudButton.Make(p, "Tab" + i, label, new Vector2(width, OzLayout.OptTabH), HudButtonKind.Small, 11, 0.04f);
                OzForkOptions.Highlight(b, label);
                b.Rt.Place(new OzRect(x + i * (bw + OzLayout.OptTabGap), OzLayout.OptTabY, width, OzLayout.OptTabH));
                AddHot(b.Rt, View.Main, () => ShowOptTab(id), null, b, "ui_tab_switch", Side.Options);
                optTabBtns.Add(b);
            }
            Hud.Img(p, "TabRule", OzUi.A(OzUi.Amber, 0.35f)).rectTransform.Place(new OzRect(x, OzLayout.OptTabY + OzLayout.OptTabH + 3f, w, 1f));
            foreach (var t in toggles)
                optionSearch.Add(t.tab, t.row.Rt, t.label, OzSettingTips.For(t.label));
            foreach (var slider in sliders)
                optionSearch.Add(OzSettingTips.TabMain, slider.track, slider.title, "Volume " + slider.bus);
            BuildAnalysisOptions(p);
            for (int tab = 0; tab < n - 1; tab++)
            {
                var rows = toggles.FindAll(t => t.tab == tab);
                rows.Sort((r1, r2) => { int o = OzForkOptions.Compare(r1.label, r2.label); return o != 0 ? o : toggles.IndexOf(r1).CompareTo(toggles.IndexOf(r2)); });
                float top = tab == OzSettingTips.TabMain ? OzLayout.OptToggleY0 + OzLayout.OptTabShift - MainOptionsVolumeOffset : OzLayout.OptTabRowY0;
                float step = OzLayout.OptToggleStep, rowH = OzLayout.OptToggleH;
                if (rows.Count > RoomyRows) { step = OzLayout.OptToggleStep * (RoomyRows - 1) / (rows.Count - 1); rowH = Mathf.Min(rowH, step - 4f); }   // v1.3: more rows than fit: the tab keeps a 9-row tab's height
                float extraHeight = 0f;
                for (int k = 0; k < rows.Count; k++)
                {
                    float height = OzSettingTips.RowHeight(rows[k].label, rowH);
                    rows[k].row.Rt.Place(new OzRect(x, top + step * k + extraHeight, w, height));
                    extraHeight += height - rowH;
                }
                tallest = Mathf.Max(tallest, top + step * rows.Count + extraHeight + 22f);
            }
            ShowOptTab(Mathf.Clamp(optTab, 0, n - 1));                                                       // a rebuild (resolution change) keeps the open tab
            return tallest;
        }

        void BuildAnalysisOptions(RectTransform panel)
        {
            analysisPage = Hud.Node("Replays", panel);
            analysisPage.Fill();
            var accent = OzForkOptions.Accent;
            var rows = new HudButton[4];
            var markers = new GameObject[rows.Length];
            var rates = new[] { 24, 30, 60 };
            var fps = new HudButton[rates.Length];
            const float x = OzLayout.OptX, width = OptW - 2 * x;

            void Text(RectTransform parent, string text, float left, float y, float w, int size, Color color) =>
                Hud.Label(parent, text, text, size, color, 0f).At(left, y, OzH.L, true, w);

            HudButton Choice(string name, string label, float left, float top, float w, System.Action choose)
            {
                var b = HudButton.Make(analysisPage, name, label, new Vector2(w, 32), HudButtonKind.Small,
                    12, 0f, flat: true);
                b.Rt.Place(new OzRect(left, top, w, 32));
                b.SelectedColor = b.SelectedLabelColor = accent;
                AddHot(b.Rt, View.Main, () => { choose(); refreshAnalysis(); }, null, b, "ui_click", Side.Options);
                return b;
            }

            void Mode(int index, string saved, string sent)
            {
                var row = rows[index] = Choice("Analysis mode " + index, null, x, 178 + 36 * index, width,
                    () => OzBattleOptions.AnalysisMode = index);
                var marker = Hud.Img(row.Content, "Selected mode", accent);
                marker.rectTransform.Place(new OzRect(4, 5, 4, 22));
                markers[index] = marker.gameObject;
                Text(row.Content, index >= 2 ? "ON" : "OFF", 15, 16, 65, 13, OzUi.Ink);
                Text(row.Content, saved, 90, 16, 175, 13, OzUi.Ink);
                Text(row.Content, sent, 272, 16, 274, 13, OzUi.Ink);
            }

            Text(analysisPage, "MATCH ANALYSIS & BUG REPORTS", x, 96, width, 16, accent);
            Text(analysisPage, "Choose one row. With Debug on, double-tap Tab to report a bug.", x, 120, width, 13, OzUi.Ink);
            Text(analysisPage, "Review saved matches in Replay Games > Analysis.", x, 138, width, 13, OzUi.Ink2);
            Text(analysisPage, "DEBUG", x + 15, 163, 65, 11, OzUi.Ink2);
            Text(analysisPage, "SAVED ON THIS DEVICE", x + 90, 163, 175, 11, OzUi.Ink2);
            Text(analysisPage, "SENT TO VALKOGNITO", x + 272, 163, 274, 11, OzUi.Ink2);
            Mode(0, "No matches", "Nothing");
            Mode(1, "Every match", "Nothing");
            Mode(2, "Every match", "Only matches you report");
            Mode(3, "Every match", "Every match, even without a report");

            const string fpsTip = "REPLAY RECORDING FPS|Estimated storage per minute of play\n" +
                "24 FPS     0.1 to 0.7 MB\n30 FPS     0.1 to 0.8 MB\n60 FPS     0.2 to 1.6 MB\n" +
                "Busy battles and short recordings can use more. Only new REC replays use this setting.|";
            var caption = Hud.Label(analysisPage, "Replay FPS", OzBattleOptions.ReplayFpsLabel, 15, accent, 0f)
                .At(x, 356, OzH.L, true, 244);
            AddHot(caption.rectTransform, View.Main, null, null, null, null, Side.Options);
            optTips[caption.rectTransform] = fpsTip;
            for (int i = 0; i < rates.Length; i++)
            {
                int rate = rates[i];
                fps[i] = Choice("Replay FPS " + rate, rate + " FPS", 284 + i * 100, 340, 92, () => OzBattleOptions.ReplayFps = rate);
                optTips[fps[i].Rt] = fpsTip;
            }
            Text(analysisPage, "24 saves space. 30 balances size and motion. 60 is smoother with larger files.", x, 394, width, 13, OzUi.Ink);
            Text(analysisPage, "Only new REC replays change. Debug keeps up to 30 seconds for review.", x, 416, width, 13, OzUi.Ink2);

            optionSearch.Add(OzSettingTips.TabNames.Length, rows[0].Rt, "Debug analysis bug reports save matches");
            optionSearch.Add(OzSettingTips.TabNames.Length, caption.rectTransform, "Replay recording FPS frame rate");
            refreshAnalysis = () =>
            {
                int mode = OzBattleOptions.AnalysisMode, rate = OzBattleOptions.ReplayFps;
                for (int i = 0; i < rows.Length; i++)
                {
                    SetSelected(rows[i], i == mode);
                    markers[i].SetActiveFast(i == mode);
                }
                for (int i = 0; i < rates.Length; i++) SetSelected(fps[i], rates[i] == rate);
            };
        }

        /// <summary>Show the selected tab's rows and the volume sliders on MAIN.</summary>
        void ShowOptTab(int tab)
        {
            optionSearch?.Reset();
            optTab = tab; dragging = null;
            bool analysis = tab == OzSettingTips.TabNames.Length;
            if (analysisPage) analysisPage.gameObject.SetActiveFast(analysis);
            if (analysis) refreshAnalysis?.Invoke();
            foreach (var t in toggles) t.row.Rt.gameObject.SetActiveFast(t.tab == tab && OzSettingTips.Visible(t.label));
            if (tab == OzSettingTips.TabGraphics) graphicsQuality.Refresh();
            if (tab == OzSettingTips.TabMain) hoverSounds.Refresh();
            if (tab == OzSettingTips.TabMain) musicMode.Refresh();
            if (optMainPage) optMainPage.gameObject.SetActiveFast(tab == OzSettingTips.TabMain);
            for (int i = 0; i < optTabBtns.Count; i++) SetSelected(optTabBtns[i], i == tab);
        }

        /// <summary>Keys, OPTIONS open: left / right step through the tabs; the ends answer.</summary>
        void StepOptTab(int dir)
        {
            int to = Mathf.Clamp(optTab + dir, 0, optTabBtns.Count - 1);
            if (to == optTab) { Sfx("ui_disabled"); return; }
            Sfx("ui_tab_switch"); ShowOptTab(to);
        }

        // ---------------------------------------------------------------- proof hooks (Play only)
        public void ProofOptTab(int tab) { if (optTabBtns.Count > 0) ShowOptTab(Mathf.Clamp(tab, 0, optTabBtns.Count - 1)); }
        public int ProofOptTabOpen => optTab;
        /// <summary>The labels of the rows shown now, in creation order, " | " between them.</summary>
        public string ProofOptTabRows
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                foreach (var t in toggles) if (t.row.Rt.gameObject.activeSelf) { if (sb.Length > 0) sb.Append(" | "); sb.Append(t.label); }
                return sb.ToString();
            }
        }
        /// <summary>The screen point in the middle of a tab button (for ProofClickAt).</summary>
        public Vector2 ProofOptTabPoint(int tab)
        {
            if (optTabBtns.Count == 0) return default;
            var rt = optTabBtns[Mathf.Clamp(tab, 0, optTabBtns.Count - 1)].Rt;
            return RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
        }
        void EndVolumeDrag()
        {
            if(dragging==null)return;
            PlayerPrefs.SetFloat(dragging.key,dragging.v);
            PlayerPrefs.Save();
            dragging=null;
        }
        void RevealSetting(Toggle t) => ShowOptTab(t.tab);

    }
}
