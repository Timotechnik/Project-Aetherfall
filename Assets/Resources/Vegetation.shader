Shader "Aetherfall/Vegetation"
{
    Properties
    {
        _BarkTex ("Bark detail", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        sampler2D _BarkTex;
        struct Input { fixed4 color : COLOR; float2 uv_BarkTex; float2 uv2_BarkTex; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            half stem = saturate(IN.uv2_BarkTex.x);
            fixed3 bark = tex2D(_BarkTex, IN.uv_BarkTex * float2(2, 1)).rgb;
            o.Albedo = IN.color.rgb * lerp(fixed3(1,1,1), bark, stem);
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
