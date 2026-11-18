// OpenZ (GPL-3.0) - version 1.6, kit xmas16_trees: the small warm bulbs on the pines of a snow level on the Christmas days.
// One low bulb mesh, drawn for every bulb of every tree in one instanced call (View/OzXmas.cs; the instance matrix carries the
// place and the size, _XmasCol the colour and the bulb's own phase). The bulb shows its own light: faint by day (a pale warm bead),
// on through the dusk and the night (_XmasLit, from the level's clock), breathing slowly (OzXmas.hlsl). It lights nothing round it (no real light source); its soft halo
// is OzXmasGlow.shader. The fog and the storm take it like everything else (MixFog).
Shader "OpenZ/XmasBulb"
{
    Properties
    {
        _XmasBulb ("brightness at night, by day, seconds a breath, depth of the breath (set by OzXmas)", Vector) = (2.2, 1.1, 4.0, 0.38)
        _XmasBulb2 ("x = least radius on screen, pixels of 1080 lines (set by OzXmas)", Vector) = (0.75, 0, 0, 0)
        _XmasLit ("lights on: 0 by day .. 1 at dusk and night (set by OzXmas)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _XmasBulb;
            float4 _XmasBulb2;
            float _XmasLit;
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
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 col : TEXCOORD0; half fog : TEXCOORD1; half rim : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                half dim;
                float3 P = OzXmasBulbWS(i.positionOS.xyz, _XmasBulb2.x, dim);
                o.positionCS = TransformWorldToHClip(P);
                float4 c = UNITY_ACCESS_INSTANCED_PROP(OzXmasProps, _XmasCol);
                half k = lerp((half)_XmasBulb.y, (half)_XmasBulb.x, (half)saturate(_XmasLit)) * OzXmasBlink(c.a, _XmasBulb) * dim;
                o.col = (half3)c.rgb * k;
                o.fog = ComputeFogFactor(o.positionCS.z);
                half3 N = TransformObjectToWorldNormal(i.normalOS);
                o.rim = saturate(dot(N, GetWorldSpaceNormalizeViewDir(P)));        // the glass is a little darker at its edge: a bulb, not a flat dot
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c = i.col * lerp(0.6h, 1.0h, i.rim);
                c = MixFog(c, i.fog);
                return half4(c, 1);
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
            Varyings vert(Attributes i) { Varyings o; UNITY_SETUP_INSTANCE_ID(i); half dim; o.positionCS = TransformWorldToHClip(OzXmasBulbWS(i.positionOS.xyz, _XmasBulb2.x, dim)); return o; }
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
            Varyings vert(Attributes i) { Varyings o; UNITY_SETUP_INSTANCE_ID(i); half dim; o.positionCS = TransformWorldToHClip(OzXmasBulbWS(i.positionOS.xyz, _XmasBulb2.x, dim)); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
