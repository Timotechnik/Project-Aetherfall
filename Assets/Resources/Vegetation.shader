Shader "Aetherfall/Vegetation"
{
    Properties
    {
        _BarkTex ("Bark detail", 2D) = "white" {}
        _BarkNormal ("Bark normal", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard addshadow vertex:vert
        #pragma multi_compile_instancing
        sampler2D _BarkTex;
        sampler2D _BarkNormal;
        float4 _AetherfallWind;
        half _AetherfallWeatherWetness;
        struct Input { fixed4 color : COLOR; float2 uv_BarkTex; float2 uv_BarkNormal; float2 uv2_BarkTex; };
        void vert(inout appdata_full v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            // Woody geometry stays rigid; foliage moves gently in world-space wind.
            float foliage=1-saturate(v.texcoord1.x);
            float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
            float2 direction=_AetherfallWind.xy;
            direction*=rsqrt(max(dot(direction,direction),.0001));
            float strength=saturate(_AetherfallWind.z);
            float storm=saturate(_AetherfallWind.w);
            float phase=dot(world.xz,direction)*.19+_Time.y*(1.15+strength*.8);
            float gust=1+.22*sin(_Time.y*.47+dot(world.xz,direction)*.055)*storm;
            float sway=sin(phase)*(.015+strength*.045)*foliage*gust;
            float3 displacement=float3(direction.x*sway,cos(phase*.83)*sway*.28,direction.y*sway);
            v.vertex.xyz+=mul((float3x3)unity_WorldToObject,displacement);
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half stem = saturate(IN.uv2_BarkTex.x);
            fixed3 bark = tex2D(_BarkTex, IN.uv_BarkTex * float2(2, 1)).rgb;
            half wetness = saturate(_AetherfallWeatherWetness) * lerp(.3h, .72h, stem);
            fixed3 albedo = IN.color.rgb * lerp(fixed3(1,1,1), bark, stem);
            o.Albedo = albedo * lerp(1.0h, .72h, wetness);
            o.Normal = normalize(lerp(half3(0,0,1), UnpackNormal(tex2D(_BarkNormal, IN.uv_BarkNormal)), stem * .65h));
            o.Metallic = 0;
            o.Smoothness = lerp(.24h, .12h, stem) + wetness * .18h;
            o.Occlusion = 1;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
