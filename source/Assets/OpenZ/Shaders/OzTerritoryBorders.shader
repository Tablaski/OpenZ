// OpenZ/TerritoryBorders (1.6 kit borders16_territory): the OPTIONS > GAME > TERRITORY BORDERS look, drawn by View/OzTerritoryBorders.cs.
// One mesh draped over the ground of every tile that touches a zone edge (0.5 m grid, lifted 7 cm; COLOR.a = 0 over cliffs, rock walls,
// deep water, above the play floor and on steep steps, WaterK on shallow water). This shader finds the borders itself:
//   _OzTbZoneTex  one texel per tile: 0 = no zone, else zone index + 1 (R8, read with Load, no filtering)
//   _OzTbCol[i]   zone i's colour (linear rgb; a = 1 a team, 0 neutral, blended during the capture fade)
//   _OzTbOwn[i], _OzTbOwn2[i], _OzTbOwn3[i]: owner weights for neutral and eight teams, blended during the fade.
// For a pixel in zone a it looks at the 8 neighbour tiles; a neighbour b != a gives an edge at a known distance (side: straight, diagonal:
// the corner point).
//   mode 1 DOTTED: the nearest zone edge; round dots every _OzTbDot.x m along it, _OzTbDot.y m inside zone a (two rows side by side where
//          two zones meet, the Z way) or, with _OzTbLook.y = 1, one row on the edge whose dots alternate between the two zones' colours.
//          Far away (dots under ~10 px apart) the dots melt into a thin line of the same ink, so nothing shimmers.
//   mode 2 STROKE: for every neighbour of a DIFFERENT owner (or the outer rim): a soft band, _OzTbBand.x at the frontier fading to 0 over
//          _OzTbBand.y m inward; the strongest of them wins (no doubling at corners). Same-owner zones merge.
// Lit like the ground (URP PBR: sun or moon, sky light, lamps, shadows, cloud shadows, fog; matte), so the colour sits in the ground and
// never glows at night. Alpha blended, no depth write, depth tested (rocks, buildings, bridges and units hide it). Queue Transparent-6:
// after the water (-10), before smoke and dust (0) and the selection rings (+50).
Shader "OpenZ/TerritoryBorders"
{
    Properties
    {
        [HideInInspector] _OzTbZoneTex ("Zone index per tile", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-6" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "TerritoryBorders"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -2
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "OpenZNightV2.hlsl"
            #include "OzCloudShadow.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"   // round 3: the ground behind (night floor)

            TEXTURE2D(_OzTbZoneTex);
            float4 _OzTbMap;      // x width (tiles), y height (tiles), z 1 = rows read the other way
            float4 _OzTbLook;     // x mode (1 dotted, 2 stroke), y alternate dots, z strength (level), w show fade 0..1
            float4 _OzTbDot;      // x step m, y inset m, z half width m, w half length m
            float4 _OzTbDot2;     // x dot alpha, y smoothness
            float4 _OzTbBand;     // x alpha at the frontier, y width m, z power, w rim edges on
            float4 _OzTbNeutral;  // x dotted neutral factor, y stroke neutral factor, z stroke band's soft outer end (m), w strength at full night (0 = the day's; round 4)
            float4 _OzTbNight;    // x alpha factor at full night, y the grey ink's colour factor at full night (a light grey dot never shines on dark
                                  // ground), z the red / blue ink's factor, w the night floor (x the ground's brightness behind; 0 = off)
            float4 _OzTbCol[64];
            float4 _OzTbOwn[64], _OzTbOwn2[64], _OzTbOwn3[64];
            float _OZNight;       // NightGrade: 0 day .. 1 night

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 color : COLOR; half fog : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // -2 outside the map (the map's own edge is never a border), -1 no zone, else the zone index
            int ZoneAt(int2 t)
            {
                if (t.x < 0 || t.y < 0 || t.x >= (int)_OzTbMap.x || t.y >= (int)_OzTbMap.y) return -2;
                int row = _OzTbMap.z > 0.5 ? (int)_OzTbMap.y - 1 - t.y : t.y;
                return (int)round(LOAD_TEXTURE2D(_OzTbZoneTex, int2(t.x, row)).r * 255.0) - 1;
            }

            static const int2 kNb[8] = { int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1), int2(1, 1), int2(1, -1), int2(-1, 1), int2(-1, -1) };

            half4 frag(V i) : SV_Target
            {
                float3 p = i.positionWS;
                float px = max(max(fwidth(p.x), fwidth(p.z)), 1e-4);          // metres per pixel (before any discard)
                float gx = p.x * 0.5, gy = -p.z * 0.5;                        // tile units: x east, y south (OzWaterLevel's rule)
                int2 t = int2((int)floor(gx), (int)floor(gy));
                float2 l = float2(gx - t.x, gy - t.y) * 2.0;                  // metres inside the tile, 0..2
                int a = ZoneAt(t);
                if (a < 0 || i.color.a <= 0.001) discard;

                float dMin = 99.0; int bMin = -1; float alongZ = 0.0;         // DOTTED: the nearest zone edge
                float band = 0.0;                                             // STROKE: the strongest frontier band
                bool rim = _OzTbBand.w > 0.5;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    int2 o = kNb[k];
                    int b = ZoneAt(t + o);
                    if (b == a || b == -2 || (b == -1 && !rim)) continue;
                    float2 e = float2(o.x > 0 ? 2.0 - l.x : (o.x < 0 ? l.x : 0.0), o.y > 0 ? 2.0 - l.y : (o.y < 0 ? l.y : 0.0));
                    bool diag = o.x != 0 && o.y != 0;
                    float d = diag ? length(e) : e.x + e.y;
                    if (d < dMin) { dMin = d; bMin = b; alongZ = (o.x != 0 && !diag) ? 1.0 : 0.0; }   // an east / west edge runs along z
                    float diff = b < 0 ? 1.0 : saturate(1.0 - (dot(_OzTbOwn[a], _OzTbOwn[b])
                        + dot(_OzTbOwn2[a], _OzTbOwn2[b]) + dot(_OzTbOwn3[a], _OzTbOwn3[b])));
                    float soft = _OzTbNeutral.z > 0.001 ? smoothstep(0.0, _OzTbNeutral.z, _OzTbBand.y - d) : 1.0;   // round 3: soft outer end
                    band = max(band, diff * _OzTbBand.x * pow(saturate(1.0 - d / _OzTbBand.y), _OzTbBand.z) * soft);
                }

                float alpha; int ci = a; float neutralK;
                if (_OzTbLook.x < 1.5)
                {   // DOTTED
                    bool alt = _OzTbLook.y > 0.5;
                    float hw = _OzTbDot.z, hl = _OzTbDot.w, stepM = _OzTbDot.x;
                    float inset = alt ? (bMin < 0 ? hw : 0.0) : _OzTbDot.y;   // alternate: on the edge (inside at the outer rim)
                    float across = dMin - inset;
                    float along = alongZ > 0.5 ? -p.z : p.x;
                    float tt = (along - (alt ? 0.0 : inset)) / stepM;        // dots land on the zone corners (edges are 2 m apart)
                    float kf = round(tt); float off = (tt - kf) * stepM;
                    float hwE = max(hw, px * 0.7);                            // never thinner than about 1.4 pixels...
                    float ink = hw / hwE;                                     // ...then fainter instead
                    float da = max(abs(off) - max(hl - hwE, 0.0), 0.0);
                    float dotM = 1.0 - smoothstep(hwE - px, hwE + px, length(float2(da, across)));
                    float lineM = (1.0 - smoothstep(hwE - px, hwE + px, abs(across))) * saturate(2.0 * hl / stepM);
                    float farK = saturate((px * 10.0 - stepM) / stepM);       // dots under ~10 px apart melt into the line
                    alpha = lerp(dotM, lineM, farK) * ink * _OzTbDot2.x;
                    if (alt && bMin >= 0)
                    {
                        int lo = min(a, bMin), hi = max(a, bMin);
                        ci = ((int)kf & 1) == 0 ? lo : hi;                     // both sides agree: the dot is one colour across the edge
                    }
                    neutralK = _OzTbNeutral.x;
                }
                else
                {   // STROKE
                    alpha = band;
                    neutralK = _OzTbNeutral.y;
                }
                float4 zc = _OzTbCol[ci];
                float strength = lerp(_OzTbLook.z, _OzTbNeutral.w > 0.001 ? _OzTbNeutral.w : _OzTbLook.z, saturate(_OZNight));   // round 4: the level's day / night strength
                alpha *= lerp(neutralK, 1.0, zc.a) * i.color.a * strength * _OzTbLook.w * lerp(1.0, _OzTbNight.x, saturate(_OZNight));
                if (alpha < 0.003) discard;

                half3 albedo = (half3)zc.rgb;
                half3 n = normalize((half3)i.normalWS);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.alpha = 1; s.metallic = 0; s.specular = 0; s.smoothness = (half)_OzTbDot2.y; s.occlusion = 1; s.normalTS = half3(0, 0, 1);
                InputData d = (InputData)0;
                d.positionWS = p; d.positionCS = i.positionCS; d.normalWS = n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                d.shadowCoord = TransformWorldToShadowCoord(p);
                d.fogCoord = i.fog; d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = OZNightEnvFix(c.rgb, d, s, 0);                            // night_v2: no day-sky reflection at night (environment class)
                Light ml = GetMainLight(d.shadowCoord);
                half ndl = saturate(dot(n, ml.direction));
                c.rgb += OZCloudSun(p, albedo * ml.color * (ndl * ml.shadowAttenuation), half3(0, 0, 0));   // the ground's cloud shadows (0 = no cloud)
                float nightW = saturate(_OZNight);
                c.rgb *= lerp(1.0, lerp(_OzTbNight.y, _OzTbNight.z, zc.a), nightW);   // round 3: red / blue keep more at night than the grey
                if (_OzTbNight.w > 0.001 && nightW > 0.001)
                {   // round 3, the night floor: never darker than NightFloor x the ground right behind, raised only up to that (never glows)
                    float3 g = SampleSceneColor(d.normalizedScreenSpaceUV);
                    float gl = dot(g, float3(0.2126, 0.7152, 0.0722));
                    float il = max(dot(c.rgb, float3(0.2126, 0.7152, 0.0722)), 1e-5);
                    float want = gl * _OzTbNight.w;
                    float up = il < want ? min(want / il, 6.0) : 1.0;
                    c.rgb *= lerp(1.0, up, nightW);
                }
                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, (half)saturate(alpha));
            }
            ENDHLSL
        }
    }
}
