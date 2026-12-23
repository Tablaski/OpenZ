Shader "OpenZ/FrontierSky"
{
    Properties
    {
        _Skydome ("Zenith", Color)=(.18,.32,.61,1)
        _SkyLow ("Horizon", Color)=(.7,.76,.9,1)
        _Twilight ("Sunrise", Float)=0
        _Evening ("Night", Float)=0
        _Squall ("Spindrift", Range(0,1))=0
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
                half _Twilight, _Evening, _Scene, _Squall;
            CBUFFER_END
            TEXTURE2D(_Cloud); SAMPLER(sampler_Cloud);
            struct V { float4 positionCS:SV_POSITION; float3 ray:TEXCOORD0; };
            V VS(float4 p:POSITION)
            {
                V i;i.positionCS=TransformObjectToHClip(p.xyz);i.ray=p.xyz;return i;
            }
            float ash(float2 p){return saturate(SAMPLE_TEXTURE2D(_Cloud,sampler_Cloud,p).r);}
            // Remove whole turns before mip selection too. An implicit derivative
            // across the atan2 cut otherwise selects the coarsest mip for one quad.
            float ribbonsAt(float2 p)
            {
                float2 dx=ddx(p), dy=ddy(p);
                dx.x-=round(dx.x);
                dy.x-=round(dy.x);
                return saturate(SAMPLE_TEXTURE2D_GRAD(_Cloud,sampler_Cloud,p,dx,dy).r);
            }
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
                float cover=smoothstep(.664,1.161,body)*smoothstep(.0,.13,y);
                float warm=saturate((.27-y)*4);
                half3 cloud=lerp(half3(.94,.93,.91),half3(.06,.046,.128),_Evening);
                cloud+=warm*half3(.275,.059,.011)*max(_Evening,_Twilight);
                cloud*=.84+.32*detail;
                if (_Scene>18.5)
                {
                    float veil=saturate(.91-.38*s+.36*ash(coarse*.84));
                    cloud=lerp(cloud,half3(.183,.215,.263),.311);
                    cloud*=lerp(1.,.51,_Evening);
                    cover=saturate(cover*.69+veil*.39*smoothstep(.001,.117,y));
                }
                if (_Scene<12.5)
                {
                    float angle=atan2(d.z,d.x);
                    float curtain=.233+.128*sin(angle*4+_Time.y*.053)+.045*sin(angle*11+_Time.y*.096);
                    float k=abs(y-curtain);
                    // Both scales must tile over a full turn. Keep movement,
                    // colour, elevation profile and cloud shading continuous.
                    float turn=angle/6.28318530718;
                    float2 trails=float2(_Time.y*.009+sin(y*4.)*.044,y*.127);
                    half wave=ribbonsAt(float2(2.*turn,0)+trails*.41+warp*.028);
                    half rays=.35+.44*wave+.33*ribbonsAt(float2(9.*turn,0)+trails*1.72);
                    float ribbons=exp(-k*k*53.1)*(.317+.689*wave)+.49*exp(-k*24.4);
                    half3 hue=lerp(half3(.014,.389,.326),half3(.063,.071,.26),smoothstep(.0,.189,y-curtain));
                    sky+=ribbons*hue*max(.028,rays*rays)*smoothstep(.001,.117,d.y)*_Evening*(abs(_Scene-11)<.25?1.12:.324);
                    cover*=1-.76*_Evening;
                    // A radial star field must fade at the horizon. Thresholding
                    // the cloud art after clamping the elevation stretched its
                    // hot pixels into long, bent streaks behind the ice.
                    float2 pt=d.xz/(1.+abs(d.y))*57.;
                    float2 cell=floor(pt);
                    float3 h=frac(float3(cell.xyx)*float3(.1031,.1030,.0973));
                    h+=dot(h,h.yzx+33.33);
                    h=frac((h.xxy+h.yzz)*h.zyx);
                    float2 rel=frac(pt)-.17-.66*h.xy;
                    float len=max(.013,length(fwidth(pt))*.43);
                    float size=.016+.019*h.x;
                    float spark=exp2(-dot(rel,rel)/(len*len+size*size));
                    float area=size*size/(size*size+len*len);
                    sky+=half3(.32,.43,.48)*spark*area*smoothstep(.62,.95,h.z)
                         *smoothstep(.064,.31,d.y)*_Evening;
                }
                sky=lerp(sky,cloud,cover*(.62+.13*detail));
                sky=lerp(sky,lerp(_SkyLow.rgb,cloud,smoothstep(.03,.46,y)*(.58+.23*detail)),_Squall*.966);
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

