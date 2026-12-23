using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public partial class FlagView
    {
        readonly Dictionary<ZObject, Flag> sectors = new Dictionary<ZObject, Flag>();
        float sectorScale = 1f;
        bool snowFlags, canvasFlags;
        float canvasDay;
        static readonly Color NeutralPaint = new Color(0.19f, 0.18f, 0.16f, 1f);
        static readonly Color CanvasBody = new Color(0.43f, 0.50f, 0.59f, 1f);
        static readonly Color CanvasEdge = new Color(0.035f, 0.043f, 0.053f, 1f);

        // A cooler field and charcoal binding on the existing cloth. Its stitched header,
        // transparency to sunlight, wind, depth and size still come from the normal flag.
        static void PaintCanvas(Color[] colors, Color paint, float day)
        {
            Color body = Color.Lerp(paint, CanvasBody, day), edge = Color.Lerp(paint, CanvasEdge, day);
            body.a = edge.a = paint.a;
            for (int j = 0; j <= ClothRows; j++)
                for (int i = 0; i <= ClothCols; i++)
                    colors[j * (ClothCols + 1) + i] = j == 0 || j == ClothRows || i == ClothCols ? edge : body;
        }

        Material sectorCloth;
        Vector4 flagWind;
        float waveScale, waveK, droop;
        static readonly Color SnowPole = new Color(0.095f, 0.115f, 0.15f, 0f);
        float BallHeight => (poleHeight + 0.05f + Mathf.Max(poleRadius * 2.1f, 0.075f) * 0.92f) * sectorScale;

        void PrepareSectorFlags()
        {
            sectorScale = OzFlagSizeOption.Saved / 100f;
            snowFlags = OzSnowMarks.Snow;
            canvasFlags = !snowFlags && (OzDesert.Is(game.level) || OzCity.Is(game.level));
            sectorCloth = cloth;
            if (snowFlags)
            {
                // Darker folded edges and less light through the fabric on ice. Leave fort and shared assets intact.
                sectorCloth = Own(new Material(cloth) { name = "Sector cloth (snow)" });
                sectorCloth.SetFloat("_HemWidth", 0.085f);
                sectorCloth.SetFloat("_HemShade", 0.38f);
                sectorCloth.SetColor("_HeaderColor", new Color(0.34f, 0.38f, 0.44f));
                sectorCloth.SetFloat("_Translucency", 0.35f);
            }
            waveScale = sectorCloth.GetFloat("_WaveScale");
            waveK = Mathf.PI * 2f / Mathf.Max(0.01f, sectorCloth.GetFloat("_WaveLength"));
            droop = sectorCloth.GetFloat("_Droop");
        }

        Color SectorColor(Team team) => snowFlags && team == Team.Neutral
            ? new Color(0.087f, 0.094f, 0.105f, 1f) : ClothColor(team);

        internal void SetSectorSize(int percent)
        {
            sectorScale = OzFlagSizeOption.Valid(percent) / 100f;
            foreach (var f in sectors.Values) ScaleSector(f);
        }

        void ScaleSector(Flag f)
        {
            // Scale the two branches equally, leaving the terrain socket, base and simulation footprint fixed.
            f.poleR.transform.localScale = f.pivot.localScale = Vector3.one * sectorScale;
        }

        /// <summary>Extra pick surface for the visible pole and cloth. PlayerInput still owns fog, priority and the base hit.</summary>
        public static bool HoverBanner(ZObject o, Camera cam, Vector2 mp)
        {
            var v = I;
            if (!v || !v.isActiveAndEnabled || !cam || o == null || o.Destroyed ||
                !v.sectors.TryGetValue(o, out var f) || !f.root || !f.root.gameObject.activeInHierarchy) return false;
            Ray ray = cam.ScreenPointToRay(mp);
            if (f.poleR.enabled && f.poleR.bounds.IntersectRay(ray)) return true;
            if (!f.clothR.enabled || !f.clothR.bounds.IntersectRay(ray)) return false;
            return v.HitsCloth(f, cam, mp);
        }

        // Test the same triangles that FlagDeform in OpenZFlagCloth.shader draws. Only reached with the pointer
        // inside the cloth bounds. A single reusable row keeps empty sky between folds available for ground orders.
        readonly Vector2[] previousRow = new Vector2[ClothCols + 1];
        bool HitsCloth(Flag f, Camera cam, Vector2 mp)
        {
            Matrix4x4 projection = cam.projectionMatrix * cam.worldToCameraMatrix * f.cloth.localToWorldMatrix;
            Vector2 cursor = (Vector2)cam.ScreenToViewportPoint(mp) * 2f - Vector2.one;
            float s = flagWind.x, g = flagWind.y, t = flagWind.z, seed = f.seed;
            float energy = Mathf.Clamp01(f.uploadedEnergy);
            float amp = f.size.x * (0.035f + 0.045f * s + 0.03f * g) * (1f + 1.4f * energy) * waveScale;
            float tip = 0.16f * (0.4f + 0.6f * Mathf.Clamp01(s + energy));
            float sag = droop * Mathf.Clamp01(1f - 0.75f * (s + 0.3f * g)) * (1f - 0.5f * energy);
            for (int j = 0; j <= ClothRows; j++)
            {
                float v = j / (float)ClothRows;
                Vector2 a = default, c = default;
                for (int i = 0; i <= ClothCols; i++)
                {
                    float u = i / (float)ClothCols, bend = 0.35f + 0.65f * u, w = u * bend;
                    float k = waveK * u, phi = k - t + seed + v * 0.9f;
                    float wave = Mathf.Sin(phi) + 0.32f * Mathf.Sin(2.3f * k - 2f * t + seed * 1.7f + v * 2.6f);
                    float flutter = Mathf.Sin(5.1f * k - 3f * t + seed * 2.3f + v * 5f);
                    float z = amp * (w * wave + tip * u * u * u * u * flutter);
                    float x = u * (f.size.x - 0.18f * Mathf.Abs(z));
                    float y = (v - 1f) * f.size.y + amp * 0.12f * w * Mathf.Sin(phi + 0.7f);
                    float cs = Mathf.Cos(sag * bend), sn = Mathf.Sin(sag * bend);
                    var p = new Vector3(x * cs + y * sn, -x * sn + y * cs, z);
                    Vector2 b = previousRow[i], d = (Vector2)projection.MultiplyPoint(p) - cursor;
                    if (i > 0 && j > 0 && (ContainsCursor(a, c, b) || ContainsCursor(b, c, d))) return true;
                    previousRow[i] = d;
                    a = b; c = d;
                }
            }
            return false;
        }

        static bool ContainsCursor(Vector2 a, Vector2 b, Vector2 c)
        {
            float ab = a.x * b.y - a.y * b.x, bc = b.x * c.y - b.y * c.x, ca = c.x * a.y - c.y * a.x;
            return ab + bc + ca != 0f &&
                   ((ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f));
        }
    }
}
