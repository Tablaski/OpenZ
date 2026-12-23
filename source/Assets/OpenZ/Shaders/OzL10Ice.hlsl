                                                                                                                                         
                                                                                                                                        
                                                                                                                                        
                                                                                                                                       
                                                                                                                                       
                                                                                                                       
#ifndef OZ_L10_ICE_INCLUDED
#define OZ_L10_ICE_INCLUDED

#if defined(_WATER_L10_ICE)
// one sampler for all six (the water already uses most of the 16 sampler slots): trilinear, repeat, anisotropic
TEXTURE2D(_L10IceMask); TEXTURE2D(_L10IceNormal); TEXTURE2D(_L10IceWide); TEXTURE2D(_L10IceFine); TEXTURE2D(_L10IceClarity); TEXTURE2D(_L10IceFrost);
SAMPLER(sampler_trilinear_repeat_aniso4);
#define sampler_L10IceMask sampler_trilinear_repeat_aniso4
#define sampler_L10IceNormal sampler_trilinear_repeat_aniso4
#define sampler_L10IceWide sampler_trilinear_repeat_aniso4
#define sampler_L10IceFine sampler_trilinear_repeat_aniso4
#define sampler_L10IceClarity sampler_trilinear_repeat_aniso4
#define sampler_L10IceFrost sampler_trilinear_repeat_aniso4
#define OZL10_AIR_SAMPLER sampler_trilinear_repeat_aniso4   // 1.6 kit l10_u4: the northern lights in the ice (OzL10Air.hlsl), no new sampler
#include "OzL10Air.hlsl"

// the environment frame of the mask (world x -24..204, z -244..24: 228 x 268 m at 0.0654 m a texel)
static const float4 kL10IceEnv = float4(-24.0, -244.0, 1.0 / 228.0, 1.0 / 268.0);
                                                                                                                                 
static const half3 kL10IceBody  = half3(0.0782, 0.4452, 0.7011);
static const half3 kL10IceTint0 = half3(0.6308, 0.8550, 0.9560);
static const half3 kL10IceTint1 = half3(0.3813, 0.7011, 0.8879);
static const half3 kL10IceMilky = half3(0.5149, 0.7454, 0.8879);
static const half3 kL10IceBub   = half3(0.8550, 0.9301, 0.9560);
static const half3 kL10IceCrack = half3(0.9216, 0.9647, 0.9823);
static const half3 kL10IceDust  = half3(0.8879, 0.9131, 0.9387);

