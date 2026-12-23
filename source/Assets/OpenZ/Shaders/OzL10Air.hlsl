// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit l10_u4 (Unity step U4): the air of level 10 as seen by the land, the ice
// and the sky. Northern lights (effects spec 14: the curtain and ramp pictures of the effects kit, set as globals by View/OzL10Weather.cs)
// in the sky, their soft light drifting over the snow and their reflection in the ice; the storm's spindrift on the ground (spec 3, the
// ground layer). Every global is 0 / unset on the other levels and with the switch OzL10Weather.On off, so nothing changes there.
#ifndef OZ_L10_AIR_INCLUDED
#define OZ_L10_AIR_INCLUDED

TEXTURE2D(_OzL10AuroraTex); TEXTURE2D(_OzL10AuroraRamp); TEXTURE2D(_OzL10DriftTex);
#if defined(OZL10_AIR_SAMPLER)
    #define OZL10_AIR_S OZL10_AIR_SAMPLER          // a shader near the 16-sampler limit (the water) lends one of its own
#else
    SAMPLER(sampler_OzL10Air_linear_repeat);
    #define OZL10_AIR_S sampler_OzL10Air_linear_repeat
#endif
float4 _OzL10Aurora;    // x strength (night x clear sky x switch; 0 = none), y night, z time (s), w share of its light on the land
float4 _OzL10Wx;        // x storm w (0 calm .. 1 storm, gusts on top), y flakes shown 0..1, z wind (m/s), w fall (m/s)
float4 _OzL10WindDir;   // xz: the wind's direction (unit)
float4 _OzL10SnowOff;   // xyz: fall and wind integrated (m), w: weather time (s)
float _OzL10AurCurtains; // kit l10_u4 round 3: 1 = the folded curtains below (OzL10Weather.Curtains), 0 = the round-2 picture

