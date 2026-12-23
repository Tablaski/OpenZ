Shader "OpenZ/DesertBrushV2"
{
    Properties
    {
        [NoScaleOffset] _BendV2("Per-root offsets",2D)="black"{}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "../DesertVisibility.hlsl"
        TEXTURE2D(_BendV2);
        struct Input
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float4 root : TEXCOORD1;
        };
        struct Varyings
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
            half3 color : TEXCOORD2;
            half fog : TEXCOORD3;
            float fade : TEXCOORD4;
        };
        void Bend(in Input a, out float3 w, out float3 n)
        {
            w=TransformObjectToWorld(a.positionOS.xyz);
            n=TransformObjectToWorldNormal(a.normalOS);
            int i=(int)round(a.root.x);
            if(i==0 || a.root.y<=0.) return;
            float2 offset=(LOAD_TEXTURE2D(_BendV2,int2(i&127,i>>7)).rg*255.-128.)/115.;
            // Bend continuously from the planted foot. Limit the displacement
            // under the heaviest body and keep leaf lengths approximately intact.
            float h=a.root.y;
            float sway=1.+.085*sin((float)i*1.429 + h*4.8);
            float2 tilt=offset*sway*(.37+.63*smoothstep(.04,.61,h));
            float norm=rsqrt(1.+dot(tilt,tilt));
            w.xz+=tilt*h*norm;
            w.y-=h*(1.-norm);
            n=normalize(n+float3(tilt.x*n.y,-dot(n.xz,tilt),tilt.y*n.y));
        }
        Varyings Vert(Input a)
        {
            Varyings o;
            float3 n;
            Bend(a,o.world,n);
            o.clipPos=TransformWorldToHClip(o.world);
            o.normal=n;
            o.color=SRGBToLinear(a.color.rgb);
            o.fog=ComputeFogFactor(o.clipPos.z);
            float3 baseOS=float3(a.root.z,a.positionOS.y-a.root.y,a.root.w);
            o.fade=OZDesertFade(TransformObjectToWorld(baseOS));
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Foliage"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Paint
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            half4 Paint(Varyings i) : SV_Target
            {
                OZDesertClip(i.clipPos,i.fade);
                half3 n=normalize(i.normal);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half nl=dot(n,sun.direction);
                half wrap=saturate((nl+.53h)/1.53h);
                half direct=saturate(nl)*.56h+.44h*wrap;
                half3 lit=SampleSH(n)*1.07h+sun.color*(direct*sun.shadowAttenuation*sun.distanceAttenuation);
            #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalWS=n;
                inputData.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clipPos);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light a=GetAdditionalLight(lightIndex,i.world);
                    lit+=a.color*(a.distanceAttenuation*a.shadowAttenuation*saturate((dot(n,a.direction)+.36h)/1.36h));
                LIGHT_LOOP_END
            #endif
                return half4(MixFog(lit*i.color,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Shade
            #pragma fragment Empty
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            float4 Shade(Input a) : SV_POSITION
            {
                float3 w,n;
                Bend(a,w,n);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 l=normalize(_LightPosition-w);
                #else
                    float3 l=_LightDirection;
                #endif
                float4 p=TransformWorldToHClip(ApplyShadowBias(w,n,l));
                #if UNITY_REVERSED_Z
                    p.z=min(p.z,UNITY_NEAR_CLIP_VALUE*p.w);
                #else
                    p.z=max(p.z,UNITY_NEAR_CLIP_VALUE*p.w);
                #endif
                return p;
            }
            half4 Empty() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(Varyings i) : SV_Target { OZDesertClip(i.clipPos,i.fade); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Normals(Varyings i) : SV_Target
            {
                OZDesertClip(i.clipPos,i.fade);
                float3 n=NormalizeNormalPerPixel(i.normal);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct=PackNormalOctQuadEncode(n);
                    return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
    }
}
