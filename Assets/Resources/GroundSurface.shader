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
            half4 weights = saturate(IN.color);
            weights /= max(dot(weights, half4(1,1,1,1)), .001h);
            float2 uv = IN.uv2_DetailTex;
            half4 detail = tex2D(_DetailTex, uv);
            half3 soil = half3(.34,.235,.155);
            half3 sand = half3(.70,.61,.43);
            half3 grass = half3(.28,.39,.19);
            half3 rock = half3(.43,.42,.40);
            half4 tone = weights * (.45h + detail * 1.15h);
            // Low-frequency variation breaks up repeating detail without extra samplers.
            half4 macro = tex2D(_DetailTex, uv * .137 + float2(.31,.67));
            half ripple = .94h + .06h * sin(uv.y * 19.0 + macro.g * 6.0);
            half3 surface = soil*tone.r*(.88h+.24h*macro.r)
                + sand*tone.g*ripple
                + grass*tone.b*(.78h+.44h*macro.b)
                + rock*tone.a*(.87h+.26h*macro.a);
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
