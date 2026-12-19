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
            half4 region = tex2D(_MainTex, IN.uv_MainTex);
            half4 terrain = saturate(IN.color);
            half wetness = saturate(region.a);
            half soilWeight = terrain.r;
            half sandWeight = terrain.g;
            half grassWeight = terrain.b;
            half rockWeight = terrain.a;

            if (dot(terrain, half4(1,1,1,1)) < .0001h) soilWeight = 1.0h;
            half forestWeight = grassWeight * smoothstep(.57h, .88h, wetness) * .68h;
            grassWeight -= forestWeight;
            half mudWeight = soilWeight * smoothstep(.56h, .86h, wetness) * .72h;
            soilWeight -= mudWeight;
            half gravelWeight = rockWeight * (1.0h - smoothstep(.35h, .77h, wetness)) * .38h;
            rockWeight -= gravelWeight;
            half soilGravelWeight = soilWeight * (1.0h - smoothstep(.31h, .68h, wetness)) * .08h;
            soilWeight -= soilGravelWeight;
            gravelWeight += soilGravelWeight;

            // Randomized offsets are smoothly blended from shared world-space lattice
            // points, removing repeated tiles without UV seams between material layers.
            float2 materialUV = IN.uv2_SoilAlbedo
                + (region.rg - .5h) * .14h
                + (region.gb - .5h) * .10h;
            GroundTextureCoords coords = MakeGroundTextureCoords(materialUV, ddx(materialUV), ddy(materialUV));
            half4 soil = SAMPLE_GROUND(_SoilAlbedo, coords);
            half4 sand = SAMPLE_GROUND(_SandAlbedo, coords);
            half4 grass = SAMPLE_GROUND(_GrassAlbedo, coords);
            half4 forest = SAMPLE_GROUND(_ForestAlbedo, coords);
            half4 mud = SAMPLE_GROUND(_MudAlbedo, coords);
            half4 gravel = SAMPLE_GROUND(_GravelAlbedo, coords);
            half4 rock = SAMPLE_GROUND(_RockAlbedo, coords);
            half4 soilMaps = SAMPLE_GROUND(_SoilMaps, coords);
            half4 sandMaps = SAMPLE_GROUND(_SandMaps, coords);
            half4 grassMaps = SAMPLE_GROUND(_GrassMaps, coords);
            half4 forestMaps = SAMPLE_GROUND(_ForestMaps, coords);
            half4 mudMaps = SAMPLE_GROUND(_MudMaps, coords);
            half4 gravelMaps = SAMPLE_GROUND(_GravelMaps, coords);
            half4 rockMaps = SAMPLE_GROUND(_RockMaps, coords);

            // Height-biased weight blending keeps transitions irregular without hard borders.
            half soilHeight = soilWeight > 0.0h ? soil.a * .19h + soilWeight : -2.0h;
            half sandHeight = sandWeight > 0.0h ? sand.a * .19h + sandWeight : -2.0h;
            half grassHeight = grassWeight > 0.0h ? grass.a * .19h + grassWeight : -2.0h;
            half forestHeight = forestWeight > 0.0h ? forest.a * .19h + forestWeight : -2.0h;
            half mudHeight = mudWeight > 0.0h ? mud.a * .19h + mudWeight : -2.0h;
            half gravelHeight = gravelWeight > 0.0h ? gravel.a * .19h + gravelWeight : -2.0h;
            half rockHeight = rockWeight > 0.0h ? rock.a * .19h + rockWeight : -2.0h;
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
            if (totalWeight < .0001h)
            {
                soilWeight = 1.0h;
                sandWeight = grassWeight = forestWeight = mudWeight = gravelWeight = rockWeight = 0.0h;
                totalWeight = 1.0h;
            }
            half inverseWeight = rcp(totalWeight);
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
    Fallback Off
}
