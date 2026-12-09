// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall", kit l10_u4 (Unity step U4): falling snow (effects spec 1 and 2; TECHNIQUES 1, option C).
// One static mesh of quads per layer (View/OzL10Weather.cs builds it); every flake is moved in the vertex shader only: start point + the
// fall and wind integrated by the C# side (_OzL10SnowOff), a slow sway, wrapped in a box round the camera's look point (far layer) or
// 3-12 m in front of the lens (near layer), faded at the box walls so the wrap never shows. Flakes turn into streaks along their screen
// motion when it is more than twice their width in one exposure of 1/12 s (the storm). Lit by the sun and sky like the land (warm at low sun, blue at
// night). No simulation, no particle system: no main-thread work.
Shader "OpenZ/L10Snowfall"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Flake atlas", 2D) = "white" {}
        [NoScaleOffset] _StreakTex ("Streak atlas (cells in a row, head at +V)", 2D) = "white" {}
        _Grid ("Flake cells x, y; streak cells x, y", Vector) = (4, 2, 4, 1)
        _Box ("Box x, y, z (m); w 0 = round the look point, 1 = in front of the lens", Vector) = (120, 40, 120, 0)
        _Size ("Flake size min, max (m); screen px min, max", Vector) = (0.2, 0.4, 2, 24)
        _Alpha ("Opacity min, max; storm cap; streaks (1 on)", Vector) = (0.75, 0.95, 0.7, 1)
        _Speed ("Speed x min, max; sway (m); sway (Hz)", Vector) = (0.8, 1.2, 0.3, 0.45)
        _Tint ("Storm snow (sRGB #D7E1E6)", Color) = (0.843, 0.882, 0.902, 1)
        _Streak ("Streak length cap (x the width); exposure (x 1/12 s) (kit l10_u4 round 3)", Vector) = (6, 1, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Flakes"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "OzL10Air.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_StreakTex); SAMPLER(sampler_StreakTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Grid, _Box, _Size, _Alpha, _Speed; half4 _Tint; float4 _Streak;
            CBUFFER_END
            float4 _OzL10SnowCenter;   // xyz: the camera's look point
            struct A { float4 pos : POSITION; float4 c : TEXCOORD0; float4 s : TEXCOORD1; };   // c: corner xy (-0.5..0.5), cell rand, show rank; s: seed xyz (0..1), rand
            struct V { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; half4 col : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                float3 box = _Box.xyz;
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float3 cen = _Box.w < 0.5 ? _OzL10SnowCenter.xyz + float3(0, box.y * 0.5 - 3.0, 0) : _WorldSpaceCameraPos + fwd * 7.5;
                float r = i.s.w;
                float spd = lerp(_Speed.x, _Speed.y, r);
                float t = _OzL10SnowOff.w;
                float3 p = i.s.xyz * box + _OzL10SnowOff.xyz * spd;
                float ph = r * 6.2831853 + i.c.z * 3.1;
                p.xz += _Speed.z * float2(sin(t * 6.2831853 * _Speed.w * (0.66 + 0.67 * frac(r * 7.31)) + ph), cos(t * 4.4 * _Speed.w + ph * 1.3));
                float3 lo = cen - box * 0.5;
                float3 f = frac((p - lo) / box);
                p = lo + f * box;
                float edge = min(min(min(f.x, 1 - f.x), min(f.y, 1 - f.y)), min(f.z, 1 - f.z));
                float shown = step(i.c.w, _OzL10Wx.y);
                float3 vel = float3(_OzL10WindDir.x * _OzL10Wx.z, -_OzL10Wx.w, _OzL10WindDir.z * _OzL10Wx.z) * spd;
                float3 vp = TransformWorldToView(p);
                float dist = max(-vp.z, 0.5);
                float ppm = _ScreenParams.y * 0.5 * UNITY_MATRIX_P[1][1] / dist;                // screen px per metre there
                float px = clamp(lerp(_Size.x, _Size.y, frac(r * 13.7)) * ppm, _Size.z, _Size.w);
                float sizeM = px / ppm * shown;
                float2 sv = mul((float3x3)UNITY_MATRIX_V, vel).xy * ppm * max(_Streak.y, 1.0) / 12.0;   // px moved in one exposure (1/12 s; kit l10_u4 round 3: x _Streak.y, the far layer 1/4 s: light snow reads as short streaks at 70 m)
                float slen = length(sv);
                float streak = (_Alpha.w > 0.5 && slen > 2.0 * px) ? 1.0 : 0.0;
                float2 ax = streak > 0.5 ? sv / slen : float2(0, 1);
                float2 ay = float2(ax.y, -ax.x);
                float lenM = streak > 0.5 ? min(slen, max(_Streak.x, 1.0) * px) / ppm * shown : sizeM;   // kit l10_u4 round 3: the cap from the material
                vp.xy += ay * (i.c.x * sizeM) + ax * (i.c.y * lenM);
                o.pos = TransformWViewToHClip(vp);
                float cells = streak > 0.5 ? _Grid.z * _Grid.w : _Grid.x * _Grid.y, cx = streak > 0.5 ? _Grid.z : _Grid.x, cy = streak > 0.5 ? _Grid.w : _Grid.y;
                float idx = min(floor(i.c.z * cells), cells - 1);
                float col = fmod(idx, cx), row = floor(idx / cx);
                o.uv = float3((col + i.c.x + 0.5) / cx, (row + i.c.y + 0.5) / cy, streak);
                Light ml = GetMainLight();
                half3 lit0 = ml.color * (half)(0.3 + 0.7 * saturate(ml.direction.y)) * 0.5 + SampleSH(half3(0, 1, 0)) * 1.15;
                // kit l10_u4 round 3: snow is white or blue-white, as bright as the light allows (round 2 multiplied the light: grey discs)
                half3 lit = half3(0.93, 0.96, 1.0) * (half)saturate(dot(lit0, half3(0.2126, 0.7152, 0.0722)) * 1.35);
                half w = (half)saturate(_OzL10Wx.x);
                half a = (half)(lerp(_Alpha.x, _Alpha.y, frac(r * 5.1)) * smoothstep(0.0, 0.08, edge) * lerp(1.0, _Alpha.z, w) * (streak > 0.5 ? 0.85 : 1.0));
                o.col = half4(lit, a);   // kit l10_u4 round 3: no grey storm tint
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half4 t = i.uv.z > 0.5 ? SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, i.uv.xy) : SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy);
                return half4(t.rgb * i.col.rgb, t.a * i.col.a);
            }
            ENDHLSL
        }
    }
}
