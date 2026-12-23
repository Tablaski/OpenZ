                                                                                                                                      
                                                                                                                                           
                                                                                                                                          
                                                                     
  
                                                                                                                                             
                                                                                                                                           
                                                                                                   
                                                                                                                              
                                                                                                                                       
                                                                                                                                         
                                                                                                                                         
                                                                     
#ifndef OZ_L10_SHORE_INCLUDED
#define OZ_L10_SHORE_INCLUDED

// View/OzL10Shores16.cs; unset = 0 = nothing changes.  _OzL10ShoreWater: x 1 = on, y = the pale rim's width (m), z = shallow -> deep over
// (m), w = the rim's strength 0..1.  _OzL10ShoreRimCol: rgb = the rim's albedo (linear).
float4 _OzL10ShoreWater;
float4 _OzL10ShoreRimCol;

#if defined(_WATER_L10_ICE)
TEXTURE2D(_OzL10ShoreS16);
float _OzWallSurface;

// x = weight (0 = as before: switch off, more than 4 m outside the map, under intact ice), y = metres into the open water from the
// drawn line (+ water, 4 m at most), z = depth 0..1 for the colour stops, w = the pale rim's weight
half4 OzL10ShoreRead(float2 xz, half iceK)
{
    // 1 on the map (180 x 220 m), fading out over 4 m beyond its edge: where a lake runs on into the outer world the two looks meet in a soft
    // band, never along a ruler-straight line at the map edge (the outer sheets use this material too; further out they are as before)
    float2 o2 = max(max(float2(0.0, -220.0) - xz, xz - float2(180.0, 0.0)), 0.0);
    float inMap = 1.0 - smoothstep(0.0, 4.0, length(o2));
    // The V2 rivers carry the same depth and opacity across the outer meshes.
    // Fade back to the distant ocean well outside both selectable banks.
    if(_OzWallSurface>.5)inMap=1.-smoothstep(43.,109.,length(o2));
    // the picture ends its water AT the map edge (beyond it it only knows the map's own shore field): within 3 m of the edge and beyond it
    // the water reads as deep, with no rim, and the land-side test below is off, so no pale line crosses a lake at the map edge
    float kEdge = smoothstep(0.0, 3.0, min(min(xz.x, 180.0 - xz.x), min(xz.y + 220.0, -xz.y)));
    float sdw = (0.5 - SAMPLE_TEXTURE2D_LOD(_OzL10ShoreS16, sampler_L10IceMask, (xz - kL10IceEnv.xy) * kL10IceEnv.zw, 0).r) * 8.0;
    // only on the water side of the line (a 12 cm hand-over): on the land side the sheet is hidden under the ground, except where a ford's
    // end sinks the bank a few cm under it; that thin film stays see-through as before (opaque, it drew pale tile-shaped squares there)
    float w = step(0.5, _OzL10ShoreWater.x) * inMap * (1.0 - iceK) * lerp(1.0, smoothstep(-0.12, 0.0, sdw), kEdge);
    float sdl = lerp(4.0, sdw, kEdge);
    float dep = 0.8 * saturate(sdl / max(_OzL10ShoreWater.z, 0.1));   // x 1.25 x _DeepDepth in the water shader: the mid stop 3/8 of the way out, the deep stop at the end, one long soft run
    float rim = (1.0 - smoothstep(0.0, max(_OzL10ShoreWater.y, 0.01), sdl)) * saturate(_OzL10ShoreWater.w);
    return half4(w, sdw, dep, rim);
}
#endif

#endif
