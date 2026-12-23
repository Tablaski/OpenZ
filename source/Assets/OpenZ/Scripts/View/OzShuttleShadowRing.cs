using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                          
                                     
                            
                                                                                                                                           
                                                                                                                                
                                                                                                                                           
                                                           
                                                                                                                                         
                                                                                                                                             
                                             
                                                                                                                                          
                                                                                                                                         
                                                                                                                                         
                                                                                                                      
                                                                                                                                          
                                                                                                                                         
                                                                                                                                           
                                                                              
                                                                       
               
                  
    public static class OzShuttleShadowRing
    {
        /// <summary>The band: metres in from the outer edge and the alpha there (SelectionOverlay.GlowRing at the light tank's 1.9 m).</summary>
        public static readonly float[] BandM = { (1.05f - 0.84f) * 1.9f, (1.05f - 0.95f) * 1.9f, (1.05f - 0.985f) * 1.9f, 0f };
        static readonly float[] BandA = { 0f, 0.55f, 1f, 0f };
        /// <summary>Fade in once it stands level, fade out, the pads' height over which it goes at a take-off, its lift over the surface (m).</summary>
        public static float FadeInSec = 0.3f, FadeOutSec = 0.15f, LiftFromM = 0.05f, LiftToM = 0.6f, LiftM = 0.08f;
        public const int Seg = 72;
                                                                                                                                          
                                                                                                     
        public static int Draws, DeckHidden, TouchHidden, DrawnOnDeck, DrawnInTouch;
        public static float LastAlpha, LastOuterM; public static Vector3 LastCentre; public static int LastId = -1;
                                                                                                      
        public static bool ProofHide;

        sealed class St
        {
            public Mesh mesh; public Vector3[] v; public Color[] c; public float[] y; public float fade, a; public int frame = -10;
            public Vector3 at = new Vector3(1e9f, 0f, 0f); public float atR = -1f, atT = -9f;
        }
        static readonly Dictionary<int, St> st = new Dictionary<int, St>(); static ZGame stGame;
        static Vector2[] dirs;

        /// <summary>The ring's alpha drawn for this shuttle in the last frame it was selected (0 = none).</summary>
        public static float AlphaOf(int id) => st.TryGetValue(id, out var s) && s.frame >= Time.frameCount - 1 ? s.a : 0f;

        /// <summary>SelectionOverlay's LateUpdate, for a selected shuttle: pulse = the units' ring pulse (1 +- 0.035); mat = the
        /// selection rings' material (OpenZ/Overlay: vertex colour x its glowing green, depth-tested, no depth write).</summary>
        public static void Draw(ZGame g, ZObject o, float pulse, Material mat)
        {
            if (g == null || o == null || !mat) return;
            if (g != stGame) { foreach (var x in st.Values) if (x.mesh) Object.Destroy(x.mesh); st.Clear(); stGame = g; }
            var ship = OzPlayableShuttle.Of(o);
            Vector3 c;
            if (ship) c = ship.transform.position;
            else if (g.Views.TryGetValue(o.Id, out var view) && view) c = view.transform.position;
            else c = g.CenterWorld(o);
            if (!st.TryGetValue(o.Id, out var s)) { s = new St(); st[o.Id] = s; }
            float dt = Mathf.Min(OzRingClock.Dt, 0.05f);                                                      // K403: the rings' frame clock (View/OzRingClock.cs)
            bool touch = ship && ship.Touch != null && ship.Touch.Active, deck = ship && ship.DeckStation >= 0, broken = ship && ship.BrokenUp;
            bool rough = o.ShuttleRoughLanding || (ship && ship.RoughArmed);
            bool standing = !broken && !touch && !deck && (o.ShuttleState == ZShuttleState.Landed || o.ShuttleState == ZShuttleState.Climb
                            || (o.ShuttleState == ZShuttleState.Descend && !rough));                         // a normal landing: it grows in as the pads come down
            float target = standing ? 1f : 0f;
            if (s.frame < Time.frameCount - 2) s.fade = target;                                            // just selected: at once, as every unit's ring
            else s.fade = Mathf.MoveTowards(s.fade, target, dt / (target > s.fade ? FadeInSec : FadeOutSec));
            s.frame = Time.frameCount;
            float feet = ship ? ship.FeetHeight : (o.ShuttleAirborne ? 9f : 0f);
            float a = s.fade * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LiftFromM, LiftToM, feet)));
            s.a = a;
            if (deck) DeckHidden++; else if (touch) TouchHidden++;
            if (a <= 0.004f) { if (o.ShuttleAirborne) OzShuttleShadow.RingSkips++; s.a = 0f; return; }   // in the air its shadow is the mark
            if (deck) DrawnOnDeck++;
            if (touch) DrawnInTouch++;
            if (ProofHide) return;
            float ro = OzShuttleShadow.RingM * pulse;
            if (dirs == null)
            {
                dirs = new Vector2[Seg + 1];
                for (int i = 0; i <= Seg; i++) { float an = i * Mathf.PI * 2f / Seg; dirs[i] = new Vector2(Mathf.Cos(an), Mathf.Sin(an)); }
            }
            int nv = (Seg + 1) * 4;
            if (!s.mesh)
            {
                s.mesh = new Mesh { name = "OZ_ShuttleRing" }; s.mesh.MarkDynamic();
                s.v = new Vector3[nv]; s.c = new Color[nv]; s.y = new float[nv];
                var tri = new int[Seg * 3 * 6]; int n = 0;
                for (int i = 0; i < Seg; i++) for (int k = 0; k < 3; k++) { int q = i * 4 + k; tri[n++] = q; tri[n++] = q + 1; tri[n++] = q + 5; tri[n++] = q; tri[n++] = q + 5; tri[n++] = q + 4; }
                s.mesh.vertices = s.v; s.mesh.colors = s.c; s.mesh.triangles = tri;
            }
            // the heights of the drawn surface under every point (again when it moved 5 cm, the pulse changed the radius 5 cm, or twice a second)
            if ((new Vector2(c.x - s.at.x, c.z - s.at.z)).sqrMagnitude > 0.0025f || Mathf.Abs(ro - s.atR) > 0.05f || Time.unscaledTime - s.atT > 0.5f)
            {
                s.at = c; s.atR = ro; s.atT = Time.unscaledTime;
                for (int i = 0; i <= Seg; i++)
                    for (int k = 0; k < 4; k++)
                    {
                        float r = ro - BandM[k]; var d = dirs[i];
                        s.y[i * 4 + k] = SelectionOverlay.Seat(g, new Vector3(c.x + d.x * r, 0f, c.z + d.y * r), LiftM, false).y;
                    }
            }
            for (int i = 0; i <= Seg; i++)
                for (int k = 0; k < 4; k++)
                {
                    float r = ro - BandM[k]; var d = dirs[i]; int q = i * 4 + k;
                    s.v[q] = new Vector3(c.x + d.x * r, s.y[q], c.z + d.y * r); s.c[q] = new Color(1f, 1f, 1f, BandA[k] * a);
                }
            s.mesh.vertices = s.v; s.mesh.colors = s.c; s.mesh.RecalculateBounds();
            Graphics.DrawMesh(s.mesh, Matrix4x4.identity, mat, 0);
            Draws++; LastAlpha = a; LastOuterM = ro; LastCentre = c; LastId = o.Id;
        }
    }
}
