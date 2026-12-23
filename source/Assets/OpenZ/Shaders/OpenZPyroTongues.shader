                                                                                                                               
                                                                                                               
                                                                                                                             
                                                                                                                              
                                                                                                          
                                                                                            
                                                                                                                     
                                                                                                                                           
                                                                                                                                                          
                                                                                        
                                                                                                                            
                                                                                                                        
                                                                            
                                                                                                                             
                                                                                                               
                                                                                                                              
                                                                                                                         
                                                                                                                            
                                                                                                                      
                               
Shader "OpenZ/PyroTongues"
{
    Properties
    {
        _LegacyToUrpR ("Legacy -> URP colour, row R", Vector) = (0.8460, -0.0317, -0.0032, 0)
        _LegacyToUrpG ("Legacy -> URP colour, row G", Vector) = (-0.0046, 0.4042, -0.0016, 0)
        _LegacyToUrpB ("Legacy -> URP colour, row B", Vector) = (-0.0464, -0.1561, 4.2025, 0)
        _Gain ("HDR gain on top (1 = legacy)", Float) = 1
        _CoreGain ("Hot core gain (1 = legacy; raised by day from C#)", Float) = 1
        _Smear ("Motion smoothing: sideways stretch by the sway (x the global shutter, 0 = none)", Float) = 4
        _Books ("Flame flipbooks: 4 books of 8 x 8 frames side by side, heat in R", 2D) = "black" {}
        _BookShare ("Share of the tongues drawn from the flipbooks (0 = none)", Range(0, 1)) = 0.5
        _BookFps ("Flipbook frames per second", Float) = 18
        _BookCore ("Hot core of a flipbook tongue (x the drawn tongue's core)", Float) = 0.8
        _BookLean ("Lean of a flipbook tongue, each way (share of its height)", Float) = 0.16
        _CoreTrim ("Hot core of the drawn tongue (1 = as it was)", Float) = 0.85
        _RootSoft ("Soft fade of a tongue into the ground (share of its height; 0 = the old cut)", Float) = 0.05
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+40" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" }
        // 1.5 kit smoke_fog_r3: the program below is shared (HLSLINCLUDE) by the forward pass (render states and pragmas as before, after it)
        // and the OzFxDist pass (this material's cover and eye depth for the fog pass: Shaders/OzFxDist.hlsl, View/OzSmokeFog.cs)
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _LegacyToUrpR, _LegacyToUrpG, _LegacyToUrpB;
                float4 _Books_TexelSize;
                float _Gain;
                float _CoreGain;
                float _Smear;
                float _BookShare, _BookFps, _BookCore, _BookLean, _CoreTrim, _RootSoft;
            CBUFFER_END
            TEXTURE2D(_Books); SAMPLER(sampler_Books);
            float _OZPyroTime;
            float4 _OZFxSmear;      // motion smoothing global (MOTION BLUR option): x shutter s (0 = off), y longest stretch (share of the width), z fade (share of a cycle)

            struct Attributes
            {
                float3 base : POSITION;       // aBase (the tongue root on the ground)
                float4 d0 : TEXCOORD0;        // uv.xy (0..1; position = (uv.x - .5, uv.y)), aSeed, aSize
                float4 d1 : TEXCOORD1;        // aSpeed, aKind, pool fade, pool rise
                float4 d2 : TEXCOORD2;        // height scale, size scale, 0, 0
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 v : TEXCOORD1;         // kind, life, seed, fade
                float fog : TEXCOORD2;
                float4 b : TEXCOORD3;         // flipbook: book (0 = the drawn tongue, 1..4), frame 0..64, mirror, distant flame blend
            };



            Varyings vert(Attributes i)
            {
                Varyings o;
                float2 uv = i.d0.xy;
                float2 position = float2(uv.x - 0.5, uv.y);
                float aSeed = i.d0.z, aSize = i.d0.w, aSpeed = i.d1.x, aKind = i.d1.y;
                float2 pf = i.d1.zw;
                float hs = i.d2.x, ss = i.d2.y;
                float uTime = _OZPyroTime;
                // uRight: the camera's right axis, flattened to the ground plane (napalm-ground.js onBeforeRender)
                float3 uRight = UNITY_MATRIX_V[0].xyz; uRight.y = 0.0; uRight = normalize(uRight + float3(1e-5, 0.0, 0.0));
                float life = frac(aSeed + uTime * aSpeed * 0.52);
                float height = lerp(1.1, 3.6, frac(aSeed * 13.73)) * (0.66 + 0.34 * sin(life * 3.14159265)) * pf.y * hs;
                float sway = sin(uTime * 4.1 + aSeed * 41.0 + uv.y * 7.0) + 0.35 * sin(uTime * 6.3 + aSeed * 17.0 + uv.y * 10.0);
                // flame variety: a stable pick per tongue; a flipbook tongue is as wide as its picture asks (about half its height),
                // leans a little to one side and sways half as far (the picture moves by itself)
                float book = (aKind < 0.5 && frac(aSeed * 7.317 + 0.137) < _BookShare) ? 1.0 + floor(frac(aSeed * 23.71 + 0.31) * 4.0) : 0.0;
                float wide0 = aSize * ss * (0.85 + 0.15 * sin(life * 3.14159265));
                if (book > 0.5)
                {
                    height *= 1.3;                                           // the picture keeps head room over its flames
                    wide0 = lerp(wide0, height * 0.5, 0.65) * (0.82 + 0.4 * frac(aSeed * 31.7));
                    sway = sway * 0.5 + (frac(aSeed * 3.77) - 0.5) * 2.0 * _BookLean * height / max(0.22 * hs, 1e-3);
                }
                float3 p = i.base + uRight * (position.x * wide0 + sway * 0.22 * hs * uv.y * (book > 0.5 ? 1.0 : uv.y));
                p.y += position.y * height;
                float thin = 1.0;
                if (_OZFxSmear.x > 0.0 && _Smear > 0.0 && aKind < 0.5)
                {   // MOTION BLUR option: the tongue is drawn out sideways by its own sway (shutter x speed, most at its tip, at most
                    // _OZFxSmear.y of its width) and thinned by the same share
                    float swayVel = 4.1 * cos(uTime * 4.1 + aSeed * 41.0 + uv.y * 7.0) + 2.205 * cos(uTime * 6.3 + aSeed * 17.0 + uv.y * 10.0);
                    float wide = max(aSize * ss * 0.85, 1e-3);
                    float extra = min(abs(swayVel) * 0.22 * hs * uv.y * uv.y * _OZFxSmear.x * _Smear, wide * _OZFxSmear.y);
                    p += uRight * (position.x * extra);
                    thin = wide / (wide + extra);
                }
                if (aKind > 0.5)
                {   // embers
                    life = frac(aSeed + uTime / 1.1);
                    float size = lerp(0.12, 0.035, life) * pf.x;
                    p = i.base + uRight * (position.x * size + sin(aSeed * 31.0) * 0.5 * hs * life);
                    p.y += 0.2 + (0.5 * life + 1.55 * life * life) * hs + position.y * size;
                }
                o.positionCS = pf.x <= 0.0 ? float4(2.0, 2.0, 2.0, 1.0) : TransformWorldToHClip(p);
                o.uv = uv;
                o.v = float4(aKind, life, aSeed, pf.x * thin);
                o.b = float4(book, frac(aSeed * 0.731 + uTime * _BookFps * (0.8 + 0.4 * frac(aSeed * 9.1)) / 64.0) * 64.0, step(0.5, frac(aSeed * 5.13)), 0.0);
                // Compare angular size, independent of resolution and of the smoke
                // pass target. Preserve the detailed profile for close flame cards.
                float span = wide0 * abs(UNITY_MATRIX_P[1][1]) / max(0.001, abs(o.positionCS.w));
                o.b.w = book > 0.5 ? 1.0 - smoothstep(0.0833, 0.23, span)
                                    : 1.0 - smoothstep(0.0333, 0.0944, span);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float3 ToUrp(float3 c) { return max(0.0, float3(dot(_LegacyToUrpR.xyz, c), dot(_LegacyToUrpG.xyz, c), dot(_LegacyToUrpB.xyz, c))) * _Gain; }

            // one frame of one book: cells of 128 x 256 in a 4096 x 2048 picture, frame 0 at the top left of its book
            float BookHeat(float bk, float frame, float2 cuv, float lod)
            {
                float row = floor(frame / 8.0), colm = frame - row * 8.0;
                float2 uv = float2((bk * 8.0 + colm + cuv.x) / 32.0, 1.0 - (row + 1.0 - cuv.y) / 8.0);
                return SAMPLE_TEXTURE2D_LOD(_Books, sampler_Books, uv, lod).r;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float vKind = i.v.x, vLife = i.v.y, vSeed = i.v.z, vFade = i.v.w;
                float2 du = ddx(i.uv), dv = ddy(i.uv);
                if (vKind > 0.5)
                {
                    float r = length(i.uv - 0.5), ea = (1.0 - smoothstep(0.12, 0.5, r)) * (1.0 - vLife) * vFade;
                    if (ea < 0.012) discard;
                    return half4(MixFog(ToUrp(float3(1.8, 0.35, 0.008)), i.fog), ea);
                }
                // Let both flame profiles die out before the card cuts them off. Round the
                // foot and feather it over at least a couple of screen pixels at RTS scale.
                float2 px = abs(du) + abs(dv);
                float edge = min(i.uv.x, 1.0 - i.uv.x);
                float side = smoothstep(0.0, clamp(2.0 * px.x, 0.14, 0.30), edge);
                float radial = 2.0 * i.uv.x - 1.0;
                float heel = 0.085 * radial * radial;
                float rise = max(_RootSoft * (i.b.x > 0.5 ? 2.0 : 1.0), clamp(2.2 * px.y, 0.14, 0.30));
                float cover = side * smoothstep(heel, heel + rise, i.uv.y);
                // At a distance the broad bases of books 2 and 4 merge into straight,
                // bright wedges. Bend the fire with a rising eddy inside the card,
                // and round the luminous core separately from the outer card fade.
                float farMix = saturate(i.b.w);
                float yFlow = saturate(i.uv.y);
                float u = i.uv.x, sy = i.uv.y, radius = abs(radial);
                [branch] if (farMix > 0.0)
                {
                    float phase = _OZPyroTime * (4.4 + 2.2 * vSeed) + vSeed * 37.17;
                    float wave = sin(phase - 7.8 * yFlow);
                    float eddy = sin(1.57 * phase - 12.6 * yFlow + 18.6 * vSeed + wave * 0.72);
                    float bend = farMix * (wave + 0.39 * eddy) * (0.035 + 0.125 * yFlow);
                    u += bend * (i.b.x > 0.5 ? 0.60 : 1.0);
                    sy += farMix * (0.030 * eddy + 0.014 * wave);
                    radius = abs(2.0 * u - 1.0);
                    float foot = 0.009 + 0.13 * radius * radius + 0.072 * radius + 0.11 * eddy * (u - 0.5);
                    float taper = 1.0 - smoothstep(0.68 - 0.30 * yFlow, 1.08 - 0.14 * yFlow, radius);
                    float arch = side * smoothstep(foot, foot + max(rise, 0.158), yFlow) * taper;
                    cover = lerp(cover, arch, farMix);
                }
                float3 bottom = float3(1.35, 0.35, 0.015);
                float3 middle = float3(1.1, 0.12, 0.004);
                float3 top = float3(0.45, 0.024, 0.001);
                if (i.b.x > 0.5)
                {   // a flipbook tongue: two neighbouring frames blended, the heat through the same colours as the drawn tongue
                    float yb = i.uv.y;
                    // Derive LOD from unwrapped card UVs. Keep both trilinear footprints in
                    // this frame, including when a neighbouring atlas cell is white-hot.
                    float2 cell = max(1.0, _Books_TexelSize.zw / float2(32.0, 8.0));
                    float2 gx = du * cell, gy = dv * cell;
                    float rho = clamp(sqrt(max(dot(gx, gx), dot(gy, gy))), 1.0, max(1.0, min(cell.x, cell.y) * 0.25));
                    // Keep the narrow tips from snapping to an opaque yellow
                    // outline. Use existing trilinear mips, including their footprint
                    // in the atlas guard. Still only two reads per animated tongue.
                    rho = max(rho, cell.x * (0.026 + 0.070 * farMix));
                    float lod = log2(rho);
                    float2 pad = min(0.5, rho / cell);
                    float2 cuv = clamp(float2(i.b.z > 0.5 ? 1.0 - u : u, sy), pad, 1.0 - pad);
                    float f0 = floor(i.b.y), f1 = f0 + 1.0; if (f1 > 63.5) f1 = 0.0;
                    float h = lerp(BookHeat(i.b.x - 1.0, f0, cuv, lod), BookHeat(i.b.x - 1.0, f1, cuv, lod), i.b.y - f0);
                    // Retain the heat gradient through the silhouette. Anchor a soft
                    // volume under the changing atlas detail, waning as we approach.
                    float lobe = exp2(-3.2 * radius * radius * (1.0 + yFlow));
                    float hearth = exp2(-10.0 * (yb - 0.235) * (yb - 0.235)) * lobe;
                    float density = lerp(h * (1.95 - 0.95 * h), hearth, 0.22 * farMix);
                    float ab = density * cover * (1.0 - smoothstep(0.86, 1.0, yb)) * (0.80 + 0.20 * sin(vSeed * 93.0 + vLife * 22.0));
                    ab *= smoothstep(0.0, 0.10, vLife) * (1.0 - smoothstep(0.86, 1.0, vLife)) * vFade * 0.80;
                    if (ab < 0.003) discard;
                    float3 cb = lerp(top, middle, smoothstep(0.02, 0.14, h));
                    cb = lerp(cb, bottom, smoothstep(0.10, 0.32, h));
                    float hot = h * (1.48 - 0.40 * h) * (0.36 + 0.75 * lobe);
                    float coreB = side * lerp(0.73 * h + 0.27 * smoothstep(0.30, 0.75, h),
                        0.80 * hot + 0.20 * hearth, farMix) * (1.0 - smoothstep(0.25, 0.87, yb));
                    cb += float3(12.0, 8.2, 0.48) * (coreB * _BookCore * (1.0 + (_CoreGain - 1.0) * smoothstep(0.02, 0.22, yb)));
                    return half4(MixFog(ToUrp(cb * 1.12), i.fog), min(ab, 0.78));
                }
                // upright world-Y quad, feathered earlier-project tongue and warm cluster bloom
                float2 q = float2(i.uv.x, 1.0 - i.uv.y);
                float y = 1.0 - q.y;
                float dx = abs(u - 0.5 + 0.07 * sin(vSeed * 43.0 + vLife * 17.0 + y * 12.0) * y * y);
                float width = lerp(0.46, 0.12, pow(abs(y), 0.85));
                float body = 1.0 - smoothstep(width * 0.22, width + 0.30, dx);
                float vertical = smoothstep(0.0, 0.06, y) * (1.0 - smoothstep(0.70, 1.0, y));
                float2 bq = float2(dx, (y - 0.10) * 1.6);
                float baseGlow = exp(-dot(bq, bq) * 9.0) * (1.0 - smoothstep(0.0, 0.5, y));
                float flicker = 0.78 + 0.22 * sin(vSeed * 93.0 + vLife * 22.0 + y * 11.0);
                float alpha = (body * vertical + baseGlow * 0.7) * flicker * (1.0 - vLife * 0.48) * vFade * 0.60;
                if (_OZFxSmear.x > 0.0 && _Smear > 0.0)
                {   // MOTION BLUR option: the tongue fades out and in where its cycle starts over (_OZFxSmear.z of the cycle each way)
                    float w = max(_OZFxSmear.z, 1e-3);
                    alpha *= smoothstep(0.0, w, vLife) * (1.0 - smoothstep(1.0 - w, 1.0, vLife));
                }
                alpha = min(alpha, 0.78) * cover;          // soft where the tongue meets the ground
                if (alpha < 0.012) discard;
                float3 col = lerp(bottom, middle, smoothstep(0.06, 0.50, y));
                col = lerp(col, top, smoothstep(0.45, 0.95, y));
                float focus = lerp(26.0, 22.0 + 20.0 * yFlow, farMix);
                float core = exp(-dx * dx * focus) * (1.0 - smoothstep(0.05, 0.72 + 0.07 * farMix, y));
                col += float3(12.0, 8.2, 0.48) * (core * _CoreTrim * (1.0 + (_CoreGain - 1.0) * smoothstep(0.02, 0.22, y)));
                // unpremultiplied warm HDR: only the yellow inner core crosses the bloom threshold
                return half4(MixFog(ToUrp(col * 1.12), i.fog), alpha);
            }
            ENDHLSL

        Pass
        {
            Name "PyroTongues"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            ENDHLSL
        }

        Pass
        {   // 1.5 kit smoke_fog_r3: cover + eye depth for the fog pass (no colour of the picture is written here)
            Name "OzFxDist"
            Tags { "LightMode"="OzFxDist" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always           // the scene depth test is in OzFxDistOut (the target has no depth buffer)
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment OzFxDistFrag
            #include "Assets/OpenZ/Shaders/OzFxDist.hlsl"
            half4 OzFxDistFrag(Varyings i) : SV_Target { half4 pix = frag(i); return OzFxDistOut(pix, i.positionCS, 0.0); }   // straight alpha: the rgb is a colour, not light
            ENDHLSL
        }
    }
    Fallback Off
}
