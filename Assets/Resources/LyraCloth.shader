// Clothing surface shader with distance-independent secondary motion.
// Standard PBR lighting plus a root-to-hem weighted vertex sway driven by
// wind and body inertia globals set by LyraClothController.
Shader "Aetherfall/LyraCloth"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Glossiness ("Smoothness", Range(0,1)) = 0.5
        _Metallic ("Metallic", Range(0,1)) = 0
        _SwayStrength ("Sway Strength", Float) = 0.006
        _SwaySpeed ("Sway Speed", Float) = 1.3
        _SwayRootY ("Sway Root Height", Float) = 0.55
        _SwayFalloff ("Sway Falloff", Float) = 0.45
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;
        half _BumpScale;
        half _SwayStrength;
        half _SwaySpeed;
        half _SwayRootY;
        half _SwayFalloff;
        float4 _LyraWindDir;
        float _LyraWindStrength;
        float3 _LyraClothInertia;
        float _LyraClothSwayScale;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
        };

        void vert (inout appdata_full v)
        {
            // Imported renderer has scale=100 and an X rotation of -90 degrees.
            // Use world-up height relative to the renderer origin, in metres.
            float3 metres = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
            float root = saturate((_SwayRootY - metres.y) / max(_SwayFalloff, 0.001));
            float weight = root * root;
            float phase = _Time.y * _SwaySpeed + metres.x * 3.0 + metres.z * 2.0;
            float3 wind = _LyraWindDir.xyz * (0.5 + 0.5 * sin(phase)) * _LyraWindStrength;
            float3 sway = (wind + _LyraClothInertia) * (_SwayStrength * weight * _LyraClothSwayScale);
            sway += UnityObjectToWorldNormal(v.normal) * (sin(phase * 0.7) * _SwayStrength * weight * _LyraClothSwayScale * 0.5);
            sway *= min(1.0, 0.004 / max(length(sway), 0.00001));
            v.vertex.xyz += mul(unity_WorldToObject, float4(sway, 0.0)).xyz;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
