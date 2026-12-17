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
        struct Input { fixed4 color : COLOR; float2 uv_BarkTex; float2 uv2_BarkTex; };
        void vert(inout appdata_full v)
        {
            // Woody geometry stays rigid; foliage moves gently in world-space wind.
            float foliage=1-saturate(v.texcoord1.x);
            float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
            float phase=world.x*.19+world.z*.13+_Time.y*1.6;
            float3 displacement=float3(sin(phase),0,cos(phase*.83))*.025*foliage;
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
