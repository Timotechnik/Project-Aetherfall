Shader "Lyra/Cornea"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,0.10)
        _Smoothness ("Smoothness", Range(0,1)) = 0.98
        _SpecIntensity ("Specular", Range(0,4)) = 2.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; };
            float4 _Color; float _Smoothness; float _SpecIntensity;
            v2f vert (appdata v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.v = WorldSpaceViewDir(v.vertex);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target {
                float3 N = normalize(i.n);
                float3 V = normalize(i.v);
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float3 H = normalize(L + V);
                float fres = pow(1.0 - saturate(dot(N, V)), 4.0);
                float spec = pow(saturate(dot(N, H)), lerp(24.0, 480.0, _Smoothness));
                float3 col = _LightColor0.rgb * (spec * _SpecIntensity + fres * 0.20) + fres * 0.04;
                float a = saturate(_Color.a + fres * 0.30 + spec * 0.6);
                return fixed4(col, a);
            }
            ENDCG
        }
    }
}
