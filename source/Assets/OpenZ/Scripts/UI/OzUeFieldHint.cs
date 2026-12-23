using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                     
                                                                                                                                    
                                                                                                                                   
                                 
                  
    public sealed class OzUeFieldHint
    {
        public const string Line1 = "DRAG UNITS UP FROM THE DOCK";
        public const string Line2 = "or click a unit, then click the field. Click units of either team, then right-click to give orders.";
        RectTransform root; CanvasGroup cg; OzText l1, l2;
        bool empty = true; float fadeFrom = 1f, fadeTo = 1f, fadeAt = -10f, shown = 1f;
        bool dirty = true;

        public void Build(OzUnitEditor ed, Transform field)
        {
            root = Hud.Node("UE_FieldHint", field);
            cg = root.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.interactable = false;
            l1 = Hud.Label(root, "Line1", Line1, 14f, OzUi.A(OzUi.Ink, 0.85f), 0.20f, OzStyle.Underlay);
            l2 = Hud.Label(root, "Line2", Line2, 13f, OzUi.Ink2, 0f, OzStyle.Underlay);
            OzUePlayground.FieldChanged += OnField;
        }

        public void Destroy() { OzUePlayground.FieldChanged -= OnField; }

        void OnField() { dirty = true; }

        /// <summary>The free field (canvas units, bottom-left origin) and the field's top (the top bar) on a canvas of cw x ch.</summary>
        public void Layout(Rect free, float cw, float ch, float topInset)
        {
            float fieldTop = topInset, fieldH = ch - topInset;
            float cx = free.width > 1f ? free.center.x : cw * 0.5f;
            float cy = fieldTop + 0.44f * fieldH;                                                  // top-left canvas coordinates
            root.TL(cx - 400f, cy - 21f, 800f, 42f);
            l1.At(400f, 8.5f, OzH.C, true, 0f);
            l2.At(400f, 33.5f, OzH.C, true, 0f);
        }

        public void Tick()
        {
            if (dirty || (wrecksHeld && Time.unscaledTime >= recheckAt))
            {
                dirty = false;
                bool any = false;
                foreach (var o in OzUePlayground.Placed()) { if (o != null) { any = true; break; } }
                wrecksHeld = !any && WrecksOnField();                                                                                                                                       
                if (wrecksHeld) recheckAt = Time.unscaledTime + 1f;                                  // they can go without a field change (sunk, swept): looked at again every second
                empty = !any && !wrecksHeld;
            }
            bool want = empty && !OzUePlace.Busy;                                                  // never while a drop is dragged or armed
            if ((fadeTo > 0.5f) != want) { fadeFrom = shown; fadeTo = want ? 1f : 0f; fadeAt = Time.unscaledTime; }
            float d = OzMotion.Dur(0.3f, true);
            float k = d <= 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - fadeAt) / d);
            shown = Mathf.Lerp(fadeFrom, fadeTo, k);
            cg.alpha = shown;
            root.gameObject.SetActiveFast(shown > 0.001f);
        }

        bool wrecksHeld; float recheckAt;

        /// <summary>1.5 pass 4: a wreck lies on the field (a wreck object of the rules, a dying hull, or drawn wreck pieces).</summary>
        static bool WrecksOnField()
        {
            var w = OzUnitEditor.I ? OzUnitEditor.I.World : null;
            if (w != null)
                foreach (var o in w.Objects)
                    if (o.Type == OpenZ.Sim.ZWorld.WreckType && !o.Destroyed && o.KillAt < 0 && !OzUePlayground.IsObstacle(o)) return true;
            foreach (var p in Object.FindObjectsByType<WreckPieces>(FindObjectsSortMode.None)) if (p && p.gameObject.activeInHierarchy) return true;
            foreach (var v in Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None)) if (v && v.Dying && v.gameObject.activeInHierarchy) return true;
            return false;
        }

        /// <summary>The hint shows now (for the counted check).</summary>
        public bool Showing => shown > 0.5f;
    }
}
