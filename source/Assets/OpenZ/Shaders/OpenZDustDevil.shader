                                                                                                                                          
                                                                                                                                          
                                                                                                                                         
                                                                                                                                          
                                                                                                                                   
                                                                                                                   
Shader "OpenZ/DustDevil"
{
    Properties
    {
        _NoiseTex ("Streak noise (R: streaks long in x, G: soft blobs; tileable)", 2D) = "grey" {}
        _Color ("Dust colour (the ground's)", Color) = (0.86, 0.74, 0.56, 1)
        _Alpha ("Opacity", Range(0, 2)) = 0.5
        _Height ("Height (m) of the mesh's v = 1", Float) = 10
        _Twist ("Streak turns along the height (whole turns, integer)", Float) = 2
        _StreakRep ("Streak bands along the height", Float) = 5
        _Spin ("Spin (turns a second) at the foot / top: x, y", Vector) = (0.55, 0.22, 0, 0)
        _Rise ("Streak rise (bands a second)", Float) = 0.6
        _Detail ("Second streak layer: amount", Range(0, 1)) = 0.5
        _Cut ("Streak cut (higher = thinner wisps)", Range(0, 1)) = 0.32
        _Body ("Soft body under the streaks (0 = streaks only)", Range(0, 1)) = 0.35
        _Edge ("View-angle edge softness (silhouettes fade)", Range(0.01, 1)) = 0.55
        _Foot ("Fade-in at the foot (share of the height)", Range(0.001, 0.5)) = 0.04
        _Top ("Fade-out towards the top (share of the height)", Range(0.01, 1)) = 0.6
        _Wrap ("Light wrap", Range(0, 1)) = 0.6
        _Shade ("Self shadow on the far side", Range(0, 1)) = 0.45
        _SoftFade ("Soft against the ground / units (m of eye depth)", Float) = 1.2
        _Lean ("Lean at the top (m, world xz)", Vector) = (0, 0, 0, 0)
        _Sway ("Sway (m at the top) and its speed", Vector) = (0.6, 0.7, 0, 0)
        _Wobble ("Lumpy, twisting outline: radial bulge (share of the radius) and its speed", Vector) = (0.18, 1.6, 0, 0)
        _Ring ("Ground swirl ring mode (uv.y = radius share)", Float) = 0
        _Strength ("Day / night amount", Range(0, 1)) = 1
        _Seed ("Per devil seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        HLSLINCLUDE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _Color;
                half _Alpha, _Detail, _Cut, _Body, _Edge, _Foot, _Top, _Wrap, _Shade, _Strength;
                float _Height, _Twist, _StreakRep, _Rise, _SoftFade, _Ring, _Seed;
                float4 _Spin, _Lean, _Sway, _Wobble;
            CBUFFER_END
            float _OZNight;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 normalWS : TEXCOORD1; float4 uv : TEXCOORD2; };

            V Vert(A v)
            {
                V o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 root = TransformObjectToWorld(float3(0, 0, 0));
                float h = saturate((p.y - root.y) / max(_Height, 0.1));
                // Interpolate a bounded wind shear and an uneven rise. Ring V is
                // radius, not world height. Whole angular turns join the UV seam.
                float band = v.uv.y;
                float theta = v.uv.x * 6.28318530718;
                float ripple = sin(theta * 2.0 + band * 5.2 + _Time.y * 1.17 + _Seed);
                float bend = sin(theta * 3.0 - band * 6.3 + _Time.y * 2.14 + _Seed * 2.3);
                float shear = (_Spin.y - _Spin.x) * (band - 0.5)
                            * (0.62 + 0.38 * sin(_Time.y * 1.47 + _Seed + band * 1.9));
                o.uv = float4(v.uv, shear, 0.061 * ripple + 0.037 * bend);
                o.normalWS.w = 1.0;
                if (_Ring < 0.5)
                {   // lean (eased in with the height: the foot stays put) and a slow serpentine sway that grows with the height
                    float t = _Time.y * _Sway.y + _Seed;
                    float2 swayPhase = float2(t * 1.3 + h * 3.1, t * 1.07 + h * 2.6 + 1.7);
                    float2 swaySin, swayCos;
                    sincos(swayPhase, swaySin, swayCos);
                    float2 sway = float2(swaySin.x, swayCos.y);
                    p.xz += _Lean.xz * (h * h) + _Sway.x * h * sway;
                    // A lumpy outline that twists round with the spin.
                    float2 rad = v.positionOS.xz; // devil root is never turned or scaled
                    float tw = _Time.y * _Wobble.y;
                    float2 phase = float2(theta * 3.0 + h * 5.0 - tw * 2.0 + _Seed,
                                          theta * 2.0 - h * 7.0 + tw * 1.3 + _Seed * 2.3);
                    float2 bulgeSin, bulgeCos;
                    sincos(phase, bulgeSin, bulgeCos);
                    float bulge = dot(bulgeSin, float2(0.55, 0.45));
                    float k = _Wobble.x * (0.35 + 0.65 * h);
                    p.xz += rad * (k * bulge);

                    // The silhouette can move by half a radius as the funnel
                    // leans and flares. Its original radial normal leaves a dark
                    // razor edge at the moving tangent. Differentiate the two
                    // offsets above once per vertex and interpolate a signed
                    // facing factor in normalWS.w. No per-fragment gradients.
                    float stretch = 1.0 + k * bulge;
                    float dTheta = k * dot(bulgeCos, float2(1.65, 0.9));
                    float dH = k * dot(bulgeCos, float2(2.75, -3.15)) + _Wobble.x * 0.65 * bulge;
                    float2 axis = normalize(rad);
                    float2 outward = axis * stretch + float2(axis.y, -axis.x) * dTheta;
                    float2 swayDH = float2(3.1 * swayCos.x, -2.6 * swaySin.y);
                    float2 slope = 2.0 * h * _Lean.xz + _Sway.x * (sway + h * swayDH) + rad * dH;
                    float taper = -v.normalOS.y / max(0.001, length(v.normalOS.xz));
                    slope = slope / max(0.1, _Height) + axis * (taper * stretch);
                    float3 wall = normalize(float3(outward.x, -dot(outward, slope), outward.y));
                    float3 eye = GetWorldSpaceNormalizeViewDir(p);
                    o.normalWS.w = dot(wall, eye) / max(0.2, length(eye.xz));
                }
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS.xyz = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float a = i.uv.x;                  // around (0..1, whole turns)
                float h = i.uv.y;                  // up the funnel (0 foot .. 1 top); ring: 0 inner .. 1 outer
                float t = _Time.y;
                // A rigid angular flow carries the streaks upward. Wrap only
                // uniform phases. The local height derivative never contains
                // elapsed time, so implicit texture filtering remains stable.
                float spin = lerp(_Spin.x, _Spin.y, 0.43);
                float winding = round(_Twist);
                float shear = i.uv.z;
                float wave = i.uv.w;
                float u = a + frac(t * spin + _Seed * 0.37) + shear;
                float v = h * _StreakRep - u * winding - frac(t * _Rise + _Seed * 0.11) + wave;
                float u2 = a * 2.0 + frac(t * (2.12 * spin) + _Seed * 0.71) + shear * 1.65;
                float v2 = h * (_StreakRep * 1.86) - u2 * winding
                         - frac(t * (_Rise * 1.69) + _Seed * 0.29) - wave * 0.57;
                float2 cloud = float2(a + frac(t * (spin * 0.83) + _Seed * 0.15) + shear * 0.65,
                    h * 1.15 - frac(t * (_Rise * 0.34) + _Seed * 0.67) + wave * 0.64);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(u,v)).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(u2,v2)).r;
                half blob = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, cloud).g;
                // Thin separated wisps over a translucent core. Keep the wide
                // cloud modulation even when the finest grains fall below a pixel.
                half filament = lerp(n1, n2, _Detail * 0.60);
                half dens = lerp(_Body, (half)1.0, smoothstep(_Cut, max((half)0.82, _Cut + (half)0.03), filament));
                dens *= lerp((half)0.35, (half)1.12, smoothstep((half)0.16, (half)0.84, blob));
                half cover;
                float3 n = normalize(i.normalWS.xyz);
                float3 vdir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                if (_Ring < 0.5)
                {
                    half foot = (half)smoothstep(0.0, _Foot, h);
                    half top = (half)(1.0 - smoothstep(1.0 - _Top, 1.0, h));
                    // the silhouette (the wall seen edge-on) fades: no hard outline. Measured on the wall's horizontal normal against the view,
                    // as a share of the most the camera's pitch allows (the RTS camera looks 55 deg down: front and back walls stay whole)
                    float3 nh = normalize(float3(n.x, 0.0, n.z) + 1e-5);
                    half side = (half)(abs(dot(nh, vdir)) / max(0.2, sqrt(saturate(1.0 - vdir.y * vdir.y))));
                    side = min(side, (half)(2.0 * i.normalWS.w * i.normalWS.w));
                    half edge = (half)smoothstep(0.0, _Edge, side * (0.55 + 0.9 * n2));   // broken up by the streaks: no clean cone line
                    cover = dens * foot * top * edge;
                }
                else
                {   // ground swirl: soft annulus, denser near the foot
                    half inner = (half)smoothstep(0.0, 0.25, h);
                    half outer = (half)(1.0 - smoothstep(0.35, 1.0, h));
                    cover = dens * inner * outer;
                }
                // soft against the ground and anything standing in it
                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
                if (_SoftFade > 0.0)
                {
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    float fragEye = -TransformWorldToView(i.positionWS).z;
                    cover *= (half)saturate((sceneEye - fragEye) / _SoftFade);
                }
                cover = saturate(cover * _Alpha * _Strength);
                // light: sun with wrap + a soft shadow on the side away from it, sky ambient; never glows at night
                Light L = GetMainLight();
                float3 ln = n; ln.y = _Ring > 0.5 ? 1.0 : ln.y * 0.5 + 0.25;
                ln = normalize(ln);
                half ndlRaw = dot(ln, L.direction);
                half ndl = saturate((ndlRaw + _Wrap) / (1.0 + _Wrap));
                ndl *= lerp((half)1.0, (half)smoothstep(-0.6, 0.6, ndlRaw), _Shade);
                half3 light = L.color * ndl + SampleSH(half3(0, 1, 0)) * 1.1;
                half3 albedo = _Color.rgb * (0.91 + 0.24 * n1);
                half3 rgb = albedo * light;
                half fogFactor = InitializeInputDataFog(float4(i.positionWS, 1.0), 0.0);
                half fogVis = MixFog(half3(1.0, 1.0, 1.0), fogFactor).r - MixFog(half3(0.0, 0.0, 0.0), fogFactor).r;
                return half4(rgb * cover * fogVis + unity_FogColor.rgb * ((1.0 - fogVis) * cover), cover);
            }
        ENDHLSL
        Pass
        {
            Name "DustDevilBack"
            Tags { "LightMode"="SRPDefaultUnlit" }   // the far wall first (URP draws this pass before UniversalForward)
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
        Pass
        {
            Name "DustDevilFront"
            Tags { "LightMode"="UniversalForward" }   // then the near wall over it: no order-dependent bands
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
