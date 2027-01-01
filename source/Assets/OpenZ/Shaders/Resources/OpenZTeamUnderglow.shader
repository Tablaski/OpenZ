Shader "OpenZ/TeamUnderglow"
{
    Properties
    {
        _GlowTint ("Linear team hue and gain", Vector) = (1, 0, 0, 0.28)
        _GlowShape ("Half width, half length, corner radius, reach", Vector) = (1.66, 2.4, 0.95, 1.4)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-19" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ColorMask RGB
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options forcemaxcount:128
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            UNITY_INSTANCING_BUFFER_START(TeamGlow)
                UNITY_DEFINE_INSTANCED_PROP(float4, _GlowTint)
                UNITY_DEFINE_INSTANCED_PROP(float4, _GlowShape)
            UNITY_INSTANCING_BUFFER_END(TeamGlow)

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                nointerpolation float3 origin : TEXCOORD0;
                nointerpolation float2 axis : TEXCOORD1;
                nointerpolation float4 tint : TEXCOORD2;
                nointerpolation float4 shape : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.origin = TransformObjectToWorld(float3(0, 0, 0));
                output.axis = TransformObjectToWorldDir(float3(1, 0, 0)).xz;
                output.tint = UNITY_ACCESS_INSTANCED_PROP(TeamGlow, _GlowTint);
                output.shape = UNITY_ACCESS_INSTANCED_PROP(TeamGlow, _GlowShape);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                float depth = raw;
                bool sky = raw <= 1e-6;
                #else
                float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, raw);
                bool sky = raw >= 1.0 - 1e-6;
                #endif
                float3 ground = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 face = cross(ddy(ground), ddx(ground));
                float upward = abs(face.y) * rsqrt(max(dot(face, face), 1e-12));
                if (sky) return 0;

                float3 p = ground - input.origin;
                float2 footprint = float2(dot(p.xz, input.axis), dot(p.xz, float2(-input.axis.y, input.axis.x)));
                float corner = min(input.shape.z, min(input.shape.x, input.shape.y));
                float2 q = abs(footprint) - input.shape.xy + corner;
                float distance = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - corner;
                float edge = 1.0 - smoothstep(-0.15, input.shape.w, distance);
                float groundMask = smoothstep(0.45, 0.85, upward) * (1.0 - smoothstep(0.35, 0.8, abs(p.y)));
                float3 hue = lerp(input.tint.rgb, 1.0, 0.15 * edge);
                return half4(hue * (input.tint.a * edge * edge * groundMask), 0);
            }
            ENDHLSL
        }
    }
}
