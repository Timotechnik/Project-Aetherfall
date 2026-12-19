Shader "Aetherfall/WorldSign"
{
    Properties
    {
        _MainTex ("Font atlas", 2D) = "white" {}
        _Color ("Text tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Back
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            struct AppData
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings vert(AppData input)
            {
                Varyings output;
                output.position=UnityObjectToClipPos(input.vertex);
                output.uv=TRANSFORM_TEX(input.uv,_MainTex);
                output.color=input.color*_Color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 text=tex2D(_MainTex,input.uv)*input.color;
                clip(text.a-.02h);
                return text;
            }
            ENDCG
        }
    }
    Fallback Off
}