                                                                                                                                           
                                                                                                                                        
                                                                                                                                           
                                                                                
Shader "OpenZ/L10Spindrift"
{
    Properties
    {
        [NoScaleOffset] _Sheet ("Spindrift sheet (R main, G fine, B gust; wind +U)", 2D) = "black" {}
        [NoScaleOffset] _Flow ("Spindrift flow (RG bend, B distortion)", 2D) = "gray" {}
        _Box ("Box x, z (m)", Vector) = (120, 120, 0, 0)
        _Tint ("Storm snow (sRGB #D7E1E6)", Color) = (0.843, 0.882, 0.902, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Spindrift"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "OzL10Air.hlsl"
                                                                                                                                            
                                                                                                                                        
            float4 _OzL10DriftFix;
            TEXTURE2D(_Sheet); SAMPLER(sampler_Sheet); TEXTURE2D(_Flow); SAMPLER(sampler_Flow);
            CBUFFER_START(UnityPerMaterial)
                float4 _Box; half4 _Tint;
            CBUFFER_END
            float4 _OzL10SnowCenter;
            TEXTURE2D(_OzL10RockMask); SAMPLER(sampler_OzL10RockMask); float4 _OzL10RockMaskOn;   // kit l10_owner28b: rocks / walls / buildings (View/OzL10Weather.cs)
            struct A { float4 pos : POSITION; float4 c : TEXCOORD0; };   // pos: corner offset from the sheet's middle (m, wind frame done in C#); c: seed x, z (0..1), height (m), end fade (0 at the ends)
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; half4 col : TEXCOORD1; float4 sp : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                float2 box = _Box.xy;
                float2 lo = _OzL10SnowCenter.xz - box * 0.5;
                float2 m = i.c.xy * box + _OzL10SnowOff.xz * 0.15;                               // the sheets themselves drift slowly
                float2 f = frac((m - lo) / box);
                float2 mid = lo + f * box;
                float edge = min(min(f.x, 1 - f.x), min(f.y, 1 - f.y));
                float3 p = float3(mid.x, i.c.z, mid.y) + i.pos.xyz;
                o.wp = p;
                o.pos = TransformWorldToHClip(p);
                o.sp = ComputeScreenPos(o.pos);
                Light ml = GetMainLight();
                half3 lit = ml.color * (half)(0.3 + 0.7 * saturate(ml.direction.y)) * 0.5 + SampleSH(half3(0, 1, 0)) * 1.15;
                half3 snowLit = half3(0.93, 0.96, 1.0) * (half)saturate(dot(lit, half3(0.2126, 0.7152, 0.0722)) * 1.35);   // kit l10_u4 round 3: white, not grey
                o.col = half4(snowLit, (half)(i.c.w * smoothstep(0.0, 0.1, edge)));
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float2 wd = _OzL10WindDir.xz; float2 pd = float2(-wd.y, wd.x);
                float scroll = dot(_OzL10SnowOff.xz, wd);
                float2 q = float2(dot(i.wp.xz, wd), dot(i.wp.xz, pd));
                half4 fl = SAMPLE_TEXTURE2D(_Flow, sampler_Flow, float2(q.x - 0.3 * scroll, q.y) / 24.0);
                float2 bend = (fl.rg - 0.5) * 0.02 + fl.b * 0.03;
                half r = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, float2(q.x - scroll, q.y) / 12.0 + bend).r;
                half4 g = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, float2(q.x - 1.3 * scroll, q.y) / 5.0 + 0.5 + bend);
                half w = (half)saturate(_OzL10Wx.x);
                half fixOn = (half)step(0.5, _OzL10DriftFix.x);
                half strength = lerp((half)smoothstep(0.3, 0.8, w), (half)saturate(_OzL10DriftFix.y), fixOn);   // FIX3: no gust pulse (was wNow with the gust)
                half a = (r * r * 1.1 + g.g * g.g * 0.5) * (0.45 + 0.55 * g.b) * strength * 0.45 * i.col.a;   // kit l10_u4 round 3: thin wisps (was a fur blanket)
                // FIX3: over a picture much darker than the wisp's own lit snow (rock, its shadow, water) the wisp fades to _OzL10DriftFix.z
                half lumS = max(dot(i.col.rgb, half3(0.2126, 0.7152, 0.0722)), (half)0.02);
                half lumB = dot((half3)SampleSceneColor(i.sp.xy / i.sp.w), half3(0.2126, 0.7152, 0.0722));
                half fromK = (half)max(_OzL10DriftFix.w, 0.05);
                half darkK = lerp((half)saturate(_OzL10DriftFix.z), (half)1.0, (half)smoothstep(fromK * 0.33, fromK, lumB / lumS));
                a *= lerp((half)1.0, darkK, fixOn);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(i.sp.xy / i.sp.w), _ZBufferParams);
                float eye = LinearEyeDepth(i.pos.z, _ZBufferParams);
                a *= (half)saturate((sceneEye - eye) / 0.5);
                                                                                                                                                  
                [branch] if (_OzL10RockMaskOn.x > 0.5)
                {
                    half rm = SAMPLE_TEXTURE2D_LOD(_OzL10RockMask, sampler_OzL10RockMask, float2(i.wp.x * _OzL10RockMaskOn.y, -i.wp.z * _OzL10RockMaskOn.z), 0).r;
                    a *= 1.0h - (half)smoothstep(0.05, 0.5, rm);
                }
                                                                                                                                             
                                                                                                             
                if (sceneEye < 400.0)
                {
                    float2 suv = i.sp.xy / i.sp.w;
                #if UNITY_REVERSED_Z
                    float rawD = SampleSceneDepth(suv);
                #else
                    float rawD = lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(suv));
                #endif
                    float3 sw = ComputeWorldSpacePosition(suv, rawD, UNITY_MATRIX_I_VP);
                    a *= (half)saturate((i.wp.y - sw.y + 0.05) / 0.3);
                }
                return half4(i.col.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}
