                                                                                                                                      
                                                                                                                                      
                                                                                                                                      
                                                                                                      
                                                                                                                                     
                                                                                                                               
Shader "OpenZ/L10Sky"
{
    Properties
    {
        _SkyTop ("Zenith", Color) = (0.55, 0.68, 0.88, 1)
        _Horizon ("Horizon", Color) = (0.86, 0.90, 0.96, 1)
        _Exponent ("Gradient exponent", Range(0.1, 3)) = 0.6
        _StormGrey ("Storm sky (sRGB #A9B6BF)", Color) = (0.66, 0.71, 0.75, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OzL10Air.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _SkyTop, _Horizon, _StormGrey; half _Exponent;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            // kit sky16_stars_small: the star field. The sky is cut into the six faces of a cube, each face into OZ_STAR_CELLS x
            // OZ_STAR_CELLS cells; a cell holds at most one star (lit with a chance that follows the cell's solid angle, so the sky is
            // evenly filled), at a fixed random point inside it (kept OZ_STAR_KEEP radians clear of the cell's edges, so no disc is ever
            // cut), drawn as a round antialiased disc. Size: OZ_STAR_DEG0 + OZ_STAR_DEG1 x b^6 degrees wide (b = the star's brightness
            // number), held between the pixel limits (px at 1440 lines, scaled with the screen height): most stars 2.0-3.4 px, the few
            // brightest at most 4.4 px (about 5 px as seen after the tone map); in the 60-degree first-person view at 1080 lines 1.5-2.3 px (before: facets of 3-4 px; in the polar
            // film at 46 degrees: 6-7 px, up to 11-13 px). Twinkle: the same 0.6 +- 0.4 at 2 rad/s as before, each star with its own phase
            // (before, every lit cell's phase was within 0.22 rad of the others: the whole sky pulsed at once). Colour, weather and night
            // factors, the moon, the northern lights and the gradient are untouched (frag below). No keyword, no property, no texture.
            static const float OZ_STAR_CELLS = 96.0;                          // cells per cube face side
            static const float OZ_STAR_LIT = 0.17;                            // share of cells lit at a face centre (less toward the corners)
            static const float OZ_STAR_DEG0 = 0.075, OZ_STAR_DEG1 = 0.080;    // diameter in degrees: every star; extra for the brightest
            static const float OZ_STAR_PXMIN0 = 2.0, OZ_STAR_PXMIN1 = 1.0;    // diameter floor (px at 1440 lines): every star; extra brightest
            static const float OZ_STAR_PXMAX0 = 3.4, OZ_STAR_PXMAX1 = 1.0;    // diameter cap (px at 1440 lines): every star; extra brightest
            static const float OZ_STAR_KEEP = 0.002;                          // radians kept clear of a cell's edge
            float OzStarHash(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }
            float3 OzStarFaceDir(float face, float2 uv)                       // face 0/1 = +x/-x (uv = z, y), 2/3 = +y/-y (x, z), 4/5 = +z/-z (x, y)
            {
                float sg = (face == 1.0 || face == 3.0 || face == 5.0) ? -1.0 : 1.0;
                if (face < 1.5) return float3(sg, uv.y, uv.x);
                if (face < 3.5) return float3(uv.x, sg, uv.y);
                return float3(uv.x, uv.y, sg);
            }
            float OzL10Stars(float3 d, float t)                               // d: unit view direction; t: weather time (s)
            {
                float pix = max(max(length(ddx(d)), length(ddy(d))), 1e-6);   // radians per pixel here
                float3 a = abs(d); float face; float2 uv;
                if (a.x >= a.y && a.x >= a.z) { face = d.x > 0.0 ? 0.0 : 1.0; uv = d.zy / a.x; }
                else if (a.y >= a.z)          { face = d.y > 0.0 ? 2.0 : 3.0; uv = d.xz / a.y; }
                else                          { face = d.z > 0.0 ? 4.0 : 5.0; uv = d.xy / a.z; }
                float n = OZ_STAR_CELLS;
                float2 c = min(floor((uv * 0.5 + 0.5) * n), n - 1.0);
                float2 cc = (c + 0.5) / n * 2.0 - 1.0;                        // the cell's centre on the face
                float g = 1.0 + dot(cc, cc);
                float lit = OzStarHash(float3(c, face)) < OZ_STAR_LIT * rsqrt(g) / g ? 1.0 : 0.0;   // x g^-1.5
                float cellRad = 2.0 / (n * g);                                // the cell's narrowest angular width (a lower bound)
                float m = saturate(OZ_STAR_KEEP / cellRad);                   // share of the cell kept clear on each side
                float2 j = float2(OzStarHash(float3(c, face + 11.0)), OzStarHash(float3(c, face + 23.0)));
                float3 s = normalize(OzStarFaceDir(face, (c + m + (1.0 - 2.0 * m) * j) / n * 2.0 - 1.0));
                float b = OzStarHash(float3(c, face + 37.0));                 // brightness number 0..1
                float k = b * b * b; k *= k;                                  // b^6: a few big ones
                float sc = clamp(_ScreenParams.y / 1440.0, 0.5, 2.0);
                float dpx = clamp(radians(OZ_STAR_DEG0 + OZ_STAR_DEG1 * k) / pix, (OZ_STAR_PXMIN0 + OZ_STAR_PXMIN1 * k) * sc,
                                  (OZ_STAR_PXMAX0 + OZ_STAR_PXMAX1 * k) * sc);
                float r = min(0.5 * dpx, OZ_STAR_KEEP / pix - 0.5);           // never over the cell's edge
                float cover = saturate(r + 0.5 - length(d - s) / pix);
                float tw = 0.6 + 0.4 * sin(t * 2.0 + OzStarHash(float3(c, face + 53.0)) * 6.2831853);
                return lit * cover * (0.7 + 0.3 * b * b) * tw * saturate(s.y * 5.0);
            }
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.dir = i.pos.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 c = lerp(_Horizon.rgb, _SkyTop.rgb, pow(saturate(d.y), _Exponent));
                half w = (half)saturate(_OzL10Wx.x);
                c = lerp(c, _StormGrey.rgb * max(dot(_Horizon.rgb, half3(0.33, 0.33, 0.34)) * 1.1, 0.12), w * 0.85);
                // stars on clear nights: kit sky16_stars_small, small round points (OzL10Stars above)
                half star = (half)OzL10Stars(d, _OzL10SnowOff.w);
                c += star * (half)(_OzL10Aurora.y * (1.0 - w)) * half3(0.85, 0.9, 1.0);
                c += OzL10AuroraSky(d, 1.0);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
