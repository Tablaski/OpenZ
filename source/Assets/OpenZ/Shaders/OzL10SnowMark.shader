// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit snow16_plates (30 Nov 2026): the 55-70 s mark a blast leaves on the
// snow (View/OzL10LifeR3.cs OzL10Dents.DrawNatural, pictures from View/OzSnowDents16.cs). Multiply blend: the pixel under the mark is
// multiplied by lerp(1, _Tint, alpha x _Fade), so the mark can only darken the snow a little in its own shade: no lit rim by day, no glow
// at night, and it takes the ground's light, fog and weather as they are. No branches, no early returns.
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
