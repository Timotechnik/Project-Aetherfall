Shader "Aetherfall/GroundSurface"
{
    Properties
    {
        _MainTex ("Regional ground tint", 2D) = "white" {}
        _DetailTex ("Soil / sand / grass / rock heights", 2D) = "gray" {}
        _SecondaryTex ("Snow / mud / gravel / moss", 2D) = "gray" {}
        _RoadForestTex ("Forest / asphalt", 2D) = "gray" {}
        _HasSecondary ("Secondary available", Float) = 0
        _HasRoadForest ("Road forest available", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_local __ GROUND_BUMP
        sampler2D _MainTex, _DetailTex, _SecondaryTex, _RoadForestTex;
        half _HasSecondary, _HasRoadForest;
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
            half4 weights = saturate(IN.color);
            float2 uv = IN.uv2_DetailTex;
            half4 detail = tex2D(_DetailTex, uv);
            half4 macro = tex2D(_DetailTex, uv * .137 + float2(.31,.67));
            half total=dot(weights,half4(1,1,1,1));
            weights=total>.001h?weights/total:half4(1,0,0,0);
            half3 soil = half3(.34,.235,.155);
            half3 sand = half3(.70,.61,.43);
            half3 grass = half3(.28,.39,.19);
            half3 rock = half3(.43,.42,.40);
            // Soil-only relief must not alter paved surfaces or other material channels.
            half soilCoverage = weights.r * (1.0h-saturate(IN.uv3_SurfaceData.x));
            detail = MaterialRelief(uv, soilCoverage);
            half soilHeight = detail.r;
            half4 tone = weights * (.45h + detail * 1.15h);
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
            half3 surface = soil*tone.r*(.88h+.24h*macro.r)
                + sand*tone.g*ripple*duneColor
                + grass*tone.b*(.78h+.44h*macro.b)
                + rock*tone.a*(.87h+.26h*macro.a)*rockStrata;
            half roadMask=saturate(IN.uv3_SurfaceData.x);
            half moistureResponse=max(dot(weights,half4(.85h,.42h,.18h,.62h)),roadMask*.74h);
            half surfaceWetness=saturate(_AetherfallWeatherWetness)*moistureResponse;
            // Continuous secondary surface profiles; roads remain independent.
            half mudMask=weights.r*smoothstep(.35h,.85h,saturate(_AetherfallWeatherWetness))*smoothstep(.35h,.75h,macro.r);
            half gravelMask=weights.a*smoothstep(.42h,.78h,macro.g)*.55h;
            half mossMask=weights.a*smoothstep(.30h,.75h,macro.b)*saturate(_AetherfallWeatherWetness)*.65h;
            half forestMask=weights.b*smoothstep(.55h,.85h,macro.r)*.45h;
            half4 secondary=lerp(half4(detail.r,detail.r,detail.a,detail.b),tex2D(_SecondaryTex,uv),saturate(_HasSecondary));
            half2 roadForest=lerp(half2(detail.r,tex2D(_DetailTex,uv*2.8).a),tex2D(_RoadForestTex,uv).rg,saturate(_HasRoadForest));
            surface=lerp(surface,half3(.20h,.13h,.08h)*(.65h+.7h*secondary.g),mudMask);
            surface=lerp(surface,half3(.48h,.45h,.40h)*(.55h+.9h*secondary.b),gravelMask);
            surface=lerp(surface,half3(.19h,.32h,.08h)*(.65h+.7h*secondary.a),mossMask);
            surface=lerp(surface,half3(.24h,.15h,.08h)*(.65h+.7h*roadForest.r),forestMask);
            half3 terrain=surface*(.58h+tex2D(_MainTex, IN.uv_MainTex).rgb*.72h)*(1.0h-surfaceWetness*.34h);
            half aggregate=saturate(roadForest.g*.70h+macro.a*.30h);
            half3 asphalt=lerp(half3(.075h,.082h,.086h),half3(.16h,.17h,.18h),aggregate*.7h)*(1.0h-surfaceWetness*.24h);
            o.Albedo=lerp(terrain,asphalt,roadMask);
            o.Metallic=lerp(weights.a*.035h,.02h,roadMask);
            half terrainSmoothness=dot(weights,half4(.09h,.14h,.08h,.18h))+.045h*smoothstep(.60h,.86h,macro.r)+surfaceWetness*.48h;
            terrainSmoothness=lerp(terrainSmoothness,.58h,mudMask);
            terrainSmoothness=lerp(terrainSmoothness,.05h,mossMask);
            half asphaltSmoothness=.12h+surfaceWetness*.50h;
            o.Smoothness=saturate(lerp(terrainSmoothness,asphaltSmoothness,roadMask));
            half terrainOcclusion=lerp(.82h,1.0h,macro.a)*lerp(1.0h,.90h,surfaceWetness);
            terrainOcclusion *= lerp(1.0h, .86h + .14h*soilHeight, soilCoverage);
            o.Occlusion=lerp(terrainOcclusion,lerp(.76h,.90h,surfaceWetness),roadMask);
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
            float4 secondaryAmplitude=float4(0,.018,.045,.022);
            float4 sx=lerp(float4(nextX.r,nextX.r,nextX.a,nextX.b),tex2D(_SecondaryTex,uv+stepX),saturate(_HasSecondary));
            float4 sy=lerp(float4(nextY.r,nextY.r,nextY.a,nextY.b),tex2D(_SecondaryTex,uv+stepY),saturate(_HasSecondary));
            float4 mx=(sx-secondary)*secondaryAmplitude/max(3.5*_DetailTex_TexelSize.x,1e-6);
            float4 my=(sy-secondary)*secondaryAmplitude/max(3.5*_DetailTex_TexelSize.y,1e-6);
            dx=lerp(lerp(lerp(dx,mx.g,mudMask),mx.b,gravelMask),mx.a,mossMask);
            dy=lerp(lerp(lerp(dy,my.g,mudMask),my.b,gravelMask),my.a,mossMask);
            float fx=lerp(nextX.r,tex2D(_RoadForestTex,uv+stepX).r,saturate(_HasRoadForest));
            float fy=lerp(nextY.r,tex2D(_RoadForestTex,uv+stepY).r,saturate(_HasRoadForest));
            dx=lerp(dx,(fx-roadForest.r)*.04/max(3.5*_DetailTex_TexelSize.x,1e-6),forestMask);
            dy=lerp(dy,(fy-roadForest.r)*.04/max(3.5*_DetailTex_TexelSize.y,1e-6),forestMask);
            float roadHeight=roadForest.g;
            float roadDx=(lerp(tex2D(_DetailTex,(uv+stepX)*2.8).a,tex2D(_RoadForestTex,uv+stepX).g,saturate(_HasRoadForest))-roadHeight)*.003/max(3.5*_DetailTex_TexelSize.x,1e-6);
            float roadDy=(lerp(tex2D(_DetailTex,(uv+stepY)*2.8).a,tex2D(_RoadForestTex,uv+stepY).g,saturate(_HasRoadForest))-roadHeight)*.003/max(3.5*_DetailTex_TexelSize.y,1e-6);
            float2 slope=lerp(float2(dx,dy),float2(roadDx,roadDy),roadMask);
            o.Normal = normalize(float3(-slope,1));
            #endif
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Standard"
}
