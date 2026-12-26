// Skin shader with a cheap subsurface approximation: wrapped diffuse plus a
// warm transmission term concentrated in the terminator, where light actually
// scatters through skin. Same property names as Standard so the existing
// material setup (albedo, normal, metallic/smoothness, occlusion) carries over.
Shader "Aetherfall/LyraSkin"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.42
        _GlossMapScale ("Smoothness Scale", Range(0,1)) = 1
        _OcclusionMap ("Occlusion", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0,1)) = 1
        _SubsurfaceColor ("Subsurface Color", Color) = (0.75,0.25,0.18,1)
        _SubsurfacePower ("Subsurface Power", Range(0.25,8)) = 2.5
        _SubsurfaceScale ("Subsurface Scale", Range(0,1.5)) = 0.55
        _Wrap ("Diffuse Wrap", Range(0,1)) = 0.45
        _SpecularPower ("Specular Power", Range(2,200)) = 40
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf LyraSkin fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MetallicGlossMap;
        sampler2D _OcclusionMap;
        fixed4 _Color;
        fixed4 _SubsurfaceColor;
        half _Glossiness;
        half _GlossMapScale;
        half _BumpScale;
        half _OcclusionStrength;
        half _SubsurfacePower;
        half _SubsurfaceScale;
        half _Wrap;
        half _SpecularPower;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float2 uv_MetallicGlossMap;
            float2 uv_OcclusionMap;
        };

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            half occ = lerp(1.0h, tex2D(_OcclusionMap, IN.uv_OcclusionMap).g, _OcclusionStrength);
            o.Albedo = c.rgb * occ;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            half4 mg = tex2D(_MetallicGlossMap, IN.uv_MetallicGlossMap);
            o.Specular = 0.5h;
            o.Gloss = mg.a * _Glossiness * _GlossMapScale;
            o.Alpha = c.a;
        }

        half4 LightingLyraSkin (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half NdotL = dot(s.Normal, lightDir);
            half wrap = saturate((NdotL + _Wrap) / (1.0h + _Wrap));
            half3 h = normalize(lightDir + viewDir);
            half NdotH = saturate(dot(s.Normal, h));
            half fresnel = 0.03h + 0.97h * pow(1.0h - saturate(dot(h, viewDir)), 5.0h);
            half spec = pow(NdotH, _SpecularPower) * fresnel * s.Gloss * 1.0h;
            // Warm transmission only in a narrow terminator band (real skin SSS),
            // not on fully backlit/shadowed surfaces where it reads as red paint.
            half NdotLBack = saturate(-NdotL);
            half terminator = saturate(1.0h - abs(NdotL));
            half trans = pow(terminator, _SubsurfacePower) * _SubsurfaceScale * (0.25h + 0.75h * NdotLBack);
            half3 c = s.Albedo * _LightColor0.rgb * wrap;
            c += _SubsurfaceColor.rgb * _LightColor0.rgb * trans * lerp(0.35h, 1.0h, s.Albedo.r);
            c += _LightColor0.rgb * spec;
            return half4(c * atten, s.Alpha);
        }
        ENDCG
    }
    FallBack "Standard"
}
