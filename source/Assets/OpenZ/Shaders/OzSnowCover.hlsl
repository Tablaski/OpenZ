// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit l10_u3 (Unity step U3): snow on objects (effects spec section 13,
// TECHNIQUES section 5). A world-up snow layer in TeamLit: faces that point up get snow with a lumpy, never straight edge and a drip
// band under the cap line, driven by one global amount. _OzSnowAmount is set only on level 10 (View/OzL10Look.cs); unset = 0 = every
// level exactly as before (the branch is skipped). Units never get it (night class 1, a per-unit property would break batching), nor a
// material with _SnowOff 1 (the penguins).
#ifndef OZ_SNOW_COVER_INCLUDED
#define OZ_SNOW_COVER_INCLUDED

float _OzSnowAmount;                                                                    // 0 = off (every level but 10); 0.15 on level 10
TEXTURE2D(_OzSnowEdgeNoise); SAMPLER(sampler_OzSnowEdgeNoise);                          // T_SnowCover_EdgeNoise: R lumpy edge, G mid, B crumbs, A drip

// the map ground's snow colour (its paint median sRGB 232 237 245), linear
static const half3 kOzSnowColor = half3(0.8070, 0.8469, 0.9131);

half4 OzSnowTri(float3 p, float3 n)
{
    float3 w = pow(abs(n), 4.0); w /= max(w.x + w.y + w.z, 1e-4);
    float3 q = p / 3.0;                                                                 // 3 m tile
    return SAMPLE_TEXTURE2D(_OzSnowEdgeNoise, sampler_OzSnowEdgeNoise, q.zy) * w.x
         + SAMPLE_TEXTURE2D(_OzSnowEdgeNoise, sampler_OzSnowEdgeNoise, q.xz) * w.y
         + SAMPLE_TEXTURE2D(_OzSnowEdgeNoise, sampler_OzSnowEdgeNoise, q.xy) * w.z;
}

// t = 1 - 3 x amount: 0.55 on level 10 (faces within about 57 deg of up), spec cover formula with the 0.06 soft band
// keep = the team paint (1 = never snowed: whose building it is must stay readable); tAdd raises the threshold (buildings 0.25: snow
// only on their flat roofs and ledges, U3 Play: at 0.55 a factory went all white)
void OzSnowCoverApply(inout SurfaceData s, float3 positionWS, float3 normalWS, half keep, half tAdd)
{
    half4 e = OzSnowTri(positionWS, normalWS);
    half t = (half)(1.0 - 3.0 * _OzSnowAmount) + tAdd;
    half k = (half)normalWS.y + (e.r * 0.6 + e.g * 0.3 + e.b * 0.1 - 0.5) * 0.55;
    half cover = smoothstep(t - 0.06, t + 0.06, k);
    half drip = e.a * smoothstep(t - 0.22, t - 0.06, k) * (1.0 - cover);                // icy drips just under the cap line
    cover *= 1.0 - saturate(keep); drip *= 1.0 - saturate(keep);
    half m = max(cover, drip * 0.45);
    s.albedo = lerp(s.albedo, kOzSnowColor, m);
    s.smoothness = lerp(s.smoothness, (half)0.18, cover);
    s.metallic *= 1.0 - cover;
}

#endif
