                                                                                                                                       
                                                                                                                                         
  
                                                                                                                                           
                                                                                                                                             
                                                                                                                                       
                                
                                                                                            
                                                                                                                                           
                                                                                                                                           
                                                                                                                                            
                                                                                                                                              
                                                                                             
                                                                                             
                                                                                                                                            
                                                                                                                                            
                                                                                                                           
                                                                                                                                           
                                                                                                                                        
                                                                                                                                         
                                                                                                                  
                                                                   
                                                                                                                               
                                              
                                                                                                                                                 
#ifndef OZ_L10_SINK_CLEAR_INCLUDED
#define OZ_L10_SINK_CLEAR_INCLUDED

#if defined(_WATER_L10_ICE) || defined(OZ_L10_SINK_GROUND)
#define OZ_L10_SINKS 4
float4 _OzL10SinkPts[OZ_L10_SINKS];
float4 _OzL10SinkHull[OZ_L10_SINKS];
float _OzL10SinkN;
float4 _OzL10SinkLook;

// 0..1: inside the soft disc of a sinking hull (1 out to 45 % of its radius, 0 at its radius) x its weight, for a point d m under the water
// line (0 below the depth the hull can reach, soft over the last 0.3 m); 0 with no place
half OzL10SinkDisc(float2 xz, float d)
{
    half k = 0.0;
    int n = (int)min(_OzL10SinkN, (float)OZ_L10_SINKS);
    [loop] for (int i = 0; i < n; i++)
    {
        float4 s = _OzL10SinkPts[i];
        float dist = length(xz - s.xy);
        if (dist >= s.z || s.w <= 0.0) continue;
        k = max(k, (half)((1.0 - smoothstep(s.z * 0.45, s.z, dist)) * saturate(s.w) * saturate((_OzL10SinkHull[i].x - d) / 0.3)));
    }
    return k;
}

// how well a thing d m under the surface shows (0..1, before the see-through share): exp(-d / depth), nothing in the first 3-10 cm (a bank
// lying just under the water never shows through)
half OzL10SinkFall(float d)
{
    return (half)(exp(-max(d, 0.0) / max(_OzL10SinkLook.y, 0.05)) * smoothstep(0.03, 0.10, d));
}
#endif

#if defined(_WATER_L10_ICE)
// (used by OpenZ/WaterV4 after OzL10Ice.hlsl: OzL10Tile / OzL10TileAt; by OpenZ/L10IceFloe for the well)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

half OzL10SinkOpenTile(float2 xz) { return (half)step(0.004, OzL10TileAt(OzL10Tile(xz)).r); }   // 1 = a broken slab's open tile

// the water's opacity A over a sinking hull (sceneWS = the point the camera sees under this water pixel, d = its depth under the surface,
// iceK = the ice cover here: ice keeps its own look). The disc and the open tile are tested where that point lies: over cut ground (deep or
// nothing) d is large and A stays; the ground left drawn lies outside the disc + 0.6 m or off the open tiles. No place: A exactly as given.
// sinkK (out) = the place's weight at this pixel (0 = none): the water shader then takes the bed tint and absorption from the real depth.
half OzL10SinkClearA(half A, float3 positionWS, float3 sceneWS, float d, half iceK, out half sinkK)
{
    sinkK = 0.0;
    half k = OzL10SinkDisc(sceneWS.xz, d) * (half)(1.0 - iceK);   // the disc round the point under the water (seen at a slant, a hull 2 m down lies ~3 m off its surface point)
    if (k <= 0.0) return A;
    k *= OzL10SinkOpenTile(sceneWS.xz);
    sinkK = k;
    return lerp(A, min(A, (half)(1.0 - saturate(_OzL10SinkLook.x) * OzL10SinkFall(d))), k);
}

// the point the camera sees behind P (the depth picture), as OpenZ/WaterV4's WaterScenePosition
float3 OzL10SinkScene(float3 P, float2 suv)
{
    float rawDepth = SampleSceneDepth(suv);
    float surfaceEye = -TransformWorldToView(P).z;
    if (IsPerspectiveProjection())
    {
        float3 camPos = GetCameraPositionWS();
        return camPos + (P - camPos) * (LinearEyeDepth(rawDepth, _ZBufferParams) / max(surfaceEye, 1e-4));
    }
    return P + GetViewForwardDir() * (LinearDepthToEyeDepth(rawDepth) - surfaceEye);
}

// the hole's dark well over a sinking hull: its opacity x this. 1.0 exactly with no place (the well as before).
half OzL10SinkWell(float3 P, float4 positionCS)
{
    half keep = 1.0;
    [branch] if (_OzL10SinkN > 0.5)   // a global: the same for every pixel (the depth read stays out of per-pixel flow control)
    {
        float3 sp = OzL10SinkScene(P, GetNormalizedScreenSpaceUV(positionCS));
        float dw = _OzL10SinkLook.z - sp.y;   // how deep under the water line the seen point lies
        half k = OzL10SinkDisc(sp.xz, dw);
        keep = (half)(1.0 - k * OzL10SinkOpenTile(sp.xz) * saturate(_OzL10SinkLook.w) * OzL10SinkFall(dw));
    }
    return keep;
}
#endif

#if defined(OZ_L10_SINK_GROUND)
// (OpenZ/L10Snow: it does not include OzL10Ice.hlsl, where this global is declared for the water, nor OzL10Shore.hlsl, where the water's
// shore global is declared)
TEXTURE2D(_OzL10IceTiles);
float4 _OzL10ShoreWater;   // View/OzL10Shores16.cs: x 1 = level 10's open water is opaque by the shore picture

// 1 = this ground point lies on the WATER side of the live baked shore line (s16 = OZL10S16, + land; at least 12 cm out, where the water's
// shore weight is full) with the water's shore cure on: only there the water over it is opaque, so cutting the ground shows nothing new.
// 0 on the land side (a ford's end slab behind the line), or with the shore cut or the water's shore cure off: the ground is then kept.
float OzL10SinkWaterSide(float s16, float live)
{
    return live * step(0.5, _OzL10ShoreWater.x) * step(s16, -0.12);
}

// < 0 = not drawn: a map-ground pixel (role 0) sunk under ford ice (iceK = OZL10IceK over 0.95: the ground lies 12 cm under the water
// sheet) on the water side of the shore line (water = OzL10SinkWaterSide), on a broken slab's open tile, within a sinking hull's place +
// 0.6 m. + 1 = drawn (always with no place). Branch-light, no early return (the ground shader's rule: an early return in a branch crashed
// its compiler once).
float OzL10SinkCut(float2 xz, float iceK, float role, float water)
{
    float cut = 0.0;
    int n = (int)min(_OzL10SinkN, (float)OZ_L10_SINKS) * (int)step(role, 0.5);
    [loop] for (int i = 0; i < n; i++)
    {
        float4 s = _OzL10SinkPts[i];
        cut = max(cut, step(length(xz - s.xy), s.z + 0.6) * step(1e-4, s.w));
    }
    cut *= step(0.95, iceK) * water;
    float open = 0.0;
    int2 t = int2((int)floor(xz.x * 0.5), (int)floor(-xz.y * 0.5));
    if (cut > 0.5 && t.x >= 0 && t.y >= 0 && t.x < 90 && t.y < 110) open = step(0.004, LOAD_TEXTURE2D(_OzL10IceTiles, t).r);
    return 1.0 - 2.0 * cut * open;
}
#endif

#endif
