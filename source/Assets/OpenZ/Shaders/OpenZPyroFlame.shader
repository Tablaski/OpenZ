                                                                                                                     
                                                                                                               
                                                                                                                                    
                                                                                                                                
                                                        
                                                                                                                                 
                                                                                                                
                                                                                                                         
                                                                                                                                                                
                                                                                                                                             
                                                                                                                                 
                                                                                                                              
Shader "OpenZ/PyroFlame"
{
    Properties
    {
        _FlameTex ("Flame flipbook 4x2 (legacy-flame.png, linear)", 2D) = "black" {}
        _NoiseTex ("Erosion noise (legacy-noise.png, linear, repeat)", 2D) = "gray" {}
        _LegacyToUrpR ("Legacy -> URP colour, row R", Vector) = (0.7267, -0.1432, -0.0145, 0)
        _LegacyToUrpG ("Legacy -> URP colour, row G", Vector) = (-0.0249, 0.3666, -0.0085, 0)
        _LegacyToUrpB ("Legacy -> URP colour, row B", Vector) = (-0.0131, -0.0442, 0.2328, 0)
        _Gain ("HDR gain on top (1 = legacy)", Float) = 1
        _SoftDepth ("Soft particle fade (m)", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+50" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" }
        // 1.5 kit smoke_fog_r3: the program below is shared (HLSLINCLUDE) by the forward pass (render states and pragmas as before, after it)
        // and the OzFxDist pass (this material's cover and eye depth for the fog pass: Shaders/OzFxDist.hlsl, View/OzSmokeFog.cs)
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_FlameTex); SAMPLER(sampler_FlameTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _FlameTex_ST;
                float4 _NoiseTex_ST;
                float4 _LegacyToUrpR, _LegacyToUrpG, _LegacyToUrpB;
                float _Gain;
                float _SoftDepth;
            CBUFFER_END
            float4 _OzJetSmooth;   // fx16_pyro_flame_smooth (global, View/Pyro/OzPyroJetSmooth.cs): x noise calm, y edge soft, z tap spacing, w most taps

            struct Attributes
            {
                float3 center : POSITION;     // sprite centre (world)
                float4 d0 : TEXCOORD0;        // corner.xy (-.5 .. .5), scale, rotation
                float4 d1 : TEXCOORD1;        // frame, alpha, floorY, life t
                float4 d2 : TEXCOORD2;        // seed, boost, soft, over (1 = this sprite draws over a wall)
                float4 d3 : TEXCOORD3;        // fx16_pyro_flame_smooth: velocity (world, m/s), streak length (m; 0 = drawn as before)
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;        // xy = atlas uv (vUv), zw = uv inside the cell (vLocal)
                float4 a : TEXCOORD1;         // alpha, life, seed, floor fade
                float4 b : TEXCOORD2;         // boost, soft, fog factor, view depth
                float4 screenPos : TEXCOORD3;
                float4 c : TEXCOORD4;         // the next flipbook frame: cell origin (xy), blend to it (z; 0 = stepped)
                float4 d : TEXCOORD5;         // fx16_pyro_flame_smooth: the streak in cell units (xy), taps (z), streaked (w 1)
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float c = cos(i.d0.w), s = sin(i.d0.w);
                float2 corner = float2(i.d0.x * c - i.d0.y * s, i.d0.x * s + i.d0.y * c) * i.d0.z;
                float3 vp = TransformWorldToView(i.center);
                // fx16_pyro_flame_smooth: a jet sprite with a streak length (d3.w > 0) is drawn motion-blurred: the quad runs along its velocity as seen,
                // from the sprite back along its travel ((size + streak) long, size wide); the texture keeps the sprite's spin and mirroring and
                // the fragment averages the sprite over the streak (o.d). d3.w = 0: exactly as before.
                float2 loc0 = i.d0.xy;
                o.d = float4(0.0, 0.0, 1.0, 0.0);
                if (i.d3.w > 1e-4)
                {
                    float3 vv = mul((float3x3)GetWorldToViewMatrix(), i.d3.xyz);
                    float vxy = length(vv.xy);
                    if (vxy > 1e-3)
                    {
                        float sc = max(i.d0.z, 1e-4);
                        float vl = max(length(i.d3.xyz), 1e-4);
                        float lv = i.d3.w * vxy / vl;                                 // the streak as seen (foreshortened)
                        float lz = i.d3.w * vv.z / vl;                                // checker 6 Dec: its depth run (view z): the tail end sits where the sprite was
                        float2 u = vv.xy / vxy, w = float2(-u.y, u.x);
                        corner = u * (i.d0.x * (sc + lv)) + w * (i.d0.y * sc);
                        loc0 = float2(c * corner.x + s * corner.y, -s * corner.x + c * corner.y) / sc;   // the sprite's own spin
                        float2 du = float2(c * u.x + s * u.y, -s * u.x + c * u.y) * (lv / sc);
                        if (frac(i.d2.x * 3.0) > 0.5) du.x = -du.x;
                        if (frac(i.d2.x * 5.0) > 0.5) du.y = -du.y;
                        float taps = clamp(ceil(lv / (sc * max(_OzJetSmooth.z, 0.1))) + 1.0, 1.0, clamp(_OzJetSmooth.w, 1.0, 16.0));
                        o.d = float4(du, taps, 1.0);
                        vp.xy -= u * (lv * 0.5);                                    // the streak trails the sprite (its head = the sprite)
                        vp.z -= lz * (0.5 - i.d0.x);                                // checker 6 Dec: tail corners (d0.x -0.5) at the tail's depth, head corners at the sprite's (no tail sunk into a hull or the ground behind it)
                    }
                }
                vp.xy += corner;
                o.positionCS = TransformWViewToHClip(vp);
                float frame = floor(i.d1.x);          // whole part = the frame; a fraction (MOTION BLUR option) blends to the next one
                float frame1 = min(frame + 1.0, 7.0);
                o.c = float4(fmod(frame1, 4.0) * 0.25, 0.5 - floor(frame1 / 4.0) * 0.5, i.d1.x - frame, 0.0);
                float fx = fmod(frame, 4.0);
                float fy = floor(frame / 4.0);
                // per-sprite seeded UV mirroring: 4 orientation variants per flipbook frame
                float2 buv = loc0 + 0.5;                                          // fx16_pyro_flame_smooth: = i.d0.xy + 0.5 unless streaked
                if (frac(i.d2.x * 3.0) > 0.5) buv.x = 1.0 - buv.x;
                if (frac(i.d2.x * 5.0) > 0.5) buv.y = 1.0 - buv.y;
                o.uv = float4((buv.x + fx) * 0.25, 1.0 - (1.0 - buv.y + fy) * 0.5, buv);
                float h = i.center.y - i.d1.z;
                o.a = float4(i.d1.y, i.d1.w, i.d2.x, smoothstep(-0.1, 0.6 * max(i.d0.z, 0.4), h));
                bool over = i.d2.w > 0.5;                                     // a stream over a wall: near-plane depth, no soft fade; the fog keeps its true depth
                o.b = float4(i.d2.y, i.d2.z, ComputeFogFactor(o.positionCS.z), over ? 0 : -vp.z);
                o.screenPos = ComputeScreenPos(o.positionCS);
                if (over) o.positionCS.z = o.positionCS.w * UNITY_NEAR_CLIP_VALUE * 0.999;
                return o;
            }

            // SAMPLE INSIDE THE CELL, NEVER ACROSS IT (the 4x2 atlas): every tap clamped to this sprite's own cell
            float4 TapCell(float2 org, float2 loc)
            {
                return SAMPLE_TEXTURE2D(_FlameTex, sampler_FlameTex, org + clamp(loc, 0.0, 1.0) * float2(0.25, 0.5));
            }

            // one flipbook cell: a single tap, or the 9-tap box blur for the sticky licks (soft > 0); used for the frame blended in
            float4 CellColour(float2 org, float2 loc, float soft)
            {
                float4 tex = TapCell(org, loc);
                if (soft > 0.001)
                {
                    float r = 0.085 * soft;
                    float d = r * 0.7071;
                    tex = (tex
                        + TapCell(org, loc + float2( r, 0.0)) + TapCell(org, loc + float2(-r, 0.0))
                        + TapCell(org, loc + float2(0.0,  r)) + TapCell(org, loc + float2(0.0, -r))
                        + TapCell(org, loc + float2( d,  d))  + TapCell(org, loc + float2(-d,  d))
                        + TapCell(org, loc + float2( d, -d))  + TapCell(org, loc + float2(-d, -d))
                        ) * 0.111111;
                }
                return tex;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 vUv = i.uv.xy, vLocal = i.uv.zw;
                float vAlpha = i.a.x, vLife = i.a.y, vSeed = i.a.z, vFloorFade = i.a.w, vBoost = i.b.x, vSoft = i.b.y;
                float2 org = float2(vUv.x - vLocal.x * 0.25, vUv.y - vLocal.y * 0.5);
                // fx16_pyro_flame_smooth: a streaked jet sprite = the sprite averaged over its streak (taps along it, each with the flipbook blend and
                // its own erosion, so the light it adds is the old sprite's, smeared). The erosion noise is held still along the streak
                // (streaked, not speckled) and calmed toward the muzzle (x (1 - life): the tip keeps its turbulence).
                float3 col = 0; float a = 0;
                float2 gx = ddx(vLocal), gy = ddy(vLocal);                        // taken outside the branch (explicit gradients in the loop)
                if (i.d.w > 0.5)
                {
                    float2 du = i.d.xy; int nT = (int)(i.d.z + 0.5);
                    float2 cg = float2(0.25, 0.5);
                    float kq = clamp(dot(vLocal - 0.5, du) / max(dot(du, du), 1e-6), -0.5, 0.5);
                    float2 nl = vLocal - du * kq;
                    float nseS = SAMPLE_TEXTURE2D_GRAD(_NoiseTex, sampler_NoiseTex, nl * 0.9 + float2(vSeed * 7.31, vSeed * 3.97), gx * 0.9, gy * 0.9).r;
                    nseS = lerp(nseS, 0.5, saturate(_OzJetSmooth.x) * (1.0 - vLife));
                    float eS = max(_OzJetSmooth.y, 0.0), thS = lerp(0.10, 0.46, vLife) - eS * 0.5, bandS = 0.46 + eS;   // the same middle, a wider (softer) band
                    float3 cSum = 0; float aSum = 0;
                    [loop] for (int k = 0; k < 16; k++)
                    {
                        if (k >= nT) break;
                        float kk = nT > 1 ? (float)k / (float)(nT - 1) - 0.5 : 0.0;
                        float2 lr = vLocal - du * kk;
                        float inCell = saturate((0.5 - max(abs(lr.x - 0.5), abs(lr.y - 0.5))) * 20.0);
                        float2 lc = clamp(lr, 0.0, 1.0);
                        float4 tx = SAMPLE_TEXTURE2D_GRAD(_FlameTex, sampler_FlameTex, org + lc * cg, gx * cg, gy * cg);
                        if (i.c.z > 0.001) tx = lerp(tx, SAMPLE_TEXTURE2D_GRAD(_FlameTex, sampler_FlameTex, i.c.xy + lc * cg, gx * cg, gy * cg), i.c.z);
                        float wt = tx.a * inCell * smoothstep(thS, thS + bandS, nseS * 0.72 + tx.a * 0.5);
                        cSum += tx.rgb * (2.6 + smoothstep(0.55, 0.95, tx.a) * 3.4) * wt;
                        aSum += wt;
                    }
                    a = aSum / (float)max(nT, 1) * vAlpha * vFloorFade;
                    if (a < 0.004) discard;
                    col = cSum / max(aSum, 1e-5) * (1.0 + vBoost);
                }
                else
                {
                float4 tex = TapCell(org, vLocal);
                if (vSoft > 0.001)
                {   // THE BLUR (sticky fire only): a real 9-tap box blur of the cell
                    float r = 0.085 * vSoft;
                    float d = r * 0.7071;
                    tex = (tex
                        + TapCell(org, vLocal + float2( r, 0.0)) + TapCell(org, vLocal + float2(-r, 0.0))
                        + TapCell(org, vLocal + float2(0.0,  r)) + TapCell(org, vLocal + float2(0.0, -r))
                        + TapCell(org, vLocal + float2( d,  d))  + TapCell(org, vLocal + float2(-d,  d))
                        + TapCell(org, vLocal + float2( d, -d))  + TapCell(org, vLocal + float2(-d, -d))
                        ) * 0.111111;
                }
                // MOTION BLUR option: blend to the next flipbook frame (the pool sends a fractional frame) instead of stepping
                if (i.c.z > 0.001) tex = lerp(tex, CellColour(i.c.xy, vLocal, vSoft), i.c.z);
                // per-fragment noise erosion: the threshold rises over the sprite's life (ragged dissolving edges)
                float nse = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, vLocal * 0.9 + float2(vSeed * 7.31, vSeed * 3.97)).r;
                nse = lerp(nse, 0.5, vSoft * 0.65);
                float th = lerp(0.10, 0.46, vLife);
                float erode = smoothstep(th, th + 0.46 + vSoft * 0.5, nse * 0.72 + tex.a * 0.5);
                // HDR: 2.6x base up to 6x in the dense core, x (1 + boost)
                float core = smoothstep(0.55, 0.95, tex.a);
                col = tex.rgb * (2.6 + core * 3.4) * (1.0 + vBoost);
                a = tex.a * vAlpha * erode * vFloorFade;
                if (a < 0.008) discard;
                }                                                                 // fx16_pyro_flame_smooth: end of the unstreaked path
                // The shooter project -> URP (linear map, tools/color_fit.py)
                col = max(0.0, float3(dot(_LegacyToUrpR.xyz, col), dot(_LegacyToUrpG.xyz, col), dot(_LegacyToUrpB.xyz, col))) * _Gain;
                                                                                          
                                                                                                                                                 
                                                                                                                                   
                                                                                                                    
                float softDepth = _SoftDepth * lerp(1.0, 0.15, saturate(vSoft));
                if (softDepth > 0.0)
                {
                    float2 suv = i.screenPos.xy / max(i.screenPos.w, 1e-5);
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    a *= saturate((sceneEye - i.b.w) / softDepth);
                }
                // fog: an additive sprite loses what the fog hides
                float fogVis = MixFog(float3(1.0, 1.0, 1.0), i.b.z).r - MixFog(float3(0.0, 0.0, 0.0), i.b.z).r;
                return half4(col * fogVis, a);
            }
            ENDHLSL

        Pass
        {
            Name "PyroFlame"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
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
            half4 OzFxDistFrag(Varyings i) : SV_Target { half4 c = frag(i); return OzFxDistOut(half4(c.rgb * c.a, 0), i.positionCS, 0.35); }   // additive: light only, no alpha
            ENDHLSL
        }
    }
    Fallback Off
}
