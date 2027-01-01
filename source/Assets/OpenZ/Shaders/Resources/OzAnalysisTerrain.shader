Shader "OpenZ/AnalysisTerrain"
{
    Properties
    {
        [PerRendererData] _MainTex ("Terrain", 2D) = "white" {}
        _V8Relief ("Biome relief", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _V8Relief;
            float4 _MainTex_TexelSize;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }

            float Same(float3 a, float3 b) { return all(a == b) ? 1.0 : 0.0; }

            float4 frag(Varyings i) : SV_Target
            {
                // Filter coverage by terrain class, keeping edges one screen pixel wide at any zoom.
                float2 tile = i.uv * _MainTex_TexelSize.zw - 0.5;
                float2 stepUV = _MainTex_TexelSize.xy;
                float2 uv = (floor(tile) + 0.5) * stepUV;
                float3 a = tex2D(_MainTex, uv).rgb;
                float3 b = tex2D(_MainTex, uv + float2(stepUV.x, 0)).rgb;
                float3 c = tex2D(_MainTex, uv + float2(0, stepUV.y)).rgb;
                float3 d = tex2D(_MainTex, uv + stepUV).rgb;
                float2 f = frac(tile);
                float4 w = float4(1-f.x, f.x, 1-f.x, f.x) * float4(1-f.y, 1-f.y, f.y, f.y);
                float4 coverage = w;
                coverage += w.yxwz * float4(Same(a,b),Same(a,b),Same(c,d),Same(c,d));
                coverage += w.zwxy * float4(Same(a,c),Same(b,d),Same(a,c),Same(b,d));
                coverage += w.wzyx * float4(Same(a,d),Same(b,c),Same(b,c),Same(a,d));
                float best = max(max(coverage.x,coverage.y),max(coverage.z,coverage.w));
                float2 pixel = fwidth(tile);
                float aa = clamp(max(pixel.x,pixel.y) * 1.6, 0.001, 1.0);
                float4 weight = w * smoothstep(best-aa, best, coverage);
                float3 rgb = (a*weight.x + b*weight.y + c*weight.z + d*weight.w) / dot(weight, float4(1,1,1,1));
                // A narrow light rim and a shaded shoulder make roads and shorelines easier to trace.
                float rim = 1 - smoothstep(0.5, 0.5 + max(aa,0.07), best);
                float shoulder = 1 - smoothstep(0.5, 0.5 + max(aa,0.24), best);
                float relief = tex2D(_V8Relief,frac((tile+.5)/8)).g;
                float mean = tex2Dlod(_V8Relief,float4(.5,.5,0,16)).g;
                rgb *= 1 + clamp(relief-mean,-8.0/255,8.0/255);
                return float4(rgb * (1 - 0.18*shoulder + 0.44*rim), 1) * i.color;
            }
            ENDCG
        }
    }
}