float2 OzL10Rot(float2 p, float deg) { float a = radians(deg), c = cos(a), s = sin(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }
float OzL10Hash(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
float OzL10Noise(float2 p)
{
    float2 i = floor(p), f = frac(p), u = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(OzL10Hash(i), OzL10Hash(i + float2(1, 0)), u.x), lerp(OzL10Hash(i + float2(0, 1)), OzL10Hash(i + float2(1, 1)), u.x), u.y);
}

// 1.6 kit l10_ice (DV213, View/OzL10IceView.cs): the crossings' slabs, globals set by the view on level 10 only (_OzL10IceSlabsOn 0 = as U3).
// Per map tile (90 x 110, read with LOAD: no sampler) R hole, G thin new ice (refreeze), B crack growth, A water in the cracks; the slab of
// each tile; a slab table (centre x, z in m, size in m, set x 4 + quarter turns); three crack stamps (effects kit T_IceCrack_Set*_Stage3:
// R core, G halo, B growth distance from the load, A water) read with the ice's shared sampler.
TEXTURE2D(_OzL10IceTiles); TEXTURE2D(_OzL10IceSlabIdx); TEXTURE2D(_OzL10IceSlabT);
TEXTURE2D(_OzL10IceStampA); TEXTURE2D(_OzL10IceStampB); TEXTURE2D(_OzL10IceStampC);
float _OzL10IceSlabsOn;
                                                                                                                                                
                                                                                                                                            
                                                                                                                                         
                                                                                                                                 
                                                                                                                                                
                                                                                                                                          
float4 _OzL10FordFx;
                                                                                                                                        
                                                                                                                                           
                                                                                                                                      
float _OzL10IceStampsOk;
// the even bed seen under ford ice (albedo; x the ice's own light, so dark at night). Skeptic 28 Nov: = View/OzL10Rim.cs BedFloorAlbedo
// (0.16 0.24 0.30), the floor exe g's ford ice already shows over deep water (measured sRGB 121 158 175), so the ice keeps exe g's colour and
// only the shapes from under the sheet go (the worker's 0.50 0.56 0.60 made all ford ice about 1.4 x brighter, unseen).
static const half3 kL10FordBed = half3(0.16, 0.24, 0.30);
TEXTURE2D(_OzL10Trail); float4 _OzL10TrailRect; float4 _OzL10TrailTx;   // round 3: the trail picture (View/OzL10Trails.cs), prints on the ice
static const half3 kL10OpenWater = half3(0.0137, 0.0423, 0.1070);   // #1F3A5C
static const half3 kL10CrackHalo = half3(0.8228, 0.9047, 0.9560);   // #EAF4FA

int2 OzL10Tile(float2 xz) { return int2((int)floor(xz.x * 0.5), (int)floor(-xz.y * 0.5)); }
float4 _OzFordGrid;
half4 OzL10TileAt(int2 t) { if (t.x < 0 || t.y < 0 || t.x >= (int)_OzFordGrid.x || t.y >= (int)_OzFordGrid.y) return half4(0, 0, 0, 0); return LOAD_TEXTURE2D(_OzL10IceTiles, t); }
half OzL10TileOpen(int2 t) { half4 s = OzL10TileAt(t); return s.r + s.g; }

                                                                                                                                     
                                                                                                                                                
                                                                                                                                          
bool OzL10HolePoly(float2 xz, int si, out float sd, out float dRay)
{
    sd = -1000.0; dRay = 1000.0;
    float4 h = LOAD_TEXTURE2D(_OzL10IceSlabT, int2(si, 1));
    if (h.z < 0.5) return false;
    float2 c = h.xy;
    float2 v[10];
    [unroll] for (int r = 0; r < 5; r++) { float4 q = LOAD_TEXTURE2D(_OzL10IceSlabT, int2(si, 2 + r)); v[2 * r] = q.xy; v[2 * r + 1] = q.zw; }
    bool inside = false; float dmin = 1000.0;
    [unroll] for (int j = 0; j < 9; j++)
    {
        float2 a = v[j], b = v[j + 1], e = b - a, pa = xz - a;
        float t = saturate(dot(pa, e) / max(dot(e, e), 1e-4));
        dmin = min(dmin, length(pa - e * t));
        float s1 = (a.x - c.x) * (xz.y - c.y) - (a.y - c.y) * (xz.x - c.x);
        float s2 = e.x * pa.y - e.y * pa.x;
        float s3 = (c.x - b.x) * (xz.y - b.y) - (c.y - b.y) * (xz.x - b.x);
        if (s1 >= 0.0 && s2 >= 0.0 && s3 >= 0.0) inside = true;
        float2 dv = normalize(a - c + 1e-4);
        float L = 0.8 + 0.9 * frac(sin(dot(a, float2(12.9898, 78.233))) * 43758.5453);
        float tr = clamp(dot(xz - a, dv), _OzL10FordFx.z > 0.5 ? -0.5 : 0.0, L);              // NO PLATE: the ray starts inside the star point, so it still meets the ragged edge
        dRay = min(dRay, length(xz - a - dv * tr) + 0.035 * max(tr, 0.0) / L);
    }
    sd = inside ? dmin : -dmin;
                                                                                                                                         
                                                                                                                                     
                                                                                                                                    
                                                                                                                                       
                                                                            
    if (_OzL10FordFx.z > 0.5) sd -= (float)(OzL10Noise(xz * 0.85 + 3.3) * 0.70 + OzL10Noise(xz * 2.9 + 9.1) * 0.30) * 0.42;
    return true;
}

// the mask under a broken / refreezing slab: open water with a broken edge (only along the sides whose neighbour tile is not open), then a
// grey slush skin (G under 0.25), then thin clear ice
void OzL10SlabMask(float2 xz, inout half4 m)
{
    if (_OzL10IceSlabsOn < 0.5) return;
    int2 t = OzL10Tile(xz); half4 s = OzL10TileAt(t);
    half me = s.r + s.g;
    if (me < 0.004) return;
    float2 f = frac(float2(xz.x, -xz.y) * 0.5);
    half n = (half)(OzL10Noise(xz * 2.7) * 0.6 + OzL10Noise(xz * 7.3) * 0.4);
    float d = 1.0;
    if (OzL10TileOpen(t + int2(-1, 0)) < 0.5 * me) d = min(d, f.x);
    if (OzL10TileOpen(t + int2(1, 0)) < 0.5 * me) d = min(d, 1.0 - f.x);
    if (OzL10TileOpen(t + int2(0, -1)) < 0.5 * me) d = min(d, f.y);
    if (OzL10TileOpen(t + int2(0, 1)) < 0.5 * me) d = min(d, 1.0 - f.y);
    half edge = (half)saturate((d - 0.05 - 0.18 * n) / 0.04);
    float hsd, hray; int hsi = (int)(LOAD_TEXTURE2D(_OzL10IceSlabIdx, t).r * 255.0 + 0.5) - 1;   // round 3: the crack-star outline, never the slab square
    bool hpoly = hsi >= 0 && OzL10HolePoly(xz, hsi, hsd, hray);
    if (hpoly) edge = (half)saturate((hsd + 0.03 * (n - 0.5)) / 0.025);
    if (_OzL10FordFx.x > 0.5 && hpoly)
    {   // kit l10_ford_fx, the refreeze: the hole closes from its broken edge inward (a ragged front of young grey skin, row 9 w = metres grown),
        // never a whole slab changing at once; when it has closed the thin ice thickens and the frost comes back with it
        float inset = LOAD_TEXTURE2D(_OzL10IceSlabT, int2(hsi, 9)).w;
        half n2 = (half)OzL10Noise(xz * 1.9 + 31.7);
        half open = (half)saturate((hsd - inset * (0.7 + 0.6 * n2) + 0.03 * (n - 0.5)) / 0.03);
        if (s.r > 0.004)
        {
            half skin = edge * (1.0 - open);
            m.r = lerp(m.r, 0.0, s.r * edge * open);
            m.r = lerp(m.r, max(s.g, (half)0.18), skin);
            m.b = lerp(m.b, (half)(0.22 + 0.5 * n), skin);
            m.g = lerp(m.g, m.g * 0.5, skin);                                               // (kit l10_polish_ice C-b: young ice keeps half of the crack network, never a blank plate)
        }
        else if (_OzL10FordFx.z > 0.5)
        {   // LOOK worker 30 Nov, NO PLATE. The closed hole (85 s on) was ONE flat sheet of thin clear ice with a hard 2.5 cm edge along
            // the polygon: no cracks, no frost, so it mirrored the sky far more than the lane round it (white under a storm sky) and read
            // as a pale tile-edged plate; where the painted lane has no ice (a ford's end over the bank) it even MADE ice. Now the young
            // ice is the lane's own ice with a patchy frost on it: it keeps the lane's crack network and its thickness mostly, is never
            // less dusted than the lane (so never shinier), fades out over 0.9 m toward the ragged outline, and thins out with time
            // (the view runs G from 0.3 to 0.9 while it thickens: OzL10IceView.FordFx.cs UploadFx).
            half young = (half)(1.0 - smoothstep(0.30, 0.95, s.g));
            half y2 = young * (half)smoothstep(0.0, 0.9, hsd) * (half)(0.45 + 0.55 * n2);
            m.r = lerp(m.r, max(s.g, (half)0.18), y2 * 0.55);
            m.b = lerp(m.b, max(m.b, (half)(0.16 + 0.42 * n)), y2 * 0.75);
            m.g = lerp(m.g, m.g * 0.65, y2);
        }
        else
        {
            half young = (half)(1.0 - smoothstep(0.30, 0.95, s.g));
            m.r = lerp(m.r, s.g, edge);
            m.b = lerp(m.b, lerp(m.b, (half)(0.08 + 0.34 * n), young), edge);
            m.g = lerp(m.g, m.g * (1.0 - 0.5 * young), edge);
        }
        return;
    }
    m.r = lerp(m.r, 0.0, s.r * edge);
    if (s.g > 0.004)
    {
        m.r = lerp(m.r, s.g, edge);
        m.b = lerp(m.b, s.g < 0.25 ? (half)(0.25 + 0.5 * n) : (half)0.06, edge);
        m.g = lerp(m.g, 0.0, edge);
    }
}

                                                                                                                
                                                                                                                                                      
                                                                                                                                                 
                                                                                                                     
static const half3 kL10CrackCore = half3(0.0080, 0.0290, 0.0480);
static const half3 kL10IceRim = half3(0.2086, 0.6514, 0.6308);   // sRGB #7ED3D0, the ice's thickness
half4 OzL10Stamp(int set, float2 uv)
{
    return set == 0 ? SAMPLE_TEXTURE2D(_OzL10IceStampA, sampler_L10IceMask, uv) : set == 1 ? SAMPLE_TEXTURE2D(_OzL10IceStampB, sampler_L10IceMask, uv)
                    : SAMPLE_TEXTURE2D(_OzL10IceStampC, sampler_L10IceMask, uv);
}
half OzL10StampBias(int set, float2 uv, float b)
{
    return set == 0 ? SAMPLE_TEXTURE2D_BIAS(_OzL10IceStampA, sampler_L10IceMask, uv, b).r : set == 1 ? SAMPLE_TEXTURE2D_BIAS(_OzL10IceStampB, sampler_L10IceMask, uv, b).r
                    : SAMPLE_TEXTURE2D_BIAS(_OzL10IceStampC, sampler_L10IceMask, uv, b).r;
}
half3 OzL10SlabCracks(float2 xz, half3 ice)
{
    if (_OzL10IceSlabsOn < 0.5) return ice;
    int2 t = OzL10Tile(xz); half4 s = OzL10TileAt(t);
    if (s.b < 0.004 && s.a < 0.004 && s.r + s.g < 0.004) return ice;
    int si = (int)(LOAD_TEXTURE2D(_OzL10IceSlabIdx, t).r * 255.0 + 0.5) - 1;
    if (si < 0) return ice;
    half lum = dot(ice, half3(0.2126, 0.7152, 0.0722));
    float hsd, hray;
    if (s.r + s.g > 0.004 && OzL10HolePoly(xz, si, hsd, hray))
    {
        float o = -hsd;                                                                       // metres outside the outline
        if (s.r > 0.004)
        {
            half rim = (half)(saturate(1.0 - o / 0.24) * step(0.0, o)) * s.r;
            ice = lerp(ice, kL10IceRim * (lum * 1.35 / 0.53), rim * 0.8);
            ice = lerp(ice, min(kL10OpenWater, ice), (half)(saturate(1.0 - o / 0.04) * step(0.0, o)) * 0.75 * s.r);
            ice = lerp(ice, min(kL10CrackCore, ice * 0.35), (half)(saturate(1.0 - hray / 0.055) * step(0.02, o)) * 0.9 * s.r);
        }
        else ice = lerp(ice, ice * 1.55, (half)saturate(1.0 - abs(hsd) / 0.06) * 0.6 * s.g);
    }
    if (s.b < 0.004 && s.a < 0.004) return ice;
    if (_OzL10IceStampsOk < 0.5) return ice;                                                  // FORD lane 2 Dec: no stamps, no star (never a fill)
    float4 tb = LOAD_TEXTURE2D(_OzL10IceSlabT, int2(si, 0));
    float2 uv = (xz - tb.xy) / max(tb.z, 1.0);
    int code = (int)(tb.w + 0.5), turns = code % 4, set = code / 4;
    [unroll] for (int k = 0; k < 3; k++) if (k < turns) uv = float2(-uv.y, uv.x);
    uv += 0.5;
    if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) return ice;
    half4 c = OzL10Stamp(set, uv);
    half cr = max(c.r, (half)saturate(OzL10StampBias(set, uv, 1.6) * 2.2));   // a blurred read: the line about 2x wider, no ghost lines
    half grow = (half)smoothstep(c.b - 0.03, c.b, s.b);
    half wetK = 0.5 * s.a * saturate(cr * 1.5) * c.a;                                                                                                                    
    ice = lerp(ice, min(kL10OpenWater, ice), wetK);
    half core = saturate(cr * grow);
    ice *= 1.0 + 0.35 * c.g * grow * (1.0 - core);
    ice = lerp(ice, min(kL10CrackCore * 4.0, ice * 0.42), 0.8 * core);
    return ice;
}
// 1.6 kit l10_ford_fx: the load's cracks as FRACTURES, never a fill. Lines only: every term below is multiplied by a read of the crack stamp's
// line channel, so no term can tint a slab, a tile or the stamp's square.
//   where    the stamp is laid from the LOAD POINT (the vehicle that cracked the slab, row 7), turned by a seeded angle and sized to reach the
//            slab's far corner, so the star starts under the tracks and never repeats; a second, smaller stamp (row 9) adds fine side branches
//            once the front has run a quarter of the way.
//   growth   the stamp's growth distance against the front (row 8 x): the cracks RUN outward; the newest 12 % of every line is whiter and
//            wider while it is fresh (row 8 z).
//   colour   white-blue fracture (the ice's own crack white x the ice's light: by night as dark as the ice, never a glow), its white fracture
//            plane read at two depths along the refracted view (it leans away from the camera like the sheet's own cracks), a crushed-ice halo
//            relative to the ice, and a hair-thin dark seam only in the very middle of a line seen close. At the critical stage (row 8 w) dark
//            water wells up INSIDE the lines between their white edges.
// lit = the ice's light (ambient + sun), off = the refracted view's shift in metres per metre of depth.
half3 OzL10SlabCracksFx(float2 xz, half3 ice, half3 lit, float2 off)
{
    if (_OzL10IceSlabsOn < 0.5) return ice;
    int2 t = OzL10Tile(xz); half4 s = OzL10TileAt(t);
    if (s.b < 0.004 && s.r + s.g < 0.004) return ice;
    int si = (int)(LOAD_TEXTURE2D(_OzL10IceSlabIdx, t).r * 255.0 + 0.5) - 1;
    if (si < 0) return ice;
    half lum = dot(ice, half3(0.2126, 0.7152, 0.0722));
    half3 fracture = kL10IceCrack * lit;
    float hsd, hray;
    if (s.r + s.g > 0.004 && OzL10HolePoly(xz, si, hsd, hray))
    {
        float o = -hsd;                                                                       // metres outside the outline
        if (s.r > 0.004)
        {   // the hole's broken edge: the blue-green thickness, its water line, and white radial fractures out of the star's points
            half rim = (half)(saturate(1.0 - o / 0.24) * step(0.0, o)) * s.r;
            ice = lerp(ice, kL10IceRim * (lum * 1.35 / 0.53), rim * 0.8);
            ice = lerp(ice, min(kL10OpenWater, ice), (half)(saturate(1.0 - o / 0.04) * step(0.0, o)) * 0.75 * s.r);
            half ray = (half)(saturate(1.0 - hray / 0.07) * step(0.02, o)) * s.r;
            ice = lerp(ice, fracture, ray * 0.85);
            ice = lerp(ice, ice * 0.4, (half)(saturate(1.0 - hray / 0.016) * step(0.02, o)) * 0.6 * s.r);
        }
        else
        {                                                                                                                             
                                                                                                                                      
            half heal = (half)saturate(1.0 - abs(hsd) / 0.06) * 0.5 * (half)(1.0 - smoothstep(0.30, 0.95, s.g));
            if (_OzL10FordFx.z > 0.5) heal *= 0.6 * (half)smoothstep(0.50, 0.72, OzL10Noise(xz * 1.4 + 7.7));
            ice = lerp(ice, fracture, heal);
        }
    }
    if (s.b < 0.004) return ice;
    if (_OzL10IceStampsOk < 0.5) return ice;                                                  // FORD lane 2 Dec: no stamps, no star (never a fill)
    float4 q7 = LOAD_TEXTURE2D(_OzL10IceSlabT, int2(si, 7));
    float4 q8 = LOAD_TEXTURE2D(_OzL10IceSlabT, int2(si, 8));
    float4 q9 = LOAD_TEXTURE2D(_OzL10IceSlabT, int2(si, 9));
    half op = (half)saturate(q8.y);
    if (op < 0.004 || q7.w < 1.0) return ice;
    float2 dl = xz - q7.xy;
    float ca = cos(q7.z), sa = sin(q7.z);
    float2 uv = float2(ca * dl.x - sa * dl.y, sa * dl.x + ca * dl.y) / q7.w + 0.5;
    float2 ouv = float2(ca * off.x - sa * off.y, sa * off.x + ca * off.y) / q7.w;             // the refracted shift in stamp space, per metre of depth
    int set = (int)(q9.x + 0.5);
    half inS = (half)(step(0.0, uv.x) * step(0.0, uv.y) * step(uv.x, 1.0) * step(uv.y, 1.0));
    half4 c = OzL10Stamp(set, uv);
    half wide = (half)saturate(OzL10StampBias(set, uv, 1.6) * 2.2);                           // a blurred read: the line holds its width at the RTS distance
    half d1 = OzL10StampBias(set, uv + ouv * 0.12, 1.0);                                      // the fracture plane 12 cm and 26 cm down
    half d2 = OzL10StampBias(set, uv + ouv * 0.26, 1.5);
    half front = (half)q8.x;
    half grow = (half)smoothstep(c.b - 0.03, c.b, front) * inS * op;
    half tip = grow * (half)smoothstep(front - 0.14, front - 0.02, c.b) * (half)saturate(q8.z);   // the part that has just run
    half cr = max(c.r, wide * (half)saturate((front - 0.2) * 2.5));                         // a hairline (front 0.34) stays thin; the full width from the cracked stage
    half lineK = saturate(cr * grow);
    half plane = saturate(max(d1 * 0.6, d2 * 0.38) * grow);
    // the fine side branches: a second stamp of another set, smaller, its own turn; thin (the sharp read only), later than the main lines
    float c2a = cos(q9.y), s2a = sin(q9.y);
    float2 uv2 = float2(c2a * dl.x - s2a * dl.y, s2a * dl.x + c2a * dl.y) / max(q9.z, 1.0) + 0.5;
    half inS2 = (half)(step(0.0, uv2.x) * step(0.0, uv2.y) * step(uv2.x, 1.0) * step(uv2.y, 1.0));
    half4 b2 = OzL10Stamp(set == 2 ? 0 : set + 1, uv2);
    half fine = b2.r * (half)smoothstep(0.25 + 0.7 * b2.b - 0.03, 0.25 + 0.7 * b2.b, front) * inS2 * op * 0.6;
    // compose: depth first, then the halo, then the surface line, the seam, the water
    ice = lerp(ice, fracture, plane * 0.5);
    ice *= 1.0 + 0.30 * c.g * grow * (1.0 - lineK);
    ice = lerp(ice, fracture, saturate(lineK * (0.82 + 0.5 * tip) + fine * 0.7));
    half seam = (half)saturate((c.r - 0.72) * 3.6) * grow;
    ice = lerp(ice, ice * 0.4, seam * 0.5);
    half wetK = (half)saturate(q8.w) * saturate(c.r * 1.5) * c.a * grow;                                                                         
    ice = lerp(ice, min(kL10OpenWater * lit * 1.6, ice), wetK * 0.7);
    return ice;
}
half4 OzL10IceMask(float2 xz) { half4 m = SAMPLE_TEXTURE2D(_L10IceMask, sampler_L10IceMask, (xz - kL10IceEnv.xy) * kL10IceEnv.zw); OzL10SlabMask(xz, m); return m; }   // 1.6 kit l10_ice: + the broken / refreezing slabs
// the mask edge is angular (0.05 m softening in the picture): ice where R > 0.15
half OzL10IceCover(half4 m) { return (half)smoothstep(0.12, 0.17, m.r); }
                                                                                                                                          
                                                                                                                                   
                                                                                                                 
