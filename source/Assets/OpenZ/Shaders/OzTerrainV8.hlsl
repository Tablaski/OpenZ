// OpenZ-VK. Sample campaign materials in world space with the converted grid's own masks.
TEXTURE2D(_V8Grain);
TEXTURE2D(_V8Surface);
TEXTURE2D(_V8Grass);
TEXTURE2D(_V8Soil);
TEXTURE2D(_V8Dust);
TEXTURE2D(_V8Rock);
TEXTURE2D(_V8Noise);
TEXTURE2D(_V8Wind);
SAMPLER(sampler_V8Grain);
#define V8_SAMPLE(tex,uv) SAMPLE_TEXTURE2D(tex,sampler_V8Grain,uv)

float OzSurfaceV8(inout half3 colour, float2 p, float road, float biome, float ice)
{
    bool volcanic = biome == 2;
    float2 r = float2(.8*p.x-.6*p.y,.6*p.x+.8*p.y);
    half3 grain = V8_SAMPLE(_V8Grain,p*(volcanic ? .171 : .1481)).rgb-.5;
    half4 dirt = V8_SAMPLE(_V8Noise,r*.189+grain.xy*.046);
    half4 patch = V8_SAMPLE(_V8Noise,p*.0241+dirt.ba*.013);
    half3 bed = V8_SAMPLE(_V8Soil,r*(volcanic ? .08631 : .0946)+dirt.rg*.003).rgb;
    half3 cover = V8_SAMPLE(_V8Grass,r*(volcanic ? .2007 : .158)+patch.gb*.009).rgb;
    half3 shoulder = V8_SAMPLE(_V8Dust,p*float2(.042,.068)+patch.rg*.022).rgb;
    half3 rock = V8_SAMPLE(_V8Rock,r*.056).rgb;
    half3 lane = V8_SAMPLE(_V8Surface,p*.091+grain.xy*.0019).rgb;
    half drift = V8_SAMPLE(_V8Wind,r*float2(.014,.081)+_Time.y*.003).r;
    half3 soil = lerp(bed,cover,patch.g);
    if (biome == 1) soil = lerp(rock,bed,drift);
    if (volcanic) soil = lerp(soil,rock,dirt.r);
    if (biome == 3) soil = lerp(rock,shoulder,patch.g);
    if (biome == 5) soil = lerp(soil,shoulder,drift);
    half3 paint = lerp(soil,lane,saturate(road));
    half3 detail = (paint-.5)*.24 + grain*.32 + (drift-.5)*.08;
    half3 tint = clamp(detail,-.2,.2)*(1-saturate(ice));
    colour *= 1+tint;
    return .016*clamp(tint.g*5,-1,1);
}
#undef V8_SAMPLE
