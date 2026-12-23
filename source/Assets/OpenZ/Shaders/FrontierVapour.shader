Shader "OpenZ/Frontier Vapour"
{
    Properties { _Toe ("Ground contact",Float)=0
    [NoScaleOffset] _Drift ("Air",2D)="gray" {} }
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
            TEXTURE2D(_Drift); SAMPLER(sampler_Drift);
            float _OzFrontNight;
            float _Toe;
            struct V { float4 positionCS:SV_POSITION; centroid float2 uv:TEXCOORD0; half4 data:TEXCOORD1; };
            V VS(float4 p:POSITION,float2 uv:TEXCOORD0,float3 size:NORMAL,half4 c:COLOR)
            {
                V o;
                float3 anchor=TransformObjectToWorld(p.xyz);
                if(_Toe>.5)
                {
                    o.positionCS=TransformWorldToHClip(anchor);
                    o.uv=uv;o.data=c;return o;
                }
                float3 ray=_WorldSpaceCameraPos-anchor;
                float d=length(ray);
                float vertical=saturate(ray.y/max(.1,d));
                float a=c.g>.71?.50:c.g<.24?.033:.1;
                float3 ws=anchor+UNITY_MATRIX_V[0].xyz*(uv.x-.5)*size.x+UNITY_MATRIX_V[1].xyz*(uv.y-a)*size.y;
                o.positionCS=TransformWorldToHClip(ws);
                o.uv=uv;
                float weight=c.g>.30&&c.g<.5?1-.37*vertical*vertical:c.g>.71?1:1-.81*vertical*vertical;
                o.data=half4(c.r,c.g,c.b,c.a*weight*smoothstep(1.05,6,d));
                return o;
            }
            float sampleCloud(float2 p){return saturate(SAMPLE_TEXTURE2D(_Drift,sampler_Drift,p).r);}
            half4 PS(V i):SV_Target
            {
                float2 q=saturate(i.uv);
                if(_Toe>.5)
                {
                    float2 r=2*q-1;
                    float a=1.-saturate(dot(r,r));
                    return half4(0,0,.002*a,a*a*i.data.w);
                }
                float seed=i.data.x;
                float stage=i.data.y;
                float t=_Time.y*(.18+.04*seed);
                float y=q.y;
                float x=q.x-.5;
                float k=saturate(.5+.5*sin(seed*24+5.9*t));
                if(stage>.945)
                {
                    // Depth-tested wisps at different heights, no spherical smoke caps.
                    float2 xy=q*2-1;
                    float2 uv=xy*float2(.21,.26)+float2(seed*3.17+.083*t,seed*6.37-.143*t);
                    half air=sampleCloud(uv);
                    half grains=sampleCloud(uv*2.39+air*.123);
                    float2 warped=xy+float2(air-.54,grains-.47)*.42;
                    float radial=saturate(1.01-dot(warped,warped)+.32*(grains-.57));
                    half density=(.28+.67*smoothstep(.12,.87,air*.66+grains*.47))*radial*radial;
                    half opacity=density*i.data.w;
                    half3 hue=lerp(half3(.246,.161,.094),half3(.782,.917,1.08),i.data.b);
                    hue*=lerp(1.,.37,_OzFrontNight)*(.73+.42*air);
                    return half4(hue*opacity,opacity);
                }
                if(stage>.71)
                {
                    float d=x*x*5+(y-.5)*(y-.5)*5;
                    float a=pow(saturate(1-d),3)/(1+11*d);
                    return half4(half3(.98,.255,.035)*i.data.w*a*(.55+.45*k)*(.18+.82*_OzFrontNight),0);
                }
                bool fire=stage>.29&&stage<.5;
                float2 p=q*float2(.35,.34)+float2(seed*1.67-t*.17,seed*6.37-t*(fire?4:.3));
                float r=sampleCloud(p*.455);
                float s=sampleCloud(p*.854+r*.026);
                float v=sampleCloud(p*1.491+s*.047-r*.02-.39*t);
                float plume=(r*.49+s*.32+v*.266);
                float centre=x-(y*y)*.285-.068*y*sin(q.y*4+t*3.1+seed*3)-.067*y*(r-s);
                if(fire)
                {
                    centre+=.18*(v-r)*y+.06*sin(t*16.41+y*10.88+seed*3.71)*y;
                    float shape=saturate(1-abs(centre)/max(.088,.355-.22*y+.114*(s-v)));
                    float fuel=shape*(1-y)*.91+plume*.69-.463+.154*(v-s);
                    float a=smoothstep(.03,.39,fuel)*smoothstep(0,.1,y)*(1-smoothstep(.62,.95,y));
                    return half4(lerp(half3(2,.25,.006),half3(3.75,2,.29),saturate(fuel*1.66))*a,a*.82);
                }
                float taper=abs(centre)/(.216+.248*y+.17*(r-.5));
                float a=saturate(1-taper*taper)*smoothstep(.067,.397,y+.087*(v-.5))*pow(saturate(1-y),1.48);
                a*=smoothstep(.143,.73,plume+.08-.217*taper);
                a*=i.data.w*(stage<.24?.343:.62+.23*k)*smoothstep(0,.12,min(q.x,1-q.x));
                half3 col=stage<.24?lerp(half3(1.37,1.31,1.22),half3(.235,.287,.362),_OzFrontNight):lerp(half3(.243,.16,.110),half3(.091,.087,.095),smoothstep(.0,.63,y));
                col*=.83+.33*s;
                return half4(col*a,a);
            }
            ENDHLSL
        }
    }
}
