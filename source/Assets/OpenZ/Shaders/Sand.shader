

// ground map keeps its layout (roads, dirt, water edges), but sand texels are graded to a clean golden orange, fine noise is
// smoothed away (blurred mip), and world-space wind ripples are added: big soft domain-warped swirls plus small ripples,
// light crests and soft troughs. Standard URP lighting (main + additional/FX lights in Forward+, SSAO, fog) with warm,
// soft shadows: shadowed sand is lifted with a warm orange-brown instead of going grey.
// signed-distance texture (the paint is sampled just outside its own soft edge on each side and blended by the pixel's
// analytic coverage: the paint keeps its colours, only the edges get sharp) + world-space detail (asphalt / concrete, dirt,
// sand: albedo, cracks, normals; two scales against tiling; faded with distance). Off by default (_SdfMode 0, _DetailOn 0),
// so the L17 ground can share this shader with every desert feature zeroed (OpenZ/Textures v2/2 Materials).
Shader "OpenZ/Sand"
{
    Properties
    {
        _BaseMap ("Ground paint", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.12
        _SandColor ("Sand colour (sRGB)", Color) = (0.93, 0.66, 0.27, 1)
        _SandRef ("Sand reference value (linear V)", Range(0.1,1)) = 0.62
        _Grade ("Grade sand to the sand colour", Range(0,1)) = 0.85
        _Blur ("Smooth fine noise", Range(0,1)) = 0.75
        _BlurLod ("Smoothing mip", Range(0,8)) = 3.5
        _RippleLarge ("Wind swirls strength", Range(0,0.4)) = 0.1
        _RippleSmall ("Small ripples strength", Range(0,0.2)) = 0.035
        _SwirlScale ("Wind swirl period (m)", Float) = 16
        _RippleScale ("Small ripple period (m)", Float) = 1.7
        _WindAngle ("Wind angle (deg)", Float) = 28
        _ShadowTint ("Warm shadow colour", Color) = (0.55, 0.28, 0.1, 1)
        _ShadowLift ("Warm shadow lift", Range(0,1.5)) = 0.55
        [NoScaleOffset] _GroundSdf ("v2 edge SDF (R road, G dash (L02) or plate weight (L17), B road markings (L17 mode 3))", 2D) = "gray" {}
        _SdfMode ("v2 crisp edges: 0 off, 1 roads + dashes, 2 roads + plates, 3 roads + plates + road markings", Float) = 0
        _SdfRange ("v2 SDF range (m)", Float) = 1
        _GroundSize ("v2 paint size x, z (m)", Vector) = (192, 228, 0, 0)
        _EdgeIO ("v2 road in, road out, dash in, dash out (m)", Vector) = (0.16, 0.12, 0.07, 0.1)
        _CrispPx ("v2 crisp full / off at pixel size (m)", Vector) = (0.05, 0.1, 0, 0)
        _MarkIO ("lights_roads_v1 road markings: paint read in, out (m)", Vector) = (0.08, 0.1, 0, 0)
        _PlateBevel ("v2 L17 plate light, dark, rivet, inset", Vector) = (1.08, 0.74, 0.12, 0.08)
        [NoScaleOffset] _DetailTex ("v2 detail (R asphalt, G dirt, B sand, A cracks)", 2D) = "gray" {}
        [NoScaleOffset] _DetailNrm ("v2 detail normals (RG asphalt, BA dirt)", 2D) = "gray" {}
        _DetailOn ("v2 detail amount", Range(0,1)) = 0
        _DetailTiles ("v2 detail tile, 2nd tile (m)", Vector) = (4, 9.7, 0, 0)
        _DetailStr ("v2 asphalt, dirt, sand, cracks", Vector) = (0.55, 0.5, 0.4, 0.4)
        _DetailNormalStr ("v2 detail normal strength", Range(0,2)) = 1
        _DetailFade ("v2 detail full to (m), min at (m), min amount", Vector) = (110, 260, 0.35, 0)
        [HideInInspector] _OzAiTerrainProfile ("AI map terrain V4 profile", Float) = 0
        [HideInInspector] _OzBiomeV7 ("Biome detail", Float) = 0
        [HideInInspector] _OzV7Road ("Road pigment", Color) = (1,1,1,1)
        [HideInInspector] _OzV7Soil ("Soil pigment", Color) = (1,1,1,1)
        [HideInInspector] _OzV7Ledge ("City scree", 2D) = "gray" {}
        [HideInInspector] _OzV7Zones ("Coast, rock, patch and shade", 2D) = "white" {}
        [HideInInspector] _V8Grain ("V8 Grain", 2D) = "gray" {}
        [HideInInspector] _V8Surface ("V8 Surface", 2D) = "gray" {}
        [HideInInspector] _V8Grass ("V8 Grass", 2D) = "gray" {}
        [HideInInspector] _V8Soil ("V8 Soil", 2D) = "gray" {}
        [HideInInspector] _V8Dust ("V8 Dust", 2D) = "gray" {}
        [HideInInspector] _V8Rock ("V8 Rock", 2D) = "gray" {}
        [HideInInspector] _V8Noise ("V8 Noise", 2D) = "gray" {}
        [HideInInspector] _V8Wind ("V8 Wind", 2D) = "gray" {}
        [HideInInspector] _OzTerrainV8 ("Converted V8", Float) = 0
        [HideInInspector] _OzAiTerrainV5 ("AI map terrain V5 detail", Float) = 0
        [NoScaleOffset] _ArcticSnowColor ("Arctic snow base color", 2D) = "white" {}
        [NoScaleOffset][Normal] _ArcticSnowNormal ("Arctic snow normal", 2D) = "bump" {}
        [NoScaleOffset] _ArcticSnowMask ("Arctic snow mask (G occlusion, A smoothness)", 2D) = "white" {}
        [HideInInspector] _ArcticSnowParams ("Arctic snow enabled, tiles per metre, normal strength", Vector) = (0,.125,.55,0)
        [NoScaleOffset] _OzArcticDetail ("OpenZ 1.6 Arctic snow detail", 2D) = "gray" {}
        [HideInInspector] _OzArcticV6 ("Arctic V6", Float) = 0
        [HideInInspector] _OzCraterRole ("Deformable terrain: 0 none, 1 ground cut under craters (MPB on TER_Ground), 2 crater patch", Float) = 0
        [HideInInspector][NoScaleOffset] _OzCraterDecal ("Deformable terrain: crater decal (UV1)", 2D) = "gray" {}
        [HideInInspector] _OzCraterDecalMul ("Deformable terrain: decal is 2x multiply (linear) instead of straight alpha", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Smoothness;
            half4 _SandColor; half _SandRef; half _Grade; half _Blur; half _BlurLod;
            half _RippleLarge; half _RippleSmall; float _SwirlScale; float _RippleScale; float _WindAngle;
            half4 _ShadowTint; half _ShadowLift;
            float4 _GroundSdf_TexelSize; half _SdfMode; float _SdfRange; float4 _GroundSize; float4 _EdgeIO; float4 _CrispPx; float4 _MarkIO;
            half4 _PlateBevel; half _DetailOn; float4 _DetailTiles; half4 _DetailStr; half _DetailNormalStr; float4 _DetailFade;
            half _OzCraterRole; half _OzCraterDecalMul;
            float _OzAiTerrainProfile;
            float _OzTerrainV8;
            float _OzAiTerrainV5;
            float _OzBiomeV7;
            float4 _OzV7Road, _OzV7Soil;
            float4 _ArcticSnowParams;
            float _OzArcticV6;
        CBUFFER_END
        // task_deformable_terrain (CraterField.cs): up to 12 craters, xy = centre (world xz), z = clip radius (the patch's inner circle), w = ease
        float4 _OzCraters[12]; float _OzCraterCount;
        void OZCraterClip(float3 positionWS)
        {   // role 1 (the rendered ground): no pixel inside a crater; its patch draws the bowl there. Every pass, so depth / SSAO agree.
            if (_OzCraterRole < 0.5 || _OzCraterRole > 1.5 || _OzCraterCount < 0.5) return;
            int n = (int)min(_OzCraterCount, 12.0);
            [loop] for (int k = 0; k < n; k++)
            {
                float2 d = positionWS.xz - _OzCraters[k].xy;
                if (dot(d, d) < _OzCraters[k].z * _OzCraters[k].z) clip(-1);
            }
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _ _OZ_NO_REFL_SPEC   // textures_v2: the L17 ground keeps URP Lit's old switches
            #pragma shader_feature_local_fragment _ _OZ_L07_GROUND     // 1.3: level 7's ground only, set by menu T1 on M_L07_Ground
            #if defined(_OZ_NO_REFL_SPEC)
                #define _ENVIRONMENTREFLECTIONS_OFF
                #define _SPECULARHIGHLIGHTS_OFF
            #endif
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "OpenZNightV2.hlsl"                                            // night_v2: day-sky reflection fix
            #include "OpenZWet.hlsl"                                                // weather_l17_v1: rain wetness (globals; 0 = dry = unchanged)
            #include "OzCloudShadow.hlsl"                                           // cloud_shadows (1.5): drifting cloud shadows (globals; strength 0 = no cloud = unchanged)
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            #include "OzAiTerrainV4.hlsl"
            #include "OzAiTerrainV5.hlsl"
            #include "OzTerrainV8.hlsl"
            TEXTURE2D(_OzV7Zones);
            TEXTURE2D(_OzV7Ledge);
            TEXTURE2D(_GroundSdf); SAMPLER(sampler_GroundSdf);
            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            TEXTURE2D(_DetailNrm); SAMPLER(sampler_DetailNrm);
            TEXTURE2D(_ArcticSnowColor); SAMPLER(sampler_ArcticSnowColor);
            TEXTURE2D(_ArcticSnowNormal);
            TEXTURE2D(_ArcticSnowMask);
            TEXTURE2D(_OzArcticDetail);
            TEXTURE2D(_OzL10Trail);
            float4 _OzL10TrailRect, _OzL10TrailTx;
            #define OZL10_AIR_SAMPLER sampler_ArcticSnowColor
            #include "OzL10Air.hlsl"

            float ArcticTrailHeight(half4 stamp)
            {
                // Official L10 trail atlas: R is the pressed depth, G the packed base, B the raised edge.
                return (stamp.r - .5) * .8 + stamp.b * .8;
            }
            TEXTURE2D(_OzCraterDecal); SAMPLER(sampler_OzCraterDecal);

            // raw SDF texel (0.5 = edge): x = road, y = dash (mode 1) or plate weight 0..1 (mode 2), z = road markings (mode 3)
            float3 OZSdf(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_GroundSdf, sampler_GroundSdf, uv, 0).rgb; }

            // the paint just outside its soft edge on each side of a feature (d = signed distance, m, + inside; dirM = unit
            // direction of growing d in metre space along (u, v)), blended by the pixel's analytic coverage
            half3 OZEdge(float2 uv, float2 duvx, float2 duvy, float d, float2 dirM, float dIn, float dOut, float aa)
            {
                float2 uvm = dirM / _GroundSize.xy;
                float tin = max(d, dIn) - d, tout = max(-d, dOut) + d;
                half3 cIn = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv + uvm * tin, duvx, duvy).rgb;
                half3 cOut = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv - uvm * tout, duvx, duvy).rgb;
                return lerp(cOut, cIn, (half)saturate(d / aa + 0.5));
            }

            // L17 concrete plates (work/tools/paint_l17_ground.py): 2 m grid on world (x, -z), a 7 cm light bevel before each
            // seam line and 7 cm dark after it, 4 rivets per plate (lit dome + offset shadow). The paint is read away from the
            // seams (inset) and bevels / rivets are drawn analytically on top, anti-aliased by the pixel footprint.
            half3 OZPlates(float2 uv, float2 duvx, float2 duvy, float3 positionWS, float3 dpx, float3 dpy, float pxm)
            {
                float2 f = frac(float2(positionWS.x, -positionWS.z) * 0.5);
                float2 dm = (clamp(f, _PlateBevel.w, 1.0 - _PlateBevel.w) - f) * 2.0;   // metres along (+x, -z)
                // uv per world metre from the screen derivatives (planar UV of any orientation)
                float2x2 muv = float2x2(duvx.x, duvy.x, duvx.y, duvy.y);
                float det = dpx.x * dpy.z - dpy.x * dpx.z;
                float2 duv = 0;
                if (abs(det) > 1e-12)
                    duv = mul(mul(muv, float2x2(dpy.z, -dpy.x, -dpx.z, dpx.x) / det), float2(dm.x, -dm.y));
                half3 base = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv + duv, duvx, duvy).rgb;
                float pf = max(pxm * 0.5, 1e-4);                                        // pixel footprint in plate units
                float2 s = min(f, 1.0 - f);
                float2 cov = saturate((0.035 - s) / pf + 0.5);
                float2 low = step(f, 0.5);
                half light = (half)max(cov.x * low.x, cov.y * low.y);
                half dark = (half)max(cov.x * (1 - low.x), cov.y * (1 - low.y));
                float2 r = min(abs(f - 0.14), abs(f - 0.86)), r2 = min(abs(f - 0.155), abs(f - 0.875));
                half riv = (half)saturate(1 - length(r) / 0.028), sh = (half)saturate(1 - length(r2) / 0.03);
                half3 cs = LinearToSRGB(base);                                           // the paint's recipe is in sRGB
                cs *= lerp((half)1, (half)_PlateBevel.x, light) * lerp((half)1, (half)_PlateBevel.y, dark) * (1 - (half)0.25 * sh);
                cs += (half)_PlateBevel.z * riv;
                return SRGBToLinear(cs);
            }

            // crisp pass: sharp road / dash / plate edges while a pixel covers <= _CrispPx.x m (fading out by _CrispPx.y m)
            half3 OZCrisp(float2 uv, float2 duvx, float2 duvy, float3 positionWS, float3 dpx, float3 dpy, float pxm, half3 paint)
            {
                half k = (half)saturate((_CrispPx.y - pxm) / max(_CrispPx.y - _CrispPx.x, 1e-4));
                if (_SdfMode < 0.5 || k <= 0) return paint;
                float aa = max(pxm, 1e-4) * 0.75;
                float2 t = _GroundSdf_TexelSize.xy;
                float3 raw3 = OZSdf(uv);
                float2 d = (raw3.xy - 0.5) * (2.0 * _SdfRange);
                float dm = (raw3.z - 0.5) * (2.0 * _SdfRange);
                bool dashes = _SdfMode < 1.5;
                bool dash = dashes && abs(d.y) < abs(d.x) && abs(d.y) < max(_EdgeIO.z, _EdgeIO.w) + aa;
                bool road = abs(d.x) < max(_EdgeIO.x, _EdgeIO.y) + aa;
                bool mark = _SdfMode > 2.5 && abs(dm) < max(_MarkIO.x, _MarkIO.y) + aa;
                half3 c = paint;
                // Centre distances determine which gradients are needed.
                // All neighbour, edge and plate samples use LOD or the
                // original screen gradients computed before this branch.
                UNITY_BRANCH if (dash || road || mark)
                {
                    float3 ru3 = OZSdf(uv + float2(t.x, 0)) - OZSdf(uv - float2(t.x, 0));
                    float3 rv3 = OZSdf(uv + float2(0, t.y)) - OZSdf(uv - float2(0, t.y));
                    if (mark)
                    {
                        // Markings override the entire edge, even on plates.
                        float2 gM = float2(ru3.z / (t.x * _GroundSize.x), rv3.z / (t.y * _GroundSize.y));
                        gM *= rsqrt(max(dot(gM, gM), 1e-12));
                        c = OZEdge(uv, duvx, duvy, dm, gM, _MarkIO.x, _MarkIO.y, aa);
                    }
                    else if (dash)
                    {
                        float2 gD = float2(ru3.y / (t.x * _GroundSize.x), rv3.y / (t.y * _GroundSize.y));
                        gD *= rsqrt(max(dot(gD, gD), 1e-12));
                        c = OZEdge(uv, duvx, duvy, d.y, gD, _EdgeIO.z, _EdgeIO.w, aa);
                    }
                    else
                    {
                        float2 gR = float2(ru3.x / (t.x * _GroundSize.x), rv3.x / (t.y * _GroundSize.y));
                        gR *= rsqrt(max(dot(gR, gR), 1e-12));
                        c = OZEdge(uv, duvx, duvy, d.x, gR, _EdgeIO.x, _EdgeIO.y, aa);
                    }
                }
                if (!mark && !dashes && raw3.y > 0.02)
                    c = lerp(c, OZPlates(uv, duvx, duvy, positionWS, dpx, dpy, pxm), (half)(saturate(raw3.y * 1.25) * saturate(-d.x / aa + 0.5)));
                return lerp(paint, c, k);
            }

            // detail: world-space asphalt / dirt / sand (a 4 m tile + a 9.7 m tile turned 37 deg against visible repeats);
            // classes from the paint colour (grey = asphalt / concrete, light warm = dune sand, else dirt); fades toward
            // _DetailFade.z beyond _DetailFade.x m. Multiplies albedo, returns the world-space normal offset (x, z).
            half2 OZDetail(float3 positionWS, half3 classCol, inout half3 albedo)
            {
                float dist = distance(positionWS, _WorldSpaceCameraPos);
                half fade = (half)(lerp(1.0, _DetailFade.z, smoothstep(_DetailFade.x, _DetailFade.y, dist)) * _DetailOn);
                const float ca = 0.79864, sa = 0.60181;
                float2 w = positionWS.xz;
                float2 uv1 = w / _DetailTiles.x;
                float2 uv2 = float2(ca * w.x - sa * w.y, sa * w.x + ca * w.y) / _DetailTiles.y;
                half4 d1 = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, uv1);
                half4 d2 = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, uv2);
                half4 n1 = SAMPLE_TEXTURE2D(_DetailNrm, sampler_DetailNrm, uv1) * 2 - 1;
                half4 n2 = SAMPLE_TEXTURE2D(_DetailNrm, sampler_DetailNrm, uv2) * 2 - 1;
                half mx = max(classCol.r, max(classCol.g, classCol.b)), mn = min(classCol.r, min(classCol.g, classCol.b));
                half sat = (mx - mn) / max(mx, (half)1e-3);
                half roadW = 1 - smoothstep((half)0.12, (half)0.28, sat);
                half sandW = smoothstep((half)0.58, (half)0.68, mx) * (1 - roadW);
                half dirtW = 1 - roadW - sandW;
                half4 m = (d1 - 0.5) * 1.5 + (d2 - 0.5) * 0.9;
                half mod = 1 + fade * (roadW * _DetailStr.x * m.r + dirtW * _DetailStr.y * m.g + sandW * _DetailStr.z * m.b);
                half crack = max(d1.a, (half)0.6 * d2.a) * roadW * _DetailStr.w * fade;
                albedo *= max(mod, (half)0) * (1 - crack);
                half2 a = n1.rg + (half)0.6 * half2(ca * n2.r + sa * n2.g, -sa * n2.r + ca * n2.g);
                half2 b = n1.ba + (half)0.6 * half2(ca * n2.b + sa * n2.a, -sa * n2.b + ca * n2.a);
                return lerp(b * (half)0.6, a, roadW) * (half)(_DetailNormalStr * fade);
            }

            float3 OZDetailNormal(float3 n, half2 o)
            {   // world-space offset (x, z) on the ground normal; the tangents follow the terrain slope
                float3 t = normalize(float3(1, 0, 0) - n * n.x), b = normalize(float3(0, 0, 1) - n * n.z);
                return normalize(n + t * o.x + b * o.y);
            }

