Shader "OpenZ/DesertSpanV2"
{
    Properties
    {
        [NoScaleOffset] _StoneGrain("Weathering",2D)="gray"{}
        _SpanV2("Part, orientation, condition",Vector)=(1,0,1,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _SpanV2;
        CBUFFER_END
        TEXTURE2D(_StoneGrain); SAMPLER(sampler_StoneGrain);
        struct Input
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
        };
        struct Varyings
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
            half3 color : TEXCOORD2;
            half fog : TEXCOORD3;
            float3 local : TEXCOORD4;
        };
        void Surface(in Input a, out float3 w, out float3 n)
        {
            w=TransformObjectToWorld(a.positionOS.xyz);
            n=TransformObjectToWorldNormal(a.normalOS);
        }
        Varyings Vert(Input a)
        {
            Varyings o;
            float3 n;
            Surface(a,o.world,n);
            o.clipPos=TransformWorldToHClip(o.world);
            o.normal=n;
            o.local=a.positionOS.xyz;
            o.color=SRGBToLinear(a.color.rgb);
            o.fog=ComputeFogFactor(o.clipPos.z);
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Crossing"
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

            float4 StoneData(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_StoneGrain, sampler_StoneGrain, uv);
            }
            // All metre measurements below are in the bridge kit's authored
            // space. Only the dash phase uses the north / east road coordinates.
            float SpanBand(float d,float radius,float aa)
            {
                return 1.-smoothstep(radius-aa,radius+aa,abs(d));
            }

            void SpanV2(float3 world,float3 local,inout half3 a,inout half3 n,inout half gloss,inout half metal)
            {
                float3 p=abs(local);
                float2 uv=local.xy+local.z*float2(.862,.557);
                float4 oxidation=StoneData(uv*.148+float2(.227,.681));
                float4 scale=StoneData(uv*.582);
                float4 sand=StoneData(uv*1.173+float2(.568,.04));
                float grain=(scale.g-.5)*.62+(sand.r-.5)*.42;
                float coarse=(oxidation.r-.5)*.61+(scale.r-.5)*.46;
                float chips=saturate(scale.b*.57+sand.a*.81+sand.b*.38);
                float abrasion=saturate(.22+grain*1.7+coarse*.56+chips*.84);
                float coat=(1.-smoothstep(.42,.82,abrasion))*(1.-.52*chips);
                float erosion=1.+.47*coarse+.47*grain-.33*chips;
                float damage=1.-_SpanV2.z;
                float aa=clamp(.65*max(fwidth(local.x),.55*fwidth(local.y)),.009,.095);
                float up=smoothstep(.35,.91,n.y);
                float bump=.012*grain+.008*coarse-.009*chips;
                half3 paint=half3(.711h,.633h,.479h);
                half3 yellow=half3(.715h,.348h,.061h);
                half3 black=half3(.034h,.028h,.024h);
                half3 oxidized=half3(.204h,.07h,.027h);
                float rust=smoothstep(.52,.82,.39+coarse+grain+.39*chips);
                if(_SpanV2.x<1.5)
                {
                    // Scuffed anti-slip panels, paired tyre sweeps, rubbed
                    // rivet crowns, broken edge paint and a sanded ramp.
                    float side=smoothstep(1.82,2.14,p.x);
                    float ramp=smoothstep(8.12,8.48,p.y);
                    float lane=SpanBand(p.x-.847,.29,.12+aa)*up;
                    float scratches=sin((local.x+.011*coarse)*108.);
                    float stile=SpanBand(p.x-1.841,.058,aa);
                    float rib=abs(frac(local.y*.610-.01)-.5);
                    float rim=smoothstep(.382,.491,rib)*(1.-ramp);
                    float crown=smoothstep(1.086,1.103,p.z)*up;
                    float contrast=saturate(.13+dot(a,half3(.29h,.48h,.23h))*1.12);
                    half3 baseTone=lerp(half3(.126h,.113h,.096h),half3(.268h,.235h,.19h),contrast);
                    half3 steel=lerp(baseTone,half3(.208h,.18h,.141h),side*.67);
                    float occlusion=lerp(.46,1.,smoothstep(.037,.240,dot(a,half3(.34h,.50h,.16h))));
                    steel*=erosion*occlusion*(1.-.12*lane+.035*lane*scratches-.22*rim);
                    steel=lerp(steel,oxidized,.62*rust);
                    float phase=frac((lerp(world.x,-world.z,_SpanV2.y)-.75)/3.+.5)-.5;
                    float dash=SpanBand(local.x,.108,aa)*SpanBand(phase,.25,aa*.34);
                    float edge=SpanBand(p.x-2.37,.074,aa);
                    float mark=saturate(dash+.61*edge)*up*coat*(.86-.43*ramp)*(1.-damage*.74);
                    steel=lerp(steel,paint*(.87+.31*grain),mark);
                    float chevron=step(.51,frac((p.y+.93*p.x)*.83+.41));
                    float tape=SpanBand(p.x-2.787,.205,aa)*smoothstep(4.72,5.08,p.y)*up;
                    steel=lerp(steel,lerp(black,yellow,chevron),tape*coat*(.76-.34*damage));
                    float buff=saturate(crown*.96+stile*.22);
                    steel=lerp(steel,half3(.40h,.335h,.231h),buff*(.86-.37*rust));
                    float soil=smoothstep(8.23,10.36,p.y+.49*coarse+.27*grain);
                    a=lerp(steel,half3(.43h,.265h,.146h)*erosion,.58*soil);
                    gloss+=.08*buff-.135*soil-.09*abrasion;
                    bump+=.012*buff-.007*rim+.004*mark;
                }
                else if(_SpanV2.x<2.5)
                {
                    // Separate iron channel, rail tops and end shoes. Local
                    // coordinates also work on the runtime detachable sections.
                    float cap=smoothstep(1.835,2.01,p.z);
                    float rub=up*(.28+.57*cap)+.11*scale.b;
                    float strip=SpanBand(p.z-1.14,.067,aa);
                    float rail=smoothstep(1.47,1.68,p.z);
                    float stripe=step(.50,frac((p.y-.77*p.z)*.74));
                    float amber=SpanBand(p.x-3.23,.32,aa)*cap*(1.-smoothstep(5.74,7.23,p.y));
                    float panel=SpanBand(p.z-1.155,.17,aa)*step(.45,frac((p.y-.98*p.z)*.97));
                    half3 iron=lerp(half3(.056h,.045h,.035h),half3(.201h,.158h,.115h),
                        saturate(rub+.14+dot(a,half3(.32h,.42h,.26h))));
                    iron*=erosion;
                    iron=lerp(iron,oxidized, .54*rust);
                    iron=lerp(iron,lerp(black,yellow,stripe),amber*coat*.84);
                    iron=lerp(iron,yellow,coat*.51*panel*(1.-rail));
                    iron=lerp(iron,paint,.54*strip*coat);
                    float2 plate=abs(p.xy-float2(3.488,7.929));
                    float2 boss=abs(plate-float2(.206,.146));
                    float bolts=SpanBand(length(boss),.055,aa);
                    float housings=SpanBand(plate.x,.34,aa)*SpanBand(plate.y,.259,aa)*up*cap;
                    float reflector=SpanBand(plate.x,.138,aa)*SpanBand(plate.y,.189,aa);
                    iron=lerp(iron,half3(.271h,.195h,.111h)*erosion,housings*.85);
                    iron=lerp(iron,yellow*(1.12-.33*abrasion),reflector*housings);
                    iron=lerp(iron,paint*.91,bolts*housings);
                    a=iron;
                    bump+=.035*bolts*housings+.018*housings+.009*panel;
                    gloss+=.148*cap-.117*rust;
                    metal+=.135*cap;
                }
                else
                {
                    // Warm sediment at the splash line, pale chipped tops and
                    // darker aggregate seams along the stone abutments.
                    float footing=1.-smoothstep(-.44,.43,world.y+.07*grain);
                    float patina=lerp(.72,1.1,saturate(dot(a,half3(.30h,.45h,.25h))*2.35));
                    float pore=smoothstep(.24,.74,sand.b+.39*scale.a);
                    float stripe=step(.50,frac((p.y+.88*p.x)*1.24));
                    float ends=smoothstep(8.18,8.40,p.y)*(1.-smoothstep(9.92,10.24,p.y))*up;
                    half3 concrete=lerp(half3(.243h,.156h,.092h),half3(.374h,.257h,.146h),up);
                    concrete*=patina*erosion*(1.-.29*footing-.22*pore);
                    a=lerp(concrete,lerp(black,yellow,stripe),ends*coat*.72);
                    bump+=.022*grain-.021*pore;
                }
                float3 dx=ddx(world),dy=ddy(world);
                float3 tx=cross(dy,n),ty=cross(n,dx);
                float det=dot(dx,tx);
                float3 heightGrad=(ddx(bump)*tx+ddy(bump)*ty)*sign(det)/max(1.e-7,abs(det));
                n=normalize((float3)n-heightGrad/max(1.,length(heightGrad)*2.65));
            }

            half4 Paint(Varyings i) : SV_Target
            {
                half3 n=normalize(i.normal);
                half3 paint=i.color;
                half gloss=.32h, metal=.16h;
                SpanV2(i.world,i.local,paint,n,gloss,metal);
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
                half3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                half3 bisector=SafeNormalize(sun.direction+eye);
                half k=pow(saturate(dot(n,bisector)),15+65*saturate(gloss));
                half3 sheen=sun.color*(k*gloss*metal*sun.shadowAttenuation*direct);
                return half4(MixFog(lit*paint+sheen,i.fog),1);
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
                Surface(a,w,n);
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
            half4 Depth() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
