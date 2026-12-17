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
        #pragma surface surf Lambert addshadow vertex:vert
        sampler2D _BarkTex;
        float4 _AetherfallWind;
        struct Input { fixed4 color : COLOR; float2 uv_BarkTex; float2 uv2_BarkTex; };
        void vert(inout appdata_full v)
        {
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
