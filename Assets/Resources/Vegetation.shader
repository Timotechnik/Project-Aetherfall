Shader "Aetherfall/Vegetation"
{
    Properties
    {
        _BarkTex ("Bark detail", 2D) = "white" {}
        _BarkNormal ("Bark normal", 2D) = "bump" {}
        _LeafTex ("Leaf veins and surface", 2D) = "white" {}
        _LeafNormal ("Leaf vein normal", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard addshadow vertex:vert
        #pragma multi_compile_instancing
        #pragma multi_compile_local __ AETHERFALL_FAR_VEGETATION
        #pragma target 3.0
        sampler2D _BarkTex;
        sampler2D _BarkNormal;
        sampler2D _LeafTex;
        sampler2D _LeafNormal;
        float4 _AetherfallWind;
        float4 _AetherfallPlayerMotion;
        half _AetherfallWeatherWetness;
        struct Input
        {
            fixed4 color : COLOR;
            float2 uv_BarkTex;
            float2 uv_BarkNormal;
            float2 uv_LeafTex;
            float2 uv_LeafNormal;
            float2 uv2_BarkTex;
            fixed facing : VFACE;
        };
        void vert(inout appdata_full v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            // UV2.x stores bark; COLOR.r stores the base-anchored wind weight.
            float foliage=saturate(v.color.r);
            float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
            float2 direction=_AetherfallWind.xy;
            direction*=rsqrt(max(dot(direction,direction),.0001));
            float strength=saturate(_AetherfallWind.z);
            float storm=saturate(_AetherfallWind.w);
            float phase=dot(world.xz,direction)*.19+_Time.y*(1.15+strength*.8);
            float gust=1+.22*sin(_Time.y*.47+dot(world.xz,direction)*.055)*storm;
            float sway=sin(phase)*(.015+strength*.045)*foliage*gust;
            float3 displacement=float3(direction.x*sway,cos(phase*.83)*sway*.28,direction.y*sway);
            // Local foliage response to actual player movement; roots and bark remain fixed.
            float2 away=world.xz-_AetherfallPlayerMotion.xz;
            float distanceSquared=dot(away,away);
            float contact=1-smoothstep(.04,1.44,distanceSquared);
            contact*=1-smoothstep(.25,1.5,abs(world.y-_AetherfallPlayerMotion.y));
            float push=contact*foliage*saturate(_AetherfallPlayerMotion.w)*.22;
            displacement.xz+=away*rsqrt(max(distanceSquared,.0025))*push;
            displacement.y-=push*.45;
            v.vertex.xyz+=mul((float3x3)unity_WorldToObject,displacement);
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half stem = saturate(IN.uv2_BarkTex.x);
            half referenceLeaf=saturate(IN.uv2_BarkTex.y);
            fixed3 tint=fixed3(IN.color.g,IN.color.b,IN.color.a);
            half wetness = saturate(_AetherfallWeatherWetness) * lerp(.3h, .72h, stem);
            half faceSign=IN.facing>=0?1.0h:-1.0h;
            #if defined(AETHERFALL_FAR_VEGETATION)
            // Beyond the last geometry LOD switch, colour and silhouette are sufficient.
            // No bark/leaf texture or normal fetches in this shader variant.
            o.Albedo=tint*lerp(1.0h,.72h,wetness);
            o.Normal=half3(0,0,faceSign);
            #else
            fixed3 bark=tex2D(_BarkTex,IN.uv_BarkTex*float2(2,1)).rgb;
            fixed3 leaf=tex2D(_LeafTex,IN.uv_LeafTex).rgb;
            fixed3 leafAlbedo=lerp(tint,leaf,.45h*referenceLeaf);
            fixed3 barkAlbedo=tint*bark;
            fixed3 albedo=lerp(leafAlbedo,barkAlbedo,stem);
            o.Albedo = albedo * lerp(1.0h, .72h, wetness);
            half3 barkNormal=UnpackNormal(tex2D(_BarkNormal,IN.uv_BarkNormal));
            half3 leafNormal=lerp(half3(0,0,1),UnpackNormal(tex2D(_LeafNormal,IN.uv_LeafNormal)),referenceLeaf);
            barkNormal.z*=faceSign;
            leafNormal.z*=faceSign;
            o.Normal=normalize(lerp(leafNormal,barkNormal,stem*.65h));
            #endif
            o.Metallic = 0;
            o.Smoothness = lerp(.24h, .12h, stem) + wetness * .18h;
            o.Occlusion = 1;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
