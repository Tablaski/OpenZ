Shader "OpenZ/Ghillie" {
Properties { _Playground("Playground",Float)=0 _Snow("Snow",Float)=0 _Fiber("Fiber",Float)=0 _Scale("Scale",Float)=1 }
SubShader { Tags { "RenderType"="Opaque" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
Pass {
Tags {"LightMode"="SRPDefaultUnlit"}
Cull Off ZWrite On
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
float _Scale,_Fiber,_Snow,_Playground;
struct Input {float4 pos:POSITION;float3 normal:NORMAL; float4 color:COLOR;};
struct V {float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float4 tint:TEXCOORD1;float3 world:TEXCOORD2;};
V vert(Input v){V o;o.world=TransformObjectToWorld(v.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(v.normal);o.tint=v.color;return o;}
float hash(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
half4 frag(V i):SV_Target{
 float2 uv=GetNormalizedScreenSpaceUV(i.pos); float3 cell=floor(i.world*float3(9,13,9));
 float2 n=lerp(float2(hash(cell),hash(cell+7)),i.tint.rg,_Fiber);
 float2 delta=(n-.5)*float2(18,18)*_Scale/float2(1920,1080)*35/max(1.0,distance(_WorldSpaceCameraPos,i.world));
 float3 patch=SampleSceneColor(uv+delta).rgb;
 float3 local=SampleSceneColor(uv+delta*.22).rgb;
 // Car Park reference grey, with the same fibre variation on every test floor.
 if (_Playground>.5) local=patch=SRGBToLinear(float3(.45,.40,.41))*(.85+.30*n.x);
 float relief=dot(normalize(i.normal),normalize(float3(-.48,.78,.39)));
 float light=lerp(.22*relief-.17,.25*(i.tint.b-.5)+.19*(i.tint.a-.5)+.12*relief-.15,_Fiber);
 float shade=1+clamp(light,-.30,.12);
 return half4(lerp(local,patch,.75)*shade*shade*lerp(1.0,lerp(0.87273276,pow(0.97,2.2),_Snow),_Fiber),1);
}
ENDHLSL
}
Pass {
Tags {"LightMode"="ShadowCaster"}
Cull Off ZWrite On ColorMask 0
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float _Snow;
float4 vert(float4 vertex:POSITION):SV_POSITION {return TransformObjectToHClip(vertex.xyz);}
half4 frag(float4 p:SV_POSITION):SV_Target {
 if (_Snow>.5) clip(.2-frac(52.982*frac(dot(floor(p.xy),float2(.06711056,.00583715)))));
 return 0;
}
ENDHLSL
} } }
