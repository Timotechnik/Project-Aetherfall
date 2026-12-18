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
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_local __ GROUND_BUMP
        sampler2D _MainTex, _DetailTex;
        float4 _DetailTex_TexelSize;
        half _AetherfallWeatherWetness;
        struct Input
        {
            float2 uv_MainTex;
            float2 uv2_DetailTex;
            fixed4 color : COLOR;
        };
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half4 weights = saturate(IN.color);
            float2 uv = IN.uv2_DetailTex;
            half4 detail = tex2D(_DetailTex, uv);
            half4 macro = tex2D(_DetailTex, uv * .137 + float2(.31,.67));
            half total=dot(weights,half4(1,1,1,1));
            weights=total>.001h?weights/total:half4(1,0,0,0);
            half3 soil = half3(.34,.235,.155);
            half3 sand = half3(.70,.61,.43);
            half3 grass = half3(.28,.39,.19);
            half3 rock = half3(.43,.42,.40);
            half4 tone = weights * (.45h + detail * 1.15h);
            // Low-frequency variation breaks up repeating detail without extra samplers.
            half ripple = .985h + .015h * sin(uv.y * 7.0 + uv.x * 2.7 + macro.g * 4.0);
            half dry=smoothstep(.35h,.72h,macro.r);
            grass=lerp(grass,half3(.39,.40,.22),dry*.35h);
            soil=lerp(soil,half3(.26,.19,.13),smoothstep(.45h,.8h,macro.a)*.28h);
            half3 surface = soil*tone.r*(.88h+.24h*macro.r)
                + sand*tone.g*ripple
                + grass*tone.b*(.78h+.44h*macro.b)
                + rock*tone.a*(.87h+.26h*macro.a);
            half moistureResponse=dot(weights,half4(.85h,.42h,.18h,.62h));
            half surfaceWetness=saturate(_AetherfallWeatherWetness)*moistureResponse;
            o.Albedo = surface * (.58h + tex2D(_MainTex, IN.uv_MainTex).rgb * .72h)*(1.0h-surfaceWetness*.34h);
            o.Metallic = weights.a * .035h;
            o.Smoothness = dot(weights, half4(.09h, .14h, .08h, .18h)) + .045h * smoothstep(.60h, .86h, macro.r)+surfaceWetness*.48h;
            o.Occlusion = lerp(.82h, 1.0h, macro.a)*lerp(1.0h,.90h,surfaceWetness);
            #ifdef GROUND_BUMP
            half h = dot(detail, weights);
            half dx = dot(tex2D(_DetailTex, uv + float2(_DetailTex_TexelSize.x,0)), weights) - h;
            half dy = dot(tex2D(_DetailTex, uv + float2(0,_DetailTex_TexelSize.y)), weights) - h;
            half relief=dot(weights,half4(1.3, .65, .9, 2.2));
            o.Normal = normalize(half3(-dx*relief,-dy*relief,1));
            #endif
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Standard"
}
