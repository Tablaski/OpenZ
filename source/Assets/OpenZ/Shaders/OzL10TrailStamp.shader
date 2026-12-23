                                                                                                                               
                                                                                                                                         
                                                                                                                                             
                                                                                                                                        
                                                                          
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
