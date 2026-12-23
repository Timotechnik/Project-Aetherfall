// Anisotropic hair shader (Kajiya-Kay dual specular lobes).
// Strand direction is carried in vertex colour RGB (tangent * 0.5 + 0.5) and
// transformed to world space here. The primary highlight is white, the shifted
// secondary lobe is tinted, and a back-scatter term fakes light through hair.
Shader "Aetherfall/LyraHair"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.5
        _GlossMapScale ("Smoothness Scale", Range(0,1)) = 1
        _OcclusionMap ("Occlusion", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0,1)) = 1
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.3
        _HairShift ("Highlight Shift", Range(0,0.6)) = 0.16
        _SpecPower1 ("Primary Spec Power", Range(4,300)) = 90
        _SpecPower2 ("Secondary Spec Power", Range(2,200)) = 24
        _SpecWeight2 ("Secondary Spec Weight", Range(0,2)) = 0.55
        _SpecIntensity ("Spec Intensity", Range(0,4)) = 1.15
        _SpecTint ("Spec Tint", Color) = (0.85,0.80,0.72,1)
        _Translucency ("Back Scatter", Range(0,2)) = 0.35
        _SwayStrength ("Sway Strength", Float) = 0.010
        _SwaySpeed ("Sway Speed", Float) = 1.6
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "DisableBatching"="True" }
        LOD 300
        CGPROGRAM
        #pragma surface surf LyraHair fullforwardshadows addshadow alphatest:_Cutoff vertex:vert
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MetallicGlossMap;
        sampler2D _OcclusionMap;
        fixed4 _Color;
        fixed4 _SpecTint;
        half _Glossiness;
        half _GlossMapScale;
        half _BumpScale;
        half _OcclusionStrength;
        half _HairShift;
        half _SpecPower1;
        half _SpecPower2;
        half _SpecWeight2;
        half _SpecIntensity;
        half _Translucency;
        half _SwayStrength;
        half _SwaySpeed;
        float4 _LyraWindDir;
        float _LyraWindStrength;
        float3 _LyraHairInertia;
        float _LyraHairSwayScale;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float2 uv_MetallicGlossMap;
            float2 uv_OcclusionMap;
            float4 strandTangent : COLOR;
        };

        struct SurfaceOutputHair
        {
            fixed3 Albedo;
            fixed3 Normal;
            fixed3 Emission;
            half Specular;
            fixed Gloss;
            fixed Alpha;
            half3 Tangent;
        };

        void vert (inout appdata_full v)
        {
            float weight = saturate(v.texcoord.y);
            weight *= weight;
            float phase = _Time.y * _SwaySpeed + v.vertex.x * 5.0 + v.vertex.z * 4.0;
            float3 wind = _LyraWindDir.xyz * (0.5 + 0.5 * sin(phase)) * _LyraWindStrength;
            float3 sway = (wind + _LyraHairInertia) * (_SwayStrength * weight * _LyraHairSwayScale);
            sway *= min(1.0, 0.012 / max(length(sway), 0.00001));
            v.vertex.xyz += mul(unity_WorldToObject, float4(sway, 0.0)).xyz;
        }

        void surf (Input IN, inout SurfaceOutputHair o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            half occ = lerp(1.0h, tex2D(_OcclusionMap, IN.uv_OcclusionMap).g, _OcclusionStrength);
            half strandMask = IN.strandTangent.a;
            o.Albedo = c.rgb * occ * lerp(0.55h, 1.0h, strandMask);
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            half4 mg = tex2D(_MetallicGlossMap, IN.uv_MetallicGlossMap);
            o.Specular = 0.5h;
            o.Gloss = mg.a * _Glossiness * _GlossMapScale * lerp(0.35h, 1.0h, strandMask);
            o.Alpha = c.a;
            half3 t = IN.strandTangent.rgb * 2.0h - 1.0h;
            o.Tangent = normalize(mul((float3x3)unity_ObjectToWorld, t));
        }

        half4 LightingLyraHair (SurfaceOutputHair s, half3 lightDir, half3 viewDir, half atten)
        {
            half3 N = normalize(s.Normal);
            half3 T = normalize(s.Tangent - N * dot(s.Tangent, N));
            half3 L = normalize(lightDir);
            half3 V = normalize(viewDir);
            half3 H = normalize(L + V);

            half3 T1 = normalize(T + N * _HairShift);
            half3 T2 = normalize(T - N * _HairShift * 1.6h);
            half d1 = dot(T1, H);
            half d2 = dot(T2, H);
            half sin1 = sqrt(saturate(1.0h - d1 * d1));
            half sin2 = sqrt(saturate(1.0h - d2 * d2));
            half spec = pow(sin1, _SpecPower1) + pow(sin2, _SpecPower2) * _SpecWeight2;
            spec *= _SpecIntensity * s.Gloss;

            half NdotL = dot(N, L);
            half diff = saturate(NdotL * 0.5h + 0.5h);
            half3 c = s.Albedo * _LightColor0.rgb * diff;
            c += _LightColor0.rgb * spec * _SpecTint.rgb;

            // Light scattering through thin strands towards the viewer.
            half back = pow(saturate(dot(V, -L)), 3.0h) * _Translucency;
            c += s.Albedo * _LightColor0.rgb * back;

            return half4(c * atten, s.Alpha);
        }
        ENDCG
    }
    FallBack "Standard"
}
