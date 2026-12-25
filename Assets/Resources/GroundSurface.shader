Shader "Aetherfall/GroundSurface"
{
    Properties
    {
        _MainTex ("Regional ground tint", 2D) = "white" {}
        _DetailTex ("Soil / sand / grass / rock heights", 2D) = "gray" {}
        _SecondaryTex ("Mud / gravel / moss / asphalt detail", 2D) = "gray" {}
        _RoadForestTex ("Forest / asphalt", 2D) = "gray" {}
        _GrassTex ("Grass albedo (CC0 adapted)", 2D) = "white" {}
        _SoilTex ("Soil/forest albedo (CC0 adapted)", 2D) = "white" {}
        _RockTex ("Rock/sand albedo (CC0 adapted)", 2D) = "white" {}
        _GrassNormal ("Grass normal", 2D) = "bump" {}
        _RockNormal ("Rock normal", 2D) = "bump" {}
        _GrassRoughness ("Grass roughness", 2D) = "white" {}
        _RockRoughness ("Rock roughness", 2D) = "white" {}
        _GrassAO ("Grass AO", 2D) = "white" {}
        _RockAO ("Rock AO", 2D) = "white" {}
        _HasSecondary ("Secondary available", Float) = 0
        _HasRoadForest ("Road forest available", Float) = 0
        _PbrBlend ("PBR blend", Range(0,1)) = 0
        _AetherfallReferenceMaterialBlend ("Reference sector material approval", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_local __ GROUND_BUMP
        sampler2D _MainTex, _DetailTex, _SecondaryTex, _RoadForestTex;
        sampler2D _GrassTex, _SoilTex, _RockTex, _GrassNormal, _RockNormal;
        sampler2D _GrassRoughness, _RockRoughness, _GrassAO, _RockAO;
        half _HasSecondary, _HasRoadForest;
        float4 _MainTex_TexelSize, _DetailTex_TexelSize;
        half _AetherfallWeatherWetness;
        half _AetherfallReferenceMaterialBlend;
        half _PbrBlend;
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
            float roadMask=saturate(IN.uv2_SurfaceData.x);
            half4 detail = tex2D(_DetailTex, uv);
            half4 macro = tex2D(_DetailTex, uv * .137 + float2(.31,.67));
            half4 micro = tex2D(_DetailTex, uv * 2.73 + float2(.11,.43));
            half4 patch = tex2D(_DetailTex, uv * .041 + float2(.73,.19));
            half total=dot(weights,half4(1,1,1,1))+dot(secondaryWeights,half4(1,1,1,1))+forestFloorWeight;
            if(total>.001h){weights/=total;secondaryWeights/=total;forestFloorWeight/=total;}
            else{weights=half4(1,0,0,0);secondaryWeights=0;forestFloorWeight=0;}
            half3 soil = half3(.33,.225,.145);
            half3 sand = half3(.70,.61,.43);
            half3 grass = half3(.24,.38,.15);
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
            half grassPatch=lerp(.72h,1.18h,smoothstep(.28h,.78h,patch.g));
            half grassMicro=lerp(.88h,1.12h,micro.g);
            grass=lerp(grass,half3(.40,.44,.20),dry*.28h);
            grass=lerp(grass,half3(.16,.28,.10),smoothstep(.45h,.85h,macro.b)*.28h);
            grass*=grassPatch*grassMicro;
            soil=lerp(soil,half3(.26,.19,.13),smoothstep(.45h,.8h,macro.a)*.28h);
            soil=lerp(soil,half3(.42,.31,.20),smoothstep(.58h,.92h,micro.r)*.18h);
            rock=lerp(rock,half3(.52,.49,.44),smoothstep(.55h,.92h,micro.a)*.25h);
            half3 legacyBaseSurface=soil*legacyTone.r*(.82h+.30h*macro.r+.10h*micro.r)
                +sand*legacyTone.g*ripple*duneColor*(.92h+.12h*micro.b)
                +grass*legacyTone.b*(.72h+.52h*macro.b)
                +rock*legacyTone.a*(.84h+.30h*macro.a)*rockStrata;
            half3 advancedBaseSurface=soil*advancedTone.r*(.82h+.30h*macro.r+.10h*micro.r)
                +sand*advancedTone.g*ripple*duneColor*(.92h+.12h*micro.b)
                +grass*advancedTone.b*(.72h+.52h*macro.b)
                +rock*advancedTone.a*(.84h+.30h*macro.a)*rockStrata;
            half legacyMoistureResponse=max(dot(legacyWeights,half4(.85h,.42h,.18h,.62h)),roadMask*.74h);
            half advancedMoistureResponse=dot(advancedWeights,half4(.85h,.42h,.18h,.62h))+
                dot(advancedSecondary,half4(.90h,.42h,.78h,.12h))+advancedForest*.58h;
            advancedMoistureResponse=max(advancedMoistureResponse,roadMask*.74h);
            half moistureResponse=lerp(legacyMoistureResponse,advancedMoistureResponse,referenceBlend);
            half surfaceWetness=saturate(_AetherfallWeatherWetness)*moistureResponse;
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
            // Real PBR albedo base (adapted CC0) + procedural detail as variation.
            half pbrMix=saturate(_PbrBlend);
            half3 terrainLegacy=surface*(.58h+tex2D(_MainTex,mainUV).rgb*.72h)*(1.0h-surfaceWetness*.34h);
            half3 terrain=terrainLegacy;
            half grassRough = 1.0h;
            half rockRough = 1.0h;
            half grassAO = 1.0h;
            half rockAO = 1.0h;
            if(pbrMix>0.001h)
            {
                half3 pbrTint = tex2D(_MainTex,mainUV).rgb;
                half3 grassPbr = tex2D(_GrassTex, uv*1.8).rgb;
                half3 soilPbr = tex2D(_SoilTex, uv*1.4).rgb;
                half3 rockPbr = tex2D(_RockTex, uv*1.2).rgb;
                grassRough = tex2D(_GrassRoughness, uv*1.8).r;
                rockRough = tex2D(_RockRoughness, uv*1.2).r;
                grassAO = tex2D(_GrassAO, uv*1.8).r;
                rockAO = tex2D(_RockAO, uv*1.2).r;
                half3 pbr = soilPbr*weights.r + lerp(soilPbr,grassPbr,.75h)*weights.b + rockPbr*weights.a + soilPbr*weights.g;
                pbr = lerp(pbr, pbr*grassPatch, weights.b);
                half3 terrainPbr=(surface*.35h + pbr*.95h + pbrTint*.20h)*(1.0h-surfaceWetness*.22h);
                terrain=lerp(terrainLegacy,terrainPbr,pbrMix);
            }
            half aggregate=saturate(roadForest.g*.70h+macro.a*.30h);
            half3 asphalt=lerp(half3(.075h,.082h,.086h),half3(.16h,.17h,.18h),aggregate*.7h)*(1.0h-surfaceWetness*.24h);
            o.Albedo=lerp(terrain,asphalt,asphaltMask);
            o.Metallic=lerp(weights.a*.035h,.02h,asphaltMask);
            half terrainSmoothness=dot(weights,half4(.08h,.14h,.07h,.17h))+
                dot(secondaryWeights,half4(.68h,.36h,.16h,.05h))+forestFloorWeight*.06h+
                .035h*smoothstep(.60h,.86h,macro.r)+surfaceWetness*.46h;
            terrainSmoothness=lerp(terrainSmoothness,.54h,mudMask);
            terrainSmoothness=lerp(terrainSmoothness,.05h,mossMask);
            half grassSmoothness=lerp(.06h,.14h,1.0h-grassRough)*grassPatch;
            half rockSmoothness=lerp(.10h,.22h,1.0h-rockRough);
            terrainSmoothness=lerp(terrainSmoothness,grassSmoothness,saturate(weights.b*.85h));
            terrainSmoothness=lerp(terrainSmoothness,rockSmoothness,saturate(weights.a*.75h));
            half asphaltSmoothness=.12h+surfaceWetness*.50h;
            o.Smoothness=saturate(lerp(terrainSmoothness,asphaltSmoothness,asphaltMask));
            half terrainOcclusion=lerp(.78h,1.0h,macro.a)*lerp(1.0h,.90h,surfaceWetness);
            terrainOcclusion *= lerp(1.0h, .84h + .16h*soilHeight, soilCoverage);
            terrainOcclusion *= lerp(1.0h, .92h + .08h*micro.r, saturate(weights.b+forestFloorWeight));
            terrainOcclusion *= lerp(1.0h, grassAO, saturate(weights.b*.75h));
            terrainOcclusion *= lerp(1.0h, rockAO, saturate(weights.a*.75h));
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
            half3 nGrass = UnpackNormal(tex2D(_GrassNormal, uv*1.8));
            half3 nRock = UnpackNormal(tex2D(_RockNormal, uv*1.2));
            half3 nPbr = normalize(lerp(nRock, nGrass, saturate(weights.b)));
            half3 nBase = normalize(float3(-slope,1));
            o.Normal = normalize(half3(nBase.xy + nPbr.xy*.35h, nBase.z*nPbr.z));
            #endif
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Standard"
}