float4 _OzL10BedFloor;
half3 OzL10BedClamp(half3 under, half3 lightN) { return _OzL10BedFloor.w > 0.5 ? max(under, (half3)_OzL10BedFloor.xyz * lightN) : under; }
// the ice's own surface: T_Ice_Normal at a 2 m tile, strength 0.18 (no flow, no waves)
half2 OzL10IceSlope(float2 xz) { return UnpackNormalScale(SAMPLE_TEXTURE2D(_L10IceNormal, sampler_L10IceNormal, xz * 0.5), 0.18).xy; }
                                                                                                                                              
                                                                                                                                            
                                                                                                                                         
                                                                                                                                         
                                                                                                                                          
                                                                                                                                    
                                                                                   
float OzL10FarK(float3 P, float d0, float d1) { return smoothstep(d0, d1, distance(_WorldSpaceCameraPos.xyz, P)); }
float3 OzL10NoiseD(float2 p)   // OzL10Noise with its gradient: x value, yz d/dp
{
    float2 i = floor(p), f = frac(p), u = f * f * (3.0 - 2.0 * f), du = 6.0 * f * (1.0 - f);
    float a = OzL10Hash(i), b = OzL10Hash(i + float2(1, 0)), c = OzL10Hash(i + float2(0, 1)), e = OzL10Hash(i + float2(1, 1));
    float k = a - b - c + e;
    return float3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y, du * float2(b - a + k * u.y, c - a + k * u.x));
}
half2 OzL10IceSlopeRead(float2 xz, float deg, float tile, float2 ofs)
{
    half2 s = UnpackNormalScale(SAMPLE_TEXTURE2D(_L10IceNormal, sampler_L10IceNormal, OzL10Rot(xz, deg) / tile + ofs), 0.18).xy;
    return (half2)OzL10Rot((float2)s, -deg);
}
// 1.6 kit l10_ice_gloss_back_fix1: the OLD 2 m read (same picture, tile, strength and turn) shifted by a random offset per cell v of a
// triangle grid. SampleGrad with the derivatives of the unshifted uv: no wrong mip at the cell edges, and no implicit derivative, so it may
// run inside a branch.
half2 OzL10IceSlopeCell(float2 uv, float2 dx, float2 dy, float2 v)
{
    float2 o = float2(OzL10Hash(v), OzL10Hash(v + float2(37.0, 17.0)));
    return UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_L10IceNormal, sampler_L10IceNormal, uv + o, dx, dy), 0.18).xy;
}
// The ford ice's surface (kit l10_ice_gloss_back_fix1, N92). The old 2 m read hex-tiled at every distance: three reads with a random shift
// per vertex of a 2.5 m triangle grid, weights squared and normalised, the sum divided by sqrt(sum w^2) so the slope is as steep in the
// blend zones as in the cell middles. Neighbouring cells never line up: no 2 m grid from high up; sparkle count and size as the old read.
// duvx / duvy = ddx / ddy of P.xz * 0.5, taken by the caller OUTSIDE its ice branch (OpenZWaterV4.shader).
half2 OzL10IceSlopeFar(float3 P, float2 duvx, float2 duvy)
{
    float2 xz = P.xz, uv = xz * 0.5;
    float2 st = xz / 2.5;
    float2 sk = float2(st.x - 0.57735027 * st.y, 1.15470054 * st.y);
    float2 b = floor(sk), f = sk - b;
    float fz = 1.0 - f.x - f.y, s = step(0.0, -fz), s2 = 2.0 * s - 1.0;
    float3 w = max(float3(-fz * s2, s - f.y * s2, s - f.x * s2), 0.0);
    w *= w; w /= dot(w, float3(1.0, 1.0, 1.0));
    return (OzL10IceSlopeCell(uv, duvx, duvy, b + float2(s, s)) * (half)w.x
          + OzL10IceSlopeCell(uv, duvx, duvy, b + float2(s, 1.0 - s)) * (half)w.y
          + OzL10IceSlopeCell(uv, duvx, duvy, b + float2(1.0 - s, s)) * (half)w.z) * (half)rsqrt(dot(w, w));
}

