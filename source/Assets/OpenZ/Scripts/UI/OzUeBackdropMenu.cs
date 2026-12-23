using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                                                                          
                                                                                                                                            
                                                                                                                                            
                                                                                                                                                  
                                                                                                                                                  
                  
    public sealed class OzUeBackdropMenu
    {
        public const float Width2 = 300f, Width3 = 440f, HeadH = 36f, ThumbLabelH = 22f, OptH = 22f;
        /// <summary>1.5 kit ue_bottom_left_r10 (A36): the VIEW header's title, and the zoom row's gap to the header's right end (u; its own 4 u end pad
        /// makes the last button's edge 10 u in, as the DAY / NIGHT switch).</summary>
        public const string ViewWord = "VIEW";
        public const float ViewRowRight = 6f;
                                                                                                                                                                  
                                                                                                                                              
                                                                                                                                            
                                                                                  
        public const string ArcticCoverWord = "Arctic snow cover", ArcticCapsWord = "Arctic vehicle snow", ArcticFallWord = "Arctic snowfall";
        public const float ArcticSegW = 134f;
        public static readonly float[] ArcticCoverCells = { 40f, 56f, 36f }, ArcticCapsCells = { 52f, 44f, 36f };
        public static int ArcticRows => OzUeArctic.On ? 3 : 0;
        /// <summary>Checks: opened, style clicks.</summary>
        public static int Opens, Picks;

        OpenZHud hud;
        public RectTransform Panel;
        RectTransform head1, head2, headV;                                                                 // 1.5 kit ue_bottom_left_r10: + the VIEW header
        OzText title, sub, show, viewTitle;
        readonly HudButton[] thumbs = new HudButton[OzUeBackdrop.StyleCount];
        readonly RawImage[] pics = new RawImage[OzUeBackdrop.StyleCount];
        readonly OzText[] names = new OzText[OzUeBackdrop.StyleCount];
        readonly Image[][] edges = new Image[OzUeBackdrop.StyleCount][];
        readonly Image[][] rings = new Image[OzUeBackdrop.StyleCount][];
        OzUeCheck lines, labels, motion;
        OzUeSeg arcticCover, arcticCaps; OzUeCheck arcticFall; OzText arcticCoverLabel, arcticCapsLabel;      // 1.6 kit ue16_arctic_backdrop
        OzUeSeg dayNight;                                                                                   // 1.5 ue_dust_night: DAY / NIGHT (View/OzUeNight.cs)
        bool open, built; int cols = 2; float panelW = Width2, panelH;
        RectTransform anchor;
        public bool IsOpen => open;
                                                                                                                                                      
        public RectTransform ViewHead => headV;
        public UeBox Box { get; private set; }

        public void Build(OzUnitEditor ed, Transform popovers, RectTransform gear)
        {
            hud = ed.Hud; anchor = gear;
            Opens = Picks = 0;
            Panel = Hud.Node("UE_BackgroundPopover", popovers);
            OzUeSolid.Under(Hud.Plate(Panel, "md"), "md");                                                    // opaque over the field (UI/OzUeSolid.cs)
            hud.AddBlocker(Panel);
            head1 = Header("Head", out title, "BACKGROUND", out sub, "floor style");
            head2 = Header("Show", out show, "SHOW", out _, null);
            headV = Header("View", out viewTitle, ViewWord, out _, null);                                  // 1.5 kit ue_bottom_left_r10 (A36): the zoom row's header, on top
            OzUeNight.Ensure(ed);                                                                               // 1.5 ue_dust_night: the DAY / NIGHT switch, default DAY
            dayNight = new OzUeSeg(head1, "DayNight", OzUeNight.Words, 11f, 0.12f);
            dayNight.SetTip(0, OzUeW.Tip("DAY", null, "The playground in daylight"));
            dayNight.SetTip(1, OzUeW.Tip("NIGHT", null, "The levels' night: lamps, neon, searchlights and beacons on, moonlit light"));
            dayNight.OnPick = k => OzUeNight.Set(k == 1);
            for (int i = 0; i < OzUeBackdrop.StyleCount; i++)
            {
                int idx = i;
                var b = OzUeW.Bare(Panel, "Style" + (i + 1), 135f, 98.8f);
                pics[i] = OzUeW.Raw(b.Rt, "Picture", null, 1f, 1f, 133f, 74.8f, Color.white);
                names[i] = Hud.Label(b.Rt, "Name", (i + 1) + ". " + OzUeBackdrop.Names[i], 12f, OzUi.Ink2, 0f, OzStyle.Plain);
                edges[i] = Hud.Border(b.Rt, OzUi.GM500);
                var ring = Hud.Node("Selected", b.Rt); ring.Fill(-1f, -1f, -1f, -1f);
                rings[i] = Hud.Border(ring, OzUi.Amber);
                b.Tooltip = OzUeW.Tip(OzUeBackdrop.Names[i], null, OzUeBackdrop.Notes[i]);
                b.OnClick = c => { Picks++; OzUeBackdrop.SetStyle(idx); Paint(); };
                thumbs[i] = b;
            }
            lines = new OzUeCheck(Panel, "FloorLines", "Floor lines", Width2 - 26f);
            lines.B.OnClick = c => OzUeBackdrop.SetFloorLines(!OzUeBackdrop.FloorLines);
            labels = new OzUeCheck(Panel, "NameLabels", "Name labels on every unit", Width2 - 26f);
            labels.B.OnClick = c => OzUeBackdrop.SetNameLabels(!OzUeBackdrop.NameLabels);
            motion = new OzUeCheck(Panel, "Motion", "Floor light motion", Width2 - 26f);
            motion.B.OnClick = c => OzUeBackdrop.SetMotion(!OzUeBackdrop.Motion);
            if (OzUeArctic.On)
            {   // 1.6 kit ue16_arctic_backdrop: the Arctic background's settings
                arcticCoverLabel = Hud.Label(Panel, "ArcticCoverLabel", ArcticCoverWord, 13f, OzUi.Ink2, 0f, OzStyle.Plain);
                arcticCover = new OzUeSeg(Panel, "ArcticCover", OzUeArctic.CoverWords, 11f, 0.12f);
                arcticCover.OnPick = k => OzUeArctic.SetCover(k);
                arcticCapsLabel = Hud.Label(Panel, "ArcticCapsLabel", ArcticCapsWord, 13f, OzUi.Ink2, 0f, OzStyle.Plain);
                arcticCaps = new OzUeSeg(Panel, "ArcticCaps", OzUeArctic.CapsWords, 11f, 0.12f);
                arcticCaps.OnPick = k => OzUeArctic.SetCaps(k);
                for (int k = 0; k < 3; k++)
                {
                    arcticCover.SetTip(k, OzUeW.Tip("SNOW COVER " + OzUeArctic.CoverWords[k], null, OzUeArctic.CoverNotes[k]));
                    arcticCaps.SetTip(k, OzUeW.Tip("SNOW ON VEHICLES " + OzUeArctic.CapsWords[k], null, OzUeArctic.CapsNotes[k]));
                }
                arcticFall = new OzUeCheck(Panel, "ArcticSnowfall", ArcticFallWord, Width2 - 26f);
                arcticFall.B.Tooltip = OzUeW.Tip("SNOWFALL", null, OzUeArctic.FallNote);
                arcticFall.B.OnClick = c => OzUeArctic.SetSnowfall(!OzUeArctic.Snowfall);
            }
            Panel.gameObject.SetActive(false);
            OzUeKeys.OnEsc(OzUeKeys.EscPopover, TryClose);
        }

        RectTransform Header(string name, out OzText t, string text, out OzText s, string subText)
        {
            var h = Hud.Node(name, Panel);
            OzUeW.Gradient(h, "Fill", OzUi.A(OzUi.GM600, 0.55f), OzUi.A(OzUi.GM800, 0.25f));
            var line = Hud.Img(h, "Line", OzUi.A(OzUi.GM400, 0.4f));
            var lr = line.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = new Vector2(1f, 0f); lr.pivot = new Vector2(0.5f, 0f); lr.sizeDelta = new Vector2(0f, 1f); lr.anchoredPosition = Vector2.zero;
            t = Hud.Label(h, "Title", text, 13f, OzUi.Ink, 0.16f, OzStyle.Plain);
            s = subText != null ? Hud.Label(h, "Sub", subText, 12f, OzUi.Muted, 0f, OzStyle.Plain) : null;
            return h;
        }

                                                                                                                                                        
                                                                                                                                            
                                                                                                                                        
                                                                                                                                   
                                                                                                                                   
                                                                                                                                       
                                                                  
        public struct Lay { public int cols, opt; public float w; public Lay(int cols, int opt, float w) { this.cols = cols; this.opt = opt; this.w = w; } }
        public const float Width5 = 562f, Width7 = 782f;
        /// <summary>The play bar's top over the canvas's bottom (UI/OzUeBottomLayout.cs: the bar at 950 of 1080, the dock under it); the
        /// popover's bottom stays 8 u over it; its top never goes over the 40 u top bar.</summary>
        public const float BarTop = 130f, BottomKeep = BarTop + 8f, TopMin = 44f;
        public static readonly Lay[] Lays = { new Lay(2, 1, Width2), new Lay(3, 1, Width3), new Lay(4, 1, Width3), new Lay(5, 2, Width5), new Lay(7, 3, Width7) };
        /// <summary>The option rows: floor lines, name labels, light motion (+ the three Arctic rows).</summary>
        public static int Options => 3 + ArcticRows;
        static Lay LayOf(int cols) { foreach (var l in Lays) if (l.cols == cols) return l; return new Lay(cols, 1, cols >= 3 ? Width3 : Width2); }

        /// <summary>The layout (index in Lays) for a canvas cw x ch u with the popover's wanted top at topY.</summary>
        public static int Pick(float topY, float cw, float ch)
        {
            if (!OzUeArctic.On) return topY + Height(2) + 12f > ch ? 1 : 0;                           // the rule of before: 2 columns, 3 where 2 would not fit the canvas
            float room = ch - BottomKeep - TopMin; int last = 0;
            for (int i = 0; i < Lays.Length; i++)
            {
                if (Lays[i].w > cw - 2f * OzUeBottomLayout.Gap) continue;
                last = i;
                if (Height(Lays[i]) <= room + 0.01f) return i;
            }
            return last;
        }

        /// <summary>The popover's top for its height h: 8 u under the gear, moved up where it would reach the bottom bar.</summary>
        public static float TopFor(float topY, float ch, float h)
            => OzUeArctic.On ? Mathf.Min(topY, Mathf.Max(TopMin, ch - BottomKeep - h)) : Mathf.Min(topY, Mathf.Max(OzUeBottomLayout.Gap, ch - h - OzUeBottomLayout.Gap));

        /// <summary>Lay the popover out for this canvas (layout, size, place 8 u under the gear, above the bottom bar).</summary>
        public void Layout(float cw, float ch)
        {
            float topY = GearBottom() + 8f;
            var lay = Lays[Pick(topY, cw, ch)];
            cols = lay.cols; panelW = lay.w;
            float pad = cols >= 3 ? 8f : 10f, gap = cols >= 3 ? 6f : 8f;
            float tw = (panelW - 2f * OzUeBottomLayout.Border - 2f * pad - (cols - 1) * gap) / cols, picH = (tw - 2f) * 9f / 16f, th = picH + 2f + ThumbLabelH;
            float x0 = OzUeBottomLayout.Border, y = OzUeBottomLayout.Border;
            headV.TL(x0, y, panelW - 2f, HeadH);                                                      // 1.5 kit ue_bottom_left_r10 (A36): VIEW, the zoom row at its right end
            viewTitle.At(12f, HeadH * 0.5f, OzH.L, true, 0f);
            y += HeadH;
            head1.TL(x0, y, panelW - 2f, HeadH);
            title.At(12f, HeadH * 0.5f, OzH.L, true, 0f);
            if (sub != null) sub.At(12f + title.WidthAt("BACKGROUND") + 10f, HeadH * 0.5f, OzH.L, true, 0f);       // the header's 10 u gap (.ph)
            if (dayNight != null)
            {   // 1.5 ue_dust_night: the switch at the header's right end; the sub words step aside when they would touch it
                float sx = panelW - 2f - 10f - OzUeNight.SegW;
                dayNight.Layout(new UeBox(sx, (HeadH - OzUeNight.SegH) * 0.5f, OzUeNight.SegW, OzUeNight.SegH), OzUeNight.SegCells);
                if (sub != null) sub.SetActive(12f + title.WidthAt("BACKGROUND") + 10f + sub.WidthAt("floor style") + 8f <= sx);
            }
            y += HeadH + pad;
            int rows = (OzUeBackdrop.StyleCount + cols - 1) / cols;
            for (int i = 0; i < OzUeBackdrop.StyleCount; i++)
            {
                int r = i / cols, c = i % cols;
                thumbs[i].Rt.TL(x0 + pad + c * (tw + gap), y + r * (th + gap), tw, th);
                pics[i].rectTransform.TL(1f, 1f, tw - 2f, picH);
                names[i].At(1f + 6f, 1f + picH + ThumbLabelH * 0.5f, OzH.L, true, tw - 14f);
            }
            y += rows * th + (rows - 1) * gap + pad;
            head2.TL(x0, y, panelW - 2f, HeadH);
            show.At(12f, HeadH * 0.5f, OzH.L, true, 0f);
            float og = cols >= 3 ? 6f : 8f;
            y += HeadH + og;
            // the option rows, column by column (one column in the layouts of before: floor lines, name labels, light motion, then the
            // Arctic rows; two columns: those three beside the three Arctic rows; three columns: two rows of three)
            int n = arcticCover != null ? 6 : 3, oc = Mathf.Max(1, lay.opt), R = (n + oc - 1) / oc;
            float cellW = (panelW - 26f - (oc - 1) * 12f) / oc;
            for (int k = 0; k < n; k++)
            {
                float cx = x0 + 12f + (k / R) * (cellW + 12f), cy = y + (k % R) * (OptH + og);
                if (k == 0) lines.B.Rt.TL(cx, cy, cellW, OptH);
                else if (k == 1) labels.B.Rt.TL(cx, cy, cellW, OptH);
                else if (k == 2) motion.B.Rt.TL(cx, cy, cellW, OptH);
                else if (k == 5) arcticFall.B.Rt.TL(cx, cy, cellW, OptH);
                else
                {   // a label with its switch at the cell's right end
                    float sx = cx + cellW - ArcticSegW, lw = cellW - ArcticSegW - 6f;
                    (k == 3 ? arcticCoverLabel : arcticCapsLabel).At(cx, cy + OptH * 0.5f, OzH.L, true, lw);
                    (k == 3 ? arcticCover : arcticCaps).Layout(new UeBox(sx, cy, ArcticSegW, OptH), k == 3 ? ArcticCoverCells : ArcticCapsCells);
                }
            }
            y += R * OptH + (R - 1) * og + (cols >= 3 ? 10f : 12f) + OzUeBottomLayout.Border;
            panelH = y;
            float gx = GearRight();
            float px = Mathf.Max(OzUeBottomLayout.Gap, Mathf.Min(cw - panelW - OzUeBottomLayout.Gap, gx - panelW));
            float py = TopFor(topY, ch, panelH);
            Box = new UeBox(px, py, panelW, panelH);
            Panel.TL(px, py, panelW, panelH);
        }

                                                                                                                                                                   
                                                                                                                  
                                                                                                                                   
        public static float Height(int cols) => Height(LayOf(cols));

        /// <summary>1.6 kit ue16_arctic_backdrop_fix1: a layout's height (the same sum as before, with the option rows in the layout's columns).</summary>
        public static float Height(Lay lay)
        {
            int cols = lay.cols;
            float pad = cols >= 3 ? 8f : 10f, gap = cols >= 3 ? 6f : 8f, w = lay.w;
            float tw = (w - 2f - 2f * pad - (cols - 1) * gap) / cols, th = (tw - 2f) * 9f / 16f + 2f + ThumbLabelH;
            int rows = (OzUeBackdrop.StyleCount + cols - 1) / cols, oc = Mathf.Max(1, lay.opt), R = (Options + oc - 1) / oc;
            float og = cols >= 3 ? 6f : 8f;
            return 2f + HeadH + HeadH + pad + rows * th + (rows - 1) * gap + pad + HeadH + og + R * OptH + (R - 1) * og + (cols >= 3 ? 10f : 12f);   // 1.5 kit ue_bottom_left_r10: + VIEW
        }

        float GearBottom() { var r = CanvasRect(anchor); return r.y + r.height; }
        float GearRight() { var r = CanvasRect(anchor); return r.x + r.width; }

        /// <summary>A RectTransform's rect in canvas units, top-left origin.</summary>
        Rect CanvasRect(RectTransform rt)
        {
            if (!rt || !hud || !hud.Root) return new Rect(17f, 56f, 28f, 28f);
            var wc = new Vector3[4]; rt.GetWorldCorners(wc);
            Vector2 a = hud.ScreenToCanvas(RectTransformUtility.WorldToScreenPoint(null, wc[1])), b = hud.ScreenToCanvas(RectTransformUtility.WorldToScreenPoint(null, wc[3]));
            float ch = OzUnitEditor.CanvasSize.y;
            return new Rect(a.x, ch - a.y, b.x - a.x, a.y - b.y);
        }

        public void Toggle()
        {
            if (open) Close(); else Open();
        }

        public void Open()
        {
            if (open) return;
            open = true; Opens++;
            if (!built)
            {                                                                         
                built = true;
                for (int i = 0; i < OzUeBackdrop.StyleCount; i++) { var m = OzUeFloor.ThumbMaterial(i); pics[i].material = m; pics[i].color = m ? Color.white : (Color)OzUeBackdrop.Looks[i].floor; }
            }
            var cs = OzUnitEditor.CanvasSize;
            Layout(cs.x, cs.y);
            Panel.gameObject.SetActive(true);
            Panel.SetAsLastSibling();
            Paint();
            Debug.Log("[OpenZ UnitEditor] background popover open");
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            Panel.gameObject.SetActive(false);
        }

        bool TryClose() { if (!open) return false; Close(); return true; }

        void Paint()
        {
            int s = OzUeBackdrop.Style;
            for (int i = 0; i < OzUeBackdrop.StyleCount; i++)
            {
                bool on = i == s, hov = thumbs[i].Hovered;
                foreach (var e in edges[i]) e.color = on ? (Color)OzUi.Amber : hov ? (Color)OzUi.Ink2 : (Color)OzUi.GM500;
                foreach (var e in rings[i]) e.enabled = on;
                names[i].color = on ? (Color)OzUi.AmberHi : (Color)OzUi.Ink2;
            }
        }

        public void Tick(bool hidden)
        {
            if (hidden && open) Close();
            if (!open) return;
            // a press anywhere outside the popover and the gear closes it
            var m = Mouse.current;
            if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame))
            {
                var p = m.position.ReadValue();
                if (!OpenZHud.Contains(Panel, p) && !(anchor && OpenZHud.Contains(anchor, p))) { Close(); return; }
            }
            Paint();
            lines.Set(OzUeBackdrop.FloorLines); labels.Set(OzUeBackdrop.NameLabels); motion.Set(OzUeBackdrop.Motion);
            if (arcticCover != null)
            {                                                                                                                             
                bool arc = OzUeArctic.Chosen;
                for (int k = 0; k < 3; k++) { arcticCover.SetDim(k, !arc); arcticCaps.SetDim(k, !arc); }
                arcticCover.Select(OzUeArctic.Cover); arcticCover.Tick(); arcticCaps.Select(OzUeArctic.Caps); arcticCaps.Tick();
                arcticFall.Set(OzUeArctic.Snowfall);
            }
            if (dayNight != null) { dayNight.Select(OzUeNight.Night ? 1 : 0); dayNight.Tick(); }               // 1.5 ue_dust_night
        }
    }
}
