                                                                                                                                       
                                                                                                                                      
                                                                                                                                          
                                                                                                         
Shader "Hidden/OpenZ/L10SnowMark"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Mark (alpha: 0 = snow untouched, 1 = snow x Tint)", 2D) = "black" {}
        _Tint ("Tint (multiplies the snow under the mark)", Color) = (0.80, 0.85, 0.94, 1)
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-15" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Mark"
            Blend DstColor Zero
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Fade;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct Vv { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            Vv vert(A i) { Vv o; o.cs = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; return o; }
            half4 frag(Vv i) : SV_Target
            {
                half a = saturate(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * _Fade);
                return half4(lerp(half3(1.0, 1.0, 1.0), _Tint.rgb, a), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
