Shader "Aetherfall/GroundSurface"
{
    Properties
    {
        _MainTex ("Regional ground tint", 2D) = "white" {}
        _GroundColorRough ("Ground color/roughness array", 2DArray) = "" {}
        _GroundNormalHeightAO ("Ground normal/height/AO array", 2DArray) = "" {}
        _GroundNearScale ("Near detail range scale", Float) = 1
        _AetherfallReferenceMaterialBlend ("Nine-channel comparison", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5
        #pragma require 2darray
        #pragma multi_compile_local __ GROUND_BUMP
        #include "GroundPbr.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        half _AetherfallReferenceMaterialBlend;
        struct Input
        {
            float2 uv2_SurfaceData;
            float2 uv3_MaterialWeights;
            float2 uv4_MaterialWeights;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
            fixed4 color : COLOR;
        };
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half4 advancedSecondary=saturate(half4(IN.uv3_MaterialWeights,IN.uv4_MaterialWeights));
            half advancedForest=saturate(IN.uv2_SurfaceData.y);
            half3 primaryRgb=saturate(IN.color.rgb);
            half primaryRock=saturate(1.0h-dot(primaryRgb,half3(1,1,1))-dot(advancedSecondary,half4(1,1,1,1))-advancedForest);
            half4 advancedWeights=half4(primaryRgb,primaryRock);
            half primaryTotal=dot(advancedWeights,half4(1,1,1,1));
            half4 legacyWeights=primaryTotal>.001h?advancedWeights/primaryTotal:half4(1,0,0,0);
            half referenceBlend=saturate(IN.color.a)*saturate(_AetherfallReferenceMaterialBlend);
            half4 weights=lerp(legacyWeights,advancedWeights,referenceBlend);
            half4 secondaryWeights=advancedSecondary*referenceBlend;
            half forestFloorWeight=advancedForest*referenceBlend;
            half roadMask=saturate(IN.uv2_SurfaceData.x);
            // Road mask is the same crossfall coverage used by the physical sampler.
            half asphaltWeight=max(roadMask,secondaryWeights.a);
            secondaryWeights.a=0;
            half naturalTotal=dot(weights,half4(1,1,1,1))+dot(secondaryWeights,half4(1,1,1,1))+forestFloorWeight;
            half invNatural=(1-asphaltWeight)/max(.0001h,naturalTotal);
            weights*=invNatural;secondaryWeights*=invNatural;forestFloorWeight*=invNatural;
            if(naturalTotal<.0001h)weights.r=1-asphaltWeight;
            half coverage[9]={weights.r,weights.g,weights.b,weights.a,secondaryWeights.r,
                secondaryWeights.g,secondaryWeights.b,asphaltWeight,forestFloorWeight};
            float distanceToCamera=distance(_WorldSpaceCameraPos,IN.worldPos);
            half detail=1-smoothstep(42,95,distanceToCamera/max(.5h,_GroundNearScale));
            half bump=0;
            #ifdef GROUND_BUMP
            bump=1-smoothstep(14,32,distanceToCamera/max(.5h,_GroundNearScale));
            #endif
            float3 n=normalize(WorldNormalVector(IN,float3(0,0,1)));
            float3 qx=ddx(IN.worldPos)/3.5,qy=ddy(IN.worldPos)/3.5;
            half3 color=0,gradient=0;half rough=0,ao=0,height=0,total=0;
            [loop] for(int layer=0;layer<9;layer++)
            {
                half w=coverage[layer];
                if(w>.001h)
                {
                    GroundPbrSample s=GroundLayer(IN.worldPos,n,layer,detail,bump,qx,qy);
                    color+=s.color*w;rough+=s.rough*w;ao+=s.ao*w;gradient+=s.gradient*w;height+=s.height*w;total+=w;
                }
            }
            total=max(total,.001h);color/=total;rough/=total;ao/=total;gradient/=total;height/=total;
            float2 worldUV=saturate((IN.worldPos.xz-float2(-1150,-850))/float2(2400,1800));
            float2 mainUV=lerp(_MainTex_TexelSize.xy*.5,1.0-_MainTex_TexelSize.xy*.5,worldUV);
            half macro=GroundNoise(IN.worldPos.xz/37.0)+.38h*GroundNoise(IN.worldPos.xz/17.0);
            half3 region=tex2D(_MainTex,mainUV).rgb;
            color*=lerp((.92h+.16h*macro)*lerp(half3(.82,.82,.82),half3(1.12,1.12,1.12),region),1.0h,asphaltWeight);
            half moistureResponse=dot(weights,half4(.85h,.42h,.18h,.62h))+
                dot(secondaryWeights,half4(.90h,.42h,.78h,0))+forestFloorWeight*.58h+asphaltWeight*.74h;
            half surfaceWetness=saturate(_AetherfallWeatherWetness)*moistureResponse;
            // Small surface depressions hold a water film on flatter terrain only.
            half puddle=smoothstep(.70h,.97h,surfaceWetness)*smoothstep(.85h,.99h,n.y)*
                (1-smoothstep(.23h,.45h,height))*bump;
            o.Albedo=color*(1.0h-surfaceWetness*.34h)*(1-puddle*.23h);
            o.Metallic=0;
            o.Smoothness=saturate(1-rough+surfaceWetness*.48h+puddle*.28h);
            o.Occlusion=lerp(ao,1,puddle);
            float3 perturbed=normalize(n-(gradient-n*dot(n,gradient))*(1-puddle*.85h));
            float3 tangent=normalize(WorldNormalVector(IN,float3(1,0,0)));
            float3 bitangent=normalize(WorldNormalVector(IN,float3(0,1,0)));
            o.Normal=normalize(float3(dot(perturbed,tangent),dot(perturbed,bitangent),dot(perturbed,n)));
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback Off
}
