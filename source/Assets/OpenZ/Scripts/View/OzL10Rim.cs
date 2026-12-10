// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall", kit l10_u2 round 3 (U2c): the map edge's flat snow plates and the outer rock
// shadows. CLF3_Snow_W / CLF3_Snow_S (flat white plates with straight edges over the rim rock) and the east snow saddles are hidden; the
// outer rock masses (OUT3_Rock_* / OUT3_Snow_*, up to 14 m tall just outside the map) cast no shadow, because their straight crests
// threw flat grey plates over the playable snow (south of the red fort). The rim rocks at the map edge keep their shadows. Called by
// OzL10Shores.Apply (switch OzL10Shores.On for the whole map edge, and Plates / OuterShadows here).
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public static class OzL10Rim
    {
        /// <summary>Hide the flat snow plates (on, default).</summary>
        public static bool Plates = true;
        /// <summary>The outer rock masses cast no shadow (on, default).</summary>
        public static bool OuterShadows = true;
        /// <summary>1.6 kit l10_u2 round 4: the map-edge band (soft heights, outer ground under the map ground, snow on empty pads; on).</summary>
        public static bool EdgeBand = true;
        /// <summary>1.6 kit l10_u2 round 4: the ice over deep spots no darker than BedFloorAlbedo x the water's light (on).</summary>
        public static bool BedFloor = true;
        public static Vector3 BedFloorAlbedo = new Vector3(0.16f, 0.24f, 0.30f);
        /// <summary>1.6 kit l10_u2 round 4: the filler water sheet where the round-3 shores gave land to the ice (scene L10_U2d_WaterFill; on).</summary>
        public static bool WaterFill = true;

        public static bool IsPlate(string n) => n == "CLF3_Snow_W" || n == "CLF3_Snow_S" || n == "EastSaddles";
        public static bool IsOuterRock(string n) => n.StartsWith("OUT3_Rock_") || n.StartsWith("OUT3_Snow_");

        public static void Apply(bool on)
        {
            Shader.SetGlobalFloat("_OzL10EdgeOff", on && EdgeBand ? 0f : 1f);   // 1.6 kit l10_u2 round 4
            Shader.SetGlobalVector("_OzL10BedFloor", new Vector4(BedFloorAlbedo.x, BedFloorAlbedo.y, BedFloorAlbedo.z, on && BedFloor ? 1f : 0f));
            var wf = GameObject.Find("L10_U2d_WaterFill"); if (wf) { var wr = wf.GetComponent<Renderer>(); if (wr) wr.enabled = on && WaterFill; }
            var outer = GameObject.Find("L10_Outer"); if (!outer) return;
            foreach (Transform c in outer.transform)
                foreach (Transform t in c)
                {
                    if (IsPlate(t.name)) { bool want = !(on && Plates); if (t.gameObject.activeSelf != want) t.gameObject.SetActive(want); }
                    else if (IsOuterRock(t.name)) { var r = t.GetComponent<Renderer>(); if (r) r.shadowCastingMode = on && OuterShadows ? ShadowCastingMode.Off : ShadowCastingMode.On; }
                }
            foreach (Transform c in outer.transform) if (IsPlate(c.name)) { bool want = !(on && Plates); if (c.gameObject.activeSelf != want) c.gameObject.SetActive(want); }
        }
    }
}