// one crack layer read at n depths along the refracted view: a thin bright line at the surface and its white fracture plane fanning
// down on the side away from the camera
half OzL10CrackLayer(TEXTURE2D_PARAM(tex, smp), float2 xz, float2 off, float deg, float tile, float dmax, int n, half density)
{
    half best = 0.0, a0 = 1.0;
    [unroll] for (int i = 0; i < 8; i++)
    {
        if (i >= n) break;
        float di = dmax * i / max(n - 1, 1);
        float2 uv = OzL10Rot(xz + off * di, deg) / tile;
        half4 w = i == 0 ? SAMPLE_TEXTURE2D(tex, smp, uv) : SAMPLE_TEXTURE2D_BIAS(tex, smp, uv, 1.0);
        if (i == 0) a0 = w.a;
        half c = w.r * (half)smoothstep(w.b, w.b + 0.08, density) * (half)(w.g * dmax >= di) * (half)(1.0 - 0.45 * i / max(n - 1, 1));
        best = max(best, c);
    }
    return best * (half)(0.55 + 0.45 * a0);
}

// the ice colour (linear, lit, before fog). under = what the open water would show here (body over the refracted bed); N = the ice
// normal; sky = the water's sky reflection along N. hq 0 = the LOW look (one crack read, no bubbles).
half3 OzL10IceShade(float3 P, half3 V, half3 N, half4 M, half3 under, half3 sunColor, half3 L, half shadow, half3 ambient, half3 sky,
                    half night, int hq)
{
    float2 xz = P.xz;
    float2 vxz = V.xz;
    float2 off = -vxz / (1.31 * sqrt(max(1.0 - dot(vxz, vxz) / 1.716, 0.05)));       // refracted view ray: metres of shift per metre of depth
    half3 lit = ambient + sunColor * (saturate(L.y) * shadow);

                                                                                                                                           
                                                                                                                                         
                                                                                                                                             
                                                                                                                                            
                                                                                                                                           
                                                                                                                  
                                                                                                                                          
                                               
#if defined(OPENZ_WATER_CONTACT_INCLUDED)
    if (_OzL10FordFx.x > 0.5) under = lerp(under, kL10FordBed * lit, (half)saturate(_OzL10FordFx.y));
#endif

    // see-through: the water under the ice, tinted (thin ice clearer, thick ice bluer), a little body scatter
    half3 tint = lerp(kL10IceTint0, kL10IceTint1, M.r);
                                                                                                                                    
                                                                                                      
    half3 ice = lerp(under * tint, kL10IceBody * lit, 0.38);

    // milky / white ice patches (1-4 m)
    half cl1 = SAMPLE_TEXTURE2D(_L10IceClarity, sampler_L10IceClarity, xz / 10.0).r;
    half cl2 = SAMPLE_TEXTURE2D(_L10IceClarity, sampler_L10IceClarity, OzL10Rot(xz, 40.0) / 23.0).r;
    half milky = saturate((half)smoothstep(0.2, 0.7, 0.5 * (cl1 + cl2)) * 0.8 + (M.r - 0.6) * 0.6);
    ice = lerp(ice, kL10IceMilky * lit, milky * 0.45);

    // bubbles at their own depth (2-25 cm)
    if (hq > 0)
    {
        half bd = SAMPLE_TEXTURE2D(_L10IceClarity, sampler_L10IceClarity, xz / 24.0).a;
        half bub = SAMPLE_TEXTURE2D(_L10IceClarity, sampler_L10IceClarity, (xz + off * (0.02 + 0.23 * bd)) / 24.0).g * 0.25 * (1.0 - milky);
        ice = lerp(ice, kL10IceBub * lit, bub);
    }

    // cracks: the wide network (24 m tile, 0.30 m deep, 8 reads) and the fine clusters (16 m, 0.12 m, 6 reads)
    half crack;
    if (hq > 0)
        crack = min(OzL10CrackLayer(TEXTURE2D_ARGS(_L10IceWide, sampler_L10IceWide), xz, off, 27.0, 24.0, 0.30, 8, M.g)
                  + OzL10CrackLayer(TEXTURE2D_ARGS(_L10IceFine, sampler_L10IceFine), xz, off, -13.0, 16.0, 0.12, 6, M.g), 1.0);
    else
        crack = OzL10CrackLayer(TEXTURE2D_ARGS(_L10IceWide, sampler_L10IceWide), xz, off, 27.0, 24.0, 0.30, 1, M.g);
    ice = lerp(ice, kL10IceCrack * lit, crack * 0.95);

    // snow dust: the mask's drift streaks, broken along the wind into pieces of at most about 1.2 m (9-R4)
    half fr = SAMPLE_TEXTURE2D(_L10IceFrost, sampler_L10IceFrost, xz / 6.0).r;
    half dust = (half)smoothstep(0.05, 0.8, M.b - 0.25 * (1.0 - fr));
    // (U3 Play look: the frost picture at a 1.2 m tile printed the same little chevrons in rows; a value noise along the wind never repeats)
    float2 pw = OzL10Rot(xz, -25.0);
    dust *= (half)smoothstep(0.3, 0.7, OzL10Noise(float2(pw.x / 1.2, pw.y / 0.5)) * 0.65 + OzL10Noise(float2(pw.x / 3.1, pw.y / 1.3) + 17.3) * 0.35);
    ice = lerp(ice, kL10IceDust * lit, dust * 0.55);

                                                                                                                                     
    [branch] if (_OzL10TrailTx.z > 0.5)
    {
        half4 trl = SAMPLE_TEXTURE2D_LOD(_OzL10Trail, sampler_L10IceMask, (xz - _OzL10TrailRect.xy) * _OzL10TrailRect.zw, 0);
        half scuff = (half)smoothstep(0.3, 0.85, trl.g);                                                                                                                               
        if (_OzL10FordFx.x > 0.5) ice = lerp(ice, max(ice, kL10IceDust * lit), scuff * 0.45);                                                                                                         
        else ice = lerp(ice, kL10IceDust * lit, scuff * 0.45);   // kit l10_owner28b: the prints no longer kill the sky sheen / glint round them (dust term removed: a darker patch)
    }
    // sky sheen (F0 0.06, Schlick), killed by dust, weaker on cracks
    half NdotV = saturate(dot(N, V));
    half F = (half)(0.06 + 0.94 * pow(1.0 - NdotV, 5.0));
    half rk = F * (1.0 - 0.85 * dust) * (1.0 - 0.5 * crack);
    ice = ice * (1.0 - rk) + sky * rk;

    // warm sun glitter: GGX at roughness 0.04 on the 2 m normal, x 1.8, faded by dust and cracks (not by milky under 0.5); a little
    // view bias by day (as the water's glints) so the streak of concept C5 lands in the RTS camera's frame
    half3 gl = SafeNormalize(lerp(float3(L), float3(reflect(-V, half3(0.0, 1.0, 0.0))), 0.3 * (1.0 - night)));
    half3 H = SafeNormalize(float3(gl) + float3(V));
    half NdotH = saturate(dot(N, H));
    half rough = lerp((half)0.04, (half)0.25, saturate(milky - 0.5) * 2.0);
    half a2 = max(rough * rough * rough * rough, (half)1e-5);
    half dd = NdotH * NdotH * (a2 - 1.0) + 1.0;
    half D = a2 / (3.14159265 * dd * dd);
    half glint = min(D * F * 0.25 / max(NdotV, (half)0.2), (half)6.0) * saturate(dot(N, gl)) * 1.8;
    glint *= (1.0 - dust) * (1.0 - crack) * saturate(L.y * 4.0) * shadow * (1.0 - 0.85 * night);
    // 1.6 kit l10_u4: the northern lights on a clear night: their reflection (lifted into the sky band: the game camera looks steeply
    // down) and their light; 0 by day, in a storm and with the switch off
    ice += OzL10AuroraSky(reflect(-V, N), 0.55) * (0.3 + 2.0 * rk) * (1.0 - 0.7 * dust) + OzL10AuroraGround(xz) * 0.6;
    if (_OzL10FordFx.x > 0.5) ice = OzL10SlabCracksFx(xz, ice, lit, off);   // 1.6 kit l10_ford_fx: running white fractures from the load point
    else ice = OzL10SlabCracks(xz, ice);   // 1.6 kit l10_ice: the load's cracks on a crossing slab (View/OzL10IceView.cs)
    return ice + sunColor * glint;
}
                                                                                                                                              
                                                                                                                                      
#define OZL10_ICE_REFLK(k) ((half)(1.0 - (_OzL10FordFx.x > 0.5 ? 0.9 : 0.6) * (k)))
#else
#define OZL10_ICE_REFLK(k) ((half)1.0)
#endif

#endif
