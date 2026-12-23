// OpenZ (GPL-3.0). Both settings screens use these labels, order and search words.
// Availability stays with the original control. A hidden option never creates a gap.
namespace OpenZ
{
    internal static class OzGraphicsRows
    {
        internal static readonly string[] Groups = { "PICTURE", "ART STYLE", "EFFECTS", "PERFORMANCE" };
        static readonly (string label, string words)[][] Rows =
        {
            new (string,string)[] {
                (OzQuality.Label, "GRAPHICS QUALITY PICTURE PRESET HIGH MEDIUM LOW PC"),
                (OzLowPicture.Label, "GRAPHICS QUALITY PICTURE RENDER RESOLUTION LOW PC 3D"),
                (OzPerfOptions.AaLabel, "AA MSAA SMAA FXAA ANTI ALIASING ANTIALIASING"),
                (OzLightRows.ShadowsLabel, "SHADOWS LIGHT LIGHTING"),
                (NightShadows.Label, "SHADOWS LIGHT LIGHTING"),
                (OzSunSteps.Label, "SHADOWS LIGHT LIGHTING SUN"),
                (OzLightRows.AoLabel, "AMBIENT OCCLUSION AO LIGHTING")
            },
            new (string,string)[] {
                (OzRobotStyle.Label, "ROBOTS MODELS V1 V2 APPEARANCE GRUNT PSYCHO SNIPER PYRO LASER TOUGH ELECTROBOT"),
                (OzDesertStyle.Label, "TERRAIN SAND V1 V2 DESERT SCENERY"),
                (OzLightRows.TreesLabel, "PLANTS VEGETATION SCENERY EFFECTS"),
                (OzLightRows.WrecksLabel, "DETAIL SCENERY EFFECTS")
            },
            new (string,string)[] {
                (OzNightRain.Label, "WEATHER ATMOSPHERE DAY"),
                (OzPerfOptions.MistLabel, "FOG WEATHER ATMOSPHERE"),
                ("MOTION BLUR · FAST DEBRIS AND SHELLS", "DETAIL EFFECTS"),
                (OzLensEdges.Label, "EDGE BLUR FOCUS VIGNETTE CHROMATIC ABERRATION"),
                (OzEndingDebris.Label, "DETAIL SCENERY")
            },
            new (string,string)[] {
                (OzFpsCap.Label, "FPS FRAME RATE FRAMERATE CAP LIMIT VSYNC"),
                (OzQuality.FpsLabel, "FPS FRAME RATE FRAMERATE COUNTER"),
                (OzSmoothFrames.Label, "FPS FRAME RATE FRAMERATE"),
                (OzCapsHonest.HeatLabel, "GPU FPS RENDER"),
                (OzGfxApi.Label, "GPU RENDER DIRECTX DX12 DX11"),
                (OzMassLod.Label, "GPU FPS RENDER"),
                (OzLightRows.LightestLabel, "PICTURE GRAPHICS PRESET LOW PC FPS GPU")
            }
        };

        internal static bool Find(string label, out int group, out int order, out string aliases)
        {
            for (group=0; group<Rows.Length; group++)
            {
                var entries=Rows[group];
                for (order=0; order<entries.Length; order++)
                    if (entries[order].label==label) { aliases=entries[order].words; return true; }
            }
            group=order=0; aliases="";
            return false;
        }
    }
}
