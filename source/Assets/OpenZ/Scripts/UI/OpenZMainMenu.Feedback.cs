using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{

    // ============================================================================================================================
    // The line "Share your ideas, report bugs,
    // request features" + a BUG REPORTS & SUGGESTIONS button at the end of the ROADMAP and CHANGES & UPDATES scroll views (the
    // same minimal big-type style), click = ui_click + OzFeedback.Open (Application.OpenURL, the system browser). A button's hot
    // area only lives while the whole button is inside its scroll view (like the credits links), so a button scrolled under the
    // header or the footer never takes a click.
    // ============================================================================================================================
    public partial class OpenZMainMenu
    {
        const float ReportMenuWidth = 1736;
        RectTransform reportsRt;
        CanvasGroup reportsCg;
        UnityEngine.UI.RawImage reportExample;
        System.Action refreshReportModes;

        // Both views edit the same two preferences. Only the visible view needs a refresh.
        System.Action BuildAnalysisModes(RectTransform parent, Side owner, float x, float top, out RectTransform first)
        {
            const float width = OptW - 2 * OzLayout.OptX;
            var rows = new HudButton[4];
            var markers = new GameObject[rows.Length];
            var accent = OzForkOptions.Accent;
            void Refresh()
            {
                int mode = OzBattleOptions.AnalysisMode;
                for (int i = 0; i < rows.Length; i++)
                {
                    SetSelected(rows[i], i == mode);
                    markers[i].SetActiveFast(i == mode);
                }
            }

            void Column(RectTransform p, string value, float left, float w, bool title = false) =>
                Hud.Label(p, value, value, title ? 11 : 13, title ? OzUi.Ink2 : OzUi.Ink, 0f)
                    .At(title ? x + left : left, title ? top - 15 : 16, OzH.L, true, w);

            void Mode(int index, string saved, string sent)
            {
                var row = rows[index] = HudButton.Make(parent, "Analysis mode " + index, null,
                    new Vector2(width, 32), HudButtonKind.Small, 12, 0f, flat: true);
                row.Rt.Place(new OzRect(x, top + 36 * index, width, 32));
                row.SelectedColor = row.SelectedLabelColor = accent;
                AddHot(row.Rt, View.Main, () => { OzBattleOptions.AnalysisMode = index; Refresh(); }, null, row, "ui_click", owner);
                var marker = Hud.Img(row.Content, "Selected mode", accent);
                marker.rectTransform.Place(new OzRect(4, 5, 4, 22));
                markers[index] = marker.gameObject;
                Column(row.Content, index >= 2 ? "ON" : "OFF", 15, 65);
                Column(row.Content, saved, 90, 175);
                Column(row.Content, sent, 272, 274);
            }

            Column(parent, "DEBUG", 15, 65, true);
            Column(parent, "SAVED ON THIS DEVICE", 90, 175, true);
            Column(parent, "SENT TO VALKOGNITO", 272, 274, true);
            Mode(0, "No matches", "Nothing");
            Mode(1, "Every match", "Nothing");
            Mode(2, "Every match", "Only matches you report");
            Mode(3, "Every match", "Every match, even without a report");
            first = rows[0].Rt;
            return Refresh;
        }

        void RefreshReportMenu()
        {
            refreshReportModes();
            if (!reportExample.texture)
                reportExample.texture = Resources.Load<Texture2D>("OpenZ/BugReport");
            reportExample.color = reportExample.texture ? Color.white : Color.clear;
        }

        void BuildReportMenu()
        {
            var p = reportsRt = SidePanel("Bug reports", "Panels/options_panel", out reportsCg);
            const float w = ReportMenuWidth, h = 948;
            void Box(RectTransform parent, string name, float x, float y, float width, float height, Color color) =>
                Hud.Img(parent, name, color).rectTransform.Place(new OzRect(x, y, width, height));
            void Line(RectTransform parent, string text, float x, float y, float width, float size, Color color) =>
                Hud.Label(parent, text, text, size, color, 0f).At(x, y, OzH.L, true, width);
            void Key(float x)
            {
                Box(p, "Key", x, 226, 104, 55, OzUi.GM950);
                Box(p, "Key edge", x, 278, 104, 3, OzUi.Ink2);
                Hud.Label(p, "Tab", "TAB", 26, OzUi.Ink).At(x + 52, 252, OzH.C, true, 96);
            }

            var ink = OzUi.Ink;
            var gold = OzUi.Amber;
            var muted = OzUi.Ink2;
            Box(p, "Surface", 3, 3, w - 6, h - 6, OzUi.GM900);
            Box(p, "Accent", 0, 25, 6, 48, gold);
            Line(p, OzFeedback.Button, 48, 50, 1240, 40, ink);
            Line(p, "OPENZ-VK", 1510, 50, 176, 24, OzForkOptions.Brand);
            Box(p, "Header", 48, 98, 1640, 1, OzUi.A(muted, .45f));
            Line(p, "Report a bug during a match", 48, 146, 640, 29, ink);
            Line(p, "Choose a Debug ON row below before starting a match.", 48, 193, 640, 21, ink);
            Key(48);
            Key(175);
            Line(p, "Press Tab twice quickly to open the report.", 302, 252, 390, 19, gold);
            Line(p, "Drag the timeline back up to 30 seconds to find the bug.", 48, 323, 640, 21, ink);
            Line(p, "Describe what went wrong and highlight it on the map.", 48, 359, 640, 21, ink);
            Line(p, "Select SUBMIT REPORT to resume play.", 48, 395, 640, 21, gold);
            Box(p, "Settings divider", 48, 442, 640, 1, OzUi.A(muted, .45f));
            Line(p, "GAME ANALYSIS", 48, 487, 640, 28, OzForkOptions.Accent);
            Line(p, "Choose which matches to save and share.", 48, 529, 640, 21, ink);
            var modes = Hud.Node("Game analysis", p).Place(new OzRect(48, 570, 552, 170));
            modes.localScale = Vector3.one * (640f / 552);
            refreshReportModes = BuildAnalysisModes(modes, Side.Reports, 0, 25, out _);
            Line(p, "Uploads run while you are in local menus.", 48, 803, 640, 18, muted);

            Line(p, "IN-GAME EXAMPLE", 744, 146, 944, 21, gold);
            var game = Hud.Node("Example", p).Place(new OzRect(744, 180, 944, 531));
            Box(game, "Background", 0, 0, 944, 531, OzUi.GM950);
            Line(game, "Double-click a unit or drag to mark an area.", 32, 260, 550, 20, ink);
            reportExample = Raw(game, "Highlighted incident");
            var form = Hud.Node("Example report", game).Place(new OzRect(645, 42, 284, 340));
            Box(form, "Panel", 0, 0, 284, 340, OzUi.GM900);
            Line(form, "DEBUG REPORT", 14, 24, 256, 18, ink);
            Line(form, "WHAT HAPPENED?", 14, 59, 256, 14, gold);
            Box(form, "Description", 14, 76, 256, 74, OzUi.GM950);
            Line(form, "My robots stopped at the junction", 22, 98, 240, 14, ink);
            Line(form, "instead of following the road north.", 22, 120, 240, 14, ink);
            Line(form, "HIGHLIGHTS", 14, 175, 256, 14, gold);
            Line(form, "Double-click a unit to highlight it.", 14, 203, 256, 14, ink);
            Line(form, "Drag on the map to draw an area.", 14, 225, 256, 14, ink);
            Line(form, "UNDO          REDO          CLEAR", 14, 258, 256, 14, muted);
            Line(form, "CANCEL", 14, 304, 90, 14, ink);
            Box(form, "Submit", 108, 285, 162, 38, gold);
            Line(form, "SUBMIT REPORT", 125, 304, 136, 15, OzUi.GM950);
            Line(p, "Double-click a unit to highlight it, or drag to mark an area like A1.", 744, 742, 944, 21, gold);
            Line(p, "ValKognito receives your description, screenshots and highlights.", 744, 786, 944, 21, ink);
            Line(p, "The full match replay is sent separately after the match ends.", 744, 818, 944, 21, ink);

            Box(p, "Footer", 48, 854, 1640, 1, OzUi.A(muted, .45f));
            SmallButton(p, "Back", "BACK", new OzRect(48, 877, 152, 46), View.Main, Side.Reports, CloseSide, 17);
            Line(p, "Have an idea for the game?", 1062, 900, 310, 19, muted);
            SmallButton(p, "Suggest", "SEND A SUGGESTION  ↗", new OzRect(1380, 877, 308, 46),
                View.Main, Side.Reports, () => OzFeedback.Open("main menu"), 16, .04f);
            Modal(p, w, h, Side.Reports);
        }

        sealed class FeedbackHot { public RectTransform hot, view; public HudButton btn; public string from; }
        readonly List<FeedbackHot> feedbackHots = new List<FeedbackHot>();
        readonly List<FeedbackHot> discordHots = new List<FeedbackHot>();                                  // the OPENZ DISCORD button under each feedback button
        static readonly Vector3[] fbA = new Vector3[4], fbB = new Vector3[4];

        const string FeedbackLineRich = "<align=center><size=20><color=#F4F2EA>" + OzFeedback.Line + "</color></size></align>";

        /// <summary>The line + button at y in a scroll content (cw wide, view = its masked scroll view); returns the height used.</summary>
        float FeedbackBlock(RectTransform content, RectTransform view, float y, float cw, Side s, string from)
        {
            float y0 = y;
            var t = Hud.Label(content, "FeedbackLine", FeedbackLineRich, OzMenuLayout.CreditsBody, OzUi.Ink2, 0.01f, OzStyle.Plain).Body(40f, y, cw - 80f);
            float lh = Mathf.Max(10f, t.preferredHeight + 4f);
            t.rectTransform.sizeDelta = new Vector2(cw - 80f, lh);
            y += lh + 12f;
            const float bw = 380f, bh = 42f;
            var b = HudButton.Make(content, "FeedbackBtn", OzFeedback.Button + "  ↗", new Vector2(bw, bh), HudButtonKind.Small, 12, 0.14f);
            b.Rt.Place(new OzRect((cw - bw) * 0.5f, y, bw, bh));
            var hot = Hud.Node("FeedbackHot", content).Place(new OzRect((cw - bw) * 0.5f, y, bw, bh));
            string f = from;
            AddHot(hot, View.Main, () => OzFeedback.Open(f), null, b, "ui_click", s);
            feedbackHots.Add(new FeedbackHot { hot = hot, view = view, btn = b, from = from });
            y += bh + 12f;
            // the OpenZ Discord: the same button, the address from the one links file, opened outside the game
            var b2 = HudButton.Make(content, "DiscordBtn", OzLinks.DiscordButton + "  ↗", new Vector2(bw, bh), HudButtonKind.Small, 12, 0.14f);
            b2.Rt.Place(new OzRect((cw - bw) * 0.5f, y, bw, bh));
            var hot2 = Hud.Node("DiscordHot", content).Place(new OzRect((cw - bw) * 0.5f, y, bw, bh));
            AddHot(hot2, View.Main, () => OzLinks.Open(OzLinks.Discord, f), null, b2, "ui_click", s);
            discordHots.Add(new FeedbackHot { hot = hot2, view = view, btn = b2, from = from });
            y += bh + 8f;
            var t2 = Hud.Label(content, "DiscordLine", "<align=center><size=15><color=#8D9286>" + OzLinks.DiscordLine + "</color></size></align>", OzMenuLayout.CreditsBody, OzUi.Ink2, 0.01f, OzStyle.Plain).Body(40f, y, cw - 80f);
            float lh2 = Mathf.Max(10f, t2.preferredHeight + 4f);
            t2.rectTransform.sizeDelta = new Vector2(cw - 80f, lh2);
            y += lh2;
            return y - y0;
        }

        /// <summary>Every frame on the main view: a feedback button takes the mouse only while it is wholly inside its scroll view.</summary>
        void TickFeedback()
        {
            for (int i = 0; i < feedbackHots.Count + discordHots.Count; i++)
            {
                var fh = i < feedbackHots.Count ? feedbackHots[i] : discordHots[i - feedbackHots.Count];
                if (!fh.hot || !fh.view) continue;
                bool shown = fh.view.gameObject.activeInHierarchy;
                if (shown)
                {
                    fh.btn.Rt.GetWorldCorners(fbA); fh.view.GetWorldCorners(fbB);
                    shown = fbA[0].y >= fbB[0].y - 0.5f && fbA[1].y <= fbB[1].y + 0.5f;
                }
                fh.hot.gameObject.SetActiveFast(shown);
            }
        }

        /// <summary></summary>
        public int ProofFeedbackCount => feedbackHots.Count;
        public int ProofDiscordCount => discordHots.Count;
        public Vector2? ProofDiscordPoint(int n)
        {
            if (n < 0 || n >= discordHots.Count || !discordHots[n].hot || !discordHots[n].hot.gameObject.activeInHierarchy) return null;
            var c = new Vector3[4]; discordHots[n].hot.GetWorldCorners(c); return (Vector2)((c[0] + c[2]) * 0.5f);
        }
        public string ProofFeedbackFrom(int n) => n >= 0 && n < feedbackHots.Count ? feedbackHots[n].from : null;
        public Vector2? ProofFeedbackPoint(int n)
        {
            if (n < 0 || n >= feedbackHots.Count || !feedbackHots[n].hot || !feedbackHots[n].hot.gameObject.activeInHierarchy) return null;
            var c = new Vector3[4]; feedbackHots[n].hot.GetWorldCorners(c); return (Vector2)((c[0] + c[2]) * 0.5f);
        }
        public void ProofScrollRoadmapEnd() { if (rmContent && rmView) rmTarget = Mathf.Max(0f, rmContent.sizeDelta.y - rmView.rect.height); }
        public void ProofOpenChanges() { if (side != Side.Changes) OpenSide(Side.Changes); }
    }
}
