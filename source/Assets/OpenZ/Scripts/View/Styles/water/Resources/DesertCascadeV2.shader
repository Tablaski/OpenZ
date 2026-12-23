Shader "OpenZ/DesertCascadeV2"
{
    Properties
    {
        _SpringAimV2("Plunge shift, world XZ", Vector)=(0,0,0,0)
        _FlowKind("Fall, veil, foot, source, spray",Float)=0
        _BaseMap("Original kit flow control",2D)="white"{}
        [HDR]_EmissionColor("Night response",Color)=(0,0,0,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Spring"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Flow
            #pragma fragment Foam
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _EmissionColor;
                float4 _SpringAimV2;
                float _FlowKind;
            CBUFFER_END

            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 tint : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            float Hash2(float2 p)
            {
                float3 v=frac(float3(p.xyx)*float3(.0917,.1137,.0983));
                v+=dot(v,v.yzx+19.81);
                return frac((v.x+v.z)*v.y);
            }
            float Field(float2 p)
            {
                float2 h=floor(p), d=frac(p);
                d=d*d*(3.-2.*d);
                return lerp(lerp(Hash2(h),Hash2(h+float2(1,0)),d.x),
                            lerp(Hash2(h+float2(0,1)),Hash2(h+1.),d.x),d.y);
            }
            Varyings Flow(Input a)
            {
                Varyings o;
                float t=_Time.y;
                float3 p=TransformObjectToWorld(a.vertex.xyz);
                o.uv=a.uv;
                o.tint=a.color;
                o.normal=float3(0,1,0);
                if(_FlowKind>3.5)
                {
                    bool head=a.color.a<.2;
                    bool haze=a.color.a>.72;
                    float seed=a.color.r, turn=6.283185*a.color.g;
                    float speed=haze?.58:head?2.16:1.55;
                    float age=frac(t*speed*(.82+.37*a.color.b)+seed);
                    float radius=(.18+age*(.54+a.color.b*.82))*(head?.53:1.);
                    float lift=haze?1.75*age : 4.*age*(1.-age)*(.21+.83*seed)*(head?.47:1.);
                    p+=float3(cos(turn)*radius,lift,sin(turn)*radius);
                    float scale=(haze?.57+1.11*age:.024+.046*a.color.b)*(head?.79:1.);
                    float2 xy=(a.uv-.5)*scale;
                    xy.y*=haze?.92:1.27+.54*seed;
                    p+=UNITY_MATRIX_V[0].xyz*xy.x+UNITY_MATRIX_V[1].xyz*xy.y;
                    o.tint.r=smoothstep(.0,.08,age)*(1.-smoothstep(.42,.99,age));
                }
                else
                {
                    float3 n=TransformObjectToWorldNormal(a.normal);
                    o.normal=n;
                    if(_FlowKind<1.5)
                    {
                        float v=a.uv.y;
                        float fall=smoothstep(.15,1.95,v);
                        float reach=saturate((v-1.42)/6.43);
                        // Match the old densely tessellated chute to its new ledges.
                    // Converge smoothly with the original pool, lip and splash.
                    p.xz+=_SpringAimV2.xy*reach*reach;
                    if(_SpringAimV2.z>.5)
                    {
                        float drop=saturate((3.336-p.y)/3.467);
                        float z=-7.8-4.969*sqrt(drop);
                        p.z=lerp(p.z,z,.95*smoothstep(.22,1.45,v));
                    }
                        float2 crossbank=float2(-n.z,n.x);
                        float2 side=crossbank*rsqrt(max(.05,dot(crossbank,crossbank)));
                        float shiver=(.035*sin(4.7*v-t*9.1)+.022*sin(v*11.-15.*t)) * fall;
                        float edge=(a.uv.x-.5)*(.045*sin(v*5.2-t*4.3)+.037*sin(v*11.4-t*7.9));
                        float fluff=(a.uv.x-.5)*(.22+.39*smoothstep(3.,7.8,v))*fall;
                        p.xz+=side*(shiver+edge+fluff);
                        if(_FlowKind>.5)
                        {
                            p.xz+=side*((a.uv.x-.5)*(.13+.32*fall)+.028*sin(2.3*v-t*3.2));
                            p+=n*(.017+fall*(.091+.046*sin(v*3.7-t*1.9)));
                        }
                    }
                }
                o.world=p;
                o.positionCS=TransformWorldToHClip(p);
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Foam(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float t=_Time.y;
                float3 n=normalize(i.normal);
                if(!front && _FlowKind<1.5)n=-n;
                Light L=GetMainLight(TransformWorldToShadowCoord(i.world));
                half shadow=lerp(.42h,1.h,L.shadowAttenuation);
                half wrap=saturate(.49h+.51h*dot(n,L.direction));
                half3 lighting=SampleSH(n)*1.03h + L.color*((.26h+.49h*wrap)*shadow*L.distanceAttenuation);
                // Diffuse sand bounce, without turning blue during night mode.
                half daylight=saturate(dot(L.color,half3(.24h,.68h,.08h))*.65h);
                lighting+=half3(.096h,.105h,.138h)*(1.h-daylight);
                lighting=min(lighting,half3(1.33h,1.29h,1.24h));
                float a=0;
                half3 baseTone=half3(.26h,.205h,.142h);
                half3 foamTone=half3(.91h,.837h,.706h);
                half3 color;
                if(_FlowKind>3.5)
                {
                    float2 q=i.uv*2.-1.;
                    float k=saturate(1.-dot(q,q));
                    float haze=step(.73,i.tint.a);
                    a=i.tint.r*k*lerp(.89,.195*k,haze);
                    color=lerp(half3(1.27h,1.16h,.94h),foamTone,haze);
                }
                else if(_FlowKind>2.5)
                {
                    // The small pool in the fracture above the lip.
                    float2 uv=i.world.xz;
                    float s=Field(uv*float2(4.4,8.2)+float2(.73,.97)*t);
                    float r=Field(uv*float2(8.7,2.1)-float2(.82,.57)*t);
                    color=lerp(baseTone,foamTone,smoothstep(.55,.95,s*.52+r*.48)*.55);
                    a=.77;
                }
                else if(_FlowKind>1.5)
                {
                    // The baked contact ring clips to the receiving pool.
                    float b=Field(float2(i.uv.x*14.+t*.81, i.uv.y*8.-t*3.3));
                    float r=Field(float2(i.world.x*7.4-t*1.09,i.world.z*8.6+t*1.04));
                    float fleck=smoothstep(.28,.70,b*.67+.33*r);
                    color=lerp(baseTone,foamTone,.44+.56*fleck);
                    float curl=.5+.5*cos(23.*i.uv.y+2.7*(r-.5)-5.8*t);
                    float pulse=smoothstep(.72,.99,curl)*(.51+.49*fleck);
                    float core=1.-smoothstep(.15,.55,i.uv.y);
                    color=lerp(color,foamTone,.78*pulse);
                    a=i.tint.a*(.21+.32*fleck+.39*pulse+.26*core);
                }
                else
                {
                    // The V spacing of the actual mesh already accelerates
                    // downhill. Two drifting currents shred the edge into
                    // strands while larger parcels alternate silt and foam.
                    bool veil=_FlowKind>.5;
                    float phase=veil?2.64:0.;
                    float y=i.uv.y;
                    float x=i.uv.x;
                    float flank=abs(x-.5)*2.;
                    float fall=smoothstep(.4,2.6,y);
                    float slide=y-(veil?2.68:2.32)*t+phase;
                    float wind=Field(float2(2.73*x+phase,slide*1.17));
                    float wavelet=Field(float2(2.4*x+wind*1.12,slide*6.9+t*.73));
                    float u=x+.083*(wind-.5)+.016*sin(y*6.1+phase-4.1*t)+.079*(wavelet-.5)*fall;
                    float broad=Field(float2(4.7*u+phase,2.95*slide+1.36*wavelet));
                    float fine=Field(float2(13.7*u+6.84,slide*6.68+t*.71));
                    float streak=Field(float2(31.*u-2.11,13.8*slide-t*.3));
                    float bevel=Field(float2(6.7*u,y*1.38+t*.68));
                    float spray=.39*fine+.21*streak+.40*broad;
                    float foam=smoothstep(.461,.742,spray+.09*i.tint.r);
                    float pearls=smoothstep(.66,.93,streak+.13*fine);
                    float rim=lerp(.99,.88,fall) + .21*(wind-.48) + .11*(fine-.48);
                    float edge=1.-smoothstep(rim-.19,rim+.04,flank);
                    float lace=smoothstep(.19,.59,spray+.22*(bevel-.58));
                    float boil=saturate(i.tint.r-.08)*.71;
                    float white=saturate(.14+.07*fine + foam*.54 + pearls*.27 + boil*spray + wavelet*.13);
                    white = saturate(white+.19*smoothstep(4.,8.,y));
                    half3 stream=lerp(half3(.147h,.168h,.151h),half3(.361h,.342h,.274h),wind);
                    color=lerp(stream,foamTone,white);
                    if(veil)
                    {
                        float glimmer=smoothstep(.54,.79,spray+.22*flank);
                        a=(.025+.58*glimmer)*edge*fall*lerp(.24,1.,flank);
                        color=foamTone*(.78+.22*fine);
                    }
                    else
                    {
                        a=edge*lerp(.28,.91,lace)*(.91+.09*fine);
                        a=lerp(a,edge*.89,boil);
                    }
                    a*=i.tint.a*smoothstep(-.15,.22,i.world.y+.18*(fine-.5));
                }
                return half4(MixFog(color*lighting,i.fog),saturate(a));
            }
            ENDHLSL
        }
    }
}
