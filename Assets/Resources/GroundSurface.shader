Shader "Aetherfall/GroundSurface"
{
    Properties
    {
        _MainTex ("Regional ground tint", 2D) = "white" {}
        _SoilAlbedo ("Soil albedo and height", 2D) = "white" {}
        _SoilMaps ("Soil normal XY, roughness and AO", 2D) = "bump" {}
        _SandAlbedo ("Sand albedo and height", 2D) = "white" {}
        _SandMaps ("Sand normal XY, roughness and AO", 2D) = "bump" {}
        _GrassAlbedo ("Grass albedo and height", 2D) = "white" {}
        _GrassMaps ("Grass normal XY, roughness and AO", 2D) = "bump" {}
        _ForestAlbedo ("Forest floor albedo and height", 2D) = "white" {}
        _ForestMaps ("Forest normal XY, roughness and AO", 2D) = "bump" {}
        _MudAlbedo ("Mud albedo and height", 2D) = "white" {}
        _MudMaps ("Mud normal XY, roughness and AO", 2D) = "bump" {}
        _GravelAlbedo ("Gravel albedo and height", 2D) = "white" {}
        _GravelMaps ("Gravel normal XY, roughness and AO", 2D) = "bump" {}
        _RockAlbedo ("Rock albedo and height", 2D) = "white" {}
        _RockMaps ("Rock normal XY, roughness and AO", 2D) = "bump" {}
        _DetailTex ("Soil / sand / grass / rock heights", 2D) = "gray" {}
        _SecondaryTex ("Mud / gravel / moss / asphalt detail", 2D) = "gray" {}
        _RoadForestTex ("Forest / asphalt", 2D) = "gray" {}
        _HasSecondary ("Secondary available", Float) = 0
        _HasRoadForest ("Road forest available", Float) = 0
        _AetherfallReferenceMaterialBlend ("Reference sector material approval", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5
        #pragma multi_compile_local __ GROUND_BUMP
        sampler2D _MainTex, _DetailTex, _SecondaryTex, _RoadForestTex;
        // All ground maps use identical repeat/trilinear/aniso import settings.
        // Separate texture objects from sampler state on supported backends.
        #if defined(SHADER_API_D3D11) || defined(SHADER_API_METAL) || defined(SHADER_API_VULKAN)
        Texture2D _SoilAlbedo, _SoilMaps, _SandAlbedo, _SandMaps;
        Texture2D _GrassAlbedo, _GrassMaps, _ForestAlbedo, _ForestMaps;
        Texture2D _MudAlbedo, _MudMaps, _GravelAlbedo, _GravelMaps;
        Texture2D _RockAlbedo, _RockMaps;
        SamplerState sampler_SoilAlbedo;
        #define GROUND_GRAD(tex, uv, dx, dy) tex.SampleGrad(sampler_SoilAlbedo, uv, dx, dy)
        #else
        sampler2D _SoilAlbedo, _SoilMaps;
        sampler2D _SandAlbedo, _SandMaps;
        sampler2D _GrassAlbedo, _GrassMaps;
        sampler2D _ForestAlbedo, _ForestMaps;
        sampler2D _MudAlbedo, _MudMaps;
        sampler2D _GravelAlbedo, _GravelMaps;
        sampler2D _RockAlbedo, _RockMaps;
        #define GROUND_GRAD(tex, uv, dx, dy) tex2Dgrad(tex, uv, dx, dy)
        #endif
        half _HasSecondary, _HasRoadForest;
        float4 _MainTex_TexelSize, _DetailTex_TexelSize;
        half _AetherfallWeatherWetness;
        half _AetherfallReferenceMaterialBlend;
        struct Input
        {
            float2 uv2_SurfaceData;
            float2 uv3_MaterialWeights;
            float2 uv4_MaterialWeights;
            float3 worldPos;
            fixed4 color : COLOR;
        };
        // Continuous, world-aligned soil relief; the same sampling is used for color and normals.
        float SoilHash(float2 p)
        {
            return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);
        }
        float SoilGrain(float2 p)
        {
            float2 cell=floor(p);
            float2 f=frac(p);
            f=f*f*(3.0-2.0*f);
            return lerp(lerp(SoilHash(cell),SoilHash(cell+float2(1,0)),f.x),
                        lerp(SoilHash(cell+float2(0,1)),SoilHash(cell+float2(1,1)),f.x),f.y);
        }
        // Irregular cell boundaries model shallow shrinkage cracks in dry earth.
        float SoilCracks(float2 p)
        {
            float2 cell=floor(p);
            float2 f=frac(p);
            float nearest=10.0, second=10.0;
            for(int y=-1;y<=1;y++)
            for(int x=-1;x<=1;x++)
            {
                float2 offset=float2(x,y);
                float2 key=cell+offset;
                float2 seed=.2+.6*float2(SoilHash(key),SoilHash(key+float2(19,47)));
                float2 delta=offset+seed-f;
                float d=dot(delta,delta);
                second=min(second,max(nearest,d));
                nearest=min(nearest,d);
            }
            float edge=second-nearest;
            float aa=max(.025,fwidth(edge));
            return 1.0-smoothstep(.025,.025+aa,edge);
        }
        half SoilHeight(float2 uv)
        {
            half fine = tex2D(_DetailTex, uv * 2.73 + float2(.17,.43)).r;
            half clods = tex2D(_DetailTex, uv * .63 + float2(.61,.23)).r;
            half pores = tex2D(_DetailTex, uv * 5.19 + float2(.37,.79)).r;
            // Fade subpixel grain to its mean to avoid distance shimmer.
            float2 grainUV=uv*193.0;
            float footprint=max(length(ddx(grainUV)),length(ddy(grainUV)));
            half grain=lerp(SoilGrain(grainUV),.5h,smoothstep(.35,1.0,footprint));
            float2 crackUV=uv*7.0;
            half dry=1.0h-saturate(_AetherfallWeatherWetness);
            half cracks=SoilCracks(crackUV)*dry*(1.0h-smoothstep(.25,1.0,max(length(ddx(crackUV)),length(ddy(crackUV)))));
            return saturate(.46h*clods + .30h*fine + .14h*pores + .10h*grain - .09h*cracks);
        }
        // Material-specific relief, sampled consistently for shading and normals.
        half4 MaterialRelief(float2 uv, half soilCoverage)
        {
            half4 baseHeight=tex2D(_DetailTex,uv);
            half4 fine=tex2D(_DetailTex,uv*3.71+float2(.19,.57));
            half4 coarse=tex2D(_DetailTex,uv*.47+float2(.43,.11));
            float2 rippleUV=uv*float2(2.4,17.0);
            half ripple=.5h+.5h*sin(rippleUV.y+coarse.g*5.0h+rippleUV.x);
            ripple=lerp(ripple,.5h,smoothstep(.35,2.0,max(length(ddx(rippleUV)),length(ddy(rippleUV)))));
            baseHeight.r=lerp(baseHeight.r,SoilHeight(uv),soilCoverage);
            baseHeight.g=saturate(.48h*baseHeight.g+.22h*fine.g+.18h*coarse.g+.12h*ripple);
            baseHeight.b=saturate(.45h*baseHeight.b+.35h*fine.b+.20h*coarse.b);
            baseHeight.a=saturate(.48h*baseHeight.a+.32h*coarse.a+.20h*fine.a-.12h*SoilCracks(uv*3.0));
            return baseHeight;
        }
        half3 DecodeGroundNormal(half4 packed)
        {
            half2 xy = packed.rg * 2.0h - 1.0h;
            float2 slope = float2(xy);
            float lengthSquared = dot(slope,slope);
            slope *= min(1.0,rsqrt(max(lengthSquared,1e-8))*.999);
            float z = sqrt(max(1e-6,1.0-dot(slope,slope)));
            return normalize(float3(slope,z));
        }

        float2 GroundHash22(float2 p)
        {
            return frac(float2(
                sin(dot(p, float2(127.1, 311.7))) * 43758.5453,
                sin(dot(p, float2(269.5, 183.3))) * 24634.6345));
        }

        struct GroundTextureCoords
        {
            float2 uv00;
            float2 uv10;
            float2 uv01;
            float2 uv11;
            float2 gradientX;
            float2 gradientY;
            half4 weights;
        };

        GroundTextureCoords MakeGroundTextureCoords(float2 worldUV, float2 gradientX, float2 gradientY)
        {
            float2 gridUV = worldUV * 2.0;
            float2 cell = floor(gridUV);
            float2 local = frac(gridUV);
            local = local * local * (3.0 - 2.0 * local);
            float2 cell00 = cell;
            float2 cell10 = cell + float2(1.0, 0.0);
            float2 cell01 = cell + float2(0.0, 1.0);
            float2 cell11 = cell + float2(1.0, 1.0);
            GroundTextureCoords coords;
            coords.uv00 = frac(worldUV - cell00 * 0.5 + GroundHash22(cell00));
            coords.uv10 = frac(worldUV - cell10 * 0.5 + GroundHash22(cell10));
            coords.uv01 = frac(worldUV - cell01 * 0.5 + GroundHash22(cell01));
            coords.uv11 = frac(worldUV - cell11 * 0.5 + GroundHash22(cell11));
            coords.gradientX = gradientX;
            coords.gradientY = gradientY;
            coords.weights = half4(
                (1.0 - local.x) * (1.0 - local.y),
                local.x * (1.0 - local.y),
                (1.0 - local.x) * local.y,
                local.x * local.y);
            return coords;
        }

        #define SAMPLE_GROUND(tex, coords) \
            (GROUND_GRAD(tex, coords.uv00, coords.gradientX, coords.gradientY) * coords.weights.x \
            + GROUND_GRAD(tex, coords.uv10, coords.gradientX, coords.gradientY) * coords.weights.y \
            + GROUND_GRAD(tex, coords.uv01, coords.gradientX, coords.gradientY) * coords.weights.z \
            + GROUND_GRAD(tex, coords.uv11, coords.gradientX, coords.gradientY) * coords.weights.w)

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half4 advancedSecondary=saturate(half4(IN.uv3_MaterialWeights,IN.uv4_MaterialWeights));
            half forestFloorWeight=saturate(IN.uv2_SurfaceData.y);
            half referenceBlend=saturate(IN.color.a)*saturate(_AetherfallReferenceMaterialBlend);
            half3 primaryRgb=saturate(IN.color.rgb);
            half primaryRock=saturate(1.0h-dot(primaryRgb,half3(1,1,1))-
                dot(advancedSecondary,half4(1,1,1,1))-forestFloorWeight);
            half4 advancedWeights=half4(primaryRgb,primaryRock);
            half advancedForest=forestFloorWeight;
            half primaryTotal=dot(advancedWeights,half4(1,1,1,1));
            half4 legacyWeights=primaryTotal>.001h?advancedWeights/primaryTotal:half4(1,0,0,0);
            half4 weights=lerp(legacyWeights,advancedWeights,referenceBlend);
            half4 secondaryWeights=advancedSecondary*referenceBlend;
            forestFloorWeight=advancedForest*referenceBlend;
            float2 uv = IN.worldPos.xz/3.5h;
            float2 worldUV=saturate((IN.worldPos.xz-float2(-1150.0h,-850.0h))/float2(2400.0h,1800.0h));
            float2 mainUV=lerp(_MainTex_TexelSize.xy*.5,1.0h-_MainTex_TexelSize.xy*.5,worldUV);
            half roadMask=saturate(IN.uv2_SurfaceData.x);
            half4 detail = tex2D(_DetailTex, uv);
            half4 macro = tex2D(_DetailTex, uv * .137 + float2(.31,.67));
            half total=dot(weights,half4(1,1,1,1))+dot(secondaryWeights,half4(1,1,1,1))+forestFloorWeight;
            if(total>.001h){weights/=total;secondaryWeights/=total;forestFloorWeight/=total;}
            else{weights=half4(1,0,0,0);secondaryWeights=0;forestFloorWeight=0;}
            half3 soil = half3(.34,.235,.155);
            half3 sand = half3(.70,.61,.43);
            half3 grass = half3(.28,.39,.19);
            half3 rock = half3(.43,.42,.40);
            // Soil-only relief must not alter paved surfaces or other material channels.
            half soilCoverage = weights.r * (1.0h-saturate(IN.uv2_SurfaceData.x));
            detail = MaterialRelief(uv, soilCoverage);
            half soilHeight = detail.r;
            half4 legacyTone=legacyWeights*(.45h+detail*1.15h);
            half4 advancedTone=advancedWeights*(.45h+detail*1.15h);
            half soilMoisture = saturate(_AetherfallWeatherWetness) * smoothstep(.25h,.75h,macro.r);
            soil = lerp(soil,half3(.22,.15,.095),soilMoisture*.35h);
            // Low-frequency variation breaks up repeating detail without extra samplers.
            half ripple = .98h + .04h * sin(uv.y * 7.0 + uv.x * 2.7 + macro.g * 4.0);
            half duneColor=.80h+.40h*smoothstep(.28h,.76h,macro.r);
            half strataPhase=sin(IN.worldPos.y*(.88h+macro.g*.52h)+macro.b*3.0h);
            half strataNoise=saturate(.5h+.5h*strataPhase+(macro.r-.5h)*.7h);
            half rockStrata=lerp(1.0h,.88h+.14h*strataNoise,smoothstep(.12h,.64h,weights.a));
            half dry=smoothstep(.35h,.72h,macro.r);
            grass=lerp(grass,half3(.39,.40,.22),dry*.35h);
            soil=lerp(soil,half3(.26,.19,.13),smoothstep(.45h,.8h,macro.a)*.28h);
            half3 legacyBaseSurface=soil*legacyTone.r*(.88h+.24h*macro.r)
                +sand*legacyTone.g*ripple*duneColor
                +grass*legacyTone.b*(.78h+.44h*macro.b)
                +rock*legacyTone.a*(.87h+.26h*macro.a)*rockStrata;
            half3 advancedBaseSurface=soil*advancedTone.r*(.88h+.24h*macro.r)
                +sand*advancedTone.g*ripple*duneColor
                +grass*advancedTone.b*(.78h+.44h*macro.b)
                +rock*advancedTone.a*(.87h+.26h*macro.a)*rockStrata;
            half legacyMoistureResponse=max(dot(legacyWeights,half4(.85h,.42h,.18h,.62h)),roadMask*.74h);
            half advancedMoistureResponse=dot(advancedWeights,half4(.85h,.42h,.18h,.62h))+
                dot(advancedSecondary,half4(.90h,.42h,.78h,.12h))+advancedForest*.58h;
            advancedMoistureResponse=max(advancedMoistureResponse,roadMask*.74h);
            half moistureResponse=lerp(legacyMoistureResponse,advancedMoistureResponse,referenceBlend);
            half4 regionalGround=tex2D(_MainTex,mainUV);
            half regionalMoisture=regionalGround.a;
            half surfaceWetness=saturate(_AetherfallWeatherWetness)*moistureResponse*lerp(.45h,1.0h,regionalMoisture);
            // New nine-channel materials stay inside the unapproved reference sector.
            half legacyMudMask=legacyWeights.r*smoothstep(.35h,.85h,saturate(_AetherfallWeatherWetness))*smoothstep(.35h,.75h,macro.r);
            half legacyGravelMask=legacyWeights.a*smoothstep(.42h,.78h,macro.g)*.55h;
            half legacyMossMask=legacyWeights.a*smoothstep(.30h,.75h,macro.b)*saturate(_AetherfallWeatherWetness)*.65h;
            half legacyForestMask=legacyWeights.b*smoothstep(.55h,.85h,macro.r)*.45h;
            half mudMask=lerp(legacyMudMask,secondaryWeights.r,referenceBlend);
            half gravelMask=lerp(legacyGravelMask,secondaryWeights.g,referenceBlend);
            half mossMask=lerp(legacyMossMask,secondaryWeights.b,referenceBlend);
            half asphaltWeight=secondaryWeights.a;
            half asphaltMask=saturate(max(roadMask,asphaltWeight));
            half forestMask=lerp(legacyForestMask,forestFloorWeight,referenceBlend);
            half4 secondary=lerp(half4(detail.r,detail.r,detail.a,detail.b),tex2D(_SecondaryTex,uv),saturate(_HasSecondary));
            half2 roadForest=lerp(half2(detail.r,tex2D(_DetailTex,uv*2.8).a),tex2D(_RoadForestTex,uv).rg,saturate(_HasRoadForest));
            half3 legacySurface=legacyBaseSurface;
            legacySurface=lerp(legacySurface,half3(.20h,.13h,.08h)*(.65h+.7h*secondary.r),legacyMudMask);
            legacySurface=lerp(legacySurface,half3(.48h,.45h,.40h)*(.55h+.9h*secondary.g),legacyGravelMask);
            legacySurface=lerp(legacySurface,half3(.19h,.32h,.08h)*(.65h+.7h*secondary.b),legacyMossMask);
            legacySurface=lerp(legacySurface,half3(.24h,.15h,.08h)*(.65h+.7h*roadForest.r),legacyForestMask);
            half3 advancedSurface=advancedBaseSurface
                +half3(.11h,.075h,.05h)*secondaryWeights.r*(.55h+.90h*secondary.r)
                +half3(.58h,.53h,.45h)*secondaryWeights.g*(.50h+1.0h*secondary.g)
                +half3(.15h,.30h,.095h)*secondaryWeights.b*(.60h+.85h*secondary.b)
                +half3(.18h,.11h,.055h)*forestFloorWeight*(.60h+.85h*roadForest.r);
            half3 surface=lerp(legacySurface,advancedSurface,referenceBlend);
            half3 terrain=surface*(.58h+regionalGround.rgb*.72h)*(1.0h-surfaceWetness*.34h);
            half aggregate=saturate(roadForest.g*.70h+macro.a*.30h);
            half3 asphalt=lerp(half3(.075h,.082h,.086h),half3(.16h,.17h,.18h),aggregate*.7h)*(1.0h-surfaceWetness*.24h);
            o.Albedo=lerp(terrain,asphalt,asphaltMask);
            o.Metallic=lerp(weights.a*.035h,.02h,asphaltMask);
            half terrainSmoothness=dot(weights,half4(.09h,.14h,.08h,.18h))+
                dot(secondaryWeights,half4(.72h,.42h,.18h,.05h))+forestFloorWeight*.07h+
                .045h*smoothstep(.60h,.86h,macro.r)+surfaceWetness*.48h;
            terrainSmoothness=lerp(terrainSmoothness,.58h,mudMask);
            terrainSmoothness=lerp(terrainSmoothness,.05h,mossMask);
            half asphaltSmoothness=.12h+surfaceWetness*.50h;
            o.Smoothness=saturate(lerp(terrainSmoothness,asphaltSmoothness,asphaltMask));
            half terrainOcclusion=lerp(.82h,1.0h,macro.a)*lerp(1.0h,.90h,surfaceWetness);
            terrainOcclusion *= lerp(1.0h, .86h + .14h*soilHeight, soilCoverage);
            o.Occlusion=lerp(terrainOcclusion,lerp(.76h,.90h,surfaceWetness),asphaltMask);
            #ifdef GROUND_BUMP
            float2 stepX = float2(_DetailTex_TexelSize.x,0);
            float2 stepY = float2(0,_DetailTex_TexelSize.y);
            half4 nextX = MaterialRelief(uv + stepX, soilCoverage);
            half4 nextY = MaterialRelief(uv + stepY, soilCoverage);
            // Convert sampled height differences to physical slopes (3.5 m per repeat).
            half4 amplitude=half4(.035h,.008h,.018h,.055h);
            float dx=dot((nextX-detail)*amplitude,weights)/max(3.5*_DetailTex_TexelSize.x,1e-6);
            float dy=dot((nextY-detail)*amplitude,weights)/max(3.5*_DetailTex_TexelSize.y,1e-6);
            // Apply the same secondary blend order to physical height gradients.
            float4 secondaryAmplitude=float4(.018,.045,.022,.003);
            float4 sx=lerp(float4(nextX.r,nextX.r,nextX.a,nextX.b),tex2D(_SecondaryTex,uv+stepX),saturate(_HasSecondary));
            float4 sy=lerp(float4(nextY.r,nextY.r,nextY.a,nextY.b),tex2D(_SecondaryTex,uv+stepY),saturate(_HasSecondary));
            float4 mx=(sx-secondary)*secondaryAmplitude/max(3.5*_DetailTex_TexelSize.x,1e-6);
            float4 my=(sy-secondary)*secondaryAmplitude/max(3.5*_DetailTex_TexelSize.y,1e-6);
            float advancedDx=dx+dot(mx,secondaryWeights);
            float advancedDy=dy+dot(my,secondaryWeights);
            float fx=lerp(nextX.r,tex2D(_RoadForestTex,uv+stepX).r,saturate(_HasRoadForest));
            float fy=lerp(nextY.r,tex2D(_RoadForestTex,uv+stepY).r,saturate(_HasRoadForest));
            float forestDx=(fx-roadForest.r)*.04/max(3.5*_DetailTex_TexelSize.x,1e-6);
            float forestDy=(fy-roadForest.r)*.04/max(3.5*_DetailTex_TexelSize.y,1e-6);
            float legacyDx=lerp(lerp(lerp(dx,mx.g,legacyMudMask),mx.b,legacyGravelMask),mx.a,legacyMossMask);
            float legacyDy=lerp(lerp(lerp(dy,my.g,legacyMudMask),my.b,legacyGravelMask),my.a,legacyMossMask);
            legacyDx=lerp(legacyDx,forestDx,legacyForestMask);
            legacyDy=lerp(legacyDy,forestDy,legacyForestMask);
            advancedDx+=forestDx*forestFloorWeight;
            advancedDy+=forestDy*forestFloorWeight;
            dx=lerp(legacyDx,advancedDx,referenceBlend);
            dy=lerp(legacyDy,advancedDy,referenceBlend);
            float roadHeight=roadForest.g;
            float roadDx=(lerp(tex2D(_DetailTex,(uv+stepX)*2.8).a,tex2D(_RoadForestTex,uv+stepX).g,saturate(_HasRoadForest))-roadHeight)*.003/max(3.5*_DetailTex_TexelSize.x,1e-6);
            float roadDy=(lerp(tex2D(_DetailTex,(uv+stepY)*2.8).a,tex2D(_RoadForestTex,uv+stepY).g,saturate(_HasRoadForest))-roadHeight)*.003/max(3.5*_DetailTex_TexelSize.y,1e-6);
            float2 slope=lerp(float2(dx,dy),float2(roadDx,roadDy),asphaltMask);
            o.Normal = normalize(float3(-slope,1));
            #endif
            // Retain the nine-channel world masks and existing asphalt/moss shading.
            float2 pbrUV = IN.worldPos.xz / 18.0;
            GroundTextureCoords pbrCoords = MakeGroundTextureCoords(pbrUV, ddx(pbrUV), ddy(pbrUV));
            half w_soil = weights.r;
            half w_sand = weights.g;
            half w_grass = weights.b;
            half w_rock = weights.a;
            half w_mud = mudMask;
            half w_gravel = gravelMask;
            half w_forest = forestMask;
            // Secondary surfaces replace a fraction of the primary coverage.
            float secondaryTotal=w_mud+w_gravel+w_forest;
            float secondaryCoverage=saturate(secondaryTotal);
            float secondaryScale=secondaryCoverage/max(secondaryTotal,1e-6);
            float primaryTotal=w_soil+w_sand+w_grass+w_rock;
            float primaryScale=(1.0-secondaryCoverage)/max(primaryTotal,1e-6);
            w_soil*=primaryScale; w_sand*=primaryScale;
            w_grass*=primaryScale; w_rock*=primaryScale;
            w_mud*=secondaryScale; w_gravel*=secondaryScale; w_forest*=secondaryScale;
            if(primaryTotal<1e-6)w_soil=1.0-secondaryCoverage;
            half pbrTotal = w_soil + w_sand + w_grass + w_rock + w_mud + w_gravel + w_forest;
            half pbrCoverage = saturate(pbrTotal)*(1.0h-asphaltMask)*(1.0h-mossMask);
            half4 pbr_soil=half4(0,0,0,0);
            half4 map_soil=half4(.5h,.5h,1,1);
            if(w_soil>0.0h)
            {
                pbr_soil=SAMPLE_GROUND(_SoilAlbedo,pbrCoords);
                map_soil=SAMPLE_GROUND(_SoilMaps,pbrCoords);
            }
            half4 pbr_sand=half4(0,0,0,0);
            half4 map_sand=half4(.5h,.5h,1,1);
            if(w_sand>0.0h)
            {
                pbr_sand=SAMPLE_GROUND(_SandAlbedo,pbrCoords);
                map_sand=SAMPLE_GROUND(_SandMaps,pbrCoords);
            }
            half4 pbr_grass=half4(0,0,0,0);
            half4 map_grass=half4(.5h,.5h,1,1);
            if(w_grass>0.0h)
            {
                pbr_grass=SAMPLE_GROUND(_GrassAlbedo,pbrCoords);
                map_grass=SAMPLE_GROUND(_GrassMaps,pbrCoords);
            }
            half4 pbr_rock=half4(0,0,0,0);
            half4 map_rock=half4(.5h,.5h,1,1);
            if(w_rock>0.0h)
            {
                pbr_rock=SAMPLE_GROUND(_RockAlbedo,pbrCoords);
                map_rock=SAMPLE_GROUND(_RockMaps,pbrCoords);
            }
            half4 pbr_mud=half4(0,0,0,0);
            half4 map_mud=half4(.5h,.5h,1,1);
            if(w_mud>0.0h)
            {
                pbr_mud=SAMPLE_GROUND(_MudAlbedo,pbrCoords);
                map_mud=SAMPLE_GROUND(_MudMaps,pbrCoords);
            }
            half4 pbr_gravel=half4(0,0,0,0);
            half4 map_gravel=half4(.5h,.5h,1,1);
            if(w_gravel>0.0h)
            {
                pbr_gravel=SAMPLE_GROUND(_GravelAlbedo,pbrCoords);
                map_gravel=SAMPLE_GROUND(_GravelMaps,pbrCoords);
            }
            half4 pbr_forest=half4(0,0,0,0);
            half4 map_forest=half4(.5h,.5h,1,1);
            if(w_forest>0.0h)
            {
                pbr_forest=SAMPLE_GROUND(_ForestAlbedo,pbrCoords);
                map_forest=SAMPLE_GROUND(_ForestMaps,pbrCoords);
            }
            half h_soil=w_soil>0.0h?w_soil+pbr_soil.a*.19h:-2.0h;
            half h_sand=w_sand>0.0h?w_sand+pbr_sand.a*.19h:-2.0h;
            half h_grass=w_grass>0.0h?w_grass+pbr_grass.a*.19h:-2.0h;
            half h_rock=w_rock>0.0h?w_rock+pbr_rock.a*.19h:-2.0h;
            half h_mud=w_mud>0.0h?w_mud+pbr_mud.a*.19h:-2.0h;
            half h_gravel=w_gravel>0.0h?w_gravel+pbr_gravel.a*.19h:-2.0h;
            half h_forest=w_forest>0.0h?w_forest+pbr_forest.a*.19h:-2.0h;
            half highest=max(max(max(max(max(max(h_soil,h_sand),h_grass),h_rock),h_mud),h_gravel),h_forest);
            w_soil*=saturate((h_soil-highest+.22h)/.22h);
            w_sand*=saturate((h_sand-highest+.22h)/.22h);
            w_grass*=saturate((h_grass-highest+.22h)/.22h);
            w_rock*=saturate((h_rock-highest+.22h)/.22h);
            w_mud*=saturate((h_mud-highest+.22h)/.22h);
            w_gravel*=saturate((h_gravel-highest+.22h)/.22h);
            w_forest*=saturate((h_forest-highest+.22h)/.22h);
            pbrTotal=w_soil+w_sand+w_grass+w_rock+w_mud+w_gravel+w_forest;
            half invPbr = rcp(max(pbrTotal,.0001h));
            half3 pbrColor = (pbr_soil.rgb*w_soil + pbr_sand.rgb*w_sand + pbr_grass.rgb*w_grass + pbr_rock.rgb*w_rock + pbr_mud.rgb*w_mud + pbr_gravel.rgb*w_gravel + pbr_forest.rgb*w_forest)*invPbr;
            half4 pbrMaps = (map_soil*w_soil + map_sand*w_sand + map_grass*w_grass + map_rock*w_rock + map_mud*w_mud + map_gravel*w_gravel + map_forest*w_forest)*invPbr;
            half3 pbrNormal = normalize(half3(0,0,.0001h)+DecodeGroundNormal(map_soil)*w_soil + DecodeGroundNormal(map_sand)*w_sand + DecodeGroundNormal(map_grass)*w_grass + DecodeGroundNormal(map_rock)*w_rock + DecodeGroundNormal(map_mud)*w_mud + DecodeGroundNormal(map_gravel)*w_gravel + DecodeGroundNormal(map_forest)*w_forest);
            o.Albedo = lerp(o.Albedo,pbrColor*(.58h+regionalGround.rgb*.72h)*(1.0h-surfaceWetness*.34h),pbrCoverage);
            o.Smoothness = lerp(o.Smoothness,saturate(1.0h-pbrMaps.b+surfaceWetness*.48h),pbrCoverage);
            o.Occlusion = lerp(o.Occlusion,pbrMaps.a,pbrCoverage);
            #ifdef GROUND_BUMP
            o.Normal = normalize(lerp(o.Normal,pbrNormal,pbrCoverage));
            #endif
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback Off
}
