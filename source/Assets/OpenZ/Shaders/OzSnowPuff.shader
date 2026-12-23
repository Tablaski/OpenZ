                                                                                                                              
                                                                                                                                
                                                                                                                      
                                                                                                                                  
                                                                                                                                  
                                                                                                                      
Shader "OpenZ/SnowPuff"
{
    Properties
    {
        _SnowColor ("Snow colour (linear; the map ground's paint median sRGB 232 237 245)", Color) = (0.8070, 0.8469, 0.9131, 1)
        _ShadeColor ("Blue shade at the puff's foot (linear, x the snow colour)", Color) = (0.72, 0.80, 0.95, 1)
        _Smoothness ("Smoothness (the snow layer on objects: 0.18)", Range(0,1)) = 0.18
        [HideInInspector] _LayerCut ("Vehicle lens cut", Range(0,1)) = 0
        _DriftAmount ("Settled snow: the cap amount 0..1 (set per draw; -1 = a puff or a clump)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _SnowColor;
            half4 _ShadeColor;
            half _Smoothness;
            float _DriftAmount;
            float _LayerCut;
        CBUFFER_END
        // 30 Nov (kit snow16_caps, OzSnowCaps.Drifts): the settled snow. A drift vertex lies 3 cm under the deck; uv0.x = the cap amount
        // it comes at, uv1.xyz = the way up to its full depth. x = how far it has come (0..1). A puff / clump draw (_DriftAmount -1): 0.
        // Branch-free on purpose (helpers with early returns crashed this project's shader compiler).
        half OzDriftGrow(float2 uv)
        {
            half g = (half)saturate((_DriftAmount - uv.x) / 0.22) * (half)step(0.0, _DriftAmount);
            return g * g * (3.0 - 2.0 * g);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 drift : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half foot : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                half dg = OzDriftGrow(i.uv);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz + i.drift.xyz * dg);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);          // the inverse transpose: right under the puff's flat scale
                o.foot = lerp((half)i.uv.y, (half)saturate(dg * 1.6), (half)step(0.0, _DriftAmount));   // 0 at the foot ring .. 1 at the crown; a drift: its thin edge
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 P = i.positionWS;
                half3 N = NormalizeNormalPerPixel(i.normalWS);
                // the foot of a puff is a little blue-grey (packed snow in its own shade): it sits ON the metal, it is not a white sticker
                half3 albedo = _SnowColor.rgb * lerp(_ShadeColor.rgb, half3(1, 1, 1), smoothstep(0.0, 0.55, i.foot));
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.alpha = 1; s.metallic = 0; s.smoothness = _Smoothness; s.occlusion = 1; s.normalTS = half3(0, 0, 1);
                InputData inputData = (InputData)0;
                inputData.positionWS = P; inputData.positionCS = i.positionCS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(P);
                inputData.shadowCoord = TransformWorldToShadowCoord(P);
                inputData.fogCoord = 0; inputData.bakedGI = SampleSH(N);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentPBR(inputData, s);
                c.rgb = MixFog(c.rgb, ComputeFogFactor(TransformWorldToHClip(P).z));   // the ground's own form (OzL10Snow.shader)
                return half4(c.rgb, 1) * (1.0h-(half)_LayerCut);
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
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 drift : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes i) { Varyings o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz + i.drift.xyz * OzDriftGrow(i.uv)); return o; }
            half frag(Varyings i) : SV_Target { return i.positionCS.z; }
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 drift : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes i) { Varyings o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz + i.drift.xyz * OzDriftGrow(i.uv)); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
