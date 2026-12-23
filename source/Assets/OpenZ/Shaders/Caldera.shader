Shader "OpenZ/Caldera"
{
    Properties
    {
        [NoScaleOffset] _Clinker ("Angular aggregate",2D) = "gray" {}
        [NoScaleOffset] _District ("Ground layers",2D) = "black" {}
        [NoScaleOffset] _Relief ("Footprint",2D) = "black" {}
        [NoScaleOffset] _Strata ("Lava-field fracture and relief",2D) = "gray" {}
        [NoScaleOffset] _RoadProfiles ("Lane, markings, rubber and heat",2D) = "black" {}
        _Rugged ("Volcano pass",Float) = 0
        [NoScaleOffset] _Grain ("Detail",2D) = "gray" {}
        [NoScaleOffset] _Ash ("Ash",2D) = "gray" {}
        [NoScaleOffset] _Basalt ("Basalt",2D) = "gray" {}
        _Area ("Dimensions, province and surface",Vector) = (100,100,0,0)
        [HideInInspector] _OzCraterRole ("Crater role",Float) = 0
        [HideInInspector] _OzCraterDecalMul ("Multiply",Float) = 1
        [HideInInspector] [NoScaleOffset] _OzCraterDecal ("Detail",2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Area;
            float _Rugged;
            float _OzCraterRole, _OzCraterDecalMul;
        CBUFFER_END
        float4 _OzCraters[12]; float _OzCraterCount;
        float _CalderaNight;
        struct Vertex
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
            float2 decal : TEXCOORD1;
        };
        struct Pix
        {
            float4 positionCS : SV_POSITION;
            float3 ws : TEXCOORD0;
            half3 n : TEXCOORD1;
            half4 c : TEXCOORD2;
            float2 uv : TEXCOORD3;
            float2 decal : TEXCOORD4;
            half fog : TEXCOORD5;
        };
        Pix Vert(Vertex i)
        {
            Pix o;
            o.ws=TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS=TransformWorldToHClip(o.ws);
            o.n=TransformObjectToWorldNormal(i.normalOS);
            o.fog=ComputeFogFactor(o.positionCS.z);
            o.c=i.color;o.uv=i.uv; o.decal=i.decal;
            return o;
        }
        // Only clear scenery when the view travels from outside towards the playfield.
        // An observer looking out from the map always sees the full enclosing ridge.
        void Vis(Pix i)
        {
            if (_Area.w<.5 && _OzCraterRole>.5 && _OzCraterRole<1.5 && _OzCraterCount>.5)
            {
                [loop] for (int k=0;k<min((int)_OzCraterCount,12);k++)
                {
                    float2 d=i.ws.xz-_OzCraters[k].xy;
                    if(dot(d,d)<_OzCraters[k].z*_OzCraters[k].z) clip(-1);
                }
            }
            if (_Area.w>.5 && i.ws.y>1 && dot(i.ws-_WorldSpaceCameraPos,i.ws-_WorldSpaceCameraPos)<196.)
            {
                float2 edge=_Area.xy*.5;
                float2 p=i.ws.xz*float2(1,-1)-edge;
                float2 eye=_WorldSpaceCameraPos.xz*float2(1,-1)-edge;
                float2 margin=abs(p)-edge;
                float2 front=(eye-p)*sign(p);
                float2 gap=min(margin+5.0,front-1.6);
                if (max(gap.x,gap.y)>0)
                {
                    float k=i.ws.y / max(1.0, _WorldSpaceCameraPos.y-i.ws.y);
                    float2 atGround=p+(p-eye)*k;
                    float2 over=abs(atGround)-edge;
                    float fade=smoothstep(-1.5,2.0,-max(over.x,over.y)) * smoothstep(0,4,max(gap.x,gap.y)) * smoothstep(1,4.5,i.ws.y);
                    float threshold=frac(52.982*frac(dot(floor(i.positionCS.xy),float2(.06711,.005837))));
                    clip(1.-fade*(1.-smoothstep(8.,14.,length(i.ws-_WorldSpaceCameraPos)))-threshold);
                }
            }
        }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_District); TEXTURE2D(_Clinker);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            TEXTURE2D(_Strata); SAMPLER(sampler_Strata);
            TEXTURE2D(_RoadProfiles); SAMPLER(sampler_RoadProfiles);
            TEXTURE2D(_Ash); SAMPLER(sampler_Ash);
            TEXTURE2D(_Basalt); SAMPLER(sampler_Basalt);
            TEXTURE2D(_OzCraterDecal); SAMPLER(sampler_OzCraterDecal);
            float _OzWetness;
            float2 Turn(float2 p){return float2(.819*p.x-.574*p.y,.574*p.x+.819*p.y);}
            float Noise(float2 p){return saturate(SAMPLE_TEXTURE2D(_Ash,sampler_Ash,p).r*14.5);}
            half Hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33); return frac((q.x+q.y)*q.z);
            }
            half3 Sq(half3 s){ return s*s; }
            half3 FloorTone(Pix i,inout half3 n,out half3 emit)
            {
                float2 p=i.ws.xz;
                half3 details=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p*.171).rgb-.5;
                float rough=Noise(Turn(p)*.114+details.xy*.03);
                float field=Noise(p*.021);
                float2 tc=p*float2(1,-1)/_Area.xy;
                float2 trim=saturate(6*min(tc,1-tc)*_Area.xy);
                float4 track=SAMPLE_TEXTURE2D(_RoadProfiles,sampler_RoadProfiles,tc)*trim.x*trim.y;

                // X/forward run-ins, buried scree, geology and hot boundaries.
                half4 district=SAMPLE_TEXTURE2D(_District,sampler_RoadProfiles,tc)*trim.x*trim.y;
                float2 chipsUV=p*.0718+float2(rough,field)*.0042;
                half4 chips=SAMPLE_TEXTURE2D(_Clinker,sampler_Strata,chipsUV);
                half4 fines=SAMPLE_TEXTURE2D(_Clinker,sampler_Strata,Turn(p)*.2007);
                half pit=saturate(district.g+(chips.a-.48)*.24);
                half fan=saturate(district.r*1.32-.09+(chips.a-.47)*.14);
                half fieldRock=saturate(district.b*.99+rough*.13-.05+(chips.a-.45)*.13);
                float suburb=_Area.z;
                float2 strataUV=Turn(p)*.03954+float2(rough,field)*.009;
                half4 soil=SAMPLE_TEXTURE2D(_Strata,sampler_Strata,strataUV);
                half4 gravel=SAMPLE_TEXTURE2D(_Strata,sampler_Strata,p*.08631-rough*.003);
                float taper=saturate(1-track.a*2)*trim.x*trim.y;
                track.a=saturate((track.a-.502)*2.02);
                float ridges=Noise(p*.42);
                half4 masks=lerp(i.c,half4(0,track.a*track.a,0,track.a),_Rugged);
                if (_OzCraterRole>1.5) masks=half4(0,0,0,0);
                float dx=max(.008,length(fwidth(p))*.51);
                float sd=(track.r-.5)*6;
                float grit=(rough-.31)*.42+details.b*.53+(ridges-.36)*.114;
                float jag=(soil.a-.32)*.287+(gravel.r-.5)*.216;
                float edge=sd+(grit+jag)*(suburb>1.5?.24:_Rugged>.5?1.38:1.04)+taper*(rough+soil.a-.71);
                edge+=_Rugged*(.213+.137*(soil.a-.38));
                float road=smoothstep(-.075-dx,.104+dx,edge);
                float border=1-smoothstep(.03,.143+dx,abs(edge+.03));
                float quarry=1-smoothstep(.09,1.56,abs(edge+.11));
                half3 dust=suburb<.5 ? half3(.30,.277,.311) : suburb<1.5 ? half3(.62,.523,.40) : half3(.324,.281,.312);
                half3 bitumen=suburb<.5 ? half3(.192,.184,.22) : suburb<1.5 ? half3(.342,.312,.27) : half3(.217,.193,.233);
                if (_Rugged>.5) { dust=half3(.288,.259,.228); bitumen=half3(.316,.325,.335); }
                float2 warp=p+(float2(rough,field)-.2)*.83;
                half crack=SAMPLE_TEXTURE2D(_Basalt,sampler_Basalt,Turn(warp)*.056).r;
                float sh=saturate(masks.b*1.25);
                float secondary=saturate(masks.a*.48+masks.g*.57);
                half erosion=saturate(taper*(1.15+rough*.25+soil.a*.26));
                half3 baseTone=lerp(dust,bitumen,lerp(road,.38,erosion));
                baseTone-=border*.059;
                half wind=Noise(float2(p.x*.028,p.y*.015)+rough*.006);
                half pocks=Noise(Turn(warp)*.49);
                half shoulder=quarry*quarry;
                baseTone+=wind*half3(.073,.051,.035)*(1-road*.59)*(1-.66*_Rugged);
                baseTone+=shoulder*half3(.052,.031,.014)*(rough+pocks-.67);
                baseTone*=.87+.34*rough+.26*field+.096*ridges+details.b*.61;
                baseTone*=1.0-(1-road)*(.12-saturate(crack)*.52);
                baseTone*=1-.38*sh;
                half veins=1-smoothstep(.109,.251,crack);
                baseTone*=1-.235*veins*(1-road*.86)*(.57+.43*field);
                half3 g=lerp(half3(.21,.156,.159),half3(.87,.755,.57),step(.5,suburb));
                baseTone=lerp(baseTone,g*(.76+rough*.52+crack*.38),secondary*(1-road*.66)*.62);
                emit=half3(.17,.023,.003)*pow(saturate(masks.g*1.15),1.85);
                if (suburb>1.5)
                {
                    // Aligned expansion joints, brass strip and fasteners in the iron deck.
                    const float pitch=2.40;
                    float2 uv=p/pitch;
                    float2 e=abs(frac(uv+.5)-.5)*pitch;
                    float pix=max(.017,max(fwidth(p).x,fwidth(p).y));
                    float gap=1-smoothstep(.014,.019+pix,min(e.x,e.y));
                    float rail=1-smoothstep(.007,.009+pix,min(abs(e.x-.081),abs(e.y-.081)));
                    float rivet=1-smoothstep(.038,.042+pix,length(e-.165));
                    float slot=max(0,1.0-pix*2.7);
                    baseTone=lerp(half3(.407,.375,.385),half3(.247,.236,.295),road);
                    baseTone*=.79+.177*Hash(floor(uv))+.12*field+.08*rough+.125*ridges+details.r*.255;
                    baseTone+=(-.091*gap+.032*rail+.067*rivet)*slot;
                    baseTone+=.152*border*(1-fan)*half3(1,.67,.26);
                    baseTone*=1-.31*sh;
                    // Thermal fatigue and brass deck markings; retain a clean lane centre.
                    baseTone+=half3(.071,.044,.015)*rail*slot;
                    float2 bolt=abs(e-.27);
                    float depress=1-smoothstep(.078,.08+pix,length(bolt));
                    float square=1-smoothstep(.042,.046+pix,max(bolt.x,bolt.y));
                    baseTone+=(-.123*depress+.188*square)*slot;
                    baseTone*=1-.09*veins;
                    emit+=half3(.116,.032,.003)*masks.a*masks.a;
                }
                // Broken shoulders, eroded stone chippings, compression rut and asphalt lips.
                float pebble=Noise(Turn(p)*1.32+details.xz*.19);
                float friable=1-smoothstep(.074+dx,.83+dx,abs(edge+.39));
                float wake=1-smoothstep(.048+dx,.194+dx,abs(edge+.444-grit*.27));
                float crest=1-smoothstep(.035,.104+dx,abs(edge-.068));
                float fractures=soil.b*saturate(.67+rough-.64*field);
                float verge=(1-smoothstep(.35,2.4,abs(edge+.44)))*saturate(1-erosion);
                if (suburb<1.5)
                {
                    half mantle=saturate(.61+rough*.36+details.b*.54);
                    baseTone=lerp(baseTone,dust*mantle*1.13,saturate(friable*(.34+pebble*.29)));
                    baseTone+=friable*(pebble-.36)*.203;
                    baseTone-=.045*wake*(.32+ridges);
                    baseTone+=crest*.054*saturate(.6+details.b-pocks*.41)*(1-erosion);
                    float lifted=saturate((.54-rough+details.r+.28*pocks)*1.28);
                    baseTone+=road*half3(.050,.047,.048)*(1-shoulder)*lifted;
                }
                // Vary the paint abrasion at three scales. Limit narrow lines to their pixel coverage.

                // Mineral flats are broken into fan-shaped scree at the foot of
                // columns, cooled flow fronts and finer drifts on the downslope.
                half loose=saturate(.38+chips.b-.417+(fines.b-.47)*.36);
                half scars=1-smoothstep(.262,.56,fieldRock+.156*(soil.a-.37));
                half ashFront=smoothstep(.51,.81,fieldRock+.12*(gravel.b-.25));
                half face=saturate(.22+pit*.72+scars*.38);
                half stoneTone=1+(.95*crack-.219)+.78*(loose-.40)+.28*(soil.a-.43);
                half3 natural=baseTone;
                half plate=0;
                half rockBase=pit*.69+(chips.a-.48)*.146;
                if (suburb<.5)
                {
                    half3 cooled=lerp(half3(.207,.211,.266),half3(.181,.166,.146),_Rugged);
                    half3 drift=lerp(half3(.49,.441,.438),half3(.443,.393,.301),_Rugged);
                    half3 earthy=lerp(half3(.339,.231,.2),half3(.254,.276,.19),_Rugged);
                    natural=lerp(natural,cooled*stoneTone,saturate(.54*scars+rockBase));
                    natural=lerp(natural,drift*(.79+.41*loose+(.42*wind-.16)),ashFront*(.75-.6*pit));
                    half band=smoothstep(.29,.385,fieldRock)*(1-smoothstep(.412,.488,fieldRock));
                    natural=lerp(natural,earthy*(.63+rough*.45+.45*loose),.64*band);
                    natural+=half3(.133,.073,.034)*saturate((soil.a-.41)*2.1)*saturate(pit+scars*.36);
                }
                else if (suburb<1.5)
                {
                    half chalk=smoothstep(.43,.81,fieldRock);
                    half rim=saturate((1-abs(fieldRock-.35)*9.1)*1.46);
                    half3 clay=lerp(half3(.346,.282,.229),half3(.816,.753,.62),smoothstep(.064,.591,fieldRock));
                    half3 crust=lerp(clay,half3(.9,.854,.763),chalk);
                    crust=lerp(crust,half3(.72,.494,.152),rim*(.44+.48*chips.a));
                    natural=lerp(natural,crust*(.767+.39*loose+.21*wind),.633);
                    natural=lerp(natural,half3(.368,.329,.28)*stoneTone,saturate(rockBase*1.25));
                    natural+=half3(.266,.203,.127)*smoothstep(.62,.854,chips.a)*pit;
                }
                else
                {
                    // Mill yards. Keep square panels around the machinery,
                    // dismantle runs of panels farther out and expose the fill.
                    float2 cell=floor(p/2.40);
                    float2 e=(frac(p/2.4)-.5)*2.4;
                    float2 d=min(1.2-abs(e),1.2);
                    half gap=smoothstep(.026,.11+dx,min(d.x,d.y));
                    half block=Hash(floor(cell*float2(.26,.32)));
                    half hash=Hash(cell+float2(5,-421));
                    half area=saturate(district.b+(block-.5)*.064);
                    plate=smoothstep(.352,.522,area+.095*(chips.a-.46)-pit*.17);
                    half3 slag=lerp(half3(.214,.202,.24),half3(.338,.317,.32),smoothstep(.02,.38,area));
                    slag*=.84+.237*rough+.26*wind;
                    slag*=stoneTone;
                    slag=lerp(slag,half3(.172,.159,.186)*stoneTone,pit*.65);
                    half oxide=smoothstep(.31,.77,fieldRock+chips.a*.24)*saturate(.9-Hash(cell*.88)*2.28);
                    half3 deck=natural*(.923+.12*block+.125*Hash(cell*.23));
                    deck=lerp(deck,half3(.361,.287,.268)*(.72+.73*loose),oxide*.77);
                    half steel=step(.497,area)*step(hash,.047);
                    half2 tail=abs(abs(e)-.876);
                    half rail=1-smoothstep(.036,.077+dx,min(tail.x,tail.y));
                    half pitmark=1-smoothstep(.059,.14+dx,length(tail));
                    half2 grill=abs(float2(e.x,e.y));
                    half grilleLine=1-smoothstep(.042,.083+dx,abs(frac(e.x/.342)-.5)*.342);
                    half slots=(1-smoothstep(.712,.74+dx,max(grill.x,grill.y)))*saturate(1-dx*3.78);
                    deck=lerp(deck,deck*half3(.627,.62,.635)+.052*rail+.12*pitmark+(.092-.191*grilleLine)*slots,steel*gap);
                    deck-=.029*(1-gap);
                    natural=lerp(slag,deck,plate);
                    half consumed=saturate(1-abs(area-pit*.17-.431)*7.3);
                    natural=lerp(natural,half3(.282,.223,.181)*(.621+loose),.72*consumed);
                }
                // Vary the road shoulder separately. The exposed lip breaks where
                // a garage track actually meets the macadam.
                half mat=1-smoothstep(.09,.528,road);
                half apron=saturate(fan*(1-road*.996)+erosion*.28*(1-road));
                half3 spall=suburb>1.5?half3(.286,.254,.241):suburb>.5?half3(.526,.413,.313):
                             _Rugged>.5?half3(.414,.353,.27):half3(.392,.331,.312);
                spall*=.842+loose*.394+.124*ridges;
                natural=lerp(natural,spall,verge*(1-fan)*(.48+.39*fines.a));
                baseTone=lerp(baseTone,natural,mat);
                baseTone*=1-(.072+.102*suburb)*road*(1-erosion)*smoothstep(.17,.43,gravel.a);
                baseTone=lerp(baseTone,spall,saturate(.91*apron));
                baseTone*=1-.147*fan*track.b;
                baseTone+=apron*(fines.b-.442)*.199;
                baseTone+=apron*(chips.b-.47)*.087;
                // Compacted gravel recedes into the paved road with a thin lip.
                float crown=smoothstep(.12,.92,road);
                float chip=smoothstep(.19,.624,.47*fines.b+.38*chips.b+.44*details.r);
                baseTone+=crown*(.046*(chip-.52)+.114*(gravel.a-.37));
                baseTone*=1-crown*(.153+.11*fines.a)*soil.b;
                baseTone+=half3(.084,.061,.043)*crown*(.65+.35*chip)*fan*shoulder;
                baseTone+=apron*half3(.082,.049,.015)*(1-smoothstep(.037,.129,abs(.327-fan)));
                baseTone+=.064*loose*verge*(1-road)*(1-fan);
                half rut=track.b*(.062+.131*apron);
                baseTone*=1-rut;
                half3 gn=half3(chips.x-.5,0,chips.y-.5);
                half3 gn2=half3(fines.x-.5,0,fines.y-.5);
                n=normalize(n+(gn*.973+gn2*.58)*saturate((face+.44*fan+.37*verge)*(1-.91*plate)*(1-.81*road)));
                float margin=suburb>1.5?.26:.205;
                float lWidth=suburb>1.5?.072:.044;
                float edgeStripe=1-smoothstep(lWidth*.36,lWidth+dx,abs(sd-margin+grit*.092));
                float hold=saturate((lWidth*1.72)/dx);
                float worn=saturate(.75+details.x*.78+rough*.41-.5*pebble-.16*field);
                half3 paint=suburb>1.5 ? half3(1,.714,.306) : suburb>.5 ? half3(.996,.81,.48) : half3(.90,.862,.735);
                half strength=suburb>1.5?.65:.395;
                float brush=edgeStripe*hold*strength*(1-erosion)*lerp(1,.22,_Rugged);
                float paintMask=saturate(brush*(1-saturate(fan*1.65))+track.g*1.06)*worn*road*(1-.82*erosion);
                if(suburb>1.5) emit+=half3(.37,.154,.019)*paintMask;
                baseTone=lerp(baseTone,paint,paintMask);
                baseTone*=1-(.176+.072*rough)*track.b;
                if(suburb<1.5)
                {
                    float uncovered=saturate(1-road+.58*erosion);
                    float broken=saturate(.24+uncovered*.79+.34*verge);
                    // Preserve silt between the outcrops. High frequency scree only along the lips.
                    float deposit=smoothstep(.15,.83,field*.93+wind*.34);
                    float body=saturate(uncovered*.82+verge*.34);
                    float quiet=(.183+.06*_Rugged+.105*deposit)*body;
                    half3 flat=dust*(.94+.28*wind+.12*deposit+.20*(rough-.39));
                    flat*=1-.086*fractures-.091*gravel.b;
                    baseTone=lerp(baseTone,flat,quiet);
                    float shoulderLight=((soil.a-.29)*.097+(gravel.a-.36)*.048)*(1-.36*_Rugged);
                    baseTone+=shoulderLight*broken;
                    baseTone*=1-fractures*(.61-.20*uncovered);
                    baseTone*=1-gravel.b*broken*.21;
                    baseTone*=1+broken*(.18*(rough-.33)+.45*(soil.r-.5));
                    baseTone-=min(erosion,1-road)*.033;
                    // Low rakes pick up the ash clods along both shoulders.
                    float2 gradient=(soil.rg-.496)*.63+(gravel.rg-.496)*.342;
                    n=normalize(n+half3(gradient.x,0,-gradient.y)*(.273+.71*broken+.149*_Rugged));
                }
                // Sidewall of each rut catches the low sun before the compressed tread.
                if (suburb<1.5)
                {
                    float displaced=SAMPLE_TEXTURE2D(_RoadProfiles,sampler_RoadProfiles,tc+float2(-.157,.143)/_Area.xy).b;
                    float lane=track.b;
                    baseTone*=1-lane*(.043+erosion*.119);
                    baseTone+=saturate(displaced-lane)*(.06+erosion*.029);
                    baseTone=lerp(baseTone,baseTone*half3(1.09,1,.902)+.019,erosion*(1-lane));
                }
                baseTone*=1-(1-road)*saturate(track.a*.42+track.a*track.a*.17);
                baseTone+=half3(.057,.029,.006)*track.a;
                n=normalize(n+half3(details.x,0,details.z)*(.35+friable*.55));
                // The alpha field is signed distance to the actual lip in metres.
                // Oxidised scoria gives way to spalled rock and then fused basalt.
                // Keep the foundry troughs sharply engineered and most of the dust off traffic.
                float standoff=(.65-district.a)*10;
                half pits=lerp(fines.b,soil.a,.42)+.57*(gravel.a-.36)+.18*details.b;
                half grain=saturate(.49*chips.b+.57*gravel.b+.41*pits);
                float coast=standoff+(rough-.48)*.96+(grain-.48)*.78+.61*(ridges-.5);
                float laneCover=1-saturate(.92*road+.59*fan);
                half apronHeat=(1-smoothstep(.35,suburb>1.5?1.98:4.84,coast))*laneCover;
                half lipFactor=(1-smoothstep(.06,suburb>1.5?.815:1.55,coast))*laneCover;
                half3 bakedOxide=lerp(half3(.199,.142,.126),half3(.43,.285,.202),grain);
                if(suburb>1.5) bakedOxide=lerp(bakedOxide,half3(.19,.168,.188),.75);
                half3 fusedBasalt=lerp(half3(.103,.087,.094),half3(.236,.192,.173),grain);
                baseTone=lerp(baseTone,bakedOxide*(.82+.39*soil.r),apronHeat*(.53+.18*gravel.r));
                baseTone=lerp(baseTone,fusedBasalt*(.64+.44*chips.a+.32*gravel.g),lipFactor*.93);
                n=normalize(n+(gn*.78+gn2*.52)*apronHeat);
                emit*=1-.66*apronHeat;
                emit+=half3(.148,.017,.002)*lipFactor*lipFactor*saturate(1.11-standoff*1.63)*(.25+.74*pits);
                half3 alb=Sq(max(baseTone,.034));
                if (_OzCraterRole>1.5)
                {
                    half4 d=SAMPLE_TEXTURE2D(_OzCraterDecal,sampler_OzCraterDecal,i.decal);
                    alb=_OzCraterDecalMul>.5 ? alb*2*d.rgb : lerp(alb,d.rgb,d.a);
                    emit=0;
                }
                return alb;
            }
            half4 Frag(Pix i):SV_Target
            {
                Vis(i);
                half3 n=normalize(i.n);
                half3 v=GetWorldSpaceNormalizeViewDir(i.ws);
                float3 P=i.ws;
                float2 p=P.xz;
                half3 alb=Sq(i.c.rgb);
                half3 lit=0;
                half3 emit=0;
                half gloss=.012;
                half band=_Area.w;
                float range=length(_WorldSpaceCameraPos-P);
                if(band<.5)
                {
                    alb=FloorTone(i,n,emit);
                    gloss+=.032*max(0,_OzWetness);
                    alb*=1-.17*saturate(_OzWetness);
                }
                else if (band<1.5)
                {
                    float2 side=abs(n.x)>.62 ? float2(P.z+.23*P.x,P.y) : float2(P.x-.17*P.z,P.y);
                    float2 uv=abs(n.y)>.65?Turn(p):side;
                    float2 bend=half2(Noise(uv*.041),Noise(p*.051));
                    half3 detail=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*.219).rgb-.5;
                    half tex=SAMPLE_TEXTURE2D(_Basalt,sampler_Basalt,uv*float2(.042,.021)+bend*.028).r;
                    float aspect=Noise(Turn(uv)*.184);
                    float2 b=abs(frac(i.uv+.5)-.5);
                    float splinter=saturate(1-min(b.x,b.y)*52);
                    float shade=.486+1.48*tex+.32*aspect+.435*bend.x+.75*detail.g;
                    if(band>1.16)
                    {
                        // Hand-built split pillars: slightly darker cores with rusty
                        // fissures, so the destructible cut still reads as a target.
                        float y=P.y+.28*(aspect-.46);
                        half upward=smoothstep(.52,.91,n.y);
                        half3 shell=_Area.z>1.5 ? half3(.058,.046,.066) : half3(.048,.055,.077);
                        if (_Area.z>.5 && _Area.z<1.5)
                        {
                            shell=lerp(half3(.125,.093,.076),half3(.53,.194,.047),smoothstep(2.44,2.52,y));
                            shell=lerp(shell,half3(.62,.50,.327),smoothstep(2.85,3.027,y));
                            shell=lerp(shell,half3(.594,.53,.42),upward);
                        }
                        else shell=lerp(shell,half3(.137,.12,.143),upward);
                        if(_Rugged>.5)
                        {
                            half4 chips=SAMPLE_TEXTURE2D(_Strata,sampler_Strata,uv*.098+bend*.008);
                            shell=lerp(half3(.067,.064,.054),half3(.138,.136,.112),upward);
                            shell*=max(.05,1-1.11*chips.b+.5*(chips.a-.32));
                            detail+=half3(chips.x-.49,chips.y-.49,chips.a-.36)*1.6;
                        }
                        float patina=Noise(Turn(uv)*.107+detail.xz*.052);
                        float banding=saturate(.51+.27*sin(y*3.1+patina*3.4)+.44*(patina-.381));
                        if(_Rugged>.5)
                        {
                            shell*=.857+.398*banding;
                            shell+=half3(.04,.033,.024)*smoothstep(.355,.659,tex+patina*.58);
                        }
                        if(_Area.z>1.5)
                        {
                            shell+=half3(.023,.018,.018)*smoothstep(.354,.530,tex+patina*.45);
                        }
                        alb=shell*saturate(.51+.47*y);
                        splinter=0;
                    }
                    float needles=Noise(float2(uv.x+.114*uv.y,uv.y*.19)*.36+bend*.054);
                    float grit=Noise(uv*.047+detail.g*.012+tex*.035);
                    float strata=0.5+.5*sin(P.y*.91+P.x*.42+P.z*.29+grit*2.1);
                    half span=saturate((P.y-3)*.125 + saturate((abs(p.x-_Area.x*.5)-_Area.x*.5)*.064));
                    half angleMask=1-smoothstep(.57,.846,abs(n.y));
                    float breakup=(.62*needles+.46*aspect+.26*grit-.552);
                    shade*=1+span*angleMask*breakup*.83;
                    shade*=lerp(1, .83+.11*strata+.162*grit,span);
                    if (_Area.z>.5 && _Area.z<1.5)
                    {
                        float runs=smoothstep(.53,.949,needles*.886+detail.y*.175+tex*.46+grit*.17);
                        alb=lerp(alb,half3(.88,.81,.70),runs*span*.462);
                        alb+=smoothstep(.05,.46,alb.r-alb.b)*half3(.098,.047,0)*(.63+span);
                        alb+=span*half3(.062,.052,.041)*smoothstep(.21,.60,alb.b);
                        shade*=1.067;
                    }
                    if(_Rugged>.5 && band<1.16)
                    {
                        // Charred ash and darker fracture seams on the outboard
                        // shoulders. Leave the authored combat field alone.
                        float over=max(max(-P.x,P.x-_Area.x),max(P.z,-P.z-_Area.y));
                        half weight=smoothstep(5,19,over);
                        half vein=smoothstep(.22,.62,grit*.68+needles*.55-tex*.31);
                        half3 slag=lerp(half3(.019,.017,.019),half3(.089,.078,.067),vein);
                        half deposit=smoothstep(.39,.91,n.y+breakup*.29);
                        slag+=half3(.041,.032,.018)*deposit;
                        alb=lerp(alb,alb*half3(.28,.306,.344)+slag*.615,weight);
                        shade*=1+weight*(.11*strata+.23*aspect-.228);
                        splinter*=1-weight;
                    }
                    if (_Area.z<.5 && band>1.08 && band<1.10)
                    {
                        // Fractured talus at the cliff feet. Tie the hue to the
                        // existing volcanic strata, with pockets of cooling crust.
                        float2 chipUV=Turn(p)*.084 + .017*bend;
                        half4 scatter=SAMPLE_TEXTURE2D(_Strata,sampler_Strata,chipUV);
                        half ledge=smoothstep(.04,.78,grit*.54+aspect*.34+.39*scatter.a+breakup*.15);
                        half cavity=saturate(1.0-scatter.b*.84-.16*needles);
                        float ridge=Noise(Turn(p)*.029+.052*detail.xz);
                        half ridgeFoot=saturate(.31+.5*ridge+.28*strata+.15*needles);
                        if (_Rugged>.5)
                        {
                            half3 shingle=lerp(half3(.019,.017,.016),half3(.103,.089,.073),ledge*ledge);
                            alb=lerp(shingle,alb,.27)*(.68+.65*cavity)*ridgeFoot;
                            half split=abs(Noise(p*.118+.093*bend+.006*detail.xz)-.442);
                            half gap=1-smoothstep(.014,.092,split);
                            half pocket=smoothstep(.58,.87,ridge*.72+.41*aspect)*smoothstep(.42,.89,n.y);
                            half hot=gap*pocket*smoothstep(1.8,4.0,P.y);
                            emit+=half3(.98,.106,.009)*hot*(.77+.22*grit);
                        }
                        else
                            alb=lerp(alb,half3(.049,.064,.09)*(.65+.37*ledge),.49)*(.86+.33*ridgeFoot);
                        detail+=half3(scatter.r-.5, scatter.g-.5, scatter.a-.4)*.43;
                        splinter=0;
                    }
                    alb*=shade;
                    alb+=half3(.024,.017,.011)*splinter*saturate(1-range*.005)*saturate(1-span*.82);
                    n=normalize(n+detail*.35+half3(breakup*.27,(strata-.5)*.12,breakup*.18)*angleMask*span);
                    gloss=.023;
                }
                else if(band<2.5)
                {
                    float2 q=abs(n.y)>.55?p:P.xz*float2(.74,-.49)+P.y*float2(.04,1.29);
                    float k=Noise(q*.48);
                    alb*=.81+.42*k;
                    gloss=.072;
                    if(i.c.a<.85) emit=alb*half3(5.1,2.3,1.3);
                }
                else if(band<3.5)
                {
                    // Sinter rim above a fractured, slowly pulsing volcanic plug.
                    float k=Noise(Turn(p)*.108);
                    float dust=Noise(p*.309);
                    float r=SAMPLE_TEXTURE2D(_Basalt,sampler_Basalt,p*.026+float2(k,dust)*.027).r;
                    float under=1-smoothstep(.078,.132,r+.031*dust);
                    float pool=.52+.19*sin(p.x*1.14+_Time.y*1.11)+.23*k;
                    float heat=under*smoothstep(.04,.25,k)+.12*dust;
                    emit=half3(2.5,.356,.019)*heat*pool+alb*half3(.65,.38,.27);
                    alb*=.43+.75*k+.5*dust;
                    n=normalize(n+half3(k-.25,0,dust-.32)*.37);
                    gloss=.008;
                }
                else if (band>5.5)
                {
                    // Flow past the stepped ledges in the same direction as the fall.
                    float downstream=-P.x-P.y*.839+.048*sin(4.21*P.z+3.26*P.y);
                    // World-space knots, kept large enough to survive the mip chain
                    // at battle height. Most of the hot core is broken by cool crust.
                    float ticker=_Time.y*.89;
                    float2 field=float2(P.z,downstream-ticker);
                    float warp=Noise(field*float2(.107,.061));
                    float knots=saturate(.64*Noise(field*float2(.33,.171)+.096*warp)+.21);
                    float ash=saturate((SAMPLE_TEXTURE2D(_Grain,sampler_Grain,field*float2(.181,.086)+.107*knots).r-.352)*3.29);
                    float grit=saturate((SAMPLE_TEXTURE2D(_Grain,sampler_Grain,field*float2(.436,.321)+ash*.026).g-.347)*3.46);
                    float edge=1-smoothstep(.031,.37,alb.g);
                    float core=saturate((alb.g-.213)*1.62);
                    float splash=1-smoothstep(-.075,.403,P.y);
                    float flux=saturate(.56*ash+.23*knots+.21*grit);
                    float crack=smoothstep(.33,.65,flux+core*.17-.29*edge);
                    float underside=1-smoothstep(.08,.47,-P.y);
                    if(P.y<-.266)clip(ash*.41+.43*knots+.16*grit-.26);
                    half3 red=lerp(half3(.053,.002,.001),half3(.44,.037,.002),flux);
                    half3 gold=lerp(half3(2.1,.087,.003),half3(3.21,.671,.013),flux)+half3(1.47,.868,.085)*core;
                    emit=lerp(red,gold,crack);
                    emit*=.73+.36*ash+.094*grit;
                    half3 lava=lerp(half3(.58,.027,.002),half3(3.19,.67,.011),smoothstep(.21,.69,flux));
                    lava+=half3(.27,.12,.021)*core;
                    emit=lerp(emit,lava,splash*underside)*(.49+.51*underside);
                    alb*=.043;
                    gloss=.032;
                }
                else if (band>4.5)
                {
                    // Local coordinates survive every placement and size. Hot vents in the
                    // shell, cool ductwork and a wash of firelight up the lower stage.
                    float y=i.uv.y;
                    float2 r=float2(i.uv.x+.005,i.decal.x+.024);
                    float radius=length(r);
                    float body=1-smoothstep(.094,.117,radius);
                    float2 d=abs(r);
                    float slit=1-smoothstep(.006,.011,min(d.x,d.y));
                    float stripe=smoothstep(.191,.25,y)*(1-smoothstep(.657,.704,y));
                    float collar=min(abs(y-.344),min(abs(y-.53),abs(y-.692)));
                    float ring=(1-smoothstep(.003,.010,collar))*(1-smoothstep(.1,.14,radius));
                    float vent=body*stripe*slit*smoothstep(.018,.04,collar);
                    float base=(1-smoothstep(.049,.099,y))*(1-smoothstep(.009,.045,abs(r.x)));
                    float fire=Noise(float2(P.x+P.z,P.y*.53-_Time.y*2.7)*.146);
                    float hotBand=(1-smoothstep(.004,.016,abs(y-.89)))*smoothstep(.119,.148,r.x);
                    float w=(vent+.43*ring+base+.38*hotBand)*(.68+fire*.71);
                    alb*=i.c.a*(.78+.59*Noise(float2(P.x*.31+P.z*.16,P.y*.42)));
                    emit=half3(6.4,1.29,.135)*w;
                    emit+=half3(.352,.049,.004)*body*stripe*(.54+fire)*saturate(.6-n.y);
                    emit+=half3(.087,.071,.15)*pow(saturate(1-dot(n,v)),2.15)*i.c.a;
                    gloss=.132;
                }
                else
                {
                    float t=_Time.y*1.56;
                    float k=.91+.06*sin(t+P.x)+.05*sin(t*.4+P.z*.7);
                    emit=alb*half3(5.35,2.61,1.44)*k;
                    if(_Area.z>1.5 && P.y>6)
                    {
                        float flicker=Noise(float2(P.x+P.z,P.y*.6-_Time.y*1.6)*.061);
                        emit*=half3(1,.79,.675)*(.74+.86*flicker);
                    }
                }
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    Light sun=GetMainLight(ComputeScreenPos(TransformWorldToHClip(P)));
                #else
                    Light sun=GetMainLight(TransformWorldToShadowCoord(P));
                #endif
                half3 direct=sun.color*sun.shadowAttenuation*sun.distanceAttenuation;
                half3 sky=max(.018,SampleSH(n));
                half3 ambient=sky*.69+half3(.032,.023,.032)+_CalderaNight*half3(.097,.066,.094);
                if (_Area.z<.5) ambient+=half3(.036,.054,.083);
                lit=alb*(ambient+direct*(.92*saturate(dot(n,sun.direction))));
                if (band>.5 && band<1.5)
                {
                    float rim=pow(saturate(1-dot(n,v)),4);
                    float above=saturate((P.y-4)*.068);
                    half glancing=saturate(dot(n,sun.direction)+.36);
                    lit+=half3(.39,.181,.052)*rim*glancing*(.144+.851*above)*(1-_CalderaNight);
                    if (_Area.z<.5 && P.y>3)
                    {
                        float edge=(1-smoothstep(.002,.047,min(i.uv.x,1-i.uv.x)))*(1-smoothstep(.27,.58,abs(n.y)));
                        float stain=Noise(float2((P.x+P.z)*.18,P.y*.019));
                        lit+=half3(.273,.132,.04)*(edge+.211*stain)*above*(.22+.78*glancing)*(1-_CalderaNight);
                    }
                }
                lit+=direct*gloss*pow(saturate(dot(n,normalize(sun.direction+v))),28)*saturate(dot(n,sun.direction));
                #ifdef _ADDITIONAL_LIGHTS
                    InputData inputData=(InputData)0;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                    inputData.positionWS=P;
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l=GetAdditionalLight(lightIndex,P);
                        lit+=alb*min(4.0,l.distanceAttenuation)*l.color*(.09+.73*saturate(dot(n,l.direction)));
                    LIGHT_LOOP_END
                #endif
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    lit*=lerp(1,ao.indirectAmbientOcclusion,.84);
                #endif
                if(band<2.5)
                {
                    float2 fieldUV=P.xz*float2(1,-1)/_Area.xy;
                    half4 footprint=SAMPLE_TEXTURE2D(_Relief,sampler_Relief,fieldUV);
                    half margin=saturate(min(min(fieldUV.x,fieldUV.y),min(1-fieldUV.x,1-fieldUV.y))*70);
                    half hot=footprint.g*margin*saturate(1-P.y*.29);
                    half lamp=footprint.a*margin*saturate(1-abs(P.y)*.45);
                    if (band<.5)
                    {
                        lit*=1-.59*footprint.r;
                        lit+=half3(.023,.018,.012)*footprint.b*(1-footprint.r)*saturate(1-i.c.r);
                    }
                    else lit*=.57+.43*smoothstep(-.35,1.2,P.y);
                    if(_Area.z>.5 && _Area.z<1.5 && band<.5)
                    {
                        half pock=Noise(p*.081);
                        half chalk=smoothstep(.063,.381,hot+pock*.17)*margin;
                        half ochre=smoothstep(.02,.23,hot+pock*.135)*saturate(1-chalk*.95);
                        lit+=half3(.035,.024,.009)*chalk*(.43+pock);
                        lit+=half3(.051,.021,.005)*ochre*(.31+pock);
                    }
                    lit+=half3(.139,.021,.002)*hot*(.95+.05*sin(P.x+_Time.y*1.95))*(band<.5?1:.205);
                    lit+=half3(.333,.138,.038)*lamp;
                    if(_Rugged>.5)
                    {
                        // Soft bounce from the two streams of the central cascade.
                        float3 rel=P-float3(108.3,1.8,-102.7);
                        float toMelt=dot(float3(.21,.56,.45),rel*rel);
                        half chalked=saturate(1-toMelt*.084);
                        lit+=half3(.36,.093,.004)*chalked*chalked*(.56+.86*Noise(p*.27));
                        lit*=1-.14*chalked;
                    }
                }
                if(_Area.z>1.5 && band>.5 && band<2.5)
                {
                    float2 border=abs(P.xz*float2(1,-1)-.5*_Area.xy)-.5*_Area.xy;
                    float outDist=max(border.x,border.y);
                    half heat=saturate((outDist-4)*.073)*saturate(1-abs(P.y-15)*.042);
                    float warm=Noise(float2(P.x+P.z,P.y*.32)*.017);
                    lit+=half3(.46,.064,.006)*heat*heat*(.16+.91*warm*warm)*(.72-.58*n.y);
                }
                half3 color=lit+emit;
                float d=saturate((range-49)*.0038);
                half3 mist=unity_FogColor.rgb;
                half footHaze=(_Area.z<.5 && band>1.08 && band<1.10)?(_Rugged>.5?.41:.85):1;
                color=lerp(color,mist,(.26-.174*_CalderaNight)*d*(band>3.5?.24:footHaze));
                if (_Area.z>1.5 && band>1.04 && band<1.12)
                {
                    float2 past=abs(P.xz*float2(1,-1)-.5*_Area.xy)-.5*_Area.xy;
                    float trail=saturate((max(past.x,past.y)-106)*.011);
                    half3 haze=lerp(half3(.24,.205,.317),half3(.042,.023,.079),_CalderaNight);
                    color=lerp(color,haze,(.48+.38*trail));
                }
                if (_Area.z<1.5 && band>.5 && band<1.5)
                {
                    float2 past=abs(P.xz*float2(1,-1)-.5*_Area.xy)-.5*_Area.xy;
                    float distant=saturate((max(past.x,past.y)-55)*.0085);
                    half3 haze=lerp(_Rugged>.5 ? half3(.409,.321,.222) : _Area.z<.5 ? half3(.279,.363,.517) : half3(.662,.409,.198),mist,_CalderaNight);
                    color=lerp(color,haze,distant*(.32+.34*saturate(1-P.y*.018)));
                }
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half Depth(Pix i):SV_Target { Vis(i);return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthN
            half4 DepthN(Pix i):SV_Target { Vis(i);return half4(normalize(i.n),0); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma fragment Block
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 Cast(Vertex i) : SV_POSITION
            {
                float3 p=TransformObjectToWorld(i.positionOS.xyz);
                float3 n=TransformObjectToWorldNormal(i.normalOS);
                #ifdef _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 l=normalize(_LightPosition-p);
                #else
                    float3 l=_LightDirection;
                #endif
                float4 clipPos=TransformWorldToHClip(ApplyShadowBias(p,n,l));
                #if UNITY_REVERSED_Z
                    clipPos.z=min(clipPos.z, UNITY_NEAR_CLIP_VALUE*clipPos.w);
                #else
                    clipPos.z=max(clipPos.z, UNITY_NEAR_CLIP_VALUE*clipPos.w);
                #endif
                return clipPos;
            }
            half4 Block() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
