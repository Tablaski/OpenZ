using UnityEngine;
using UnityEngine.UI;

namespace OpenZ
{
    // One static canvas mesh per route or dust volume. Motion runs in the vertex shader.
    // No hierarchy of individual motes and no canvas mesh rebuilds when the gaze moves.
    public sealed class OzFlightPlot : Graphic
    {
        Vector2[] knots;
        bool dust, linear;
        int stops;
        public static OzFlightPlot Create(RectTransform parent, string label, Vector2[] points, bool straight = false)
        {
            var rt = Hud.Node(label, parent); rt.Fill();
            var plot = rt.gameObject.AddComponent<OzFlightPlot>();
            plot.knots = points; plot.dust = points == null; plot.linear = straight;
            plot.raycastTarget = false;
            return plot;
        }
        public void Wins(int won)
        {
            if (won == stops) return;
            stops = won; SetVerticesDirty();
        }
        static readonly Color32 Pale = new Color32(238,232,206,173);
        static readonly Color32 Lit = new Color32(136,204,255,255);
        static readonly Color32 Shadow = new Color32(14,17,17,171);
        static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col, float u = 0, float v = 0)
        {
            int k = vh.currentVertCount;
            vh.AddVert(a, col, new Vector2(u+.01f,v+.01f)); vh.AddVert(b, col, new Vector2(u+.01f,v+.99f));
            vh.AddVert(c, col, new Vector2(u+.99f,v+.99f)); vh.AddVert(d, col, new Vector2(u+.99f,v+.01f));
            vh.AddTriangle(k,k+1,k+2); vh.AddTriangle(k,k+2,k+3);
        }
        static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float w, Color32 col)
        {
            Vector2 v = b-a, p = new Vector2(-v.y, v.x).normalized * (.5f*w);
            Quad(vh, a-p, a+p, b+p, b-p, col);
        }
        static float Random01(ref uint seed)
        {
            seed = unchecked(seed*1664525u+1013904223u);
            return (seed >> 8) * (1f/16777216f);
        }
        static void Sky(VertexHelper vh, Rect rect)
        {
            uint seed = 1937111;
            for (int i=0; i<640; i++)
            {
                bool gas = i<36;
                float x = Random01(ref seed), z = Random01(ref seed), phase = Random01(ref seed);
                float y = gas ? .36f + .38f*x + Random01(ref seed)*.23f : Random01(ref seed)*.97f+.02f;
                Vector2 c = rect.min + new Vector2(x*rect.width,y*rect.height);
                float r = gas ? 57f+phase*130f : .91f + 2.4f*z*z + phase*.7f;
                var tint = x<.45f ? new Color32(255,195,114,255) : new Color32(131,195,255,255);
                if (!gas && i%4==0) tint = new Color32(236,245,255,255);
                tint.a=(byte)(gas ? 9+phase*10 : 47+phase*175);
                Vector2 dx=Vector2.right*r, dy=Vector2.up*r*(gas ? .64f:1f);
                Quad(vh,c-dx-dy,c-dx+dy,c+dx+dy,c+dx-dy,tint,Mathf.Floor(phase*1000f),Mathf.Floor(z*1023f)+(gas?1024:0));
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var rect = rectTransform.rect;
            if (dust) { Sky(vh,rect); return; }
            if (knots == null || knots.Length < 2) return;
            Vector2 origin = new Vector2(rect.xMin,rect.yMax);
            for (int n=1;n<knots.Length;n++)
            {
                var a=knots[n-1]; var b=knots[n]; int segments = Mathf.Max(8,Mathf.RoundToInt((b.x-a.x)/(linear?19f:17f)));
                bool won = (stops & (1<<(n-1)))!=0;
                Vector2 Point(float t)
                {
                    float y=linear?t:t*t*(3-2*t);
                    return origin + new Vector2(Mathf.Lerp(a.x,b.x,t),-Mathf.Lerp(a.y,b.y,y));
                }
                for(int j=0;j<segments;j++)
                {
                    var p=Point(j/(float)segments); var q=Point((j+1f)/segments);
                    Stroke(vh,p,q,linear?4f:5f,Shadow);
                    Stroke(vh,p,Vector2.Lerp(p,q,.55f),linear?2f:2.1f,won?(linear?OzUi.Go:Lit):Pale);
                }
            }
        }
    }
}
