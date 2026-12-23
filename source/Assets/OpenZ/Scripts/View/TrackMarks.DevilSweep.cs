                                                                                                                                       
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                 
                                                                                                                                                      
                                                                                                                                                     
                                                                                                                                               
                                                                                                                                                              
                                                                                                                                       
                                                                                                                  
                  
    public partial class TrackMarks
    {
        /// <summary>Quads across a swept disc (at a 2.6 m radius: 0.65 m cells).</summary>
        public const int SweepCells = 8;
                                                               
        public static int SweepsWritten;
        readonly Vector3[] sweepGrid = new Vector3[(SweepCells + 1) * (SweepCells + 1)];

        readonly float[] sweepDry = new float[(SweepCells + 1) * (SweepCells + 1)];
        readonly List<Transform> sweepDecks = new List<Transform>(8);

        // A disc centred on sand can still lap onto a nearby bridge. Work
        // from the active deck bounds once per stamp, including repaired spans.
        // No per-vertex deck raycasts or additional renderer are needed.
        void ShelterDecks(Vector3 centre, float radius)
        {
            sweepDecks.Clear();
            OzViewScans.WalkDecks(sweepDecks);
            foreach (var t in sweepDecks)
            {
                if (!t || !t.TryGetComponent<MeshCollider>(out var deck) || !deck.enabled) continue;
                var b = deck.bounds;
                var c = b.center; var e = b.extents;
                if (Mathf.Abs(centre.x - c.x) > radius + e.x + 0.8f ||
                    Mathf.Abs(centre.z - c.z) > radius + e.z + 0.8f) continue;
                for (int v = 0; v < sweepGrid.Length; v++)
                {
                    var p = sweepGrid[v];
                    float margin = Mathf.Max(Mathf.Abs(p.x - c.x) - e.x, Mathf.Abs(p.z - c.z) - e.z);
                    sweepDry[v] *= Mathf.InverseLerp(0.06f, 0.8f, margin);
                }
            }
        }

        /// <summary>One swept disc at centre (radius m, the devil's heading rad in xz (atan2 z, x), strength 0..1, life s). False: not written (not ready, a deck).</summary>
        public bool DevilSweep(Vector3 centre, float radius, float heading, float strength, float life)
        {
            if (!ready || Surface == null || radius < 0.2f || strength < 0.01f) return false;
            var c0 = centre; if (Height(ref c0) || !OzDustDevilTrace.Dry(c0)) return false;
            const int N = SweepCells; int row = N + 1;
            for (int j = 0; j <= N; j++)
                for (int i = 0; i <= N; i++)
                {
                    var p = centre + new Vector3((2f * i / N - 1f) * radius, 0f, (2f * j / N - 1f) * radius);
                    OnGround(ref p);
                    int v = j * row + i;
                    sweepGrid[v] = p;
                    Surface.Classes(p.x, p.z, out float road, out float wet, out float rock);
                    // Feather back *before* wet tiles and the actual water mesh.
                    float dry = 1f - Mathf.InverseLerp(0f, 0.12f, wet);
                    dry *= 1f - Mathf.InverseLerp(0.04f, 0.24f, Mathf.Max(road, rock));
                    dry *= Mathf.InverseLerp(OzDustDevilTrace.SandMin, 0.95f, Surface.MarkStrength(p.x, p.z));
                    sweepDry[v] = dry > 0f && OzDustDevilTrace.Dry(p) ? dry : 0f;
                }
            ShelterDecks(centre, radius);
            float sb = Mathf.Clamp01(strength) * 255f;
            float h01 = Mathf.Repeat(heading / (2f * Mathf.PI), 1f);
            float ks = 4f + Mathf.Min(0.8999f, h01 * 0.9f);                                                   // kind 4 + the heading (the streaks' direction; the dissolve's seed too)
            int n = 0;
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float u0 = 2f * i / N - 1f, u1 = 2f * (i + 1) / N - 1f, v0 = 2f * j / N - 1f, v1 = 2f * (j + 1) / N - 1f;
                    float nu = Mathf.Clamp(0f, u0, u1), nv = Mathf.Clamp(0f, v0, v1);                           // the cell's point nearest the centre
                    if (nu * nu + nv * nv > 1.02f) continue;                                                  // wholly outside the disc
                    int g = j * row + i;
                    // Reject straddlers, even if the centre vertex was dry.
                    float ab = Mathf.Min(sweepDry[g], sweepDry[g + 1]);
                    float cd = Mathf.Min(sweepDry[g + row], sweepDry[g + row + 1]);
                    if (Mathf.Min(ab, cd) * sb < 1f) continue;
                    Quad(sweepGrid[g], sweepGrid[g + 1], sweepGrid[g + row + 1], sweepGrid[g + row],
                         new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1), clock, clock,
                         (byte)Mathf.RoundToInt(ab * sb), (byte)Mathf.RoundToInt(cd * sb), life, ks);
                    n++;
                }
            if (n == 0) return false;
            SweepsWritten++;
            return true;
        }
    }
}