#if defined(_OZ_L07_GROUND)
            // 1.3, level 7 only (M_L07_Ground, keyword set by menu T1). One read of the field: road and cracks. Cracks are a distance field, so their edges stay smooth at the closest camera and thin out instead of shimmering far away;
            // they sit in the ground: a dark slit with a burnt rim, a soft dim glow, hot only in a few spots. Shore heat comes in the paint's alpha. Everything hot uses OzLavaRamp and breathes with _OZLavaMood.
            #include "OzLavaRamp.hlsl"
            half _OZNight; float _OZLavaMood;
            half2 OZL07Ground(float2 uv, float3 positionWS, float pxm, half shoreT, inout half3 albedo, out half3 heat, out half roadK)
            {
                float4 f = SAMPLE_TEXTURE2D_LOD(_GroundSdf, sampler_GroundSdf, uv, 0);
                roadK = (half)smoothstep(-0.15, 0.25, (f.r - 0.5) * (2.0 * _SdfRange));
                float dist = distance(positionWS, _WorldSpaceCameraPos);
                half fade = (half)(lerp(1.0, _DetailFade.z, smoothstep(_DetailFade.x, _DetailFade.y, dist)) * _DetailOn);
                const float ca = 0.79864, sa = 0.60181;
                float2 w = positionWS.xz;
                float2 uv1 = w / _DetailTiles.x;
                float2 uv2 = float2(ca * w.x - sa * w.y, sa * w.x + ca * w.y) / _DetailTiles.y;
                half4 d1 = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, uv1);
                half4 d2 = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, uv2);
                half4 n1 = SAMPLE_TEXTURE2D(_DetailNrm, sampler_DetailNrm, uv1) * 2 - 1;
                half4 n2 = SAMPLE_TEXTURE2D(_DetailNrm, sampler_DetailNrm, uv2) * 2 - 1;
                half4 m = (d1 - 0.5) * 1.5 + (d2 - 0.5) * 0.9;
                half mod = 1 + fade * (roadK * _DetailStr.x * m.r + (1 - roadK) * _DetailStr.y * m.g);
                half gap = max(d1.a, (half)0.6 * d2.a) * roadK * _DetailStr.w * fade;
                albedo *= max(mod, (half)0) * (1 - gap);
                float hw = f.b * 0.4;                                                        // half width, m
                if (_OzBiomeV7 > .5)
                {
                    float rind = V5Noise(w * 4.6 + 8.3);
                    hw *= lerp(.55,1.28,rind);
                    f.a = saturate(f.a * 1.65 + rind*.44 - .43);
                }
                float e = f.g + ((d1.g - 0.5) + 0.7 * (d2.g - 0.5)) * 0.09 - hw;             // m outside the crack's edge; the grit breaks the edge up close
                float aa = max(pxm * 0.75, 0.004);
                half cov = (half)(saturate(0.5 - e / aa) * saturate(2.0 * hw / aa + 0.15));  // a crack thinner than a pixel dims, it does not shimmer
                half on = hw > 0.004 ? (half)1 : (half)0;
                float x = saturate(f.g / max(hw, 0.001));
                half Tcore = (half)(_PlateBevel.x + _PlateBevel.y * pow(f.a, 1.25));
                half Tc = lerp(Tcore, (half)0.44, (half)(x * x)) + (half)0.34 * ((d1.g - 0.5) + 0.7 * (d2.g - 0.5));   // never an even stripe: crust grain inside the slit
                float eo = max(e, 0.0);
                half tail = (half)(exp(-eo / 0.13) * (_PlateBevel.z + _PlateBevel.w * f.a)) * on;
                half burn = (half)exp(-eo * eo / 0.0676) * on;
                if (_OzBiomeV7 > .5)
                {
                    float lip = exp(-eo*eo/.031)*on;
                    albedo *= 1-.66*lip;
                    tail *= .54;
                    cov *= lerp(.36,1,smoothstep(.15,.64,f.a));
                }
                albedo *= (1 - (half)0.20 * burn) * (1 - (half)0.86 * cov) * half3(1, 1 - (half)0.09 * burn, 1 - (half)0.17 * burn);
                float mood = _OZLavaMood > 0.01 ? _OZLavaMood : 1.0;
                heat = (OzLavaEmit(shoreT, _OZNight) + OzLavaEmit(Tc, _OZNight) * cov + OzLavaEmit(tail, _OZNight) * (1 - cov)) * (half)(pow(mood, _MarkIO.x) * (1.0 + _MarkIO.y * _OZNight));
                half2 a = n1.rg + (half)0.6 * half2(ca * n2.r + sa * n2.g, -sa * n2.r + ca * n2.g);
                half2 b = n1.ba + (half)0.6 * half2(ca * n2.b + sa * n2.a, -sa * n2.b + ca * n2.a);
                return lerp(b * (half)0.6, a, roadK) * (half)(_DetailNormalStr * fade);
            }
