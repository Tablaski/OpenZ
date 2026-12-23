                                                                                                                                     
                                                                                                                                     
                                                                                                                                     
                                                                                                                                       
                                           
#ifndef OZ_SNOW_COVER_INCLUDED
#define OZ_SNOW_COVER_INCLUDED

float _OzSnowAmount;                                                                    // 0 = off (every level but 10); 0.15 on level 10
TEXTURE2D(_OzSnowEdgeNoise); SAMPLER(sampler_OzSnowEdgeNoise);                          // T_SnowCover_EdgeNoise: R lumpy edge, G mid, B crumbs, A drip

// the map ground's snow colour (its paint median sRGB 232 237 245), linear
static const half3 kOzSnowColor = half3(0.8070, 0.8469, 0.9131);

half4 OzSnowTri(float3 p, float3 n)
{
    float3 w = pow(abs(n), 4.0); w /= max(w.x + w.y + w.z, 1e-4);
    float3 q = p / 3.0;                                                                 // 3 m tile
    return SAMPLE_TEXTURE2D(_OzSnowEdgeNoise, sampler_OzSnowEdgeNoise, q.zy) * w.x
         + SAMPLE_TEXTURE2D(_OzSnowEdgeNoise, sampler_OzSnowEdgeNoise, q.xz) * w.y
         + SAMPLE_TEXTURE2D(_OzSnowEdgeNoise, sampler_OzSnowEdgeNoise, q.xy) * w.z;
}

                                                                                                                     
                                                                                                                                     
                                                                                  
void OzSnowCoverApply(inout SurfaceData s, float3 positionWS, float3 normalWS, half keep, half tAdd)
{
    half4 e = OzSnowTri(positionWS, normalWS);
    half t = (half)(1.0 - 3.0 * _OzSnowAmount) + tAdd;
    half k = (half)normalWS.y + (e.r * 0.6 + e.g * 0.3 + e.b * 0.1 - 0.5) * 0.55;
    half cover = smoothstep(t - 0.06, t + 0.06, k);
    half drip = e.a * smoothstep(t - 0.22, t - 0.06, k) * (1.0 - cover);                // icy drips just under the cap line
    cover *= 1.0 - saturate(keep); drip *= 1.0 - saturate(keep);
    half m = max(cover, drip * 0.45);
    s.albedo = lerp(s.albedo, kOzSnowColor, m);
    s.smoothness = lerp(s.smoothness, (half)0.18, cover);
    s.metallic *= 1.0 - cover;
}

// Rails retain a fine white crest. Wind packs loose snow onto the deck
// shoulders while two vehicle tracks and partial steel joints remain visible.
// No second mesh, physics geometry, or object that can survive a bridge collapse.
void OzCrossingSnow(inout SurfaceData s, float3 p, float3 n, float4 deck)
{
    float2 uv = deck.w > 0 ? p.xz : p.zx;
    float run = uv.y;
    float offset = uv.x - deck.x;
    float crossDeck = abs(offset) / deck.y;
    half4 bank = SAMPLE_TEXTURE2D(_OzSnowEdgeNoise,sampler_OzSnowEdgeNoise,uv*float2(.167,.146));
    half4 grit = SAMPLE_TEXTURE2D(_OzSnowEdgeNoise,sampler_OzSnowEdgeNoise,uv*float2(.981,.637));
    half clumps = (bank.g*.47 + bank.r*.31 + grit.b*.22) - .5;
    float crest = smoothstep(deck.z+.23,deck.z+.57,p.y);
    float slope = smoothstep(.57,.942,n.y);
    float rim = smoothstep(.52,.92,crossDeck+clumps*.86);
    float rut = 1.-smoothstep(.085,.295,abs(abs(offset+bank.b*.068)-.98));
    float settled = smoothstep(.075,.284,clumps + .061*bank.b);
    half coat = saturate(.049+.22*grit.b + .59*settled + .84*rim);
    coat *= 1.-.86*rut;
    coat = lerp(coat,.85+.15*grit.g,crest) * slope;
    s.albedo = lerp(s.albedo, kOzSnowColor*(.70+.18*grit.r+.12*bank.b),coat);
    s.metallic *= 1.-coat;
    s.smoothness = lerp(s.smoothness,.175h,coat);
}

#endif