// kit l10_u4 round 3: three folded curtains (u wraps round the sky, v 0 foot .. 1 top): a sharp lower hem that folds and drifts, vertical
// rays (1D noise in u, moving sideways), bright and faint stretches, the effects kit's colour ramp from the hem up
float OzL10Hash1(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
float OzL10VNoise1(float x) { float i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(OzL10Hash1(i), OzL10Hash1(i + 1.0), f); }
half3 OzL10AuroraCurtains(float2 uv)
{
    float t = _OzL10Aurora.z;
    half3 acc = 0;
    [unroll] for (int k = 0; k < 3; k++)
    {
        float fk = k;
        float u = uv.x * (1.0 + 0.21 * fk) + fk * 0.37;
        float foot = 0.08 + 0.13 * fk + 0.07 * sin(u * 10.68 + t * (0.05 + 0.02 * fk)) + 0.035 * sin(u * 27.0 - t * 0.11 + fk * 2.1) + 0.012 * sin(u * 69.1 + t * 0.27);
        float hgt = 0.34 + 0.1 * sin(u * 14.5 + fk * 1.7 + t * 0.04);
        float y = (uv.y - foot) / hgt;
        float body = smoothstep(-0.06, 0.03, y) * pow(saturate(1.0 - y), 1.7);
        float ru = u * 95.0 + t * (0.25 + 0.12 * fk) + 7.3 * fk;
        float rays = saturate(OzL10VNoise1(ru) * 0.65 + OzL10VNoise1(ru * 2.7 + 13.1) * 0.35);
        rays = rays * rays * rays;
        float patch = saturate(0.2 + 1.1 * OzL10VNoise1(u * 6.0 + fk * 5.3 + t * 0.02));
        half3 col = SAMPLE_TEXTURE2D_LOD(_OzL10AuroraRamp, OZL10_AIR_S, float2(clamp(y, 0.02, 0.98), 0.5), 0).rgb;
        acc += col * (half)(body * (0.18 + 1.6 * rays) * patch * (1.0 - 0.22 * fk));
    }
    return acc * 0.85;
}

// the curtains at (u wraps round the sky, v 0 = foot .. 1 = top): ramp(v) x (curtain A + B) x (0.55 + 0.45 rays) x 0.9
half3 OzL10AuroraUV(float2 uv)
{
    half3 colour = 0;
    if (_OzL10AurCurtains > 0.5) colour = OzL10AuroraCurtains(uv);   // kit l10_u4 round 3
    else
    {
        float t = _OzL10Aurora.z;
        float2 a = float2(uv.x + t * 0.001, uv.y + 0.02 * sin(t * 0.314 + uv.x * 6.2831853));
        half4 c = SAMPLE_TEXTURE2D_LOD(_OzL10AuroraTex, OZL10_AIR_S, a, 0);
        half rays = SAMPLE_TEXTURE2D_LOD(_OzL10AuroraTex, OZL10_AIR_S, float2(uv.x + t * 0.004, uv.y), 0).b;
        half3 ramp = SAMPLE_TEXTURE2D_LOD(_OzL10AuroraRamp, OZL10_AIR_S, float2(clamp(uv.y, 0.02, 0.98), 0.5), 0).rgb;
        colour = ramp * (c.r + c.g) * (0.55 + 0.45 * rays) * 0.9;
    }
    return colour;
}

// the sky between elevation 12 and 50 deg (spec 14); squash < 1 lifts a steep reflection into the band (the ice under the game camera)
half3 OzL10AuroraSky(float3 dir, float squash)
{
    if (_OzL10Aurora.x <= 0.001) return 0;
    dir = normalize(float3(dir.x, dir.y * squash, dir.z));
    float el = degrees(asin(saturate(dir.y)));
    float v = (el - 12.0) / 38.0;
    if (v <= 0.0 || v >= 1.0) return 0;
    float u = atan2(dir.x, dir.z) / 6.2831853 * 2.0;
    // atan2 jumps from +1 to -1 at the south meridian. The analytic
    // curtains include non-periodic harmonics and noise. Continue both
    // charts through that meridian and join them with matching slopes.
    // The texture path is already periodic. Ice uses this same direction.
    half3 glow = OzL10AuroraUV(float2(u, v));
    const float joinWidth = 0.0625;
    float edge = 1.0 - abs(u);
    [branch] if (_OzL10AurCurtains > 0.5 && edge < joinWidth)
    {
        float other = u + (u < 0.0 ? 2.0 : -2.0);
        half3 continuation = OzL10AuroraCurtains(float2(other, v));
        float w = smoothstep(-joinWidth, joinWidth, edge);
        glow = lerp(continuation, glow, w);
    }
    return glow * (_OzL10Aurora.x * smoothstep(0.0, 0.1, v) * (1.0 - smoothstep(0.8, 1.0, v)));
}

// the curtains' light on the land: slow green bands drifting over the map (never in a storm, only on clear nights)
half3 OzL10AuroraGround(float2 xz)
{
    if (_OzL10Aurora.x <= 0.001) return 0;
    float t = _OzL10Aurora.z;
    float u = xz.x / 520.0 + xz.y / 1400.0 + t * 0.0015;
    float v = _OzL10AurCurtains > 0.5 ? 0.22 + 0.22 * sin(xz.y / 70.0 + xz.x / 210.0 + t * 0.05) : 0.16 + 0.12 * sin(xz.y / 90.0 + xz.x / 260.0 + t * 0.05);   // kit l10_u4 round 3: the light crosses the curtains' folds
    return OzL10AuroraUV(float2(u, v)) * (_OzL10Aurora.x * _OzL10Aurora.w);
}

// spindrift on the ground (spec 3): the sheet at a 16 m tile slid along the wind at half its speed; brighter wisps, a little shade between
half OzL10DriftGround(float2 xz)
{
    if (_OzL10Wx.x <= 0.01) return 1;
    float2 wd = _OzL10WindDir.xz; float2 pd = float2(-wd.y, wd.x);
    float a = dot(xz, wd) - 0.5 * dot(_OzL10SnowOff.xz, wd), b = dot(xz, pd);
    half4 s = SAMPLE_TEXTURE2D(_OzL10DriftTex, OZL10_AIR_S, float2(a, b) / 16.0);
    half k = (s.r * 0.7 + s.g * 0.3) * (0.45 + 0.55 * s.b);
    half w = (half)saturate(_OzL10Wx.x);
    return 1.0 + 0.2 * w * k - 0.07 * w * (1.0 - k);
}
#endif
