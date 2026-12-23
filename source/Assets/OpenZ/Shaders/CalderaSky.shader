Shader "OpenZ/CalderaSky"
{
    Properties
    {
        _Skydome ("Zenith", Color)=(.18,.32,.61,1)
        _SkyLow ("Horizon", Color)=(.7,.76,.9,1)
        _Twilight ("Sunrise", Float)=0
        _Evening ("Night", Float)=0
        _Scene ("Region",Float)=0
        [NoScaleOffset] _Cloud ("Cloud grain",2D)="gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex VS
            #pragma fragment PS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Skydome, _SkyLow;
                half _Twilight, _Evening, _Scene;
            CBUFFER_END
            TEXTURE2D(_Cloud); SAMPLER(sampler_Cloud);
            struct V { float4 positionCS:SV_POSITION; float3 ray:TEXCOORD0; };
            V VS(float4 p:POSITION)
            {
                V i;i.positionCS=TransformObjectToHClip(p.xyz);i.ray=p.xyz;return i;
            }
            float ash(float2 p){return saturate(SAMPLE_TEXTURE2D(_Cloud,sampler_Cloud,p).r*15);}
            half4 PS(V i):SV_Target
            {
                float3 d=normalize(i.ray);
                float y=max(.001,d.y);
                half3 sky=lerp(_SkyLow.rgb,_Skydome.rgb,saturate(1-exp(-6.1*y)));
                float2 top=(d.xz/(y+.095))*.131+float2(.003,.0003)*_Time.y;
                float2 coarse=top*float2(.386,1.28);
                float s=ash(coarse*.48);
                float warp=ash(top*.38+s*.018);
                float detail=ash(top*1.07+warp*.032);
                float body=.64*warp+.25*detail+.61*s;
                float cover=smoothstep(.42,.76,body)*smoothstep(.0,.13,y);
                float warm=saturate((.27-y)*4);
                half3 cloud=lerp(half3(.94,.93,.91),half3(.06,.046,.128),_Evening);
                cloud+=warm*half3(.275,.059,.011)*max(_Evening,_Twilight);
                cloud*=.84+.32*detail;
                sky=lerp(sky,cloud,cover*(.64+.16*detail));
                half3 lightDir=normalize(GetMainLight().direction);
                float t=saturate(dot(d,lightDir));
                float core=smoothstep(.99965,.99987,t);
                sky+=(core*half3(3.1,2.52,1.59)+pow(t,68)*half3(.55,.38,.16))*(1-.82*cover)*(1-.87*_Evening);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
