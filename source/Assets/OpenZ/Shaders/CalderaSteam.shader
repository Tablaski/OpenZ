Shader "OpenZ/CalderaSteam"
{
    Properties { [NoScaleOffset] _Grain ("Drift",2D)="gray" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            Name "Air"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VS
            #pragma fragment PS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            float _CalderaNight;
            struct V { float4 positionCS:SV_POSITION; centroid float2 uv:TEXCOORD0; half4 data:TEXCOORD1; };
            V VS(float4 p:POSITION,float2 uv:TEXCOORD0,float3 size:NORMAL,half4 c:COLOR)
            {
                V o;
                float3 anchor=TransformObjectToWorld(p.xyz);
                float3 ray=_WorldSpaceCameraPos-anchor;
                float distance=length(ray);
                float3 up=UNITY_MATRIX_V[1].xyz;
                float3 side=UNITY_MATRIX_V[0].xyz;
                float3 ws=anchor+side*(uv.x-.5)*size.x+up*(uv.y-.1)*size.y;
                o.positionCS=TransformWorldToHClip(ws);
                o.uv=uv;
                float vertical=saturate(ray.y/max(.1,distance));
                o.data=half4(c.r,c.g,c.b,c.a*(1-vertical*vertical)*smoothstep(4,24,distance));
                return o;
            }
            float sampleCloud(float2 p){return saturate(SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p).r*14.5);}
            half4 PS(V i):SV_Target
            {
                // At covered MSAA edges the centre can be outside the quad.
                // Keep the fractional fade in its real domain before HDR bloom.
                float2 q=saturate(i.uv);
                float seed=i.data.x;
                float stage=i.data.y;
                float t=_Time.y*(.065+.034*seed);
                float y=q.y;
                float x=q.x-.5;
                float k=saturate(.5+.5*sin(seed*24+1.9*t));
                if (stage>.89)
                {
                    float d=x*x*5+(y-.32)*(y-.32)*2.1;
                    float a=pow(saturate(1-d),3)*(1-smoothstep(.15,.55,abs(y-.58)));
                    return half4(half3(.66,.068,.001)*i.data.w*a*(.67+.33*k),0);
                }
                float2 p=q*float2(.35,.34)+float2(seed*1.67-t*.17,seed*6.37-t);
                float r=sampleCloud(p*.455);
                float s=sampleCloud(p*.854+r*.026);
                float v=sampleCloud(p*1.491+s*.047-r*.02-.39*t);
                float plume=(r*.55+s*.34+v*.266);
                float centre=x-(y*y)*.285-.068*y*sin(q.y*4+t*3.1+seed*3)-.067*y*(r-s);
                float taper=abs(centre)/(.062+.34*y);
                float a=saturate(1-taper*taper)*smoothstep(0,.15,y)*pow(saturate(1-y),1.48);
                a*=smoothstep(.143,.73,plume+.08-.217*taper);
                a*=i.data.w*(.76+.24*k);
                half3 col=stage<.235?lerp(half3(1.47,1.53,1.51),half3(.235,.287,.362),_CalderaNight):stage>.61?lerp(half3(.724,.182,.047),half3(.216,.165,.234),smoothstep(.03,.41,y)):half3(.359,.179,.104);
                col*=.83+.33*s;
                return half4(col*a,a);
            }
            ENDHLSL
        }
    }
}
