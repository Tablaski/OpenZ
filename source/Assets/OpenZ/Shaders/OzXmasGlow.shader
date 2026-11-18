// OpenZ (GPL-3.0) - version 1.6, kit xmas16_trees: the soft halo round each Christmas bulb ("bloom lights", subtle).
// One card per bulb, all in one instanced call with the bulbs' own matrices and colours (View/OzXmas.cs). The vertex shader opens
// the card toward the camera round the bulb's centre: its radius is a few bulb radii, never under a pixel and a half on screen
// (a far tree keeps small steady points instead of flicker; the light it gives is kept, so far halos are fainter, not bigger),
// and it is drawn a little toward the camera so the needles round the bulb do not cut it. Additive, depth tested, no depth
// write: a bulb behind the tree has no halo. Faint by day, on through the dusk and the night (_XmasLit, from the level's clock),
// breathing with its bulb (OzXmas.hlsl). A tight warm core and a wide faint skirt: the snow round a bulb takes a little of its light.
// The fog and the storm take it (the fog's own share). No texture.
Shader "OpenZ/XmasGlow"
{
    Properties
    {
        _XmasBulb ("the bulb's numbers (z = seconds a breath, w = depth; set by OzXmas)", Vector) = (2.2, 1.1, 4.0, 0.38)
        _XmasGlow ("halo: brightness at night, by day, radius in bulb radii, least radius in pixels of 1080 lines", Vector) = (0.70, 0.05, 6.5, 1.6)
        _XmasLit ("lights on: 0 by day .. 1 at dusk and night (set by OzXmas)", Range(0,1)) = 0
        _XmasGlow2 ("halo: drawn toward the camera by this many bulb radii", Vector) = (2.5, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "Glow"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _XmasBulb;
                float4 _XmasGlow;
                float4 _XmasGlow2;
                float _XmasLit;
            CBUFFER_END
            #include "OzXmas.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 col : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                float4x4 M = UNITY_MATRIX_M;
                float3 centreWS = float3(M._m03, M._m13, M._m23);
                float bulbR = length(float3(M._m00, M._m10, M._m20));                       // the instance's size = the bulb's radius (m)
                float3 v = TransformWorldToView(centreWS);
                float dist = max(-v.z, 0.01);
                // metres a pixel at the bulb (a 1080-line frame's pixel, so the look is the same at every resolution)
                float mpp = unity_OrthoParams.w > 0.5 ? 2.0 * unity_OrthoParams.y / 1080.0 : dist * 2.0 / (abs(UNITY_MATRIX_P._m11) * 1080.0);
                float R = bulbR * _XmasGlow.z;
                float R2 = max(R, _XmasGlow.w * mpp);
                float keep = clamp((R * R) / (R2 * R2), 0.2, 1.0);                           // the same light on a wider card
                v.xy += i.uv * R2;
                v.z += min(bulbR * _XmasGlow2.x, dist * 0.5);                                // toward the camera (view space looks down -z)
                o.positionCS = TransformWViewToHClip(v);
                float4 c = UNITY_ACCESS_INSTANCED_PROP(OzXmasProps, _XmasCol);
                half k = lerp((half)_XmasGlow.y, (half)_XmasGlow.x, (half)saturate(_XmasLit)) * OzXmasBlink(c.a, _XmasBulb) * (half)keep;
                k *= (half)ComputeFogIntensity(ComputeFogFactor(o.positionCS.z));            // additive light: the fog takes its share
                o.col = (half3)c.rgb * k;
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half r = (half)length(i.uv);
                half a = saturate(1.0h - r);
                half a2 = a * a;
                half g = a2 * a2 * a + 0.14h * a2;                                           // a tight core and a wide faint skirt, both falling to nothing at the card's edge
                return half4(i.col * g, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