#endif

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; half fog : TEXCOORD3; float2 uv1 : TEXCOORD4; };

            V vert(A i)
            {
                V o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.fog = ComputeFogFactor(p.positionCS.z);
                o.uv1 = i.uv1;                                                              // task_deformable_terrain: crater decal UV
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
            }
            half3 RgbToHsv(half3 c)
            {
                half4 K = half4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
                half4 p = lerp(half4(c.bg, K.wz), half4(c.gb, K.xy), step(c.b, c.g));
                half4 q = lerp(half4(p.xyw, c.r), half4(c.r, p.yzx), step(p.x, c.r));
                half d = q.x - min(q.w, q.y); half e = 1.0e-4;
                return half3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
            }

            half4 frag(V i) : SV_Target
            {
                OZCraterClip(i.positionWS);                                                  // task_deformable_terrain (role 1 only)
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float2 ozDuvx = ddx(i.uv), ozDuvy = ddy(i.uv);                                 // textures_v2
                float3 ozDpx = ddx(i.positionWS), ozDpy = ddy(i.positionWS);
                float ozPxm = max(length(ozDpx.xz), length(ozDpy.xz));                       // ground metres per pixel
                tex.rgb = OZCrisp(i.uv, ozDuvx, ozDuvy, i.positionWS, ozDpx, ozDpy, ozPxm, tex.rgb);
                // Industrial ground shares the desert shader with all four
                // sand controls off. Skip the unused blurred sample, hue
                // classification and four wind-noise fields in that case.
                float2 w = i.positionWS.xz;
                half3 albedo = tex.rgb * _BaseColor.rgb;
                UNITY_BRANCH if (any(float4(_Blur, _Grade, _RippleLarge, _RippleSmall) != 0.0))
                {
                    half4 soft = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, i.uv, _BlurLod);
                    half3 hsv = RgbToHsv(soft.rgb);
                    // sand = warm hue, some saturation, not dark (roads are greyer, water edges darker, dirt browner)
                    half sand = smoothstep(0.03, 0.07, hsv.x) * (1 - smoothstep(0.15, 0.2, hsv.x)) * smoothstep(0.18, 0.32, hsv.y) * smoothstep(0.25, 0.45, hsv.z);
                    albedo = lerp(tex.rgb, soft.rgb, _Blur * sand) * _BaseColor.rgb;
                    half v = RgbToHsv(albedo).z;
                    half3 graded = _SandColor.rgb * clamp(v / _SandRef, 0.82, 1.12);
                    albedo = lerp(albedo, graded, sand * _Grade);

                    // wind ripples: domain-warped bands, light crests + soft troughs (Tanks! / low-poly desert look)
                    float a = radians(_WindAngle); float2 dir = float2(cos(a), sin(a)), dir2 = float2(cos(a + 0.35), sin(a + 0.35));
                    float warp = vnoise(w / (_SwirlScale * 2.2)) * 7.0 + vnoise(w / (_SwirlScale * 0.8)) * 2.0;
                    float big = sin(dot(w, dir) * 6.2832 / _SwirlScale + warp);
                    float crest = smoothstep(0.35, 0.95, big) - 0.7 * smoothstep(0.2, 0.9, -big) * smoothstep(0.1, 0.6, vnoise(w / 9.0));
                    float small = sin(dot(w, dir2) * 6.2832 / _RippleScale + warp * 3.0 + vnoise(w * 0.7) * 2.0);
                    albedo *= 1 + sand * (crest * _RippleLarge + small * _RippleSmall);
                }
