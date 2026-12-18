Shader "Aetherfall/GroundSurface"
{
    Properties
    {
        _BakedAlbedo ("Baked material atlas", 2D) = "white" {}
        _BakedSurface ("Baked normal XY / roughness / height atlas", 2D) = "gray" {}
        _MainTex ("Regional ground tint", 2D) = "white" {}
        _DetailTex ("Soil / sand / grass / rock heights", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_local __ GROUND_BUMP
        #pragma multi_compile_local __ GROUND_BAKED
        sampler2D _MainTex, _DetailTex;
        sampler2D _BakedAlbedo, _BakedSurface;
        float4 _DetailTex_TexelSize;
        half _AetherfallWeatherWetness;
        struct Input
        {
            float2 uv_MainTex;
            float2 uv2_DetailTex;
            float2 uv3_SurfaceData;
            float3 worldPos;
            fixed4 color : COLOR;
        };
        // Continuous world-space variation, independent of terrain tile boundaries.
        float groundHash(float2 p)
        {
            return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);
        }
        float groundNoise(float2 p)
        {
            float2 i=floor(p), f=frac(p);
            f=f*f*(3.0-2.0*f);
            return lerp(lerp(groundHash(i),groundHash(i+float2(1,0)),f.x),
                        lerp(groundHash(i+float2(0,1)),groundHash(i+float2(1,1)),f.x),f.y);
        }
        // Four horizontal material strips with periodic sampling and padded edges.
        float2 bakedUV(float2 uv,float material)
        {
            return float2((material+lerp(.015,.985,frac(uv.x)))*.25,frac(uv.y));
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half4 weights = saturate(IN.color);
            float2 uv = IN.uv2_DetailTex;
            half4 detail = tex2D(_DetailTex, uv);
            half4 macro = tex2D(_DetailTex, uv * .137 + float2(.31,.67));
            half total=dot(weights,half4(1,1,1,1));
            weights=total>.001h?weights/total:half4(1,0,0,0);
            float2 world=IN.worldPos.xz;
            half patch=groundNoise(world*.075);
            half grain=groundNoise(world*3.7);
            half stones=smoothstep(.72h,.91h,groundNoise(world*1.9));
            half3 soil = lerp(half3(.19,.125,.075),half3(.36,.25,.15),patch);
            half3 sand = lerp(half3(.40,.30,.18),half3(.66,.54,.35),patch);
            half3 grass = lerp(half3(.12,.19,.065),half3(.29,.36,.15),patch);
            half3 rock = lerp(half3(.25,.24,.22),half3(.46,.43,.38),patch);
            // Height-aware transitions retain small exposed stones and soil between grass.
            half4 heightWeights=weights*(.65h+detail*.70h);
            weights=heightWeights/max(dot(heightWeights,half4(1,1,1,1)),.001h);
            // Rotate the second sampling domain to reduce directional repetition.
            float2 uvFine=float2(dot(uv,float2(.8,.6)),dot(uv,float2(-.6,.8)))*3.1;
            half4 fine=tex2D(_DetailTex,uvFine+float2(.37,.19));
            half4 tone = weights * (.60h + detail * .65h + fine*.15h);
            // Low-frequency variation breaks up repeating detail without extra samplers.
            half ripple = .98h + .04h * sin(uv.y * 7.0 + uv.x * 2.7 + macro.g * 4.0);
            half duneColor=.80h+.40h*smoothstep(.28h,.76h,macro.r);
            half strataPhase=sin(IN.worldPos.y*(.88h+macro.g*.52h)+macro.b*3.0h);
            half strataNoise=saturate(.5h+.5h*strataPhase+(macro.r-.5h)*.7h);
            half rockStrata=lerp(1.0h,.88h+.14h*strataNoise,smoothstep(.12h,.64h,weights.a));
            half dry=smoothstep(.35h,.72h,macro.r);
            grass=lerp(grass,half3(.39,.40,.22),dry*.35h);
            soil=lerp(soil,half3(.26,.19,.13),smoothstep(.45h,.8h,macro.a)*.28h);
            half3 surface = soil*tone.r*(.88h+.24h*macro.r)
                + sand*tone.g*ripple*duneColor
                + grass*tone.b*(.78h+.44h*macro.b)
                + rock*tone.a*(.87h+.26h*macro.a)*rockStrata;
            surface *= lerp(.84h,1.12h,grain);
            surface = lerp(surface,rock*(.75h+.35h*grain),stones*weights.r*.38h);
            #ifdef GROUND_BAKED
            float2 bakedCoord=world*.5;
            half3 bakedColor=0;
            half4 bakedData=0;
            for(int material=0;material<4;material++)
            {
                float2 coord=bakedUV(bakedCoord,material);
                bakedColor+=tex2D(_BakedAlbedo,coord).rgb*weights[material];
                bakedData+=tex2D(_BakedSurface,coord)*weights[material];
            }
            surface=bakedColor*lerp(.85h,1.15h,patch);
            #endif
            half roadMask=saturate(IN.uv3_SurfaceData.x);
            half moistureResponse=max(dot(weights,half4(.85h,.42h,.18h,.62h)),roadMask*.74h);
            half surfaceWetness=saturate(_AetherfallWeatherWetness)*moistureResponse;
            // Fine-scale deposits are restricted to existing material masks.
            // Broken erosion channels and dry soil fissures, masked away from vegetation.
            float2 erosionUV=world*float2(.42,1.35);
            half erosionField=groundNoise(erosionUV+float2(patch*1.7,grain*.24));
            half erosion=(1.0h-smoothstep(.025h,.105h,abs(erosionField-.5h)))*weights.r;
            half crackField=groundNoise(world*2.1+float2(macro.r,macro.g));
            half fissure=(1.0h-smoothstep(.012h,.045h,abs(crackField-.5h)))
                *smoothstep(.48h,.78h,macro.r)*weights.r*(1.0h-saturate(_AetherfallWeatherWetness));
            surface*=1.0h-erosion*.15h-fissure*.26h;
            half dust=smoothstep(.55h,.82h,macro.g)*weights.r;
            surface=lerp(surface,half3(.38h,.29h,.19h),dust*.22h);
            half litter=smoothstep(.64h,.88h,fine.r)*weights.b;
            surface=lerp(surface,half3(.23h,.16h,.075h),litter*.45h);
            half3 terrain=surface*(.58h+tex2D(_MainTex, IN.uv_MainTex).rgb*.72h)*(1.0h-surfaceWetness*.34h);
            half aggregate=saturate(detail.r*.45h+fine.a*.40h+macro.r*.15h);
            half3 asphalt=lerp(half3(.075h,.082h,.086h),half3(.16h,.17h,.18h),aggregate*.7h)*(1.0h-surfaceWetness*.24h);
            o.Albedo=lerp(terrain,asphalt,roadMask);
            o.Metallic=0;
            half terrainSmoothness=dot(weights,half4(.09h,.14h,.08h,.18h))+.045h*smoothstep(.60h,.86h,macro.r)+surfaceWetness*.48h;
            #ifdef GROUND_BAKED
            terrainSmoothness=saturate(1.0h-bakedData.b+surfaceWetness*.48h);
            #endif
            // Wet depressions form irregular glossy patches, not geometric water bodies.
            half depression=1.0h-smoothstep(.24h,.52h,dot(detail,weights));
            half wetPatch=smoothstep(.48h,.82h,macro.r)*depression;
            half film=smoothstep(.55h,.95h,saturate(_AetherfallWeatherWetness))*wetPatch;
            film*=lerp(1.0h-weights.b*.85h,1.0h,roadMask);
            o.Albedo*=1.0h-film*.20h;
            terrainSmoothness=lerp(terrainSmoothness,.84h,film*.65h);
            half asphaltSmoothness=lerp(.12h+surfaceWetness*.50h,.90h,film*.75h);
            o.Smoothness=saturate(lerp(terrainSmoothness,asphaltSmoothness,roadMask));
            half cavity=dot(detail,weights);
            half terrainOcclusion=lerp(.70h,1.0h,smoothstep(.12h,.65h,cavity))*lerp(1.0h,.90h,surfaceWetness)*(1.0h-fissure*.25h-erosion*.12h);
            o.Occlusion=lerp(terrainOcclusion,lerp(.76h,.90h,surfaceWetness),roadMask);
            #ifdef GROUND_BUMP
            half4 bumpWeights=lerp(weights,half4(.8h,0,0,.2h),roadMask);
            half h = dot(detail, bumpWeights);
            half dx = dot(tex2D(_DetailTex, uv + float2(_DetailTex_TexelSize.x,0)), bumpWeights) - h;
            half dy = dot(tex2D(_DetailTex, uv + float2(0,_DetailTex_TexelSize.y)), bumpWeights) - h;
            half relief=lerp(dot(weights,half4(2.4,1.2,1.5,3.0)),1.6h,roadMask);
            half fineHeight=dot(fine,bumpWeights);
            half fx=dot(tex2D(_DetailTex,uvFine+float2(.37,.19)+float2(_DetailTex_TexelSize.x,0)),bumpWeights)-fineHeight;
            half fy=dot(tex2D(_DetailTex,uvFine+float2(.37,.19)+float2(0,_DetailTex_TexelSize.y)),bumpWeights)-fineHeight;
            half2 fineSlope=half2(.8h*fx-.6h*fy,.6h*fx+.8h*fy);
            // Use screen-space derivatives to recover the local erosion gradient
            // in the same tangent frame as the world-aligned ground UVs.
            float2 du=ddx(uv),dv=ddy(uv);
            float det=du.x*dv.y-du.y*dv.x;
            float erosionHeight=-.035*erosion-.018*fissure;
            float ex=ddx(erosionHeight),ey=ddy(erosionHeight);
            float2 erosionSlope=abs(det)>1e-8?float2(ex*dv.y-ey*du.y,ey*du.x-ex*dv.x)/det:float2(0,0);
            half2 slope=((half2(dx,dy)+fineSlope*.65h)*relief+clamp(erosionSlope/3.5,-.35,.35)*(1.0h-roadMask))*(1.0h-film*.55h);
            #ifdef GROUND_BAKED
            slope=lerp(slope,(bakedData.rg*2.0h-1.0h)*half2(-1,1),1.0h-roadMask);
            #endif
            o.Normal = normalize(half3(-slope.x,-slope.y,1));
            #endif
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Standard"
}
