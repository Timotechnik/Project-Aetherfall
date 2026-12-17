Shader "Aetherfall/GroundSurface"
{
    Properties
    {
        _MainTex ("Regional ground tint", 2D) = "white" {}
        _DetailTex ("Soil / sand / grass / rock heights", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert
        #pragma target 2.0
        #pragma multi_compile_local __ GROUND_BUMP
        sampler2D _MainTex, _DetailTex;
        float4 _DetailTex_TexelSize;
        struct Input
        {
            float2 uv_MainTex;
            float2 uv2_DetailTex;
            fixed4 color : COLOR;
        };
        void surf(Input IN, inout SurfaceOutput o)
        {
            half4 weights = IN.color;
            float2 uv = IN.uv2_DetailTex;
            half4 detail = tex2D(_DetailTex, uv);
            half3 soil = half3(.34,.235,.155);
            half3 sand = half3(.70,.61,.43);
            half3 grass = half3(.28,.39,.19);
            half3 rock = half3(.43,.42,.40);
            half4 tone = weights * (.45h + detail * 1.15h);
            half3 surface = soil*tone.r + sand*tone.g + grass*tone.b + rock*tone.a;
            o.Albedo = surface * (.70h + tex2D(_MainTex, IN.uv_MainTex).rgb);
            #ifdef GROUND_BUMP
            half h = dot(detail, weights);
            half dx = dot(tex2D(_DetailTex, uv + float2(_DetailTex_TexelSize.x,0)), weights) - h;
            half dy = dot(tex2D(_DetailTex, uv + float2(0,_DetailTex_TexelSize.y)), weights) - h;
            o.Normal = normalize(half3(-dx*1.6h,-dy*1.6h,1));
            #endif
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