#if defined(_OZ_L07_GROUND)
                half3 ozHeat; half ozRoadK;
                half2 ozNrm = OZL07Ground(i.uv, i.positionWS, ozPxm, tex.a * (half)1.1, albedo, ozHeat, ozRoadK);
#else
                half2 ozNrm = OZDetail(i.positionWS, tex.rgb, albedo);                       // textures_v2 detail
#endif
                bool arcticV5 = _OzAiTerrainV5 > .5 && _OzAiTerrainProfile > 4.5;
                bool cityV7 = _OzBiomeV7 > .5 && _OzAiTerrainProfile >= 2.5 && _OzAiTerrainProfile < 3.5;
                if (_OzAiTerrainProfile > .5 && !arcticV5 && !cityV7)
                    OZAiV4Surface(albedo, w, ozPxm, _OzAiTerrainProfile, OZSdf(i.uv).r);
                float materialHeight = 0;
                float iceGlaze = 0;
                float3 trailSlope = 0;
                half trailShade = 1;
                half snowSmoothness = _Smoothness;
                half snowOcclusion = 1;
                if (_OzAiTerrainV5 > .5)
                {
                    float4 field = SAMPLE_TEXTURE2D_LOD(_GroundSdf, sampler_GroundSdf, i.uv, 0);
                    if (arcticV5)
                    {
                        iceGlaze = V5LakeIceMask(field.a) * (1-smoothstep(.18,.47,field.r));
                        // Snow gets its own granular normal. The road and lake ice keep their existing detail.
                        ozNrm *= saturate(smoothstep(.31,.67,field.r) + iceGlaze);
                        half snow = _ArcticSnowParams.x * (1 - smoothstep(.16,.36,field.r)) *
                            (1 - iceGlaze) * (1 - smoothstep(.26,.79,field.g));
                        materialHeight = V5ArcticSurface(albedo,w,ozPxm,field.r,iceGlaze,snow);
                        half blend = snow * (1 - smoothstep(.08,.24,ozPxm));
                        [branch] if (blend > .002)
                        {
                            // Explicit gradients keep the mip selection stable across the snow-mask boundary.
                            float scale = _ArcticSnowParams.y;
                            float2 uvSnow = w * scale, dxSnow = ozDpx.xz * scale, dySnow = ozDpy.xz * scale;
                            half3 snowColor = SAMPLE_TEXTURE2D_GRAD(_ArcticSnowColor, sampler_ArcticSnowColor, uvSnow, dxSnow, dySnow).rgb;
                            half4 packed = SAMPLE_TEXTURE2D_GRAD(_ArcticSnowMask, sampler_ArcticSnowColor, uvSnow, dxSnow, dySnow);
                            half2 normal = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_ArcticSnowNormal, sampler_ArcticSnowColor,
                                uvSnow, dxSnow, dySnow), _ArcticSnowParams.z).xy;
                            albedo *= lerp(1, snowColor / .80, blend * .67);
                            ozNrm += normal * blend;
                            snowSmoothness = lerp(_Smoothness, min(packed.a, .24), blend);
                            snowOcclusion = lerp(1, packed.g, blend * .45);
                        }
                        float brokenIce = 4 * iceGlaze * (1 - iceGlaze) * smoothstep(.11,.60,field.g);
                        float rimGrain = V5Noise(w * 6.2) * V5Resolved(ozPxm,6.2);
                        albedo = lerp(albedo,half3(.27,.43,.51),brokenIce * (.18 + .25 * rimGrain));
                        if (_OzArcticV6 > .5)
                        {
                            float grit = SAMPLE_TEXTURE2D(_OzArcticDetail, sampler_ArcticSnowColor, w * .25).r;
                            float resolved = 1 - smoothstep(.10,.42,ozPxm);
                            float road = smoothstep(.25,.65,field.r);
                            albedo *= lerp(1, .84 + grit * .36, resolved * (1 - iceGlaze));
                            albedo = lerp(albedo, albedo * half3(.88,.94,1.02), (1 - road) * (1 - iceGlaze) * .55);
                            float2 trailUV = (i.positionWS.xz - _OzL10TrailRect.xy) * _OzL10TrailRect.zw;
                            [branch] if (_OzL10TrailTx.z > .5 && all(trailUV > 0) && all(trailUV < 1) &&
                                i.positionWS.y > -.28 && iceGlaze < .98)
                            {
                                half4 stamp = SAMPLE_TEXTURE2D_LOD(_OzL10Trail, sampler_LinearClamp, trailUV, 0);
                                // The neutral R value is 128 in the 8-bit atlas. Only sample slopes around a mark.
                                [branch] if (stamp.r < .497 || stamp.g + stamp.b > .004)
                                {
                                    float deep = lerp(1, .15, road) * (1 - iceGlaze);
                                    float2 texel = _OzL10TrailTx.xy;
                                    float2 span = texel / _OzL10TrailRect.zw;
                                    float h = ArcticTrailHeight(stamp);
                                    float hx = ArcticTrailHeight(SAMPLE_TEXTURE2D_LOD(_OzL10Trail, sampler_LinearClamp, trailUV + float2(texel.x, 0), 0));
                                    float hz = ArcticTrailHeight(SAMPLE_TEXTURE2D_LOD(_OzL10Trail, sampler_LinearClamp, trailUV + float2(0, texel.y), 0));
                                    trailSlope = float3((h - hx) / span.x, 0, (h - hz) / span.y) * deep;
                                    half pressed = saturate(-h * deep / .25);
                                    albedo = lerp(albedo, half3(.3372,.4342,.6308), pressed * .35);
                                    albedo = lerp(albedo, half3(.6867,.7305,.7913), stamp.g * .12);
                                    trailShade -= pressed * .18;
                                }
                            }
                        }
                    }
                    else if (!cityV7) materialHeight = OZAiV5Surface(albedo,w,ozPxm,_OzAiTerrainProfile,field.r,field.a);
                    [branch] if (_OzBiomeV7 > .5)
                    {
                        float4 zone = SAMPLE_TEXTURE2D_LOD(_OzV7Zones, sampler_GroundSdf, i.uv, 0);
                        float grit = V5Noise(w * 4.7) - .5;
                        float wear = V5Noise(w * .47 + 14) + .21 * grit;
                        float road7 = smoothstep(.24, .81, field.r);
                        float coast7 = smoothstep(.45, .94, zone.r + .14 * grit);
                        float rubble = smoothstep(.37,.91,zone.g + .3 * grit);
                        float detail = V5Resolved(ozPxm,4.7);
                        float3 pigment = lerp(_OzV7Soil.rgb,_OzV7Road.rgb,road7);
                        float3 local = albedo;
                        float relief7 = 0;
                        if (_OzAiTerrainProfile < 1.5)
                        {
                            float drift = w.x*.69 + w.y*.28 + V5Noise(w*.13)*2.1;
                            float sand = sin(drift*6.28)*.5 + .5;
                            float dune = (1-road7)*(1-rubble)*smoothstep(.47,.68,zone.b+.15*(wear-.5));
                            local = lerp(local,pigment,.29);
                            local *= 1 + dune*(sand-.5)*.07 + (wear-.5)*.11;
                            local *= lerp(float3(.64,.53,.47),float3(1.11,1.08,1.02),saturate(dune+road7));
                            local *= lerp(float3(1,1,1),float3(.65,.72,.72),coast7*(1-road7));
                            float shingle = smoothstep(.81,.95,wear+.46*grit)*(1-road7);
                            // Warm ochre on dry dunes, darker gravel along stream beds.
                            float3 ochre = lerp(float3(1.15,1.14,1.04),float3(.97,.64,.50),shingle*detail);
                            local *= lerp(ochre,float3(.82,.99,1.32),road7);
                            local *= 1 + .21*dune;
                            local = lerp(local,float3(.17,.21,.059),smoothstep(.67,.87,wear+grit*.41)*coast7*(1-road7));
                            local = lerp(local,float3(.73,.68,.59),road7*smoothstep(.22,.74,field.g)*.79);
                            relief7 = dune*sand*.006 + rubble*grit*.039;
                        }
                        else if (_OzAiTerrainProfile < 2.5)
                        {
                            float crust = smoothstep(.29,.64,wear + .17*grit);
                            float scorch = (1-road7)*saturate(coast7+zone.g*.22);
                            local = lerp(local,pigment,.36);
                            float cinders = smoothstep(.62,.85,wear+.51*grit)*detail*(1-road7);
                            local *= lerp(float3(.68,.77,.71),float3(.33,.31,.29),cinders) * (1 - .26*road7);
                            local += float3(.14,.125,.11)*smoothstep(.84,.97,grit+.5)*detail*(1-road7);
                            local *= lerp(float3(1.02,1.02,1.07),float3(.64,.51,.48),scorch);
                            local += float3(.105,.019,.003)*coast7*crust*(1-road7);
                            relief7 = (crust-.5)*(.035+.045*scorch);
                        }
                        else if (_OzAiTerrainProfile < 3.5)
                        {
                            // OZCrisp has already resolved the same pavement seams,
                            // bevels and rivets as the authored City material.
                            float road = smoothstep(.47,.53,field.r);
                            float2 paver = float2(w.x,-w.y)*.5;
                            float2 cell = floor(paver);
                            float2 q = frac(paver)-.5;
                            float2 edge = abs(q);
                            float kind = V5Hash(cell+81.33);
                            float variation = V5Hash(cell+49.24)-.5;
                            float clear7 = (1-road)*(1-coast7*.85);
                            local *= 1 + .28*variation*clear7 + .15*(wear-.5);
                            // The white side stripe follows the road boundary through
                            // bends. Only the center line and zebra stripes use lane ink.
                            float aa = clamp(.39*ozPxm,.006,.064);
                            float border = 1-smoothstep(.04-aa,.04+aa,abs(field.r-.686));
                            float paint = max(border,smoothstep(.26,.66,field.b));
                            local = lerp(local,float3(.46,.45,.43)*(.87+.25*wear),road*paint);
                            // Utility covers occupy one plate, leaving the four
                            // corner rivets and every crossing clear.
                            float service = V5Noise(cell*.21+41);
                            float metal = step(kind,.033+.085*smoothstep(.35,.8,service))*clear7*V5Resolved(ozPxm,3);
                            float panelD = max(edge.x-.296,edge.y-.262);
                            float cover = 1-smoothstep(-.012,.012,panelD);
                            float trim = 1-smoothstep(.005,.017,abs(panelD+.041));
                            float grille = step(.057,kind)*(1-smoothstep(.127,.151,edge.y))*
                                (1-smoothstep(.19,.21,edge.x))*smoothstep(.15,.31,abs(frac(q.x*18)-.5));
                            float bolt = 1-smoothstep(.009,.022,length(edge-float2(.225,.185)));
                            float rim7 = 1-smoothstep(.004,.016,abs(panelD));
                            local *= 1+metal*(-.24*cover+.20*trim+.55*bolt-.54*grille-.43*rim7);
                            // Material breaks along the slab grid at the cliff foot.
                            // The earth underneath continues through eroded corners.
                            float soil = V5Noise(w*.24 + V5Noise(w*.37)*.68);
                            float chip = V5Noise(w*1.3+47.1);
                            float pavement = zone.g+.40*(soil-.5)+.37*variation+.10*(chip-.5);
                            float slopeDust = smoothstep(.47,.54,pavement)*clear7;
                            float2 dustUV=float2(.78*w.x-.63*w.y,.63*w.x+.78*w.y);
                            float3 dust = SAMPLE_TEXTURE2D(_OzV7Ledge,sampler_DetailTex,dustUV*.14).rgb;
                            float2 gravel=dustUV*2.35 + float2(soil,wear)*.62;
                            float2 pebble=floor(gravel);
                            float2 seed=float2(V5Hash(pebble),V5Hash(pebble+57));
                            float2 offset=frac(gravel)-(.29+.42*seed);
                            float scatter=V5Hash(pebble+21);
                            float flecks=(1-smoothstep(.04,.18+.13*seed.y,length(offset)))*
                                smoothstep(.16,.60,scatter+.36*(soil-.5))*detail;
                            float3 earth=float3(.103,.070,.055)*(.51+.29*wear+.62*flecks+1.91*dust);
                            earth*=1-.28*smoothstep(.76,.97,zone.g);
                            local=lerp(local,earth,slopeDust);
                            ozNrm *= 1-slopeDust;
                            relief7=.013*flecks*slopeDust+metal*(1-slopeDust)*(.017*cover+.011*bolt-.014*rim7-.020*grille);
                            float face = smoothstep(.02,.31,-i.positionWS.y);
                            float damp = smoothstep(.14,.34,-i.positionWS.y+grit*.12);
                            local *= (1-.32*face) * lerp(float3(1,1,1),float3(.49,.53,.42),damp);
                        }
                        else
                        {
                            float drift = sin(w.x*2.7 + w.y*.75 + V5Noise(w*.17)*5);
                            float frost = (1-road7)*(1-iceGlaze)*smoothstep(.19,.7,zone.b);
                            local = lerp(local,pigment,lerp(.39,.66,road7)*(1-iceGlaze));
                            // Leave room for direct sunlight on snow. Packed tracks
                            // expose darker aggregate and remain distinct at midday.
                            local *= lerp(float3(1.32,1.21,1.08),float3(1,1,1),iceGlaze);
                            local *= 1 - .19*road7*(1-iceGlaze);
                            local *= 1 + frost*(drift*.027+grit*.058) - rubble*.045;
                            relief7 = frost*(drift*.019 + grit*.023);

                            // Wind deposits fine powder in broad patches between firmer crust.
                            // Use the existing road and shore fields to taper into exposed ground.
                            float drySnow = (1-smoothstep(.03,.28,field.r)) *
                                (1-smoothstep(.16,.54,field.g)) * (1-iceGlaze);
                            float2 windUV = float2(dot(w,float2(.14,.07)),dot(w,float2(-.11,.26)));
                            float swell = V5Noise(windUV + .38 * zone.b);
                            float crust = V5Noise(windUV*2.7 + .83*swell);
                            float powder = smoothstep(.27,.75,.73*swell+.27*crust);
                            local *= lerp((float3)1, lerp(float3(.82,.88,.94),
                                float3(1.055,1.04,1.015),powder),drySnow);
                            materialHeight += drySnow*(.17*swell+.042*crust);
                            snowSmoothness = lerp(snowSmoothness,lerp(.23,.095,powder),drySnow*.65);
                        }
                        albedo = local * lerp(zone.a,1,road7);
                        materialHeight += relief7*detail;
                        [branch] if (_OzTerrainV8 > .5)
                            materialHeight += OzSurfaceV8(albedo,w,road7,_OzAiTerrainProfile,iceGlaze);
                    }
                }
                if (_OzCraterRole > 1.5)
                {   // task_deformable_terrain: the crater decal on its own patch (UV1): no second draw, cannot z-fight
                    half4 dc = SAMPLE_TEXTURE2D(_OzCraterDecal, sampler_OzCraterDecal, i.uv1);
                    albedo = _OzCraterDecalMul > 0.5 ? albedo * lerp((half3)1, dc.rgb * 2, dc.a) : lerp(albedo, dc.rgb, dc.a);
                }
                half ozWetP = 0;                                                             // weather_l17_v1: damp ground + puddles (OpenZWet.hlsl)
                if (_OzWetness > 0.001) albedo = OZWetAlbedo(i.positionWS.xz, albedo, (half)normalize(i.normalWS).y, ozWetP);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.alpha = 1; s.metallic = 0; s.smoothness = snowSmoothness; s.occlusion = snowOcclusion; s.normalTS = half3(0, 0, 1);
                s.smoothness = lerp(s.smoothness,.91,iceGlaze * .94);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS; inputData.positionCS = i.positionCS;
                inputData.normalWS = NormalizeNormalPerPixel(i.normalWS);
                inputData.normalWS = OZDetailNormal(inputData.normalWS, ozNrm);                 // textures_v2 detail normal
                if (_OzAiTerrainV5 > .5)
                    inputData.normalWS = V5Normal(inputData.normalWS, i.positionWS, materialHeight);
                if (_OzArcticV6 > .5)
                    inputData.normalWS = normalize(inputData.normalWS + trailSlope);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fog; inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentPBR(inputData, s);
                if (iceGlaze > .01)
                {
                    float3 reflected = reflect(-inputData.viewDirectionWS,inputData.normalWS);
                    half horizon = pow(1 - saturate(dot(inputData.normalWS,inputData.viewDirectionWS)),3);
                    float2 reflectedSky = reflected.xz * 3 + i.positionWS.xz * .038;
                    half cloud = smoothstep(.36,.70,V5Noise(reflectedSky) * .72 + V5Noise(reflectedSky * 2.3) * .28);
                    c.rgb += half3(.19,.30,.40) * (.12 + .55*horizon) * (.25 + .75*cloud) * iceGlaze;
                }
                c.rgb = OZNightEnvFix(c.rgb, inputData, s, 0);                          // night_v2: ground = environment class
                if (_OzArcticV6 > .5)
                    c.rgb = c.rgb * (trailShade * OzL10DriftGround(i.positionWS.xz)) + albedo * OzL10AuroraGround(i.positionWS.xz);
                // soft warm shadows: shadowed sand keeps a warm bounce instead of going grey
                Light ml = GetMainLight(inputData.shadowCoord);
                half ndl = saturate(dot(inputData.normalWS, ml.direction));
                c.rgb += albedo * _ShadowTint.rgb * ml.color * ndl * (1 - ml.shadowAttenuation) * _ShadowLift;
                c.rgb += OZCloudSun(i.positionWS, albedo * ml.color * (ndl * ml.shadowAttenuation), _ShadowTint.rgb * _ShadowLift);   // cloud_shadows (1.5): a cloud takes its share of the direct sun and gives back the same share of the warm bounce (OzCloudShadow.hlsl; 0 = no cloud)
                // fog factor per pixel (the interpolated vertex factor darkened the whole floor on this 40k-triangle ground mesh)
                if (_OzWetness > 0.001)                                                      // weather_l17_v1: wet sheen, puddle reflections, drop ripples
                    c.rgb += OZWetSheen(i.positionWS, (half3)inputData.normalWS, (half3)inputData.viewDirectionWS, inputData.normalizedScreenSpaceUV, inputData.shadowCoord, ozWetP, ozPxm);
