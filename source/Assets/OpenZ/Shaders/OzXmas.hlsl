// OpenZ (GPL-3.0) - version 1.6, kit xmas16_trees: what the three Christmas-tree shaders share (OzXmasBall, OzXmasBulb, OzXmasGlow).
// Include AFTER Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl.
// Per instance (View/OzXmas.cs, one MaterialPropertyBlock array a draw): _XmasCol = the ball's or the bulb's colour (linear); a = the
// bulb's own phase 0..1 (its speed comes from it too).
#ifndef OZ_XMAS_INCLUDED
#define OZ_XMAS_INCLUDED

UNITY_INSTANCING_BUFFER_START(OzXmasProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _XmasCol)
UNITY_INSTANCING_BUFFER_END(OzXmasProps)

// One bulb's brightness round its mean: 1 - depth .. 1 + depth. A slow soft breathing (k.z seconds a breath, each bulb at 0.8 .. 1.25 of
// that speed from its own phase) with a slower second wave inside it: never off, never a step, no two bulbs in step for long.
half OzXmasBlink(float phase, float4 k)
{
    float h = frac(phase * 7.137 + 0.31);
    float sp = lerp(0.80, 1.25, h) / max(k.z, 0.5);
    float t = _Time.y;
    float a = sin(6.2831853 * (t * sp + phase));
    float b = sin(6.2831853 * (t * sp * 0.37 + phase * 3.3));
    return (half)(1.0 + k.w * (0.8 * a + 0.2 * b));
}

// A bulb's vertex in world space. A bulb whose radius on screen is under minPx pixels (of a 1080-line frame) is drawn at that size
// and dimmed by the same share (dim): a far tree keeps small steady points, no twinkle of sub-pixel dots while the camera moves.
// Call after UNITY_SETUP_INSTANCE_ID; the same in every pass (the depth passes must match the colour pass).
float3 OzXmasBulbWS(float3 positionOS, float minPx, out half dim)
{
    float4x4 M = UNITY_MATRIX_M;
    float3 centreWS = float3(M._m03, M._m13, M._m23);
    float3 P = TransformObjectToWorld(positionOS);
    float bulbR = length(float3(M._m00, M._m10, M._m20));                           // the instance's size = the bulb's radius (m)
    float dist = max(-TransformWorldToView(centreWS).z, 0.01);
    float mpp = unity_OrthoParams.w > 0.5 ? 2.0 * unity_OrthoParams.y / 1080.0 : dist * 2.0 / (abs(UNITY_MATRIX_P._m11) * 1080.0);
    float s = max(1.0, minPx * mpp / max(bulbR, 1e-5));
    dim = (half)max(1.0 / (s * s), 0.25);
    return centreWS + (P - centreWS) * s;
}

#endif
