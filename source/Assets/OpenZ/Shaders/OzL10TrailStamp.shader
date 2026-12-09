// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit l10_u3 (Unity step U3): draws the trail stamps (effects kit
// trails\L10_Trail_*) into the level's one trail picture (View/OzL10Trails.cs), effects spec section 8 "Blend": three channels, R depth,
// G packed, B bank. Pass 0 (Min): R = min(s, 0.5), G neutral, B = clear factor (a new trench clears an older bank). Pass 1 (Max): R neutral,
// G = stamp packed, B = max(s - 0.5, 0). Height (m, deep snow) = (R - 0.5) x 0.8 + B x 0.8. Vertices are (world x, world z, 0) under an
// orthographic projection of the map rectangle set by the command buffer.
Shader "Hidden/OpenZ/L10TrailStamp"
{
    Properties
    {
        [NoScaleOffset] _StampH ("Height stamp (s = 0.5 + h / 0.8)", 2D) = "gray" {}
        [NoScaleOffset] _StampP ("Packed stamp (1 = pressed hard)", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_StampH); SAMPLER(sampler_StampH);
        TEXTURE2D(_StampP); SAMPLER(sampler_StampP);
        struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
        struct Vv { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
        Vv vert(A i) { Vv o; o.cs = mul(UNITY_MATRIX_VP, float4(i.p, 1.0)); o.uv = i.uv; return o; }
        ENDHLSL
        Pass
        {
            Name "Min"
            BlendOp Min
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Vv i) : SV_Target
            {
                half s = SAMPLE_TEXTURE2D(_StampH, sampler_StampH, i.uv).r;
                return half4(min(s, (half)0.5), 1.0, saturate((s - 0.425) / 0.05), 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Max"
            BlendOp Max
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Vv i) : SV_Target
            {
                half s = SAMPLE_TEXTURE2D(_StampH, sampler_StampH, i.uv).r;
                half p = SAMPLE_TEXTURE2D(_StampP, sampler_StampP, i.uv).r;
                return half4(0.0, p, max(s - (half)0.5, (half)0.0), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
