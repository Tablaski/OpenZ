                                                                                                                                       
                                                                                                                                       
                                                                                                                                     
                                                                                                                                    
                                                                                                                                     
                                                                                                                                 
                                                                                                                                 
Shader "OpenZ/L10Snow"
{
    Properties
    {
        [NoScaleOffset] _GroundPaint ("Map ground paint (environment frame, by world x z)", 2D) = "white" {}
        [NoScaleOffset] _OuterPaint ("Outer paint (UV1, the outer world kit's 2.4 km square)", 2D) = "white" {}
        [NoScaleOffset] _EdgeBlend ("Hand-over: 1 = map paint, 0 = outer paint (environment frame)", 2D) = "black" {}
        _EnvRect ("Environment frame: west x, south z, 1 / width, 1 / depth (m)", Vector) = (-24, -244, 0.004385965, 0.003731343)
        [NoScaleOffset] _SnowDetail ("Snow detail (RGB tangent normal, OpenGL, linear), world tile", 2D) = "bump" {}
        _DetailTile ("Snow detail tile (m)", Float) = 4
        _DetailStrength ("Snow detail strength", Range(0, 2)) = 1
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.12
        _Role ("Role: 0 map ground, 1 outer ground, 2 outer bed, 3 floor patch on the map's cliff tiles", Float) = 0
        _LumRule ("Outer ground: map paint only where its linear luminance is over x .. full at y", Vector) = (0.45, 0.62, 0, 0)
        _UnderIce ("Under the outer ice (roles 1, 2): ice top y, depth gain, max depth (m), bed colour fade (m)", Vector) = (-0.17, 6, 0.6, 0.03)
        _SnowColor ("Snow colour (sRGB; the map's ground paint median 232 237 245)", Color) = (0.910, 0.929, 0.961, 1)
        _BedColor ("Under the outer ice: bed colour away from the map (sRGB; the map's lake bed median 67 80 94)", Color) = (0.263, 0.314, 0.369, 1)
        [NoScaleOffset] _SnowDepth ("Snow depth (L10_snow_depth: 0 road / water / rock, 0.5 packed, 1 deep), environment frame (kit l10_u3)", 2D) = "black" {}
        [NoScaleOffset] _IceMask ("Ice mask (L10_ice_mask: G crack density = ice), environment frame (kit l10_u3: the map ground under a crossing sinks below the ice)", 2D) = "black" {}
        [NoScaleOffset] _ShoreSdf ("Kit shore SDF (L10_ground_sdf: G = 0.5 + d / 4, + land), environment frame (kit l10_u2 round 2)", 2D) = "gray" {}
        [NoScaleOffset] _ShoreNew ("New organic shore (L10_shore_new: R x 4 - 2 m, + land), environment frame (kit l10_u2 round 2)", 2D) = "gray" {}
        _ShoreOn ("Organic shores (kit l10_u2 round 2): 1 on, 0 = the kit shore as before", Float) = 0
        _ShoreEnc ("Shore picture decode (kit l10_u2 round 3): m = R x X + Y (round 2: 4, -2; round 3: 12, -6)", Vector) = (4, -2, 0, 0)
        [NoScaleOffset] _WarpTex ("Paint / relief warp (L10_warp_u2c: RG x z offset (c - 0.5) x 5 m, B height (B - 0.5) x 1.2 m), environment frame (kit l10_u2 round 3)", 2D) = "gray" {}
        _WarpOn ("Bent paint and relief (kit l10_u2 round 3): 1 on, 0 = as round 2", Float) = 0
        [NoScaleOffset] _EdgeTex ("Map-edge band (L10_edge_u2d: R snow over empty pads, G height G x 2 - 1 m, B band weight), environment frame (kit l10_u2 round 4)", 2D) = "black" {}
        _EdgeOn ("Map-edge band (kit l10_u2 round 4): 1 on, 0 = as round 3", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _EnvRect; float _DetailTile; float _DetailStrength; half4 _BaseColor; half _Smoothness; float _Role; float4 _LumRule; float4 _UnderIce; half4 _BedColor; half4 _SnowColor; float _ShoreOn; float4 _ShoreEnc; float _WarpOn; float _EdgeOn;
        CBUFFER_END
                                                                                                                                        
                                                                                                                                          
                                                                                                                                 
                                                                                                                                       
                                                                                                                                              
                                                                                    
        TEXTURE2D(_OzL10Trail); SAMPLER(sampler_OzL10Trail);
        TEXTURE2D(_SnowDepth); SAMPLER(sampler_SnowDepth);
        float4 _OzL10TrailRect; float4 _OzL10TrailTx;
        float OZL10TrailH(float2 xz)
        {
            half4 t = SAMPLE_TEXTURE2D_LOD(_OzL10Trail, sampler_OzL10Trail, (xz - _OzL10TrailRect.xy) * _OzL10TrailRect.zw, 0);
            return (t.r - 0.5) * 0.8 + t.b * 0.8;
        }
        float OZL10Deep(float2 xz)
        {
            half d = SAMPLE_TEXTURE2D_LOD(_SnowDepth, sampler_SnowDepth, (xz - _EnvRect.xy) * _EnvRect.zw, 0).r;
            return lerp(0.15, 1.0, saturate((d - 0.5) * 2.0));
        }
        // the dense map ground (one point about every 35 cm) pushed down by the trench (a 4-tap average: the mesh is coarser than the picture)
        float3 OZL10Press(float3 p)
        {
            if (_OzL10TrailTx.z < 0.5) return p;
            float h = 0.25 * (OZL10TrailH(p.xz + float2(0.12, 0)) + OZL10TrailH(p.xz - float2(0.12, 0)) + OZL10TrailH(p.xz + float2(0, 0.12)) + OZL10TrailH(p.xz - float2(0, 0.12)));
            p.y += h * OZL10Deep(p.xz);
            return p;
        }
                                                                                                                                            
                                                                                                                                    
        TEXTURE2D(_IceMask); SAMPLER(sampler_IceMask);
        TEXTURE2D(_OzL10Fords); SAMPLER(sampler_OzL10Fords); float _OzL10FordOn;   // the crossings' water tiles (View/OzL10Trails.cs, one texel a tile)
        // kit l10_u2 round 3: the sunk ground of the ice and the crossings (their outlines follow the 2 m tile steps) shrinks inward by a
        // wandering 0-1.4 m (6 / 9 m value noise; the least of four looks round the point), so the snow / ice outline is organic and the
        // ground never sinks where the water sheet has no ice. Map ground only, with _WarpOn.
        float OZL10H2(float2 c) { return frac(sin(dot(c, float2(127.1, 311.7))) * 43758.5453); }
        float OZL10VN(float2 x) { float2 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(lerp(OZL10H2(i), OZL10H2(i + float2(1, 0)), f.x), lerp(OZL10H2(i + float2(0, 1)), OZL10H2(i + float2(1, 1)), f.x), f.y); }
        float2 OZL10FordWobble(float2 xz)
        {
            if (_Role > 0.5 || _WarpOn < 0.5) return 0;
            float m = saturate(OZL10VN(xz / 6.0) * 1.3 - 0.15) * 1.4, a = OZL10VN(xz / 9.0 + 17.0) * 12.566;
            return m * float2(cos(a), sin(a));
        }
        half OZL10IceG(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_IceMask, sampler_IceMask, (xz - _EnvRect.xy) * _EnvRect.zw, 0).g; }
        float OZL10FordK(float2 xz) { return smoothstep(0.3, 0.7, SAMPLE_TEXTURE2D_LOD(_OzL10Fords, sampler_OzL10Fords, float2(xz.x / 180.0, (xz.y + 220.0) / 220.0), 0).r); }
        // 28 Nov Play: shrinking the sunk area raised the ground up to the map mesh's own stepped hole border (a staircase); the ice mask's
        // outline is already round, so it stays as it was, and only the crossings' tile picture is blurred and cut a little OUTSIDE its tiles
        half OZL10IceGW(float2 xz) { return OZL10IceG(xz); }
        float OZL10FordT(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_OzL10Fords, sampler_OzL10Fords, float2(xz.x / 180.0, (xz.y + 220.0) / 220.0), 0).r; }
        float OZL10FordKW(float2 xz)   // the one-texel-a-tile picture blurred over 1.3 m (no staircase), cut at a wandering level 0.2-0.44 (outside only)
        {
            // (29 Nov Unity import: no early return; called inside a branch (OZL10Shore, the under-ice shadow) the early-return form
            // crashed the shader compiler with a stack overflow)
            float b = (OZL10FordT(xz) * 2.0 + OZL10FordT(xz + float2(1.3, 0.9)) + OZL10FordT(xz + float2(-0.9, 1.3)) + OZL10FordT(xz + float2(-1.3, -0.9)) + OZL10FordT(xz + float2(0.9, -1.3))) / 6.0;
            float t = 0.32 + 0.24 * (OZL10VN(xz / 4.0 + 3.1) - 0.5);
            float fk = OZL10FordK(xz);
            return (_Role > 0.5 || _WarpOn < 0.5) ? fk : max(fk, smoothstep(t - 0.06, t + 0.06, b));
        }
        float3 OZL10UnderIce(float3 p)
        {
            half g = OZL10IceGW(p.xz);   // kit l10_u2 round 3: the ice outline shrinks by a wandering 0-1.4 m (no tile steps)
            float k = saturate((g - 0.03) * 12.0);
            if (_OzL10FordOn > 0.5) k = max(k, OZL10FordKW(p.xz));   // kit l10_u2 round 3: the crossings' outline wanders too
            if (k > 0 && p.y > -0.32) p.y = lerp(p.y, -0.32, k);
            return p;
        }
                                                                                                                                                
        float OZL10IceK(float2 xz) { float k = saturate((OZL10IceGW(xz) - 0.03) * 12.0); if (_OzL10FordOn > 0.5) k = max(k, OZL10FordKW(xz)); return k; }
                                                                                                                              
                                                                                                                                           
                                                                                                                        
                                                                                                                                         
                                                                                                                                      
        float _OzL10TrailIceOld, _OzL10UnderIceShadowOld;
        float OZL10SunkK(float y) { return _OzL10TrailIceOld > 0.5 ? 0.0 : saturate((-0.20 - y) / 0.08); }
        float3 OZL10PressIce(float3 p) { return lerp(OZL10Press(p), p, max(OZL10IceK(p.xz), OZL10SunkK(p.y))); }
        // 1.6 kit l10_u2 round 2 (U2b): organic shores. The map ground is laid to the shore profile of a new rounded, wandering water line
        // (L10_shore_new: the kit's shore field moved -2.0 .. +0.6 m, 12 / 5 / 2.5 m wander, never at roads, yards, buildings, crossings,
        // rocks or the map edge). The profile is the kit's own, measured on TER_Ground: y -0.19 at the line, -0.65 1 m out, 0 from 1.2 m in.
        // Off: material _ShoreOn 0, or the global _OzL10ShoreOff 1 (switch OzL10Weather.Shores off).
        TEXTURE2D(_ShoreSdf); SAMPLER(sampler_ShoreSdf); TEXTURE2D(_ShoreNew); SAMPLER(sampler_ShoreNew); float _OzL10ShoreOff;
        float OZL10Prof(float d) { d = clamp(d, -1.1, 1.21); return d < 0 ? -0.19 + 0.13 * d - 0.33 * d * d : -0.19 + 0.29 * d - 0.12 * d * d; }
        float2 OZL10ShoreD(float2 xz)   // x = the kit's signed distance to the water line, y = the new one (m, + land, both clamped at 2 m)
        {
            float2 uv = (xz - _EnvRect.xy) * _EnvRect.zw;
            return float2((SAMPLE_TEXTURE2D_LOD(_ShoreSdf, sampler_ShoreSdf, uv, 0).g - 0.5) * 4.0, SAMPLE_TEXTURE2D_LOD(_ShoreNew, sampler_ShoreNew, uv, 0).r * _ShoreEnc.x + _ShoreEnc.y);   // kit l10_u2 round 3: decode from the material
        }
        bool OZL10ShoreLive() { return _Role < 0.5 && _ShoreOn > 0.5 && _OzL10ShoreOff < 0.5; }
                                                                                                                                               
                                                                                                                                               
                                                                                                                                             
                                                                                                                                              
                                                                                                                                            
                                                                                                                                         
                                                                                                                                               
                                                                                                                                          
                                                                                                                                               
                                                                                                                                             
                                                                     
                                                                                                                                        
                                                                                                                                        
                                                                                                                                             
                                                                                                                                           
                                                                                                                                        
                                                                                                                           
                                                                                                                                   
                                                                                                                                   
                                                                                                                                             
                                                                                                                                  
                                                                                                                                    
                                                                                     
        TEXTURE2D(_OzWallRoad); TEXTURE2D(_OzWallCliffs);
        TEXTURE2D(_OzWallStone); TEXTURE2D(_OzWallGrit); TEXTURE2D(_OzWallWeather);
        float _OzWallSurface;
        TEXTURE2D(_OzL10ShoreS16); float _OzL10Shore16; float _OzL10ShoreCut; float4 _OzL10ShoreRim;
        float OZL10S16(float2 xz) { return (SAMPLE_TEXTURE2D_LOD(_OzL10ShoreS16, sampler_LinearClamp, (xz - _EnvRect.xy) * _EnvRect.zw, 0).r - 0.5) * 8.0; }   // (URP's own sampler: the depth passes' fragment has no _ShoreNew)
        bool OZL10S16Live() { return _OzL10Shore16 > 0.5 && OZL10ShoreLive(); }
        float OZL10S16K() { return step(0.5, _OzL10Shore16) * step(_Role, 0.5) * step(0.5, _ShoreOn) * step(_OzL10ShoreOff, 0.5); }   // 1 = the baked line is live (branch-free)
        float OZL10ShoreDy(float2 xz)   // a rise only where the old bank is in reach (the mesh ends 1.1 m out: no raised mesh edge)
        {
            if (!OZL10ShoreLive()) return 0;
            float2 d = OZL10ShoreD(xz);
            float up = max(d.y - d.x, 0); d.y = min(d.y, d.x + up * smoothstep(-1.1, -0.6, d.x));
            // kit l10_shores16: the baked line, no cap (29 Nov Unity import: written without a second early return; that form
            // crashed the shader compiler with a stack overflow on every pass, as the first OZL10Edge did on 28 Nov)
            float s16 = step(0.5, _OzL10Shore16);
            float dn = lerp(d.y, OZL10S16(xz), s16);
            // shore cure: + a 7 cm lip at the baked line, gone 1.1 m to either side (0 in the ford lanes, where both distances are far out)
            return OZL10Prof(dn) - OZL10Prof(d.x) + 0.07 * s16 * (1.0 - saturate(abs(dn) / 1.1));
        }
        float3 OZL10Shore(float3 p)
        {
            p.y += OZL10ShoreDy(p.xz);
            // (shore cure, 29 Nov: the sink to -1.55 m under open water is gone; the part beyond the line is cut per pixel, OZL10ShoreCut)
            return p;
        }
        float3 OZL10ShoreNormal(float3 n, float2 xz)   // the bank's new slope on the mesh normal (0.3 m differences)
        {
            if (!OZL10ShoreLive()) return n;
            float gx = (OZL10ShoreDy(xz + float2(0.3, 0)) - OZL10ShoreDy(xz - float2(0.3, 0))) / 0.6, gz = (OZL10ShoreDy(xz + float2(0, 0.3)) - OZL10ShoreDy(xz - float2(0, 0.3))) / 0.6;
            return normalize(n + float3(-gx, 0, -gz));
        }
        // 1.6 kit l10_u2 round 3 (U2c): the ground paint and its relief bent by one smooth field (L10_warp_u2c), so yards, packed plates,
        // terrace steps and the snow edges at the map rim lose their ruler-straight tile lines (never at buildings, pads, doors, crossings,
        // shores or the seam with the land outside). Roles 0 (map ground) and 3 (floor patch). Off: _WarpOn 0, or the global _OzL10ShoreOff 1.
        TEXTURE2D(_WarpTex);
        bool OZL10WarpLive() { return (_Role < 0.5 || _Role > 2.5) && _WarpOn > 0.5 && _OzL10ShoreOff < 0.5; }
        float3 OZL10WarpS(float2 xz)   // x, y: the paint lookup's offset (m); z: the relief's height change (m)
        {
            float3 c = SAMPLE_TEXTURE2D_LOD(_WarpTex, sampler_ShoreNew, (xz - _EnvRect.xy) * _EnvRect.zw, 0).rgb;
            return float3((c.r - 0.5) * 5.0, (c.g - 0.5) * 5.0, (c.b - 0.5) * 1.2);
        }
        float3 OZL10WarpH(float3 p) { if (OZL10WarpLive()) p.y += OZL10WarpS(p.xz).z; return p; }
        float2 OZL10WarpXZ(float2 xz) { return OZL10WarpLive() ? xz + OZL10WarpS(xz).xy : xz; }
        float3 OZL10WarpNormal(float3 n, float2 xz)   // the bent relief's slope on the mesh normal (0.35 m differences)
        {
            if (!OZL10WarpLive()) return n;
            float gx = (OZL10WarpS(xz + float2(0.35, 0)).z - OZL10WarpS(xz - float2(0.35, 0)).z) / 0.7, gz = (OZL10WarpS(xz + float2(0, 0.35)).z - OZL10WarpS(xz - float2(0, 0.35)).z) / 0.7;
            return normalize(n + float3(-gx, 0, -gz));
        }
                                                                                                                                       
                                                                                                                                           
                                                                                                                                          
                                                                                                                                          
                                                                                                                                          
        TEXTURE2D(_EdgeTex); float _OzL10EdgeOff;
        TEXTURE2D(_OzL10RimBandTex); float _OzL10StairsFix;   // STAIRS lane 2 Dec (kit l10_polish_life): rim picture (G = band weight raise), 1 = the stairs cure
        float _OzL10Round4;                                     // STAIRS round 4: 1 = outer ground / floor patch raise (picture B), bank and shore clip
        float _OzL10Round4Shore;                                // STAIRS round 4 fix-up: 1 = the bank and the shore clip of roles 1 / 3 (0 = raise only)
        float OZL10R4K() { return step(0.5, _OzL10Round4) * (step(0.5, _Role) * (1.0 - step(1.5, _Role)) + step(2.5, _Role)); }   // roles 1 and 3
        bool OZL10EdgeLive() { return _EdgeOn > 0.5 && _OzL10EdgeOff < 0.5 && _OzL10ShoreOff < 0.5 && (_Role < 1.5 || _Role > 2.5); }   // roles 0, 1, 3
        float OZL10EdgeIn(float2 xz) { return min(min(xz.x, 180.0 - xz.x), min(xz.y + 220.0, -xz.y)); }   // + inside the map (m)
        // (28 Nov: written without early returns; the first form crashed the shader compiler on every vertex program)
        float3 OZL10EdgeS(float2 xz)   // STAIRS lane 2 Dec: + the band round / inside the map ground's land holes at the rim (fix on)
        {
            float2 uv = (xz - _EnvRect.xy) * _EnvRect.zw;
            float3 e = SAMPLE_TEXTURE2D_LOD(_EdgeTex, sampler_ShoreNew, uv, 0).rgb;
            e.b = max(e.b, step(0.5, _OzL10StairsFix) * SAMPLE_TEXTURE2D_LOD(_OzL10RimBandTex, sampler_LinearClamp, uv, 0).g);
            return e;
        }
        float OZL10EdgeK(float3 w) { return (OZL10EdgeLive() && OZL10EdgeIn(w.xz) >= -6.0 && (_Role < 0.5 || w.y >= -0.05)) ? 1.0 : 0.0; }   // outer ground: land only (beds stay); the band runs 6 m over the seam
        float3 OZL10Edge(float3 p)
        {
            float3 e = OZL10EdgeS(p.xz);
            float ein = OZL10EdgeIn(p.xz);   // + inside the map: the outer ground 4 cm under the map ground; outside (the weld zone) exactly on T
            float T = e.g * 2.0 - 1.0 - (0.04 + 0.02 * step(2.5, _Role) * step(0.5, _OzL10StairsFix)) * step(0.5, _Role) * smoothstep(0.0, 1.0, ein);   // STAIRS lane 2 Dec: floor patch 2 cm under the outer ground (fix on)
            // (28 Nov Play: lowered-only left the map mesh's stepped hole borders as dips; the facets seen first were the paint's 4-tap blur)
            p.y = lerp(p.y, T, e.b * OZL10EdgeK(p));
            return p;
        }
        float3 OZL10EdgeNormal(float3 n, float3 w)   // the soft height's slope (1 m differences), by the band weight
        {
            float b = OZL10EdgeS(w.xz).b * OZL10EdgeK(w);
            float gx = (OZL10EdgeS(w.xz + float2(0.5, 0)).g - OZL10EdgeS(w.xz - float2(0.5, 0)).g) * 2.0, gz = (OZL10EdgeS(w.xz + float2(0, 0.5)).g - OZL10EdgeS(w.xz - float2(0, 0.5)).g) * 2.0;
            return normalize(lerp(n, normalize(float3(-gx, 1.0, -gz)), b));
        }
                                                                                                                                         
                                                                                                                                        
                                                                                                                                          
                                                                                                                                    
                                                                                                                                     
        TEXTURE2D(_OzL10LandCutTex); float4 _OzL10LandCut;   // x 1 = on, y the dip at the line (m), z its reach inside the line (m)
        float _OzL10SnowDayDim;                              // the share taken off the snow's albedo by day (0 = unchanged)
        float OZL10LandD(float2 xz) { return (SAMPLE_TEXTURE2D_LOD(_OzL10LandCutTex, sampler_LinearClamp, (xz - _EnvRect.xy) * _EnvRect.zw, 0).r - 0.5) * 8.0; }
        float OZL10LandOn() { return step(0.5, _OzL10LandCut.x) * step(_Role, 0.5); }
        float3 OZL10LandDip(float3 p)
        {
            float k = OZL10LandOn() * (1.0 - saturate(OZL10LandD(p.xz) / max(_OzL10LandCut.z, 0.01)));
            p.y -= _OzL10LandCut.y * k * k;
            return p;
        }
        float3 OZL10Sink(float3 p)
        {
            if (_Role < 0.5) p = OZL10LandDip(OZL10PressIce(OZL10UnderIce(OZL10Shore(OZL10Edge(OZL10WarpH(p))))));   // 1.6 kit l10_u3; kit l10_u2 round 2: OZL10Shore; round 3: OZL10WarpH; round 4: OZL10Edge
            else
            {
                if (_Role < 1.5) p = OZL10Edge(p);   // kit l10_u2 round 4: the outer ground inside the map lies just under the soft map ground
                if (_Role > 2.5) p = OZL10Edge(OZL10WarpH(p));   // kit l10_u2 round 3: the floor patch over the cliff tiles takes the same relief change; round 4: lowered under the soft band (its coarse triangles showed as facets)
                // STAIRS round 4 (2 Dec, _OzL10Round4): outer ground + floor patch (roles 1, 3) raised by the rim picture's B (x 0.5 m) where the
                // border cut needs them up to just under the map ground, and inside the map sunk along the map ground's bank profile over the
                // last 0.4 m before the baked shore line (beyond it they are clipped, OZL10R4Clip): the water shelves' right-angled outlines go
                float r4 = OZL10R4K();
                p.y += r4 * SAMPLE_TEXTURE2D_LOD(_OzL10RimBandTex, sampler_LinearClamp, (p.xz - _EnvRect.xy) * _EnvRect.zw, 0).b * 0.5;
                float s4 = OZL10S16(p.xz);
                p.y = lerp(p.y, min(p.y, OZL10Prof(s4)), r4 * step(0.5, _OzL10Round4Shore) * smoothstep(0.0, 1.5, OZL10EdgeIn(p.xz)) * (1.0 - smoothstep(0.1, 0.4, s4)));
                float d = _UnderIce.x - p.y;
                // none at the map edge (there the ground meets the map's own bank and bed: OpenZSetup.L10U2 welds it), full from 6 m out
                float2 o = max(max(float2(0, -220) - p.xz, p.xz - float2(180, 0)), 0);
                float w = smoothstep(0.5, 6.0, length(o));
                if (d > 0) p.y = lerp(p.y, min(p.y, _UnderIce.x - min(d * _UnderIce.y, _UnderIce.z)), w);
                // Wall V2 only. The decorative outer terrain crosses the ice as
                // nearly coplanar slivers. Settle the low shelf; lift the drifts.
                if (_OzWallSurface > .5 && _Role > .5 && _Role < 1.5)
                {
                    float k = smoothstep(5., 15., length(o));
                    float crest = .5 + .5 * sin(dot(p.xz, float2(.28,.44)) + .61 * sin(p.z*.8));
                    float soft = 1. - smoothstep(_UnderIce.x - .042, _UnderIce.x, p.y);
                    p.y += k * (.175 * crest * smoothstep(-.04, .21, p.y) - .263 * soft);
                }
            }
            return p;
        }
        // shore cure, 29 Nov: under 0 = this pixel of the map ground lies beyond the drawn line and not under ford ice: not drawn
        // (clip in ForwardLit, DepthOnly and DepthNormals, so colour, the depth picture and the water agree). Branch-free, no early return.
        float OZL10R4Clip(float2 xz) { return lerp(1.0, OZL10S16(xz), OZL10R4K() * step(0.5, _OzL10Round4Shore) * step(0.5, OZL10EdgeIn(xz))); }   // STAIRS round 4: < 0 = not drawn
        #define OZ_L10_SINK_GROUND 1   // 1.6 kit l10_sink_clear (N37): the map ground under a sinking hull (OzL10SinkClear.hlsl OzL10SinkCut)
        #include "OzL10SinkClear.hlsl"
        float OZL10ShoreCut(float2 xz)
        {
            float live = OZL10S16K() * step(0.5, _OzL10ShoreCut);
            float ik = OZL10IceK(xz);   // 1.6 kit l10_sink_clear (N37): read once, used by the shore cut and the sink cut
            float s16c = OZL10S16(xz);   // 1.6 kit l10_sink_clear (N37): read once, used by the shore cut and the sink cut (its water side)
            float c = lerp(1.0, max(s16c, ik - 0.5), live);
            float cl = lerp(c, min(c, OZL10LandD(xz)), OZL10LandOn());   // LOOK worker 30 Nov stage 4: + the land cut (kit l10_polish_life)
            return min(min(cl, OZL10R4Clip(xz)), OzL10SinkCut(xz, ik, _Role, OzL10SinkWaterSide(s16c, live)));   // STAIRS round 4: outer ground / floor patch inside the map not drawn beyond the shore line
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define _SPECULARHIGHLIGHTS_OFF 1                                           // the map ground's URP Lit values (M_L10_Ground of step U1)
            #define _ENVIRONMENTREFLECTIONS_OFF 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "OzL10Air.hlsl"   // 1.6 kit l10_u4: spindrift on the ground, the light of the northern lights

            TEXTURE2D(_GroundPaint); SAMPLER(sampler_GroundPaint);
            TEXTURE2D(_OuterPaint); SAMPLER(sampler_OuterPaint);
            TEXTURE2D(_EdgeBlend); SAMPLER(sampler_EdgeBlend);
            TEXTURE2D(_SnowDetail); SAMPLER(sampler_SnowDetail);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv1 : TEXCOORD2; float under : TEXCOORD3; };

            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                float3 w = TransformObjectToWorld(i.positionOS.xyz);
                o.under = _Role > 0.5 ? max(_UnderIce.x - w.y, 0) : 0;
                o.positionWS = OZL10Sink(w); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = OZL10EdgeNormal(OZL10WarpNormal(OZL10ShoreNormal(TransformObjectToWorldNormal(i.normalOS), w.xz), w.xz), w); o.uv1 = i.uv1; return o;   // kit l10_u2 round 2: the new bank's slope; round 3: the bent relief
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 P = i.positionWS;
                // shore cure, 29 Nov: the one shore line, per pixel. The ice weight and the baked picture are read once here and reused below
                // (three inlined copies of OZL10IceK crashed the shader compiler at the first import)
                float iceKp = OZL10IceK(P.xz) * step(_Role, 0.5);
                float s16p = OZL10S16(P.xz);
                float cutK = OZL10S16K() * step(0.5, _OzL10ShoreCut);
                clip(lerp(1.0, max(s16p, iceKp - 0.5), cutK));
                clip(lerp(1.0, OZL10LandD(P.xz), OZL10LandOn()));   // LOOK worker 30 Nov stage 4: the land cut in the colour pass too
                clip(OZL10R4Clip(P.xz));   // STAIRS round 4: outer ground / floor patch inside the map not drawn beyond the shore line
                clip(OzL10SinkCut(P.xz, iceKp, _Role, OzL10SinkWaterSide(s16p, cutK)));   // 1.6 kit l10_sink_clear (N37): not drawn under a sinking hull (no hull sinking = + 1, nothing cut)
                float2 euv = (OZL10WarpXZ(P.xz) - _EnvRect.xy) * _EnvRect.zw;                  // environment frame (the ground paint's own UV); kit l10_u2 round 3: bent lookup
                half3 map = SAMPLE_TEXTURE2D(_GroundPaint, sampler_GroundPaint, euv).rgb;
                [branch] if (OZL10EdgeLive() && OZL10EdgeIn(P.xz) > -6.0)   // kit l10_u2 round 4: the edge band's paint blurred (2.2 m), snow over empty pads
                {
                    half3 e = OZL10EdgeS(P.xz);
                    // the paint's own blur from its mip chain (level 6.5 of the 8192 px paint: about 2.5 m; 28 Nov Play: four offset taps printed ghost copies of the old ledge lines)
                    if (e.b > 0.01) map = lerp(map, SAMPLE_TEXTURE2D_LOD(_GroundPaint, sampler_GroundPaint, euv, 6.5).rgb, 0.85 * e.b);
                    map = lerp(map, _SnowColor.rgb, e.r);
                }
                // STAIRS lane 2 Dec, fix-up after the editor look: the stepped grey band left at his 67,2 N place stays with the outer ground,
                // the floor patch and the snow shells hidden and goes with TER_Ground: it is the map ground's PAINT. The environment paint has
                // the rim's rock tiles dark (lum 0.37) in the map ground's holes, and the band's 2.5 m paint blur pulls them 1-2 m onto the snow
                // (0.94 -> 0.85 at the hole border), drawn along the tile-stepped hole outline. Round / inside those holes (rim picture G) the map
                // ground's paint is never darker than the snow colour (fix on; the shore side is outside G).
                map = lerp(map, max(map, _SnowColor.rgb), (half)(step(_Role, 0.5) * step(0.5, _OzL10StairsFix) * SAMPLE_TEXTURE2D_LOD(_OzL10RimBandTex, sampler_LinearClamp, (P.xz - _EnvRect.xy) * _EnvRect.zw, 0).g));
                half3 albedo = map;
                half lumMap = dot(map, half3(0.2126, 0.7152, 0.0722));
                if (_Role > 2.5)
                {   // role 3, the floor patch over the map's cliff tiles: the paint there is the old border rock's colour; where no rock
                    // stands any more the patch is snow (the map's own snow colour where the paint is dark)
                    albedo = lerp(_SnowColor.rgb, map, (half)smoothstep(_LumRule.x, _LumRule.y, lumMap));
                }
                else if (_Role > 0.5)
                {
                    half inside = (half)(all(euv > 0.0) && all(euv < 1.0));
                    half k = SAMPLE_TEXTURE2D(_EdgeBlend, sampler_EdgeBlend, euv).r * inside;
                    if (_Role < 1.5) k *= (half)smoothstep(_LumRule.x, _LumRule.y, lumMap);
                    half3 outer = SAMPLE_TEXTURE2D(_OuterPaint, sampler_OuterPaint, i.uv1).rgb;
                    albedo = lerp(outer, map, k);
                    // dry outer ground is snow: where both paints are dark (bed colours painted on a bank or a land tip) it takes the snow colour
                    if (_Role < 1.5)
                    {
                        half dry = (half)smoothstep(_UnderIce.x + 0.02, _UnderIce.x + 0.2, P.y);
                        half dark = (half)saturate((_LumRule.y - dot(albedo, half3(0.2126, 0.7152, 0.0722))) / max(_LumRule.y - 0.2, 1e-3));
                        albedo = lerp(albedo, _SnowColor.rgb, dry * dark);
                    }
                    // under the outer ice: the bed. Next to the map the map's own bed paint (the hand-over), farther out the map's bed colour
                    half bk = (half)saturate(i.under / max(_UnderIce.w, 1e-4));
                    float2 eo = max(max(float2(0, -220) - P.xz, P.xz - float2(180, 0)), 0);
                    half kb = inside * (half)(1.0 - smoothstep(12.0, 22.0, length(eo)));          // the map's bed paint runs on over the 24 m apron (as the river bed under it), then a 10 m fade
                    albedo = lerp(albedo, lerp(_BedColor.rgb, map, kb), bk);
                }
                [branch] if (OZL10ShoreLive())   // kit l10_u2 round 2: land given to the ice takes the bed under the ice (pale at the new line, the
                {                                // map's bed colour 0.8 m out); ice given to the land takes the snow
                    float2 sd = OZL10ShoreD(P.xz);
                    sd.y = lerp(sd.y, s16p, step(0.5, _OzL10Shore16));   // kit l10_shores16: the paint follows the baked line
                    half kW = (half)(smoothstep(0.05, -0.25, sd.y) * smoothstep(-0.1, 0.2, sd.x));
                    albedo = lerp(albedo, lerp(_SnowColor.rgb * 0.82, _BedColor.rgb, (half)smoothstep(0.0, 0.8, -sd.y)), kW);
                    half kL = (half)(smoothstep(-0.05, 0.25, sd.y) * smoothstep(0.1, -0.2, sd.x));
                    albedo = lerp(albedo, _SnowColor.rgb, kL);
                    // shore cure, 29 Nov: a narrow wet / icy rim on the land side of the line (soft, from the same picture as the cut)
                    half rimK = (half)(cutK * (1.0 - smoothstep(0.0, max(_OzL10ShoreRim.w, 0.01), sd.y)) * step(-0.02, sd.y) * step(0.005, _OzL10ShoreRim.w));
                    albedo = lerp(albedo, albedo * _OzL10ShoreRim.rgb, rimK);
                }
                albedo *= _BaseColor.rgb * (half)(1.0 - _OzL10SnowDayDim);   // LOOK worker 30 Nov stage 4: the day snow tone (0 = unchanged)

                // the 4 m snow detail on world x z (tile origin at world 0, 0: the same phase in and out of the map)
                float3 N = normalize(i.normalWS);
                half4 d = SAMPLE_TEXTURE2D(_SnowDetail, sampler_SnowDetail, P.xz / _DetailTile);
                half2 nxy = (d.rg * 2.0 - 1.0) * _DetailStrength;
                half3 nt = half3(nxy, sqrt(saturate(1.0 - dot(nxy, nxy))));
                float3 T = normalize(float3(1, 0, 0) - N * N.x), B = cross(T, N);
                float3 Nd = normalize(nt.x * T + nt.y * B + nt.z * N);
                [branch] if (_OzWallSurface>.5 && (_Role<1.5 || _Role>2.5))
                {
                    float2 field=P.xz*float2(1./180.,-1./220.);
                    float dist=min(min(P.x,180.-P.x),min(-P.z,P.z+220.));
                    float patch=smoothstep(-6.48,-.38,dist)*(1-max(iceKp,OZL10SunkK(P.y)));
                    if(_Role>.5) patch*=smoothstep(-.215,-.088,P.y);
                    half4 lane=SAMPLE_TEXTURE2D(_OzWallRoad,sampler_LinearClamp,field);
                    lane*=smoothstep(-.38,.49,dist);
                    half4 ledge=SAMPLE_TEXTURE2D(_OzWallCliffs,sampler_LinearClamp,field);
                    float dx=clamp(length(fwidth(P.xz))*.52,.012,.31);
                    float2 q=float2(P.x*.342-P.z*.940,P.x*.940+P.z*.342);
                    half cold=SAMPLE_TEXTURE2D(_SnowDetail,sampler_SnowDetail,q*.041).a;
                    half slag=SAMPLE_TEXTURE2D(_SnowDetail,sampler_SnowDetail,P.xz*.436).a;
                    // Preserve the broad windswept V2 shapes. Let untracked snow
                    // settle over high frequency pepper on the broad flats.
                    half fleck=(slag-.50)*.45+(d.a-.51)*.29+(cold-.49)*.26;
                    half edge=(lane.r-.5)*6.+fleck*.87;
                    half press=smoothstep(-.097-dx,.104+dx,edge);
                    half shoulder=1.-smoothstep(.0,1.53,abs(edge+.356+.529*fleck));
                    half contact=smoothstep(.027,.687,lane.b);
                    half slope=1-smoothstep(.49,.784,ledge.b+.127*fleck);
                    half powder=smoothstep(.091,.361,fleck+shoulder*.34+.24*cold-.32*contact);
                    half3 shale=lerp(half3(.093,.082,.084),half3(.41,.437,.438),saturate(.31+1.6*fleck+.44*cold));
                    half4 pebble=SAMPLE_TEXTURE2D(_OzWallGrit,sampler_SnowDetail,q*.146);
                    half4 gravel=SAMPLE_TEXTURE2D(_OzWallStone,sampler_SnowDetail,P.xz*.147+.01*pebble.rg);
                    half strata=SAMPLE_TEXTURE2D(_OzWallStone,sampler_SnowDetail,q*.026+.01*pebble.rb).r;
                    half shelf=1.-smoothstep(.491,.689,ledge.r+.019*fleck);
                    // The snow and rock sources are both quite light. Sculpt the eroded
                    // pockets with a low-frequency weather field before applying rock grain.
                    half4 storm=SAMPLE_TEXTURE2D(_OzWallWeather,sampler_SnowDetail,q*float2(.021,.058));
                    half4 dust=SAMPLE_TEXTURE2D(_OzWallWeather,sampler_SnowDetail,q*float2(.179,.276)+storm.rg*.072);
                    half localWear=saturate((.54-storm.r)*2.46+.33+.32*(dust.b-.43));
                    half drifts=saturate(.28+storm.g*.48+.47*(1.-localWear)+.28*fleck);
                    half ridges=saturate(.46+(.258-strata)*.87+.34*fleck+.22*(pebble.a-.5)+.52*(drifts-.5));
                    half sorted=smoothstep(.22,.764,ridges+.133-.84*gravel.g+.69*(pebble.r-.48));
                    half shoulderRock=saturate(.51*slope+.849*shelf+.61*shoulder+.43*lane.a);
                    half chips=smoothstep(.286,.684,.27*dust.r+.59*dust.g+.23*storm.b+.129*fleck);
                    sorted=max(sorted*.65,smoothstep(.315,.82,.08+localWear*.64+.417*chips+.14*shoulderRock));
                    half deposits=saturate((.063+shoulderRock*.79)*sorted+.30*shoulderRock*localWear*chips);
                    half fresh=(1.-.84*shoulderRock)*(1.-contact);
                    half crack=smoothstep(.351,.697,gravel.g+.18*fleck+.195*dust.r);
                    half3 brown=lerp(half3(.081,.068,.071),gravel.rgb,.52)*(.61+crack*.49+dust.g*.34);
                    shale=lerp(shale,brown,.693);
                    half3 blue=albedo*lerp(half3(.719,.824,.943),half3(1.,1.,1.),saturate(.21+.83*ridges));
                    half3 body=lerp(blue,shale,saturate(.16*slope+.147*shoulder+.43*lane.a+.73*deposits));
                    Nd=normalize(Nd+patch*(.043+.30*deposits)*half3(pebble.r-.5,0,pebble.b-.5));
                    body*=1.-saturate(.43+.83*fleck)*.09;
                    half trace=smoothstep(.17,.61,localWear*.52+.48*chips-.27*drifts);
                    body=lerp(body,half3(.18,.212,.244)*(.45+.73*crack+1.09*dust.r),trace*shoulderRock*.46);
                    body*=lerp(half3(.72,.79,.87),half3(1.,1.,1.),saturate(.23+.94*drifts));
                    Nd=normalize(Nd+patch*half3(dust.r-.5,0,dust.g-.5)*(.081+.31*trace+.32*deposits));
                    half3 asphalt=half3(.093,.088,.087)*(.961+.27*(cold-.5)+1.87*fleck);
                    asphalt+=.032*powder;
                    half paint=saturate(lane.g*1.23)*(.92-.13*powder);
                    asphalt=lerp(asphalt,half3(.813,.784,.708),paint);
                    asphalt=lerp(asphalt,albedo, .19*powder*(1-paint));
                    body=lerp(body,albedo,.09+.21*fresh);
                    body=lerp(body,asphalt,press);
                    float ridge=SAMPLE_TEXTURE2D(_OzWallRoad,sampler_LinearClamp,field+float2(-.18/180.,.17/220.)).b*smoothstep(-.38,.49,dist);
                    body*=1.-contact*lerp(.441,.227,press);
                    body+=saturate(ridge-lane.b)*half3(.211,.232,.264)*(1.-.84*press);
                    albedo=lerp(albedo,max(.019,body),patch);
                    if (_Role>.5 && _Role<1.5)
                    {
                        half outK=smoothstep(1.7,6.9,-dist)*smoothstep(-.212,-.128,P.y);
                        half scarf=saturate(.15+.65*drifts+.15*ridges+.37*fleck);
                        half chipsK=saturate(.085+.71*localWear+.61*gravel.g+.28*fleck-.34*drifts);
                        half3 wind=lerp(half3(.473,.593,.729),half3(.946,.97,.993),scarf);
                        wind=lerp(wind,half3(.237,.31,.38),smoothstep(.41,.82,chipsK)*.39);
                        albedo=lerp(albedo,albedo*wind,outK);
                        Nd=normalize(Nd+outK*half3(dust.r-.5,0,dust.g-.5)*(.14+.304*chipsK));
                    }
                }
                half trailShade = 1.0;
                float trK = _Role < 0.5 ? 1.0 - max(iceKp, OZL10SunkK(P.y)) : 0.0;   // kit l10_owner28: none under the ice; kit l10_polish_ice: nor on sunk ground
                [branch] if (_Role < 0.5 && _OzL10TrailTx.z > 0.5 && trK > 0.01)   // 1.6 kit l10_u3: the trench, its banks, blue shade, packed bottom, sun shadow
                {
                    float deep = OZL10Deep(P.xz) * trK;
                    float2 m = _OzL10TrailTx.xy / _OzL10TrailRect.zw;                             // one texel in metres
                    half4 t0 = SAMPLE_TEXTURE2D_LOD(_OzL10Trail, sampler_OzL10Trail, (P.xz - _OzL10TrailRect.xy) * _OzL10TrailRect.zw, 0);
                    float h = ((t0.r - 0.5) * 0.8 + t0.b * 0.8) * deep;
                    float2 g = float2(OZL10TrailH(P.xz + float2(m.x, 0)) - OZL10TrailH(P.xz - float2(m.x, 0)),
                                      OZL10TrailH(P.xz + float2(0, m.y)) - OZL10TrailH(P.xz - float2(0, m.y))) * deep / (2.0 * m);
                    Nd = normalize(Nd + float3(-g.x, 0, -g.y));
                    half dT = (half)saturate(-h / 0.25);
                    albedo = lerp(albedo, half3(0.3372, 0.4342, 0.6308), 0.35 * dT);           // #9DB0D0 inside the trench, by depth (U3 Play: 0.25 read faint at 35 m)
                    albedo = lerp(albedo, half3(0.6867, 0.7305, 0.7913), 0.12 * t0.g * trK);         // #D8DEE6 packed bottoms
                    Light ml = GetMainLight();
                    float2 ld = normalize(ml.direction.xz + 1e-5);
                    float tanE = ml.direction.y / max(length(ml.direction.xz), 1e-3);
                    float occ = 0;
                    [unroll] for (int k = 1; k <= 4; k++)
                    {
                        float tt = 0.07 * k;
                        occ = max(occ, saturate((OZL10TrailH(P.xz + ld * tt) * deep - h - tt * tanE) / 0.025));
                    }
                    trailShade = (half)(1.0 - 0.45 * occ * saturate(ml.direction.y * 4.0));
                }

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.alpha = 1; s.metallic = 0; s.smoothness = _Smoothness; s.occlusion = 1; s.normalTS = half3(0, 0, 1);
                InputData inputData = (InputData)0;
                inputData.positionWS = P; inputData.positionCS = i.positionCS;
                inputData.normalWS = Nd;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(P);
                inputData.shadowCoord = TransformWorldToShadowCoord(P);
                inputData.fogCoord = 0; inputData.bakedGI = SampleSH(Nd);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentPBR(inputData, s);
                // 1.6 kit l10_polish_ice: the sun's shadow lifted on the ground under a crossing's ice
                // skeptic 28 Nov: only ground SUNK under the ice (the soft ford outline also reaches dry bank ground at a ford's ends: a unit there kept no shadow)
                // (29 Nov Unity import: the weight is worked out outside the branch, one branch only; the nested-branch form crashed the shader compiler)
                half underK = (_Role < 0.5 && _OzL10UnderIceShadowOld < 0.5) ? (half)(iceKp * saturate((-0.20 - P.y) / 0.08)) : (half)0;
                [branch] if (underK > 0.01)
                {
                    Light ls = GetMainLight(inputData.shadowCoord);
                    c.rgb += albedo * ls.color * (half)saturate(dot(Nd, ls.direction)) * (1.0 - ls.shadowAttenuation) * underK;
                }
                c.rgb *= trailShade;   // 1.6 kit l10_u3: the trench wall's own shadow
                c.rgb = c.rgb * OzL10DriftGround(P.xz) + albedo * OzL10AuroraGround(P.xz);   // 1.6 kit l10_u4: spindrift in the storm, the lights' glow (1 / 0 otherwise)
                c.rgb = MixFog(c.rgb, ComputeFogFactor(TransformWorldToHClip(P).z));
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 xz : TEXCOORD0; };   // 1.6 kit l10_sink_clear (N37): + xz for the sink cut
            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                float3 positionWS = OZL10Sink(TransformObjectToWorld(i.positionOS.xyz)); float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS; o.xz = positionWS.xz; return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float sk = 1.0;   // 1.6 kit l10_sink_clear (N37): the ground under a sinking hull casts no sun shadow on it (no hull sinking = branch not taken, + 1, nothing cut)
                [branch] if (_OzL10SinkN > 0.5) sk = OzL10SinkCut(i.xz, OZL10IceK(i.xz), _Role, OzL10SinkWaterSide(OZL10S16(i.xz), OZL10S16K() * step(0.5, _OzL10ShoreCut)));
                clip(sk);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 xz : TEXCOORD0; };
            Varyings vert(Attributes i) { Varyings o; UNITY_SETUP_INSTANCE_ID(i); float3 w = OZL10Sink(TransformObjectToWorld(i.positionOS.xyz)); o.positionCS = TransformWorldToHClip(w); o.xz = w.xz; return o; }
            half frag(Varyings i) : SV_Target { clip(OZL10ShoreCut(i.xz)); return i.positionCS.z; }   // shore cure, 29 Nov: the cut
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 xz : TEXCOORD1; };
            Varyings vert(Attributes i)   // STAIRS lane 2 Dec: SSAO gets the drawn normal (the colour pass's chain) when the fix is on
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i); float3 w0 = TransformObjectToWorld(i.positionOS.xyz); float3 w = OZL10Sink(w0);
                o.positionCS = TransformWorldToHClip(w); o.xz = w.xz; float3 n = TransformObjectToWorldNormal(i.normalOS);
                o.normalWS = lerp(n, OZL10EdgeNormal(OZL10WarpNormal(OZL10ShoreNormal(n, w0.xz), w0.xz), w0), step(0.5, _OzL10StairsFix)); return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(OZL10ShoreCut(i.xz)); return half4(NormalizeNormalPerPixel(i.normalWS), 0); }   // shore cure, 29 Nov: the cut
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
