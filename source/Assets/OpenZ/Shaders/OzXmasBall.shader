// OpenZ (GPL-3.0) - version 1.6, kit xmas16_trees: the ornament balls on the pines of a snow level on the Christmas days.
// One small ball mesh with a brass cap, drawn for every ball of every tree in one instanced call (View/OzXmas.cs,
// Graphics.RenderMeshInstanced; the instance matrix carries the place and the size, _XmasCol the colour). Lit by the scene's own
// light like every other object: the main light with its shadow, the lamps, the sky's ambient (URP's Blinn-Phong: one small
// highlight from the light itself). NO emission, NO rim, NO sky reflection: a ball cannot glow at night. No ShadowCaster pass.
Shader "OpenZ/XmasBall"
{
    Properties
    {
        _CapColor ("Cap colour (linear brass)", Color) = (0.55, 0.42, 0.17, 1)
        _Smoothness ("Smoothness of the highlight", Range(0,1)) = 0.62
        _Spec ("Highlight strength", Range(0,1)) = 0.30
        _Ambient ("Ambient share (the pines' own boost is 1.25)", Range(0.5,2)) = 1.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _CapColor;
            half _Smoothness;
            half _Spec;
            half _Ambient;
        CBUFFER_END
        #include "OzXmas.hlsl"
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
            #define _SPECULAR_COLOR
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 col : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                float4 c = UNITY_ACCESS_INSTANCED_PROP(OzXmasProps, _XmasCol);
                o.col = half4(lerp(c.rgb, _CapColor.rgb, saturate(i.uv.x)), i.uv.x);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 P = i.positionWS;
                half3 N = NormalizeNormalPerPixel(i.normalWS);
                SurfaceData s = (SurfaceData)0;
                s.albedo = i.col.rgb; s.alpha = 1; s.metallic = 0; s.occlusion = 1; s.normalTS = half3(0, 0, 1);
                s.specular = _Spec.xxx; s.smoothness = _Smoothness;
                InputData d = (InputData)0;
                d.positionWS = P; d.positionCS = i.positionCS;
                d.normalWS = N;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(P);
                d.shadowCoord = TransformWorldToShadowCoord(P);
                d.fogCoord = 0; d.bakedGI = SampleSH(N) * _Ambient;
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentBlinnPhong(d, s);
                c.rgb = MixFog(c.rgb, ComputeFogFactor(TransformWorldToHClip(P).z));
                return half4(c.rgb, 1);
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
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes i) { Varyings o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes i) { Varyings o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
