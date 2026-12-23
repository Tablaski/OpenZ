Shader "OpenZ/Frontier"
{
    Properties
    {
        [NoScaleOffset] _Road ("Approaches and worn roads",2D)="gray" {}
        [NoScaleOffset] _Field ("Coast and footings",2D)="gray" {}
        _OuterHaze ("Harbour haze",Color)=(.08,.12,.17,1)
        [NoScaleOffset] _LightmapOz ("Lamp reach",2D)="gray" {}
        [NoScaleOffset] _Grain ("Crystals",2D)="gray" {}
        [NoScaleOffset] _Rock ("Cleaved stone",2D)="gray" {}
        [NoScaleOffset] _Soil ("Local earth",2D)="gray" {}
        [NoScaleOffset] _Dust ("Shoulders",2D)="gray" {}
        [NoScaleOffset] _Current ("Currents",2D)="gray" {}
        [NoScaleOffset] _Ground ("Paved surface",2D)="gray" {}
        [NoScaleOffset] _Grass ("Seasonal cover",2D)="gray" {}
        [NoScaleOffset] _Dirt ("Wind and eddies",2D)="gray" {}
        [HideInInspector] _Ceiling ("Carved height",Float) = 40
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
            half4 _OuterHaze;
            float _Ceiling;
    
            float _OzCraterRole, _OzCraterDecalMul;
        CBUFFER_END
        float4 _OzCraters[12]; float _OzCraterCount;
        float _OzFrontNight;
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
            // Lower only the near edge of a border outcrop. Keep solid silhouettes at
            // field scale, including the caps, instead of dissolving half a foreground.
            bool bankSkirt=_Area.w<.5 && _Area.z>13.5 && _Area.z<15.5 && i.uv.x< -1.5;
            // This surface lies under planted, independent tree meshes. Cutting
            // along the extension of a corner would detach the roots.
            bool forestBed=_Area.w>5.5 && _Area.w<6.5 && i.uv.x< -3.5;
            if(!forestBed && (_Area.w>.5 || bankSkirt) && o.ws.y>.02 && (_Area.w<2.5 || _Area.w>4.5))
            {
                float2 p=o.ws.xz*float2(1,-1)-.5*_Area.xy;
                float2 eye=_WorldSpaceCameraPos.xz*float2(1,-1)-.5*_Area.xy;
                float2 border=abs(p)-.5*_Area.xy;
                // The camera may sit outside two boundaries at once. Lower
                // only the part between the lens and nearby map cells. A
                // separate fade at every vertex along a distant ridge folded
                // its cap and exposed the seam at the back of the rock.
                float2 eyeMargin=eye*sign(p)-.5*_Area.xy;
                float2 cut=smoothstep(-7.3,-1.15,border)*(1.-smoothstep(3.,16.,border));
                float2 across=abs(eye-p).yx;
                float2 nearBand=1.-smoothstep(13.,52.,across-.40*max(0.,eyeMargin));
                cut*=nearBand*smoothstep(-2.,12.,eyeMargin);
                float a=max(cut.x,cut.y);
                // Keep heights ordered from base to summit even at full cut.
                o.ws.y=lerp(o.ws.y, .016+o.ws.y*.20, a);
            }
            o.positionCS=TransformWorldToHClip(o.ws);
            o.n=TransformObjectToWorldNormal(i.normalOS);
            o.fog=ComputeFogFactor(o.positionCS.z);
            o.c=i.color;o.uv=i.uv; o.decal=i.decal;
            if(_Area.w>.5&&_Area.w<1.5)o.uv.y=1.+(i.positionOS.y-_Ceiling)*.42;
            return o;
        }
        // Only cut crater marks in the ground material. The border responds in Vert.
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
            TEXTURE2D(_Road); SAMPLER(sampler_Road);
            TEXTURE2D(_Field); TEXTURE2D(_LightmapOz);
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            TEXTURE2D(_Rock); TEXTURE2D(_Soil); TEXTURE2D(_Dust);
            TEXTURE2D(_Current); TEXTURE2D(_Ground);
            TEXTURE2D(_Grass); TEXTURE2D(_Dirt);
            TEXTURE2D(_OzCraterDecal); SAMPLER(sampler_OzCraterDecal);

            #define LOCAL(t,uv) SAMPLE_TEXTURE2D(t,sampler_Grain,uv)
            #define CHART(t,uv) SAMPLE_TEXTURE2D(t,sampler_Road,uv)
            #define SCENE _Area.z
            #define WINTER (SCENE<12.5)
            #define FEN (SCENE>12.5 && SCENE<18.5)
            #define PORT (SCENE>18.5)
            #define IS(k) (abs(SCENE-(k))<.25)
            float2 skew(float2 p){return float2(dot(p,float2(.871,.491)),dot(p,float2(-.491,.871)));}
            half key(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            half wind(float2 p){return LOCAL(_Dirt,p).r;}
            float2 lampUV(float2 pos){return PORT?(pos*_Area.xy+12.)/(_Area.xy+24.):pos;}
            half3 sq(half3 a){return a*a;}
            half3 root(half3 x){return sqrt(max(.0004,x));}
            half2 aurora(float2 p)
            {
                float d=_Time.y*.041;
                float plume=sin(p.x*3.8+p.y*.85+.25*sin(p.x*13.4+d)+.55*d);
                float y=abs(p.y+.83*plume+.34*sin(2.4*p.x-d));
                half sheet=.3+.7*wind(float2(p.x*.231+d*.04,p.y*.015));
                return half2(exp(-y*y*2.7),exp(-abs(y-.81)*3.1))*sheet;
            }
            // Z slopes toward the north. All the control profiles run from
            // the NW edge into the playing area and sample at texel centres.
            half3 skin(Pix i, inout half3 n, inout half gloss, out half wet, out half3 emit)
            {
                float2 p=i.ws.xz;
                float2 tc=p*float2(1,-1)/_Area.xy;
                float dx=max(.008,length(fwidth(p))*.54);
                half4 info=CHART(_Road,tc);
                float4 field=(CHART(_Field,tc)*2-1)*float4(9,7,9,10);
                // Continue leaf litter and moss beyond the play field without
                // stretching lane marks or building wear out into the trees.
                if(IS(14) || IS(15))
                {
                    float2 beyond=(abs(tc-.5)-.5)*_Area.xy;
                    float spread=smoothstep(.04,3.8,max(beyond.x,beyond.y));
                    info*=1.-spread;
                    field=lerp(field,float4(4.5,6.6,1.98,9.7),spread);
                }
                float2 r=skew(p);
                half4 dust=LOCAL(_Grain,p*.1481)-.5;
                half4 grain=LOCAL(_Dirt,r*.189+dust.xy*.046);
                half4 mix1=LOCAL(_Dirt,p*.0241+grain.ba*.013);
                half4 mix2=LOCAL(_Dirt,r*float2(.0088,.0141)+mix1.rg*.031);
                float body=mix1.g*.36+mix2.g*.44+.21*mix1.b-.5;
                float windward=lerp(wind(r*float2(.014,.081)+mix1.r*.031),mix2.g*.53+mix1.b*.41+.094*grain.r,WINTER?.85:.56);
                float bits=grain.a*.43+grain.g*.53+dust.x*.62-.48;
                float rugged=(grain.r-.5)*.49+(dust.z-dust.y)*.95+bits*.73;
                float plant=1-smoothstep(.22,8.48,field.z+body*7+grain.g*1.04);
                float apronZone=1-smoothstep(.29,6.84,field.w+bits*1.71+body*2.2);
                float bank=1-smoothstep(-.19,3.8,field.x+bits*1.73);
                float born=(info.r-.5)*6;
                float carry=saturate(info.a*1.22+rugged*.17);
                float sd=born+rugged*(PORT?.091:IS(14)?.64:WINTER?.48:.29)+bits*.17;
                float macadam=smoothstep(-.138-dx,.141+dx,sd);
                float edge=1-smoothstep(.143,.97+dx,abs(sd+.14));
                float shoulder=1-smoothstep(.11,2.4,abs(sd+.42+rugged*.55));
                float tack=1-smoothstep(.022+dx,.16+dx,abs(sd+.41+.15*bits));
                float stripe=1-smoothstep(.019,.065+dx,abs(sd-.236));
                float apron=carry*(1-macadam);
                float wear=info.b;
                float crown=macadam*(1-.83*carry);
                float shade=saturate(1.0-bits*.81-.21*body);
                half3 road=root(LOCAL(_Ground,p*.091+rugged*.0019).rgb);
                half4 soil=LOCAL(_Soil,r*.0946+grain.rg*.003);
                half4 strata=LOCAL(_Dust,p*float2(.042,.068)+mix1.rg*.022);
                half4 grass=LOCAL(_Grass,r*.158+mix2.gb*.009);
                half3 tone,ink;
                half paint=0;
                half outside=0;
                emit=0;wet=0;
                UNITY_BRANCH if(WINTER)
                {
                    float dune=saturate(.51+.376*(windward-.57)+.22*(mix2.r-.44)+1.08*body+.256*grain.g-.109);
                    float drift=smoothstep(.34,.81,dune+bits*.198+.28*plant);
                    float crush=saturate(.88*(1-dune)+.97*plant+.64*bank+1.12*shoulder);
                    float shelf=1-smoothstep(.023,.16+dx,abs(field.x-.45+rugged*.48));
                    half3 ice=sq(half3(.524,.72,.811));
                    half3 snow=lerp(half3(.686,.768,.855),half3(.945,.965,.98),.31+.64*drift);
                    half crystals=pow(saturate(1.32*soil.a-.10),4.);
                    snow+=half3(.034,.031,.023)*(crystals+bits);
                    snow+=half3(.017,.014,.006)*(grain.r-.5);
                    float2 lee=skew(p)*float2(.048,.179);
                    half spindrift=wind(lee+.044*mix1.rb+.063*mix2.rg);
                    float wavecrest=sin(dot(skew(p),float2(.417,3.8))+6.08*mix1.b+9.31*mix2.r+1.94*spindrift);
                    half scallop=smoothstep(.33,.9,spindrift*.62+.4*dune);
                    snow*=1.-half3(.147,.120,.084)*scallop*pow(saturate(.49+.51*wavecrest),2);
                    snow+=half3(.107,.111,.135)*saturate(.66-spindrift*.89)*scallop;
                    n=normalize(n+half3(.051,0,.127)*wavecrest*scallop);
                    float snowErode=smoothstep(.293,.721,plant*.53+bank*.428+bits*.638+.086+body*.28+.164*apronZone);
                    half3 rubble=lerp(half3(.295,.295,.324),half3(.64,.613,.564),strata.a);
                    rubble*=.69+soil.a*.48+grain.g*.28;
                    if(IS(12))
                    {
                        // The thaw leaves a narrow band of ochre moss and
                        // revealed slate before rising onto untouched snow.
                        half thaw=smoothstep(.276,.716,.235-dune*.281+plant*.49+.52*bank+.41*bits+.31*apronZone+mix2.b*.094);
                        half rust=smoothstep(.26,.64,windward+body+bits*.91);
                        half3 lichen=lerp(half3(.259,.19,.124),half3(.719,.455,.167),rust);
                        rubble=lerp(rubble,lichen,.54);
                        snowErode=max(snowErode,thaw);
                        snow*=half3(.934,.963,1.);
                    }
                    if(IS(10)) snowErode=max(snowErode,smoothstep(.47,.812,.29+.39*plant+.38*bank+.34*bits+.22*body+.32*(strata.a-.5)));
                    tone=lerp(snow,rubble,snowErode);
                    tone+=shelf*half3(.101,.122,.127);
                    tone=lerp(tone,lerp(root(ice),rubble,IS(12)?.82:.16),bank*.32);
                    tone*=.972+.058*windward+.098*bits;
                    half3 packed=lerp(half3(.379,.445,.527),half3(.687,.758,.815),drift);
                    half lift=saturate(shoulder*(.78+.26*bits));
                    float aprLoose=smoothstep(.22,.97,info.a);
                    float apronGrain=apron*(1-saturate(bits*.27+body*.36));
                    half3 slush=lerp(half3(.217,.219,.246),half3(.612,.563,.482),saturate(drift+body+.191));
                    tone=lerp(tone,lerp(packed,slush,IS(10)?.59:IS(12)?.53:.121),saturate(.914*apronGrain+.49*lift));
                    float cover=smoothstep(.34,.812,dune+bits*.418+.25*body-.1*wear);
                    half3 pave=lerp(half3(.406,.489,.6),half3(.659,.716,.768),saturate(.456+body*.87+.28*drift));
                    half3 asphalt=lerp(half3(.204,.221,.241),half3(.394,.401,.403),saturate(.43+.48*bits+.118*(grain.g-.5)+.22*body+.21*(soil.a-.49)));
                    asphalt+=.238*(road-.47)+.172*dust.y+.063*(grass.x-.43);
                    if(IS(12))pave=lerp(half3(.315,.245,.196),pave,.61);
                    if(IS(10))pave=asphalt;
                    float gapNoise=saturate((.683*cover+.424*bits+.28*body+.44*edge-.14)*1.44);
                    pave=lerp(pave,snow,(IS(10)?.38:IS(12)?.48:.341)*gapNoise);
                    // A gravel spur fans over the road shoulder. Crossfade
                    // both packed surfaces well past the painted edge and
                    // carry its wheel traces through the merge.
                    float mixLane=aprLoose*(1-smoothstep(.32,1.93,sd));
                    float junction=smoothstep(-1.83,1.23,sd+.54*rugged+.51*body);
                    tone=lerp(tone,pave,lerp(macadam,junction,.867*aprLoose));
                    float seam=sin(dot(float2(.98,.33),p)*2.87+.34*grain.g);
                    float mottling=.38*spindrift+.41*mix1.b+.21*wind(r*.059+mix1.rg*.26);
                    float gust=smoothstep(.224,.81,mottling+.22*bits+.168*body+.074*seam);
                    float driftEdge=saturate(max(macadam,mixLane)*1.12+.32*apron);
                    if(!IS(10))
                    {
                        half3 crust=lerp(half3(.412,.473,.553),half3(.757,.801,.844),gust);
                        if(IS(12))crust*=half3(.906,.852,.831);
                        // Vary snow cover across the traffic surface.
                        tone=lerp(tone,crust,.429*driftEdge);
                        tone+=driftEdge*(.091*bits+.039*(spindrift-.5));
                    }
                    half3 stains=lerp(half3(.209,.202,.176),half3(.694,.771,.837),drift);
                    tone=lerp(tone,stains,edge*(IS(10)?.281:.146));
                    tone-=tack*.052*(1.-aprLoose);
                    float pressure=smoothstep(.031,.641,wear);
                    tone*=1-(.216+.186*apron+(IS(10)?.136:0))*pressure;
                    tone+=pressure*half3(.009,.013,.024);
                    float ridge=CHART(_Road,tc+float2(-.172,.163)/_Area.xy).b;
                    tone+=.194*saturate(ridge-wear)*(1-.59*macadam);
                    float powder=grain.b+.68*dust.x;
                    paint=IS(10)?saturate(info.g*(1-gapNoise*.514)+.19*stripe*crown)*1.39:0;
                    ink=half3(.945,.906,.854);
                    float2 icy=(soil.xy-.501)*.72;
                    n=normalize(n+half3(icy.x,0,icy.y)*(.74+crush+snowErode));
                    wet=bank*.17+cover*.11;
                    gloss=.049+wet*.19+pow(saturate(powder),8)*.16;
                    outside=.22*plant+.076*apronZone;
                }
                else if(FEN)
                {
                    half moss=saturate(.57*mix1.g+.65*mix2.r+bits*.56);
                    half thick=smoothstep(.31,.709,moss+.22*plant-.285*bank-.26*apronZone-.372*shoulder);
                    half3 grassTop=root(grass.rgb);
                    half3 leaf=IS(13)?half3(.26,.401,.072):IS(15)?half3(.135,.243,.201):half3(.306,.357,.141);
                    grassTop=lerp(grassTop,leaf,IS(13)?.41:.68);
                    if(!IS(13))grassTop*=IS(15)?half3(.67,.841,.71):half3(.918,.852,.871);
                    half3 fern=lerp(grassTop,leaf*.73,plant*.49);
                    half3 mire=root(soil.rgb)*half3(.96,.858,.73);
                    half3 bare=lerp(mire,root(strata.rgb),.46);
                    if(IS(14))bare=lerp(bare,half3(.417,.323,.228)*(.923+bits*.48),.54);
                    if(IS(15))bare=lerp(bare,half3(.18,.203,.148)*(.81+.28*windward),.56);
                    half3 wild=lerp(bare,fern,saturate(thick*.826+.155));
                    wild+=smoothstep(.59,.93,grass.a+.31*bits)*half3(.064,.079,.023)*thick;
                    half fringe=smoothstep(.251,.67,grass.a*.68+.2*grain.b+bits*.218);
                    half shadowLeaf=wind(p*.066+float2(.006,-.003)*sin(.61*_Time.y)+mix1.rg*.135);
                    half patch=smoothstep(.38,.76,shadowLeaf*.65+mix2.b*.27+grain.g*.14);
                    half groundShade=saturate(.31+.72*plant+.24*bank+.25*body-.47*apronZone);
                    wild=lerp(wild,fern*1.17,bank*fringe*.86);
                    wild*=lerp(half3(1,1,.91),half3(.662,.746,.727),groundShade*(1-patch));
                    wild+=smoothstep(.59,.86,shadowLeaf+bits*.29)*half3(.065,.081,.013)*(1-apronZone);
                    if(IS(14))
                    {
                        half weeds=smoothstep(.08,.72,saturate(bank*1.56+plant*.81))*(.51+.49*fringe);
                        half3 loam=lerp(half3(.428,.337,.269),half3(.277,.222,.168),saturate(.32+bits+.48*grain.a));
                        wild=lerp(lerp(wild,loam,.54),fern*half3(.79,1.21,.769),weeds);
                    }
                    float sandbar=1.-smoothstep(.078,.971,field.x+bits*.73+body*.77);
                    half wrack=saturate(.304+windward*.46+.15*grain.r+.32*bits);
                    wild=lerp(wild,lerp(half3(.171,.106,.066),half3(.384,.32,.151),wrack),sandbar*.88);
                    half puddle=bank*.72+saturate(1-.52*windward-.63*mix1.r-.45)*.55;
                    wet=puddle*.66;
                    wild*=1-.235*puddle;
                    wild*=1.-bank*smoothstep(.21,.56,.58*mix1.b+.31*grain.r+.32*bits)*.19;
                    if(IS(14))wild+=half3(.039,.062,.007)*plant*thick;
                    tone=wild*lerp(half3(1,.943,.84),half3(.924,1,.914),saturate(.39+body+.56*moss));
                    half earth=IS(14)?.89:.774;
                    half3 dirt=lerp(mire,half3(.533,.422,.31)*(.796+.52*strata.a),earth);
                    tone=lerp(tone,dirt,saturate(.45*shoulder+.94*apron));
                    half3 pave=road*(IS(13)?.862:IS(14)?.973:.84);
                    float path=smoothstep(.28,.64,windward+bits);
                    if(IS(14))
                    {
                        half gutter=smoothstep(.05,.4,sd)*smoothstep(1.11,.34,sd+bits*.15);
                        half3 clay=lerp(dirt,half3(.472,.352,.26)*(.75+.41*grain.g+.43*bits),.41);
                        pave=lerp(pave,clay,.147+.375*path);
                        pave*=1.-.26*gutter*path;
                        half caked=smoothstep(.17,.79,grain.g*.31+bits*.73+windward*.57);
                        pave=lerp(pave,half3(.192,.181,.161)*(.81+.64*strata.b),(.23+.52*caked)*(1.-.34*edge));
                        tone=lerp(tone,clay*.786,apron*wear);
                    }
                    tone=lerp(tone,pave,macadam);
                    tone-=edge*half3(.084,.071,.047)*shade;
                    tone*=1-.116*tack;
                    tone+=shoulder*(dust.g*.31+bits*.096)+.037*edge*grain.a;
                    tone*=1-(IS(14)?.411:.264)*wear;
                    tone+=half3(.063,.044,.024)*(1.-saturate(6.*abs(wear-.27)))*smoothstep(.02,.4,wear);
                    if(IS(15))tone=lerp(tone,tone*half3(1.35,1.23,1.46),.83);
                    paint=saturate(info.g+.32*stripe*crown)*(IS(14)?.52:.924);
                    ink=half3(.919,.84,.728);
                    n=normalize(n+half3(dust.x,0,dust.y)*(.55+.35*apron+.77*thick));
                    outside=plant*.32+.093*apronZone;
                    gloss=.023+wet*.148;
                }
                else
                {
                    float2 cell=floor(p/3.2);
                    float2 tiled=abs(frac(p/3.2+.5)-.5)*3.2;
                    float joint=min(tiled.x,tiled.y);
                    half district=key(floor(cell*float2(.26,.41)));
                    half tint=key(cell);
                    half rust=smoothstep(.35,.76,.53*windward+.16*tint+.36*district+.38*bits);
                    half wetPatch=smoothstep(.37,.75,.49*mix1.b+.43*mix2.r+.28*grain.g+.43*dust.z);
                    float inset=1-smoothstep(.023,.039+dx,joint);
                    float bevel=1-smoothstep(.01,.012+dx,abs(joint-.11));
                    float head=1-smoothstep(.051,.062+dx,length(tiled-.186));
                    float chipped=saturate(.91+bits*.73+.19*tint);
                    half3 baseTone=root(soil.rgb)*half3(.608,.577,.532);
                    half3 ballast=root(strata.rgb)*half3(.29,.284,.297);
                    half3 iron=half3(.28,.217,.177)*(1.08+bits*.43);
                    half3 silty=lerp(ballast,iron,saturate(.84*rust+.13));
                    tone=lerp(baseTone,silty,saturate(.17+.35*plant+.35*bank+.49*rust+.12*district));
                    tone*=.839+.26*tint+.19*bits;
                    float apronWear=smoothstep(.28,.64,body*.69+rust*.61+.38*mix1.r+.41*bits);
                    tone+=(-.096*inset+.041*bevel+.085*head)*chipped*(1.-apronWear*.68);
                    half patchMix=smoothstep(.31,.62,district*.69+bits*.74+.31*mix2.r);
                    tone=lerp(tone,lerp(ballast*1.41,iron*1.46,wetPatch),patchMix*apronWear*.573);
                    tone*=1.061+.12*apronWear;
                    half track=saturate(.44*windward+.357*grain.g+.34*tint);
                    half3 paved=road*.443*lerp(half3(.76,.815,.889),half3(.82,.762,.69),track);
                    tone=lerp(tone,paved,saturate(macadam+.71*apron));
                    tone+=edge*(.023+bits*.17);
                    float s=1-smoothstep(.021,.071+dx,abs(sd+.347));
                    float line2=1-smoothstep(.018,.056+dx,abs(sd-.448));
                    tone-=.124*s+.070*tack;
                    float2 ditch=abs(frac(p*.1066)-.5);
                    float block=key(floor(p*.1066));
                    float barsOn=step(.425,block)*smoothstep(.68,3.,field.x);
                    // Hardstanding has former cargo lanes, faded bay numbers' backing plates
                    // and paired rail grooves alongside the water, broken by drive aprons.
                    float ramp=1.-saturate(1.6*apron+macadam+.46*plant);
                    float linePatina=1-smoothstep(.044,.109+dx,min(abs(ditch.x-.44),abs(ditch.y-.385))*9.38);
                    float rustbed=smoothstep(.34,.72,.47*district+.316*mix1.g+body+bits+.29);
                    float bed=field.x-.9;
                    float rail=1.-smoothstep(.037,.095+dx,abs(abs(bed-1.11)-.431));
                    float coal=1.-smoothstep(.33,1.73,abs(bed-1.11)+bits*.54);
                    float yard=ramp*chipped*smoothstep(.08,.81,block);
                    tone=lerp(tone,half3(.548,.41,.202),linePatina*yard*(.29+rustbed*.48));
                    tone*=1.-rustbed*ramp*.147;
                    tone=lerp(tone,half3(.197,.134,.093)*(.71+.74*grain.g),ramp*coal*.58);
                    tone=lerp(tone,half3(.593,.43,.251)*(.61+.52*grain.g),rail*ramp*saturate(.82+bits));
                    
                    float slot=max(ditch.x,ditch.y);
                    float bars=1-smoothstep(.016,.039+dx,abs(frac(dot(p,float2(4,4)))-.5)*.24);
                    float warning=step(.49,frac(.271*(p.x+p.y)));
                    float lip=1-smoothstep(.05,.18+dx,abs(field.x-.72));
                    float lanes=max(.86*info.g, (.745*stripe+.36*line2)*crown);
                    tone*=1-.178*wear;
                    tone=lerp(tone,lerp(half3(.118,.104,.074),half3(.896,.566,.074),warning),lip*chipped);
                    tone=lerp(tone,.129+.156*bars,(1-smoothstep(.034,.042+dx*.07,slot))*barsOn*ramp);
                    ink=half3(.923,.868,.79);
                    wet=saturate(.23+.61*wetPatch+.13*macadam-.26*plant);
                    gloss=.115+.323*wet;
                    paint=lanes*lerp(.83,.37,saturate(.93*apronWear*rust));
                    n=normalize(n+half3(dust.x,0,dust.y)*(.63-.39*wet));
                    outside=plant*.28+apronZone*.12;
                }
                float worn=saturate(.81+.59*bits+.127*mix1.g-.194*grain.g);
                tone=lerp(tone,ink,saturate(paint*worn));
                tone*=1.-outside;
                half3 albedo=sq(max(tone,.025));
                if(_OzCraterRole>1.5)
                {
                    half4 dab=SAMPLE_TEXTURE2D(_OzCraterDecal,sampler_OzCraterDecal,i.decal);
                    albedo=_OzCraterDecalMul>.5 ? albedo*2*dab.rgb:lerp(albedo,dab.rgb,dab.a);
                }
                return albedo;
            }

            // Shallow sills and deep channels, two wind directions. Reflection
            // bands compress with the camera and break at a wave crest.
            half3 waterColor(Pix i, inout half3 n,half3 v,Light sun)
            {
                float2 p=i.ws.xz;
                float2 tc=p*float2(1,-1)/_Area.xy;
                float t=_Time.y;
                float2 drift=float2(.032,.014)*t*(FEN?.37:1.);
                float2 patchFlow=LOCAL(_Dirt,p*.026+drift*.51).bg-.5;
                half3 swell=UnpackNormalScale(LOCAL(_Current,p*.153+patchFlow*.23+drift*.51),.484);
                half3 ripples=UnpackNormalScale(LOCAL(_Current,skew(p)*.327+patchFlow*.12-drift*.81),.61);
                float2 grad=swell.xy+float2(-ripples.y,ripples.x)*.83+patchFlow*.189;
                float2 wave=p*.051+grad*.029;
                half riff=LOCAL(_Dirt,wave+drift).g;
                half sand=LOCAL(_Dirt,skew(p)*.17+grad*.018).b;
                float shore=-(CHART(_Field,tc).r-.5)*18;
                float2 border=min(tc,1-tc)*_Area.xy;
                float farbank=1.-smoothstep(-2.01,1.12,min(border.x,border.y));
                shore=lerp(shore,3.8,farbank);
                float depth=max(.0,shore+(wind(wave)-.47)*.44+.19*grad.y);
                half thin=1-smoothstep(.12,3.8,depth);
                half night=_OzFrontNight;
                half fade=smoothstep(.041,.83,shore);
                half3 bank=half3(.012,.458,.543),deep=half3(.002,.028,.092);
                if(IS(10)){bank=half3(.147,.256,.242);deep=half3(.017,.07,.092);}
                if(IS(12)){bank=half3(.148,.235,.201);deep=half3(.017,.046,.069);}
                if(FEN)
                {
                    // Distinct dissolved colours. Sun through temple moss, muddy delta and blackwater.
                    bank=IS(13)?half3(.137,.192,.053):IS(14)?half3(.181,.166,.064):half3(.079,.153,.073);
                    deep=IS(13)?half3(.026,.057,.027):IS(14)?half3(.051,.055,.022):half3(.012,.049,.033);
                }
                if(PORT){bank=half3(.042,.183,.16);deep=half3(.008,.066,.089);}
                half3 rock=LOCAL(_Rock,skew(p)*.078+grad*.021).rgb;
                half3 water=lerp(deep,bank,thin*thin*(.546+.37*riff)+.036*riff);
                water*=.83+.24*riff+.21*sand;
                water=lerp(water,rock,thin*thin*thin*.18);
                water*=.763+.287*saturate(.22+wind(skew(p)*.237)*1.34+.174*ripples.x);
                water*=lerp(1,half3(.185,.375,.592),night)*(.57+.43*sun.shadowAttenuation);
                if(FEN)
                {
                    half moss=saturate(wind(skew(p)*.061+grad*.032)*1.21-.15);
                    // Broken ribbons of duckweed concentrate in the sheltered fringe.
                    half pocket=saturate(.31+.76*thin-.53*farbank);
                    half stain=smoothstep(.26,.65,moss*.63+.36*sand);
                    half skin=smoothstep(.48,.71,.47*moss+.34*sand+.38*riff+.096*thin);
                    // Floating duckweed collects in irregular patches. Bend two
                    // differently sized samples with the slow current, so the
                    // individual clumps never repeat on a visible diagonal grid.
                    float2 eddy=patchFlow*.79+float2(riff-.48,sand-.51)*.68+grad*.083;
                    half broad=wind(p*float2(.361,.415)+eddy*.61+drift*.121);
                    half grain=wind(skew(p)*.927+eddy+float2(broad,-broad)*.41+drift*.151);
                    half speck=saturate(.45+.93*(broad-.45)+.71*(grain-.45));
                    half mat=skin*smoothstep(.27,.53,.73*speck+.12*riff)*pocket;
                    half3 algae=IS(15)?half3(.063,.148,.055):IS(13)?half3(.184,.233,.058):half3(.172,.201,.039);
                    half3 shade=lerp(half3(.73,.79,.43),half3(.27,.416,.532),night);
                    half3 silt=lerp(half3(.117,.081,.037),half3(.038,.081,.039),stain);
                    water=lerp(water,silt*shade,thin*(.17+.28*stain));
                    water=lerp(water,algae*shade*(.50+.99*speck)*(.69+.31*sun.shadowAttenuation),mat*.86);
                    grad*=.79-.38*mat;
                    water*=IS(15)?half3(.68,1.04,.91):half3(.846,.986,.792);
                }
                n=normalize(half3(grad.x*(PORT?.29:FEN?.39:.43),1,grad.y*(FEN?.412:.542)));
                half3 reflectDir=reflect(-v,n);
                half facing=saturate(dot(n,v));
                half rim=pow(1-facing,3.9);
                half gleam=saturate(dot(normalize(sun.direction+v),n));
                half3 streak=lerp(half3(.741,.889,1),half3(.082,.20,.31),night);
                if(FEN)streak=lerp(half3(.77,.74,.535),half3(.107,.179,.209),night);
                water+=streak*(.008+.237*rim)*(.55+.376*riff);
                float2 cam=normalize(v.xz+float2(0.0001,0));
                if(IS(11))
                {
                    float2 mask=float2(dot(p,float2(.91,.34))*.138+.261*grad.x,.0142*p.y+.165*grad.y);
                    mask.x+=.32*wind(skew(p)*.052)+.13*sin(mask.y*6.7+_Time.y*.17);
                    half2 b=aurora(mask);
                    half shafts=wind(float2(mask.x*.18,_Time.y*.002+mask.y*.138));
                    water+=(half3(.009,.174,.165)*b.x+half3(.024,.031,.082)*b.y)*night*(.102+shafts)*(.34+.77*rim)*(.26+riff);
                }
                if(IS(12))
                {
                    half headWind=.77+.225*sin(.244*p.x+.09*p.y+5*riff);
                    half shaft=smoothstep(.231,.697,wind(float2(p.x*.076+grad.x*.028,p.y*.079)+.23*grad));
                    water+=half3(.117,.052,.025)*pow(shaft,2)*(.26+.49*riff)*headWind*(1-night)*(.33+.67*thin);
                }
                if(IS(15)||PORT||IS(11))
                {
                    half glow=0.;
                    float2 uv=tc;
                    [unroll]for(int k=0;k<6;k++)
                    {
                        float2 d2=(-cam*(.32+k*1.76)+grad*((IS(11)?1.81:1.26)+k*.14))*float2(1,-1)/_Area.xy;
                        glow=max(glow,CHART(_LightmapOz,lampUV(uv+d2)).r*(1-.094*k));
                    }
                    if(PORT||IS(11))
                    {
                        float2 path=normalize(cam+float2(.0002,.0001));
                        float2 flanks=float2(-path.y,path.x);
                        half breakUp=wind(float2(dot(flanks,p)*.33,dot(path,p)*1.46+.33*t)+grad*.187);
                        half reflection=smoothstep(.15,.83,breakUp)*(.77+.23*sin(19*dot(path,p)+5*grad.x+4*t));
                        glow=glow*sqrt(.056+.9*reflection);
                        if(IS(11))glow*=.74+.16*ripples.x;
                    }
                    water+=half3(2.27,.785,.145)*glow*glow*(.344+riff+.68*rim)*(.22+.78*night);
                }
                float scrape=sin(depth*4.44-1.6*t+.81*riff+.695*grad.y)*.5+.5;
                float bubbles=saturate((.506-depth*.45+.346*scrape+.31*riff+.18*sand));
                float crest=smoothstep(.195,.673,2.38*rim+.26*riff+.15*sand);
                half mud=FEN?smoothstep(.272,.71,.37*riff+.64*wind(skew(p)*.114)):1.;
                water+=streak*bubbles*bubbles*bubbles*(WINTER?.157:FEN?.014+mud*.067:.096);
                if(FEN)water*=1.-saturate(1.-mud)*.29*thin;
                water+=streak*(crest*.021+.013*bubbles);
                float scint=smoothstep(.413,.743,riff+.187*sand+.264*grad.x);
                half3 shine=min(half3(1,.919,.823),sun.color)*sun.shadowAttenuation;
                water+=shine*(pow(gleam,407)*(IS(9)?.133:.209)*scint+pow(gleam,61)*.026);
                water+=(FEN?half3(.045,.054,.023):half3(.056,.136,.172))*smoothstep(.48,.93,-grad.x*1.21+.32*patchFlow.x)*(.16+.51*riff);
                return max(.003,water);
            }

            half4 Frag(Pix i):SV_Target
            {
                Vis(i);
                float3 P=i.ws;
                half3 n=normalize(i.n);
                half3 v=GetWorldSpaceNormalizeViewDir(P);
                float2 p=P.xz;
                float2 tc=p*float2(1,-1)/_Area.xy;
                float2 clampUV=saturate(min(tc,1-tc)*23);
                float bound=clampUV.x*clampUV.y;
                float range=length(_WorldSpaceCameraPos-P);
                float mode=_Area.w;
                half night=_OzFrontNight;
                half3 emit=0;
                half3 alb=sq(i.c.rgb);
                half gloss=.017,wet=0;
                if(PORT && abs(mode-3.)<.48 && P.y< -1.32)
                {
                    half ripple=wind(p*float2(.028,.12)+_Time.y*float2(.012,.036));
                    half patch=wind(p*float2(.015,.006)+ripple*.048);
                    half3 base=lerp(half3(.033,.087,.116),half3(.009,.021,.043),night);
                    base*=.774+.31*ripple+.178*patch;
                    half m=smoothstep(.57,.967,ripple)*pow(saturate(patch),3.);
                    base+=half3(.057,.081,.102)*m*(1.-smoothstep(80.,290.,range));
                    half k=smoothstep(83.,617.,range);
                    return half4(lerp(base,_OuterHaze.rgb,k*k*(3.-2.*k)),1.);
                }
                half3 lit=0;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    Light sun=GetMainLight(ComputeScreenPos(TransformWorldToHClip(P)));
                #else
                    Light sun=GetMainLight(TransformWorldToShadowCoord(P));
                #endif
                half3 direct=sun.color*sun.shadowAttenuation*sun.distanceAttenuation;
                UNITY_BRANCH if (mode<.5)
                {
                    alb=skin(i,n,gloss,wet,emit);
                }
                else if (mode<1.5 || (mode>5.5 && mode<6.5))
                {
                    float2 side=abs(n.x)>.59?float2(p.y+.21*P.x,P.y):float2(P.x-.33*p.y,P.y);
                    float2 u=abs(n.y)>.68?skew(p):side;
                    float2 warp=u*float2(.094,.052)+wind(skew(u)*.027)*.028;
                    half3 face=LOCAL(_Rock,warp).rgb;
                    half3 shard=LOCAL(_Grain,u*.23).rgb-.5;
                    half4 stone=LOCAL(_Dust,u*.116+face.rb*.031);
                    half cracks=wind(u*float2(.187,.035)+shard.xy*.12);
                    half stain=wind(skew(u)*.065);
                    half upward=smoothstep(.376,.817,n.y+shard.y*.56+(stain-.428)*.38);
                    half lichen=smoothstep(.399,.67,.39*stain+.42*cracks+.23*upward+shard.r*.28);
                    half strat=.538+.461*sin(P.y*3.1+cracks*.84+stain*1.52);
                    half3 tint=mode<1.5?half3(.186,.176,.171):alb;
                    if(WINTER)
                    {
                        if(mode<1.5)tint=lerp(half3(.108,.083,.061),half3(.237,.219,.246),strat*.67);
                        half ledge=saturate(i.c.b-i.c.r);
                        half glaze=saturate((.27+cracks*.36+stain*.38)*ledge*1.89);
                        alb=lerp(tint,face,mode<1.5?.581:.287)*(.52+.92*stain);
                        alb=lerp(alb,half3(.29,.612,.825),glaze);
                        alb+=smoothstep(.42,.89,cracks)*.066*half3(.72,.86,1);
                        half3 powder=half3(.73,.833,.941)*(.824+.31*stain+shard.z*.28);
                        half cover=mode<1.5?smoothstep(.773,.986,i.uv.y+.078*(stain-.52)):1;
                        alb=lerp(alb,powder,upward*cover);
                        if(mode<1.5)
                        {
                            float pockets=wind(u*float2(.85,.093)+.043*shard.rg);
                            float layer=smoothstep(.816,.964,i.uv.y+.193*(stain-.52)+.042*(cracks-.47));
                            float blue=smoothstep(.43,.88,i.uv.y+.312*(pockets-.48));
                            half3 drop=lerp(half3(.019,.213,.359),half3(.181,.569,.807),saturate(.34+.68*pockets+.41*cracks));
                            alb=lerp(alb,drop,blue*.839);
                            alb=lerp(alb,powder*.918,layer*(.73+.24*cracks));
                        }
                        gloss=.079+.17*glaze;
                    }
                    else if(FEN)
                    {
                        half3 moss=IS(14)?half3(.088,.103,.028):IS(15)?half3(.021,.097,.049):half3(.142,.211,.027);
                        if(mode<1.5)tint=half3(.234,.172,.095);
                        alb=lerp(tint,face,.492)*(.66+.62*stain);
                        alb=lerp(alb,moss*(.79+.61*cracks+.76*shard.z),saturate(.64*lichen+.82*upward));
                        wet=saturate(.57+.41*lichen+.08*upward);
                        gloss=.06;
                        if(i.uv.x< -3.5)
                        {
                            // Jungle foothills. Project leaf litter horizontally
                            // on the slopes, retaining exposed rock on steep faces.
                            float2 q=skew(p)*.115+shard.rb*.025;
                            half3 mulch=LOCAL(_Soil,q*.68).rgb;
                            half3 leaves=LOCAL(_Grass,q).rgb;
                            half pocket=wind(p*.029+shard.gb*.023);
                            half cover=smoothstep(.22,.74,.56*pocket+.29*stain+.31*lichen);
                            half3 litter=lerp(.43*mulch+.51*tint,.38*leaves+.59*moss,cover);
                            half soft=smoothstep(.59,.93,n.y+.16*(pocket-.5));
                            alb=lerp(alb,litter,.81*soft)*(.62+.51*stain+.26*shard.r)*i.uv.y;
                            gloss=.027;
                        }
                    }
                    else
                    {
                        half3 lime=lerp(tint,face,.61);
                        float2 courses=float2(u.x*1.28,P.y*2.35);
                        courses.x+=.5*floor(courses.y);
                        float mortar=1.-smoothstep(.031,.094,min(abs(frac(courses.x)-.5),abs(frac(courses.y)-.5)));
                        float smoke=smoothstep(.411,.81,stain*1.09+shard.g*.32);
                        lime=lerp(lime,half3(.148,.059,.028),.59*smoke);
                        lime*=1.-.31*mortar;
                        half joints=1-smoothstep(.017,.045,abs(frac(P.y*.72+.5)-.5));
                        alb=lime*(.717+.56*stain+.19*cracks-.27*joints);
                        wet=.32+.29*cracks;
                        gloss=.098;
                    }
                    if(IS(10) && mode>5.5 && P.y>-.36 && abs(n.y)<.79)
                    {
                        // Fault lines in exposed granite follow the slab, not
                        // the snow cap. Coarse fractures branch into fissures.
                        float2 seam=u*float2(.58,.142);
                        seam.x+=.145*P.y+stain*.14+shard.y*.064;
                        seam.y+=.038*u.x+shard.r*.065+cracks*.016;
                        float2 d=abs(frac(seam)-.5);
                        float joint=1.-smoothstep(.013,.054,min(d.x,.71*d.y));
                        half warmth=.68+.24*cracks+.18*strat;
                        half3 granite=(alb*.51+half3(.137,.103,.086)*.31+face*.099)*warmth;
                        granite*=.73+.39*face.r+.24*shard.z+.17*step(.5,frac(seam.x));
                        granite*=1.-joint*saturate(.38+stain*.37-.4*cracks);
                        alb=lerp(granite,alb,smoothstep(.22,.77,n.y));
                    }
                    alb*=.862+.206*strat+.28*(stone.a-.46);
                    alb*=.52+.48*smoothstep(-.32,1.3,P.y);
                    n=normalize(n+half3(shard.x,shard.y,shard.z)*.61);
                }
                else if(mode<2.5)
                {
                    // Ground drifts can run downhill along a diagonal. Adding height
                        // to both axes near that slope collapses a UV axis.
                        half micro=wind(p*.23+P.y*((WINTER && !IS(10))?.021:.32));
                    if(PORT)
                    {
                        float2 ux=abs(n.y)>.68?p:float2(abs(n.z)>.64?p.x:p.y,P.y*.83);
                        half soot=wind(ux*float2(.089,.023));
                        alb*=lerp(half3(.482,.386,.333),half3(1.31,1.15,1.01),soot);
                        alb=lerp(alb,LOCAL(_Grass,ux*.136).rgb,saturate(.55*soot-.16)*smoothstep(2.1,5.22,P.y));
                    }
                    alb*=.72+.41*micro+.24*wind(p*.06);
                    wet=PORT?.51:.16;
                    gloss=.149;
                }
                else if(mode<3.5)lit=waterColor(i,n,v,sun);
                else if(mode<4.5)
                {
                    emit=alb*half3(4.35,3.54,2.4)*(.52+.849*night);
                }
                else if(mode<5.5)
                {
                    float2 uv=abs(n.y)>.741?p:float2(p.x+p.y*.249,P.y*.53);
                    half3 tex=LOCAL(_Rock,uv*.099+wind(uv*.086)*.021).rgb;
                    half w=wind(uv*.31);
                    half3 baseTone=lerp(alb,half3(.107,.496,.597),.411);
                    alb=baseTone*(.705+.45*w+.439*tex.r);
                    alb+=half3(.212,.34,.411)*smoothstep(.293,.413,tex.r)*saturate(.3+n.y);
                    emit+=half3(.017,.042,.065)*pow(1-saturate(dot(n,v)),2.3);
                    gloss=.345;
                }
                else
                {
                    if(mode>7.5)
                    {
                        half froth=wind(float2(p.x+p.y,P.y)*float2(.77,.43)+float2(.07,.577)*_Time.y);
                        half stream=wind(float2(p.x-p.y,P.y+_Time.y*4.)*float2(.33,.077));
                        alb*=.63+froth*.417+stream*.27;
                        emit+=alb*(.132+.232*froth)*lerp(1,half3(.095,.215,.282),night);
                    }
                    half back=saturate(-dot(sun.direction,n));
                    alb*=.729+.46*wind(p*.22);
                    emit+=.374*alb*back*sun.color;
                    n=normalize(lerp(n,half3(0,1,0),.43));
                }
                UNITY_BRANCH if(abs(mode-3)>.5)
                {
                    half3 sky=max(.014,SampleSH(n));
                    half3 fill=WINTER?half3(.084,.136,.227):half3(.057,.067,.077);
                    half3 ambient=.733*sky+fill*lerp(.479,1.41,night);
                    half wrapped=saturate(.057+.951*dot(n,sun.direction));
                    half3 albedo=alb*(1-wet*.145);
                    lit=albedo*(ambient+direct*(.92*wrapped));
                    if(IS(12)&&mode>6.5)
                        lit+=alb*half3(.704,.344,.093)*(1-night)*.81;
                    if(IS(15)||PORT)
                        lit+=albedo*night*(PORT?half3(.26,.316,.436):half3(.249,.336,.39))*(.66+.34*saturate(n.y));
                    if(IS(15) && mode<1.5 && mode>.5)
                        lit+=half3(.004,.028,.022)*night*smoothstep(1.4,3.8,P.y);
                    half3 H=normalize(v+sun.direction);
                    half spec=pow(saturate(dot(H,n)),lerp(53.,141.,wet));
                    half grazing=pow(saturate(1-dot(n,v)),4.27);
                    lit+=direct*spec*gloss*lerp(.414,1.1,wet);
                    if(wet>.12)
                    {
                        half3 skyline=lerp(half3(.24,.328,.408),half3(.088,.137,.216),night);
                        half patch=wind(p*.043);
                        lit+=skyline*(.019+.85*grazing+.042*patch)*wet;
                    }
                    if(PORT && mode<.5)
                    {
                        half2 eye=normalize(v.xz+float2(0,.0001));
                        half streak=0;
                        [unroll]for(int k=1;k<=4;k++)
                        {
                            float2 spread=(eye*(-1.74*k)+n.xz*4.86)*float2(1,-1)/_Area.xy;
                            streak=max(streak,CHART(_LightmapOz,lampUV(tc+spread)).r*(1-.12*k));
                        }
                        half glint=wind(p*.18);
                    half grain=wind(float2(dot(eye,p)*2.21,dot(float2(-eye.y,eye.x),p)*.54)+n.xz);
                    half raincut=lerp(.42,1.41,smoothstep(.22,.74,grain));
                    lit+=half3(.995,.407,.128)*streak*wet*(.23+glint)*(.22+night)*raincut;
                    lit+=half3(.043,.061,.084)*night*wet*wet*(.23+grazing)*(.42+glint);
                    }
                }
                #ifdef _ADDITIONAL_LIGHTS
                    InputData inputData=(InputData)0;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                    inputData.positionWS=P;
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l=GetAdditionalLight(lightIndex,P);
                        half3 diffuse=alb*min(4.0,l.distanceAttenuation)*l.color*(.09+.73*saturate(dot(n,l.direction)));
                        // Opaque land takes the full headlight beam. Water transmits most of it,
                        // leaving only scattered, rippled light instead of a white disc.
                        if(abs(mode-3.)<.5)
                        {
                            half ripple=saturate(.31+.58*n.x-.42*n.z);
                            diffuse*=ripple*.34/(.65+dot(diffuse,half3(.25,.55,.2)));
                        }
                        // The station sweeps a 600-intensity searchlight over
                        // bright snow. Preserve the sweep and snow grain with
                        // a soft highlight shoulder rather than a hard clip.
                        if(IS(11) && mode<.5)
                        {
                            half lum=max(dot(diffuse,half3(.24,.62,.14)),0.);
                            diffuse*=rcp(1.+lum*2.94);
                        }
                        lit+=diffuse;
                    LIGHT_LOOP_END
                #endif
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    lit*=lerp(1,ao.indirectAmbientOcclusion,.84);
                #endif
                half2 fixedLight=CHART(_LightmapOz,lampUV(tc)).rg;
                half footprint=fixedLight.r;
                if(mode<.5)lit*=1.-fixedLight.g*bound*.78;
                half flare=footprint*(PORT?1.:bound)*saturate(1-abs(P.y)*.39);
                if(PORT && mode>.5 && mode<6.5 && abs(mode-3.)>.5)
                {
                    half wall=smoothstep(.15,.83,P.y)*(1.-smoothstep(1.5,8.35,P.y));
                    half hot=wall*(footprint+.36*sqrt(footprint))*(.86+.069*sin(P.x+P.z*.21+_Time.y*6.8)+.084*sin(P.z+_Time.y*11.37));
                    lit+=half3(.85,.289,.054)*hot*(.46+.76*night)*(.61+alb);
                }
                if(IS(11)&&abs(mode-3.)<.5)flare*=.14;
                lit+=half3(.715,.254,.049)*flare*(.53+.67*night);
                half3 c=lit+emit;
                half haze=saturate((range-44)*.0034);
                half air=(WINTER?.215:FEN?.199:.329)*lerp(1,.54,night);
                if(FEN || PORT)
                {
                    float d=max(abs(p.x-.5*_Area.x)-.5*_Area.x,abs(-p.y-.5*_Area.y)-.5*_Area.y);
                    air+=smoothstep(7.,54.,d)*(PORT?.56:.41);
                    if(PORT)
                    {
                        // Cold air behind ruined blocks, warm pockets under the arches.
                        half skyline=smoothstep(29.,64.,d);
                        half ash=smoothstep(2.,33.,P.y);
                        haze=lerp(haze,max(haze,.56+.22*ash),skyline);
                        c*=lerp(1.,.61+.17*ash,skyline);
                        // Let the water and the rubble converge into one fog
                        // colour beyond the lights, without fogging units or roads.
                        half remote=skyline*(1.-smoothstep(2.,11.,P.y));
                        c=lerp(c,half3(.019,.032,.054)*(.43+.17*wind(p*.053)),remote*night*.83);
                    }
                }
                c=lerp(c,unity_FogColor.rgb,haze*air);
                return half4(c,1);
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
