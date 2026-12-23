// Additive HDR beam for LineRenderers (laser core + glow trail): colour x intensity feeds the Bloom, vertex alpha fades it,
// soft falloff across the beam width from the line UV (v = 0..1 across).
Shader "OpenZ/Beam"
{
    Properties
    {
        [HideInInspector] _SightFeather ("Soft sight bolt", Float) = 0
        [HDR] _Color ("Color", Color) = (0.3, 4, 0.6, 1)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test (8 = Always: a shot over a wall)", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _SightFeather;
            CBUFFER_END
            struct A { float4 pos : POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.col = i.col; o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float across = 1 - abs(i.uv.y * 2 - 1);
                float soft = across * across;
                // The normal sniper and tactical beams still reach both
                // endpoints. Only a scoped laser uses this tapered envelope.
                if (_SightFeather>.5)
                {
                    float tip=saturate(min(i.uv.x,1-i.uv.x)*4.0);
                    float radial=abs(2*i.uv.y-1);
                    float edge=1-smoothstep(.04,1,length(float2(1-tip,radial)));
                    soft*=edge*smoothstep(0,.88,tip);
                }
                return half4(_Color.rgb * i.col.rgb * i.col.a * soft, 0);
            }
            ENDHLSL
        }
    }
}
