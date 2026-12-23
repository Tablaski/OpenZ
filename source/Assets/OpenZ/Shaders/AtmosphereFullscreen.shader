                                                                                                            
                                                                                                               
                                                                                                                     
                                                                                                                     
                                                                                                                    
                                                                                              
                                                                                                       
Shader "OpenZ/AtmosphereFullscreen"
{
    Properties { [HideInInspector] _OzThinAir ("Share coherent air samples", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always
        Pass
        {
            Name "Atmosphere"
            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "FlybySky.hlsl"                                                      // audit_E NB39: flyby sky weight, sun glow, sea plane

            float _AtmoEnabled;
            float _OzThinAir;
            float _AtmoSteps;          // task_performance_pass: ray-march steps (OzQuality: HIGH 16 = as before, MEDIUM 12, LOW 9; 0 / unset = 16)
            float _AtmoKeepAlpha;      // task_intro_cutscene: 1 = pass the camera's alpha through (the intro's transparent cut-out RTs); 0 = opaque (default)
            float4 _FogColor;          // rgb albedo of the fog
            float4 _FogAmbient;        // rgb ambient light on the fog
            float _FogDensity;         // base extinction per metre at the ground plane of play
            float _FogHeightFalloff;   // metres: density halves every ~0.7*falloff above _FogBase
            float _FogBase;            // height (m) of the fog floor
            float _FogNoiseScale, _FogNoiseAmount;
            float4 _FogWind;           // xyz wind velocity (m/s)
            float4 _OZFogShift;        // xyz metres: the path the wind has blown minus wind x time (0 unless a level turns its wind: level 16 in rain)
            float _FogMaxDistance;
            float _FogSunScatter, _FogG;
            float _MinTransmittance;
            float4 _HorizonColor; float _HorizonStart, _HorizonEnd;
            float _LowFogDensity, _LowFogHeight, _LowFogWaterBoost;   // L17 mystery fog / L02 blue-hour river mist
            float _LowFogMode; // -1 = desert twilight, integrated with a shallow floor.          // audit_E VX6: 0 = the original low mist (L02), 1 = drifting banks (L17)
            float4 _LowFogExact;       // 1.6 kit l10_water_colour: x 1 = the mode 0 mist integrated per step (no jitter dots), y metres under the fog base where it ends; unset = 0 = as before
            float4 _LowFogBanks;       // x bank noise scale (1/m), y cover threshold, z threshold softness, w depth over water (m)
            float4 _LowFogShape;       // x density factor over land, y water value beyond the map edge, z cover bonus over water, w band step share
            float4 _LowFogBanks2;      // l17_night_fog_read: x bank drift (x wind), y detail octave share, z sky floor height (m, the depthless sea skirt), w detail scale
            float4 _FogMapRect;        // x0, z0, sizeX, sizeZ of the water mask in world metres
            TEXTURE2D(_FogWaterMask); SAMPLER(sampler_FogWaterMask);
            float4 _FogLamps[16];      // xyz position, w range
            float4 _FogLampColors[16];
            float _FogLampCount;
            float _AtmoLampCullOff;    // task_optimization_soak_round: 1 = the old path (every lamp at every step), for the A/B frame pair only; unset / 0 = the lossless pre-cull
            float _ShimmerAmount;      // heat shimmer strength (0 off)
            float4 _AtmoHole;          // nuke_fx_v3: xyz centre, w radius of the nuke fireball (0 = none), set by NukeFx
            float4 _AtmoColumn;        // endings round 4: xyz foot, w radius of the blast cloud's stem (0 = none), set while the level 16 ending scene draws
            float4 _AtmoColumnCap;     // endings round 4: xyz centre, w radius of the blast cloud's cap (0 = none)
            float _AtmoColumnTop;      // endings round 4: the stem's height over its foot (m)
            float4 _AtmoFarRect;       // endings round 4: the map's ground (x0, z0, x1, z1), set while the level 16 ending scene draws
            float4 _AtmoFarSky;        // endings round 4: x, y the far land's blend (m outside the map: from, to), w on (0 = the pass exactly as before)
            // 1.5 kit smoke_fog_r3: the see-through smoke's own cover and eye depth (View/OzSmokeFog.cs, Shaders/OzFxDist.hlsl): R = eye depth x cover,
            // G = cover, both composited front over back; _OzFxDistOn 1 only for the camera that drew it this frame (0 = the pass exactly as before)
            TEXTURE2D(_OzFxDistTex);
            float _OzFxDistOn;

            float Hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise3(float3 x)
            {
                float3 i = floor(x); float3 f = frac(x); f = f * f * (3 - 2 * f);
                // Hash3 over four XY corners, then the same corners one cell up.
                // Keep the XYZ product, sum and interpolation order of the scalar noise.
                float3 lo = frac(i * 0.3183099 + 0.1) * 17.0;
                float3 hi = frac((i + 1.0) * 0.3183099 + 0.1) * 17.0;
                float4 hx = float4(lo.x, hi.x, lo.x, hi.x);
                float4 hy = float4(lo.y, lo.y, hi.y, hi.y);
                float4 xy = hx * hy, sumXY = hx + hy;
                float4 a = frac(xy * lo.z * (sumXY + lo.z));
                float4 b = frac(xy * hi.z * (sumXY + hi.z));
                float2 bot = lerp(a.xz, a.yw, f.x), top = lerp(b.xz, b.yw, f.x);
                return lerp(lerp(bot.x, bot.y, f.y), lerp(top.x, top.y, f.y), f.z);
            }
            float Fbm(float3 p) { return 0.55 * Noise3(p) + 0.3 * Noise3(p * 2.03 + 11.7) + 0.15 * Noise3(p * 4.1 + 3.1); }
            // Keep the full set of ray samples. Only the repeated FBM corner
            // evaluation is cached, never visibility, shadows, lamps or a fog frame.
            TEXTURE3D(_OzFogGrid);
            float4 _OzGridLo0, _OzGridLo1, _OzGridLo2, _OzGridCenter;
            float GridOctave(float3 p, float3 offset)
            {
                float3 f = frac(p);
                float3 coord = (floor(p) - offset) + (f*f*(3-2*f) + 0.5);
                return SAMPLE_TEXTURE3D_LOD(_OzFogGrid, sampler_LinearClamp, coord * float3(1./64.,1./64.,1./192.),0).r;
            }
            float HazeFbm(float3 q)
            {
                // Out-of-window rays and unsupported devices use the original function.
                // Seven cells at frequency 4.1 leave > 2 texels for the filter footprint.
                float noise = 0;
                [branch] if (_OzGridCenter.w > 0.5 && all(abs(q-_OzGridCenter.xyz)<7.0))
                    noise = 0.55 * GridOctave(q, _OzGridLo0.xyz)
                         + 0.3  * GridOctave(q*2.03+11.7, _OzGridLo1.xyz)
                         + 0.15 * GridOctave(q*4.1+3.1, _OzGridLo2.xyz);
                else noise = Fbm(q);
                return noise;
            }
            float Ign(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }
            float HG(float c, float g) { float g2 = g * g; return (1 - g2) / (12.566371 * pow(max(1e-3, 1 + g2 - 2 * g * c), 1.5)); }

            float WaterMask(float3 p)
            {
                float2 uv = (p.xz - _FogMapRect.xy) / max(_FogMapRect.zw, 1e-4);                 // 1.2 item 49: the map size is 0 until Atmosphere read a map grid (never x / 0)
                if (any(uv < 0) || any(uv > 1)) return 0;
                return SAMPLE_TEXTURE2D_LOD(_FogWaterMask, sampler_FogWaterMask, uv, 0).r;
            }

            // audit_E VX6: x = water here, y = soft proximity to water (Atmosphere's blurred G). Beyond the map edge the clamped edge texel
            // eases to the level's outside value over 40 m, so the banks never run out in clamped streaks or stop at the border.
            float2 WaterNear(float3 p)
            {
                float2 uv = (p.xz - _FogMapRect.xy) / max(_FogMapRect.zw, 1e-4);                 // 1.2 item 49: as in WaterMask (never x / 0, never 0 x inf below)
                float2 m = SAMPLE_TEXTURE2D_LOD(_FogWaterMask, sampler_FogWaterMask, saturate(uv), 0).rg;
                float2 o = max(0, max(-uv, uv - 1)) * _FogMapRect.zw;
                return lerp(m, _LowFogShape.yy, saturate(length(o) / 40.0));
            }

                                                                                                                                           
                                                                                                                   
                                                                                                                                    
                                                                                                                                     
                                                                                                                                        
                                                                                                                                        
                                                                                                                                     
                                                                                                                                
                                                                                                                                     
                                                                                                                                  
            float Noise2(float2 x)
            {
                float2 i = floor(x); float2 f = frac(x); f = f * f * (3 - 2 * f);
                float a = Hash3(float3(i, 0)), b = Hash3(float3(i + float2(1, 0), 0)), c = Hash3(float3(i + float2(0, 1), 0)), d = Hash3(float3(i + 1, 0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // mean extinction of the banks over the ray segment whose heights run from yA to yB (p = the step's sample point, for the
            // 2D bank pattern). The height profile (1 - h / top)^2 is integrated exactly; under the floor down to the water (-0.35 m)
            // it is 1, below that 0 (only the depthless skirt reaches there).
            float LowBankStep(float3 p, float yA, float yB)
            {
                float lo_ = min(yA, yB), hi_ = max(yA, yB);
                if (lo_ - _FogBase >= max(_LowFogHeight, _LowFogBanks.w) || hi_ < _FogBase - 0.35) return 0;   // segment outside the band: no fetch, no noise
                float near = WaterNear(p).y;
                // The domed profile cannot rise above the local land/water blend.
                // Test both the full interval and the jitter sample (short spans),
                // and keep the original math for unbounded city tuning.
                float heightLimit = max(.1, lerp(_LowFogHeight, _LowFogBanks.w, near));
                [branch] if (min(lo_, p.y) - _FogBase > heightLimit + .002 &&
                    (_LowFogMode <= 1.5 || max(abs(near - .5), abs(_LowFogBanks2.y - .5)) <= .5)) return 0;
                float2 w = _FogWind.xz * (_Time.y * _LowFogBanks.x * _LowFogBanks2.x) + _OZFogShift.xz * (_LowFogBanks.x * _LowFogBanks2.x);
                float2 xz = p.xz * _LowFogBanks.x;
                float n0 = Noise2(xz - w);
                float2 detail=xz*_LowFogBanks2.w-w*1.7+float2(-w.y,w.x)*.6;
                // Keep both fields drifting with the world wind but break the
                // common noise lattice between the wisps and their parent bank.
                if(_LowFogMode>1.5)
                    detail=mul(float2x2(.819,-.574,.574,.819),detail);
                float n1 = Noise2(detail+n0*1.4+5.2);
                float n = lerp(n0, n1, _LowFogBanks2.y);
                float lo = _LowFogBanks.y - _LowFogShape.z * near;
                float patch = smoothstep(lo, lo + _LowFogBanks.z, n);
                if(_LowFogMode>1.5)
                    // Broad, continuous base haze on the water. Keep denser
                    // wisps but let the quays and bridge surfaces read through.
                    patch=lerp(patch, .25+.425*n, .505+.215*near);
                if (patch <= 0) return 0;
                float top = max(0.1, lerp(_LowFogHeight, _LowFogBanks.w, near) * (0.45 + 0.55 * patch));   // domed: thick cores, thin edges
                float ha = clamp(lo_ - _FogBase, 0, top), hb = clamp(hi_ - _FogBase, 0, top);
                float ua = 1 - ha / top, ub = 1 - hb / top;
                float below = max(0, min(hi_, _FogBase) - max(lo_, _FogBase - 0.35));
                float span = hi_ - lo_;
                float um = saturate(1 - (p.y - _FogBase) / top);
                float prof = span > 1e-3 ? (top * (ua * ua * ua - ub * ub * ub) / 3 + below) / span : um * um;
                return _LowFogDensity * prof * lerp(_LowFogShape.x, _LowFogWaterBoost, near) * patch;
            }

                                                                                                                                           
                                                                                                                                         
                                                                                                                                      
                                                                                                                                 
                                                                                                                                       
            float LowMistStep(float3 cam, float3 dir, float tA, float tB, out float3 mistCenter)
            {
                mistCenter = cam + dir * (0.5 * (tA + tB));
                float H = max(0.1, _LowFogHeight);
                float yA = cam.y + dir.y * tA, yB = cam.y + dir.y * tB;
                float lo_ = min(yA, yB), hi_ = max(yA, yB);
                float floorY = _FogBase - (_LowFogMode < -0.5 ? 0.20 : max(0, _LowFogExact.y)), topY = _FogBase + H;
                if (lo_ >= topY || hi_ <= floorY) return 0;
                float a = clamp(lo_, floorY, topY), b = clamp(hi_, floorY, topY);
                float span = hi_ - lo_;
                float um = saturate(1 - (0.5 * (a + b) - _FogBase) / H);
                float prof = um * um;                                                              // a level ray: the profile at its own height
                if (span > 1e-3)
                {
                    float below = max(0, min(b, _FogBase) - a);
                    float ua = 1 - clamp(a - _FogBase, 0, H) / H, ub = 1 - clamp(b - _FogBase, 0, H) / H;
                    prof = (below + H * (ua * ua * ua - ub * ub * ub) / 3) / span;               // the mean over the whole segment (0 outside the band)
                }
                float tm = abs(dir.y) > 1e-4 ? clamp((0.5 * (a + b) - cam.y) / dir.y, tA, tB) : 0.5 * (tA + tB);
                float3 pm = cam + dir * tm;
                mistCenter = pm;
                float3 q = pm * _FogNoiseScale + _FogWind.xyz * _Time.y * _FogNoiseScale + _OZFogShift.xyz * _FogNoiseScale;
                float low = _LowFogDensity * prof * lerp(1, _LowFogWaterBoost, WaterMask(pm)) * saturate(Fbm(q * 1.7 + 5.3) * 1.8 - 0.25);
                return low * (1 - 0.8 * _FlybySkyW) * lerp(1, Fbm(q) * 1.6, _FogNoiseAmount) * (tB - tA);   // as Density(): x the haze noise, thinned in the flyby
            }

            // ray distance of the march position u (0..1) with the band split (sb > 0) or uniform
            float BandT(float u, float sb, float tBand, float maxD)
            {
                if (sb <= 0) return u * maxD;
                return u < 1 - sb ? u / (1 - sb) * tBand : tBand + (u - (1 - sb)) / sb * (maxD - tBand);
            }

            // perf pass 27 Sep (GPU 11.3 ms, this pass 6.5 ms of it at 1080p): the same density, but the noise is only evaluated
            // where it can matter: the low-fog FBM only inside its height band, the main FBM only where there is any density
            float Density(float3 p)
            {
                float3 q = p * _FogNoiseScale + _FogWind.xyz * _Time.y * _FogNoiseScale + _OZFogShift.xyz * _FogNoiseScale;
                float haze = _FogDensity * exp(-max(0, p.y - _FogBase) / max(0.1, _FogHeightFalloff));
                float low = 0;
                if (abs(_LowFogMode) > 0.5) low = 0;                                                  // l17_night_fog_read: the L17 banks are integrated per segment in Frag (LowBankStep), not x the haze FBM
                else if (_LowFogDensity > 0 && _LowFogExact.x < 0.5)                              // 1.6 kit l10_water_colour: with the exact mist on it is added per step in Frag (LowMistStep)
                {
                    float hMask = saturate(1 - (p.y - _FogBase) / max(0.1, _LowFogHeight));
                    if (hMask > 0)
                    {
                        float w = WaterMask(p);
                        low = _LowFogDensity * hMask * hMask * lerp(1, _LowFogWaterBoost, w) * saturate(Fbm(q * 1.7 + 5.3) * 1.8 - 0.25);
                    }
                }
                float d = haze + low * (1 - 0.8 * _FlybySkyW);                                  // task_flyby_sunrise: from the low flyby the L17 banks read as a curtain with a hard top edge: thinned while the flyby sky is on (gameplay W = 0: unchanged)
                if (d < 1e-6) return 0;
                return d * lerp(1, HazeFbm(q) * 1.6, _FogNoiseAmount);
            }

            // endings round 4: the ray against the blast cloud's stem (an upright column) and cap (a ball): w = how far inside it runs
            // (1 on the axis, a soft edge from 55 % of the radius out), t = the distance to the shape's front
            void AtmoColumnHit(float3 cam, float3 dir, out float w, out float t)
            {
                w = 0; t = 0;
                if (_AtmoColumnCap.w > 0)
                {
                    float3 oc = cam - _AtmoColumnCap.xyz; float bq = dot(oc, dir); float r = _AtmoColumnCap.w;
                    float c2 = max(0, dot(oc, oc) - bq * bq);
                    if (c2 < r * r && -bq > 0)
                    {
                        float k = 1 - smoothstep(0.55 * r, r, sqrt(c2));
                        float tc = -bq - sqrt(max(0, r * r - c2));
                        if (k > w) { w = k; t = max(tc, 0.5); }
                    }
                }
                float2 o = cam.xz - _AtmoColumn.xz; float2 d2 = dir.xz; float a = dot(d2, d2);
                if (a > 1e-6)
                {
                    float tc = -dot(o, d2) / a; float2 q = o + d2 * tc; float c2 = dot(q, q); float r = _AtmoColumn.w;
                    if (tc > 0 && c2 < r * r)
                    {
                        float y = cam.y + dir.y * tc;
                        float hk = smoothstep(_AtmoColumn.y - 2, _AtmoColumn.y, y) * (1 - smoothstep(_AtmoColumn.y + _AtmoColumnTop, _AtmoColumn.y + _AtmoColumnTop + r, y));
                        float k = (1 - smoothstep(0.55 * r, r, sqrt(c2))) * hk;
                        float te = tc - sqrt(max(0, (r * r - c2) / a));
                        if (k > w) { w = k; t = max(te, 0.5); }
                    }
                }
            }

            // endings round 4: how much a ground pixel is far land (0 on the map, 1 from _AtmoFarSky.y metres outside it; 0 when off)
            float AtmoFarW(float3 p)
            {
                if (_AtmoFarSky.w <= 0) return 0;
                float2 o = max(0, max(_AtmoFarRect.xy - p.xz, p.xz - _AtmoFarRect.zw));
                return smoothstep(_AtmoFarSky.x, _AtmoFarSky.y, length(o)) * saturate(_AtmoFarSky.w);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float rawDepth = SampleSceneDepth(uv);
                float3 posWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 cam = _WorldSpaceCameraPos;
                float3 dir = posWS - cam; float dist = length(dir); dir /= max(dist, 1e-4);
                #if UNITY_REVERSED_Z
                    bool sky = rawDepth <= 1e-6;
                #else
                    bool sky = rawDepth >= 1 - 1e-6;
                #endif
                float farDist = sky ? 0 : dist;                                                                
                                                                                                                                                       
                                                                                                                                                    
                                                                                                                                                  
                                                                                                                                                        
                float fxA = 0, fxT = 0;
                if (_OzFxDistOn > 0.5)
                {
                    float2 fxd = SAMPLE_TEXTURE2D_LOD(_OzFxDistTex, sampler_LinearClamp, uv, 0).rg;
                    if (fxd.y > 0.004)
                    {
                        fxT = (fxd.x / fxd.y) / max(dot(dir, -UNITY_MATRIX_V[2].xyz), 0.05);         // eye depth -> distance along this pixel's ray
                        fxA = (sky || fxT < dist) ? saturate(fxd.y) : 0;                              // only smoke in front of what this pixel shows
                    }
                }
                if (sky) dist = _FogMaxDistance;
                // endings round 4: see-through effects (the fire's glow and smoke, flames, the blast cloud) write no depth, so their pixels took
                // the haze of what stood behind them: over the far hills the hills' haze, over the open sky just above them the sky's, and a
                // line ran across the effect where the hills meet the sky. While the level 16 ending scene draws, the far land outside the map
                // takes the sky's own treatment at its height (fog distance, readability rule, in-scatter, haze band, clearing, dawn grade):
                // the same on both sides of the crest, so nothing in front of it shows the crest as a line. farW = 0: the pass as before.
                float farW = 0;
                [branch] if (_AtmoFarSky.w > 0 && !sky)
                {
                    farW = AtmoFarW(posWS);
                    if (farW > 0) dist = lerp(dist, max(dist, _FogMaxDistance), farW);
                }
                // nuke_fx_v3: the transparent fireball writes no depth, so its pixels were fogged down to the ground behind it (a
                // grey veil over the glow). Inside the fireball sphere the fog runs only to its front surface.
                [branch] if (_AtmoHole.w > 0)
                {
                    float3 oc = cam - _AtmoHole.xyz; float bq = dot(oc, dir);
                    float hq = bq * bq - (dot(oc, oc) - _AtmoHole.w * _AtmoHole.w);
                    if (hq > 0)
                    {                                                                                                                   
                                                                                                                                              
                                                                                                                                      
                        float c = sqrt(max(0, _AtmoHole.w * _AtmoHole.w - hq));             // the ray's closest pass to the centre
                        float k = 1 - smoothstep(0.55 * _AtmoHole.w, _AtmoHole.w, c);
                        float tn = -bq - sqrt(hq); if (tn > 0 && tn < dist) dist = lerp(dist, tn, k);
                    }
                }
                // endings round 4: the level 16 ending's blast cloud writes no depth either: inside its stem and cap the fog and the far haze
                // run only to the cloud's front, so the far hills behind it no longer haze it more than the open sky (no line at the horizon)
                float colW = 0, colT = 0;
                if (_AtmoColumn.w > 0) AtmoColumnHit(cam, dir, colW, colT);
                if (colW > 0) dist = lerp(dist, min(dist, colT), colW);

                // heat shimmer: screen refraction near the hot ground, masked by distance
                // VX7 (27 Sep): only the flat ground itself shimmers. Bridge planks, walls, rocks, buildings and units stay
                // still: the pixel must lie within 0.3 m of the ground base and face up, and the displaced sample must too
                // (so a structure's pixels are never pulled into the ground's wobble, and vice versa).
                float2 uvc = uv;
                float3 nWS = normalize(cross(ddy(posWS), ddx(posWS)) + float3(0, 1e-7, 0));
                if (_ShimmerAmount > 0 && !sky)
                {
                    float m = saturate((dist - 15) / 60) * saturate(1 - (posWS.y - _FogBase - 0.05) / 0.25)
                            * saturate((posWS.y - _FogBase + 0.25) / 0.1)                      // not the water (-0.35 m)
                            * smoothstep(0.85, 0.97, abs(nWS.y));
                    if (m > 0)
                    {
                        float3 sp = float3(posWS.xz * 0.35, _Time.y * 1.7);
                        float2 off = float2(Noise3(sp) - 0.5, Noise3(sp + 7.3) - 0.5);
                        float2 uvd = uv + off * _ShimmerAmount * m * 0.006;
                        float3 pd = ComputeWorldSpacePosition(uvd, SampleSceneDepth(uvd), UNITY_MATRIX_I_VP);
                        if (pd.y - _FogBase < 0.3 && pd.y - _FogBase > -0.25) uvc = uvd;
                    }
                }
                half4 src4 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uvc);
                half3 col = src4.rgb;
                half outA = _AtmoKeepAlpha > 0.5 ? src4.a : 1;
                if (_AtmoEnabled < 0.5) return half4(col, outA);

                int STEPS = _AtmoSteps >= 1 ? (int)_AtmoSteps : 16;                      // perf pass 27 Sep: was 24 (the IGN jitter hides it); task_performance_pass: per preset
                float maxD = min(dist, _FogMaxDistance);
                // l17_night_fog_read: the L17 sea skirt writes no depth, so its pixels marched 480 m (under the floor) uncapped while the
                // map next to them marched ~80 m: a hard bright band at the map border, day and night. In gameplay those rays now end on
                // the skirt plane and take the readability cap like the ground; the flyby (W >= 0.25) keeps its tuned look (eased).
                float floorK = 0;
                if (_LowFogMode > 0.5 && sky && dir.y < -0.01)
                {
                    floorK = saturate(1 - _FlybySkyW * 4);
                    maxD = lerp(maxD, min(maxD, max(0, cam.y - _LowFogBanks2.z) / -dir.y), floorK);
                }
                bool banks = _LowFogMode > 0.5 && _LowFogDensity > 0;
                bool mistX = _LowFogMode < 0.5 && _LowFogDensity > 0 && (_LowFogMode < -0.5 || _LowFogExact.x > 0.5);      // 1.6 kit l10_water_colour: the plain low mist, exact per step
                float stepLen = maxD / STEPS;
                // audit_E VX6: no extra steps. From the 70 m RTS camera the bank band (the last ~6 m over the ground) is ~8 % of the ray, so
                // uniform steps put ~1 sample in it (why the old low fog never read). With banks on, the same 16 steps are split: a share sb
                // (>= _LowFogShape.w) inside the band, the rest above it. sb = 0: the original uniform march, bit for bit.
                float sb = 0, tBand = maxD;
                if (_LowFogMode > 0.5 && _LowFogDensity > 0 && dir.y < -0.02)
                {
                    float bandTop = _FogBase + max(_LowFogHeight, _LowFogBanks.w);
                    if (cam.y > bandTop)
                    {
                        tBand = min(maxD, (cam.y - bandTop) / -dir.y);
                        float fb = 1 - tBand / max(maxD, 1e-3);
                        sb = fb > 1e-3 ? max(fb, _LowFogShape.w) : 0;
                    }
                }
                // shadow_fix 03: a STILL jitter pattern. The per-frame offset (+ frac(_Time.y * 7.1) * 97) only averages out under TAA,
                // and OpenZ runs MSAA + SMAA: every frame each pixel's 16 steps landed at new depths across the shadow-volume edges,
                // so the sun-scatter term inside every cast shadow boiled frame to frame (up to one step of in-scatter per pixel).
                float jitter = Ign(uv * _ScreenParams.xy);
                                                                                                  
                                                                                                 
                float thin = _LowFogMode < -0.5 ? smoothstep(0.0, 0.012, _LowFogDensity) : 0;
                jitter = lerp(jitter, 0.5, thin);
                Light sun = GetMainLight();
                // task_flyby_sunrise: during the flyby the forward in-scatter peaks on the drawn (low) sun, not 10 deg over it
                float3 phaseDir = sun.direction;
                [branch] if (_FlybySkyW > 0)
                {
                    float3 skySun = FlybySafeDir(lerp(sun.direction, _FlybySunDir.xyz, _FlybySkyW), sun.direction);
                    if (sky) phaseDir = skySun;
                    if (farW > 0) phaseDir = FlybySafeDir(lerp(phaseDir, skySun, farW), phaseDir);
                }
                float phase = HG(dot(dir, phaseDir), _FogG) * 12.566371;   // normalised so isotropic = 1
                // At grazing sun angles a single binary caster sample cannot
                // represent light scattered across the whole thin layer. Blend
                // toward diffuse sky fill for steep views of the desert mist.
                // Keep near-horizontal shafts and ground shadow maps unchanged.
                float mistFill = thin * smoothstep(0.20, 0.48, -dir.y)
                    * (1.0 - smoothstep(0.19, 0.43, sun.direction.y));
                float trans = 1; float3 scat = 0;
                float trS = 1; float3 scS = 0; bool snapS = fxA <= 0;   // 1.5 kit smoke_fog_r3: the fog between the camera and the smoke (taken where the march passes it)
                int lampCount = (int)_FogLampCount;
                // prebuilt_perf_last_ms (lossless): bit l = lamp l can reach this pixel's ray segment [0, maxD] (every step's sample lies
                // on it). A lamp further than its range w from the whole segment adds exactly 0 at every step (saturate(1 - ld / w) = 0),
                // so the step loop skips it; the 5 % + 5 cm margin keeps float rounding on the safe side, w <= 0 is always kept (as before).
                uint lampMask = 0;
                for (int lc = 0; lc < lampCount; lc++)
                {
                    float3 lo = _FogLamps[lc].xyz - cam;
                    float tc = clamp(dot(lo, dir), 0, maxD);
                    float3 dv = lo - dir * tc;
                    float rr = _FogLamps[lc].w * 1.05 + 0.05;
                    if (_AtmoLampCullOff > 0.5 || _FogLamps[lc].w <= 0 || dot(dv, dv) < rr * rr) lampMask |= 1u << (uint)lc;
                }
                // Clear, thin air uses coherent adjacent rays. A lane evaluates four consecutive
                // strata with both shadow taps; the ordered prefix product still spans all 16.
                // Colour, depth, incidence angle, and phase remain at the native pixel grid.
                uint2 parity = uint2(input.positionCS.xy) & 1u;
                float2 signPair = 1.0 - 2.0 * float2(parity);
                bool simple = lampMask == 0 && snapS;
                float3 ok = float3(simple ? 1 : 0, maxD, -maxD);
                float3 both = min(ok, ok + signPair.x * ddx_fine(ok));
                float3 allFour = min(both, both + signPair.y * ddy_fine(both));
                bool uniformAir = allFour.x > .5 && -allFour.z-allFour.y < max(.15, allFour.y*.002);
                [branch] if (_OzThinAir > .5 && STEPS == 16 && _LowFogDensity <= 0 && _FogDensity <= .002 && _OzGridCenter.w > .5 && uniformAir)
                {
                    float3 side = normalize(cross(sun.direction, float3(0, 1, 0.001))) * 0.6;
                    float falloff = -1.0 / max(0.1, _FogHeightFalloff);
                    const int part=4;
                    int first = part * (parity.x + 2 * parity.y);
                    float2 pair = float2(1,0);
                    [loop] for (int j = 0; j < part; j++)
                    {
                        float3 p = cam + dir * ((first + j + jitter) * stepLen);
                        float h = _FogDensity * exp(max(0, p.y - _FogBase) * falloff);
                        // The three noise weights sum to one. Even the brightest
                        // possible sample cannot reach the original density threshold.
                        [branch] if(h * max(1.0,1.0+.6*_FogNoiseAmount) < .999e-5)continue;
                        float3 q = p * _FogNoiseScale + _FogWind.xyz * _Time.y * _FogNoiseScale + _OZFogShift.xyz * _FogNoiseScale;
                        float f = HazeFbm(q);
                        float d = h * lerp(1, f * 1.6, _FogNoiseAmount);
                        [branch] if(d < 1e-5)continue;
                        float sh = .5 * (MainLightRealtimeShadow(TransformWorldToShadowCoord(p + side)) + MainLightRealtimeShadow(TransformWorldToShadowCoord(p - side)));
                        float t = exp(-d * stepLen);
                        pair.y += pair.x * lerp(.3, 1, sh) * (1 - t);
                        pair.x *= t;
                    }
                    float2 other = pair + signPair.x * ddx_fine(pair);
                    float2 left = parity.x == 0 ? pair : other;
                    float2 right = parity.x == 0 ? other : pair;
                    float2 row = float2(left.x * right.x, left.y + left.x * right.y);
                    float2 opposite = row + signPair.y * ddy_fine(row);
                    float2 fore = parity.y == 0 ? row : opposite;
                    float2 back = parity.y == 0 ? opposite : row;
                    trans = fore.x * back.x;
                    float lit = fore.y + fore.x * back.y;
                    scat = (_FogAmbient.rgb * (1 - trans) + sun.color * (lit * phase * _FogSunScatter)) * _FogColor.rgb;
                }
                else
                [loop] for (int i = 0; i < STEPS; i++)
                {
                    float tS = (i + jitter) * stepLen, dS = stepLen;                    // audit_E VX6: uniform unless the band split is on
                    [branch] if (sb > 0)
                    {
                        float u = (i + jitter) / STEPS;
                        if (u < 1 - sb) { tS = u / (1 - sb) * tBand; dS = tBand / ((1 - sb) * STEPS); }
                        else { tS = tBand + (u - (1 - sb)) / sb * (maxD - tBand); dS = (maxD - tBand) / (sb * STEPS); }
                    }
                    float3 p = cam + dir * tS;
                    float d = Density(p);
                    float extLow = 0;                                                                // l17_night_fog_read: the banks' optical depth over this step's own segment
                    if (banks)
                    {
                        float tA = BandT(i / (float)STEPS, sb, tBand, maxD), tB = BandT((i + 1) / (float)STEPS, sb, tBand, maxD);
                        extLow = LowBankStep(p, cam.y + dir.y * tA, cam.y + dir.y * tB) * (tB - tA) * (1 - 0.8 * _FlybySkyW);
                    }
                    else if (mistX)
                    {
                        float3 mistCenter;
                        extLow = LowMistStep(cam, dir, i * stepLen, (i + 1) * stepLen, mistCenter);
                        float weight = extLow / max(extLow + d * dS, 1e-6);
                        p = lerp(p, mistCenter, weight * thin);
                    }   // mode 0 never splits the march (sb = 0): uniform steps
                    // Smoke needs a depth boundary only until its first crossing.
                    float sEnd = 0;
                    [branch] if (!snapS)
                        sEnd = sb > 0 ? BandT((i + 1) / (float)STEPS, sb, tBand, maxD) : (i + 1) * stepLen;
                    bool atS = !snapS && fxT < sEnd;
                    if (atS && d < 1e-5 && extLow < 1e-6) { trS = trans; scS = scat; snapS = true; }
                    if (d < 1e-5 && extLow < 1e-6) continue;
                                                                                                                                
                                                                                                                                   
                    float3 side = normalize(cross(sun.direction, float3(0, 1, 0.001))) * 0.6;
                    float sh = 0.5 * (MainLightRealtimeShadow(TransformWorldToShadowCoord(p + side)) + MainLightRealtimeShadow(TransformWorldToShadowCoord(p - side)));
                    sh = lerp(0.3, 1, sh);
                    sh = lerp(sh, 0.92, 0.95 * mistFill);
                    float3 light = _FogAmbient.rgb + sun.color * (sh * phase * _FogSunScatter);
                                                                                 
                                                                                   
                    uint remaining = lampMask;
                    [loop] while (remaining != 0u)
                    {
                        uint l = firstbitlow(remaining);
                        remaining &= remaining - 1u;
                        float3 lp = _FogLamps[l].xyz - p; float ld = length(lp);
                        float a = saturate(1 - ld / _FogLamps[l].w);
                        light += _FogLampColors[l].rgb * (a * a);
                    }
                    float ext = d * dS + extLow;
                    float t = exp(-ext);
                    [branch] if (atS && !snapS)   // 1.5 kit smoke_fog_r3: the smoke lies inside this step: its share of the step
                    {
                        float sBeg = sb > 0 ? BandT(i / (float)STEPS, sb, tBand, maxD) : i * stepLen;
                        float tp = exp(-ext * saturate((fxT - sBeg) / max(sEnd - sBeg, 1e-4)));
                        scS = scat + trans * light * _FogColor.rgb * (1 - tp); trS = trans * tp; snapS = true;
                    }
                    scat += trans * light * _FogColor.rgb * (1 - t);
                    trans *= t;
                    if (trans < 0.02) break;
                }
                if (!snapS) { trS = trans; scS = scat; }   // 1.5 kit smoke_fog_r3: the smoke beyond the march (or the march stopped before it)
                // readability cap: fog never hides more than (1 - _MinTransmittance) of the scene behind it
                float capK = saturate((1 - _MinTransmittance) / max(1e-3, 1 - trans));
                float k = sky ? lerp(1, capK, floorK) : lerp(capK, 1, farW);                     // l17_night_fog_read: the skirt is capped like the ground; endings round 4: the far land as the sky
                trans = lerp(1, trans, k); scat *= k;
                                                                                                                              
                                                                                                                    
                half3 outc = col * trans + scat;
                // audit_E NB39: while the flyby sky is on (_FlybySkyW > 0) the far haze carries the same sun glow as the sky dome, and sky
                // pixels under the horizon (the L17 sea skirt writes no depth, the skirt edge, the far-clip cut) get the haze at their distance
                // to the skirt plane: far ground, skirt edge and painted horizon meet in one colour, no band, no line. W = 0: unchanged.
                float hazeD = farDist;
                if (sky && _FlybySkyW > 0 && dir.y < 0) hazeD = max(0, cam.y - _FlybySeaY) / max(1e-4, -dir.y);
                float hz = smoothstep(_HorizonStart, _HorizonEnd, hazeD) * (sky ? _FlybySkyW : 1);
                // Gameplay, without smoke or ending overrides. Preserve horizon
                // haze and the intro's camera alpha without computing the flyby grade.
                [branch] if (_FlybySkyW == 0 && _AtmoFarSky.w <= 0 && _AtmoColumn.w <= 0 && fxA <= 0)
                    return half4(lerp(outc, _HorizonColor.rgb, hz), outA);
                                                                                                                                        
                                                                                                                                           
                                                                                                                                           
                                                                                                                        
                                                                                                                                           
                                                                                                                                                
                float bandH = max(1e-3, _FlybyHorizonBlend * max(0.5, _FlybyHazeBandK));
                float clearK = 0;
                if (sky && _FlybySkyW > 0 && dir.y >= 0)
                {
                    hz = (1 - smoothstep(0, bandH, dir.y)) * _FlybySkyW;
                    clearK = _FlybySkyW * saturate(_FlybySkyClear) * smoothstep(0, bandH, dir.y) * (1 - colW);   // endings round 4: inside the cloud the sky is fogged like the hills
                    outc = lerp(outc, col, clearK);
                }
                if (farW > 0)
                {   // endings round 4: the far land hazed and cleared as the sky at its height (as the sky: no clearing inside the cloud)
                    float sbF = smoothstep(0, bandH, dir.y);
                    float hzF = (dir.y >= 0 ? 1 - sbF : smoothstep(_HorizonStart, _HorizonEnd, max(0, cam.y - _FlybySeaY) / max(1e-4, -dir.y))) * _FlybySkyW;
                    clearK = (dir.y >= 0 ? _FlybySkyW * saturate(_FlybySkyClear) * sbF * (1 - colW) : 0) * farW;
                    outc = lerp(outc, col, clearK);
                    hz = lerp(hz, hzF, farW);
                }
                hz = lerp(hz, smoothstep(_HorizonStart, _HorizonEnd, colT), colW);                    // endings round 4: inside the cloud, the haze of its own distance
                outc = lerp(outc, _HorizonColor.rgb + FlybyGlow(dir) * _FlybySkyW, hz);
                                                                                                                                            
                                                                                                                                          
                                                                                                                                            
                                 
                if (_FlybySkyW > 0)
                {
                    half k = (half)(_FlybySkyW * saturate(_FlybySunDir.w * 1.6));
                    half3 dawn = lerp((half3)1, half3(1.22, 0.84, 0.48), k);                   // graded before the tonemapper, which mutes it
                    if (sky) outc *= dawn;
                    else
                    {                                                                                                                  
                        half3 base = col * (half)(trans * (1 - hz));
                        outc = lerp(base * lerp((half3)1, half3(0.90, 0.76, 0.62), k) + (outc - base) * dawn, outc * dawn, (half)farW);   // endings round 4: the far land graded as the sky
                    }
                }
                if (sky && _FlybySkyW > 0)
                {
                    float disc = FlybySunDiscMask(dir);
                    if (disc > 0)
                    {
                        float vis = lerp(trans, 1, clearK) * (1 - hz);                       // the share of the dome's own disc that came through
                        outc += _FlybySunDisc.rgb * (disc * max(0, saturate(_FlybySunThrough) - vis) * _FlybySkyW);
                    }
                }
                if (fxA > 0)
                {   // 1.5 kit smoke_fog_r3: the smoke's share fogged by its OWN distance, by the ground's rules (readability cap, horizon haze, the
                    // flyby's dawn grade): near smoke stays in front of the far haze, the horizon band and the cliff's outline; far smoke still hazes
                    float capS = saturate((1 - _MinTransmittance) / max(1e-3, 1 - trS));
                    float trS2 = lerp(1, trS, capS);
                    half3 oS = col * (half)trS2 + (half3)(scS * capS);
                    float hzS = smoothstep(_HorizonStart, _HorizonEnd, fxT);
                    oS = lerp(oS, _HorizonColor.rgb + FlybyGlow(dir) * _FlybySkyW, hzS);
                    if (_FlybySkyW > 0)
                    {
                        half kS = (half)(_FlybySkyW * saturate(_FlybySunDir.w * 1.6));
                        half3 dawnS = lerp((half3)1, half3(1.22, 0.84, 0.48), kS);
                        half3 baseS = col * (half)(trS2 * (1 - hzS));
                        oS = baseS * lerp((half3)1, half3(0.90, 0.76, 0.62), kS) + (oS - baseS) * dawnS;
                    }
                    outc = lerp(outc, oS, (half)fxA);
                }
                return half4(outc, outA);
            }
            ENDHLSL
        }
    }
}