#if defined(_OZ_L07_GROUND)
                c.rgb += ozHeat + albedo * lerp((half)_MarkIO.z, (half)_MarkIO.w, ozRoadK) * _OZNight;   // night floor: roads keep reading in the dark
#endif
                [branch] if (_OzBiomeV7 > .5 && arcticV5)
                {
                    // Preserve snow texture as the brightest channel approaches
                    // display white, without shifting hue or lifting the shadows.
                    float peak = max(c.r,max(c.g,c.b));
                    float excess = max(0,peak-.72);
                    float rolloff = excess*excess/(.28+excess);
                    c.rgb *= 1 - rolloff/max(peak,.72);
                }
                c.rgb = MixFog(c.rgb, ComputeFogFactor(TransformWorldToHClip(i.positionWS).z));
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        // (no shadow caster: the ground receives shadows only; a borrowed caster self-shadowed the whole floor)
        // task_deformable_terrain: Sand's own depth passes (TeamLit's output: depth, normalised world normal) with the crater clip,
        // so the SSAO prepass sees the bowl, not the cut-away flat ground
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings vert(Attributes i) { Varyings o; UNITY_SETUP_INSTANCE_ID(i); o.positionWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); return o; }
            half frag(Varyings i) : SV_Target { OZCraterClip(i.positionWS); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings vert(Attributes i) { Varyings o; UNITY_SETUP_INSTANCE_ID(i); o.positionWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target { OZCraterClip(i.positionWS); return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
