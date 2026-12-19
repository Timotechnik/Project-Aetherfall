// AETHERFALL_GROUND_PBR_V1
Shader "Aetherfall/GroundSurface"
{
    Properties
    {
        _MainTex ("Regional ground colour and moisture", 2D) = "white" {}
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
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5

        sampler2D _MainTex;
        sampler2D _SoilAlbedo, _SoilMaps;
        sampler2D _SandAlbedo, _SandMaps;
        sampler2D _GrassAlbedo, _GrassMaps;
        sampler2D _ForestAlbedo, _ForestMaps;
        sampler2D _MudAlbedo, _MudMaps;
        sampler2D _GravelAlbedo, _GravelMaps;
        sampler2D _RockAlbedo, _RockMaps;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv2_SoilAlbedo;
            fixed4 color : COLOR;
        };

        half3 DecodeGroundNormal(half4 packed)
        {
            half2 xy = packed.rg * 2.0h - 1.0h;
            half z = sqrt(saturate(1.0h - dot(xy, xy)));
            return normalize(half3(xy, z));
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half4 region = tex2D(_MainTex, IN.uv_MainTex);
            half4 terrain = saturate(IN.color);
            half wetness = saturate(region.a);
            half soilWeight = terrain.r;
            half sandWeight = terrain.g;
            half grassWeight = terrain.b;
            half rockWeight = terrain.a;

            half forestWeight = grassWeight * smoothstep(.57h, .88h, wetness) * .68h;
            grassWeight -= forestWeight;
            half mudWeight = soilWeight * smoothstep(.56h, .86h, wetness) * .72h;
            soilWeight -= mudWeight;
            half gravelWeight = rockWeight * (1.0h - smoothstep(.35h, .77h, wetness)) * .38h;
            rockWeight -= gravelWeight;
            gravelWeight += soilWeight * (1.0h - smoothstep(.31h, .68h, wetness)) * .08h;

            // Low-frequency regional colour variation warps the detail lookup so adjacent
            // ground repeats do not line up as a visible grid.
            float2 uv = IN.uv2_SoilAlbedo
                + (region.rg - .5h) * .37h
                + (region.gb - .5h) * .23h;
            half4 soil = tex2D(_SoilAlbedo, uv);
            half4 sand = tex2D(_SandAlbedo, uv);
            half4 grass = tex2D(_GrassAlbedo, uv);
            half4 forest = tex2D(_ForestAlbedo, uv);
            half4 mud = tex2D(_MudAlbedo, uv);
            half4 gravel = tex2D(_GravelAlbedo, uv);
            half4 rock = tex2D(_RockAlbedo, uv);
            half4 soilMaps = tex2D(_SoilMaps, uv);
            half4 sandMaps = tex2D(_SandMaps, uv);
            half4 grassMaps = tex2D(_GrassMaps, uv);
            half4 forestMaps = tex2D(_ForestMaps, uv);
            half4 mudMaps = tex2D(_MudMaps, uv);
            half4 gravelMaps = tex2D(_GravelMaps, uv);
            half4 rockMaps = tex2D(_RockMaps, uv);

            // Height-biased weight blending keeps transitions irregular without hard borders.
            half soilHeight = soil.a + soilWeight * .19h;
            half sandHeight = sand.a + sandWeight * .19h;
            half grassHeight = grass.a + grassWeight * .19h;
            half forestHeight = forest.a + forestWeight * .19h;
            half mudHeight = mud.a + mudWeight * .19h;
            half gravelHeight = gravel.a + gravelWeight * .19h;
            half rockHeight = rock.a + rockWeight * .19h;
            half maximumHeight = max(max(max(soilHeight, sandHeight), max(grassHeight, forestHeight)),
                max(max(mudHeight, gravelHeight), rockHeight));
            const half blendRange = .29h;
            soilWeight *= saturate((soilHeight - maximumHeight + blendRange) / blendRange);
            sandWeight *= saturate((sandHeight - maximumHeight + blendRange) / blendRange);
            grassWeight *= saturate((grassHeight - maximumHeight + blendRange) / blendRange);
            forestWeight *= saturate((forestHeight - maximumHeight + blendRange) / blendRange);
            mudWeight *= saturate((mudHeight - maximumHeight + blendRange) / blendRange);
            gravelWeight *= saturate((gravelHeight - maximumHeight + blendRange) / blendRange);
            rockWeight *= saturate((rockHeight - maximumHeight + blendRange) / blendRange);

            half totalWeight = soilWeight + sandWeight + grassWeight + forestWeight
                + mudWeight + gravelWeight + rockWeight;
            half inverseWeight = rcp(max(totalWeight, .0001h));
            half4 weights = half4(soilWeight, sandWeight, grassWeight, forestWeight) * inverseWeight;
            half3 extraWeights = half3(mudWeight, gravelWeight, rockWeight) * inverseWeight;
            half3 albedo = soil.rgb * weights.r + sand.rgb * weights.g
                + grass.rgb * weights.b + forest.rgb * weights.a
                + mud.rgb * extraWeights.r + gravel.rgb * extraWeights.g + rock.rgb * extraWeights.b;
            half4 maps = soilMaps * weights.r + sandMaps * weights.g
                + grassMaps * weights.b + forestMaps * weights.a
                + mudMaps * extraWeights.r + gravelMaps * extraWeights.g + rockMaps * extraWeights.b;
            half3 normal = DecodeGroundNormal(soilMaps) * weights.r
                + DecodeGroundNormal(sandMaps) * weights.g
                + DecodeGroundNormal(grassMaps) * weights.b
                + DecodeGroundNormal(forestMaps) * weights.a
                + DecodeGroundNormal(mudMaps) * extraWeights.r
                + DecodeGroundNormal(gravelMaps) * extraWeights.g
                + DecodeGroundNormal(rockMaps) * extraWeights.b;

            o.Albedo = albedo * lerp(.78h, 1.18h, region.rgb);
            o.Normal = normalize(normal);
            o.Smoothness = saturate(1.0h - maps.b);
            o.Occlusion = maps.a;
            o.Metallic = 0.0h;
            o.Alpha = 1.0h;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
