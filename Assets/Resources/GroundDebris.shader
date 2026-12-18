Shader "Aetherfall/GroundDebris"
{
    Properties { _SoilAlbedo ("Soil master", 2D) = "white" {} _SoilRoughness ("Soil roughness", 2D) = "white" {} _UseSoilMaster ("Use soil master", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        half _AetherfallWeatherWetness;
        sampler2D _SoilAlbedo, _SoilRoughness;
        half _UseSoilMaster;
        struct Input { float3 worldPos; fixed4 color : COLOR; };
        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            float3 p=IN.worldPos*73.0;
            half grain=sin(p.x+sin(p.z*1.7))*sin(p.y*1.3+p.z);
            half coarse=sin(p.x*.19+p.y*.27)*sin(p.z*.23-p.y*.11);
            half mineral=smoothstep(.72h,.98h,grain*.6h+coarse*.4h);
            half soil=saturate(IN.color.a);
            half wet=saturate(_AetherfallWeatherWetness);
            o.Albedo=IN.color.rgb*(.90h+grain*.07h+coarse*.12h)*(1.0h-wet*lerp(.24h,.40h,soil));
            o.Albedo=lerp(o.Albedo,half3(.48h,.45h,.39h),mineral*(1.0h-soil)*.18h);
            o.Metallic=0;
            o.Smoothness=lerp(.19h,.07h,soil)+wet*lerp(.43h,.23h,soil);
            if(soil>.5h && _UseSoilMaster>.5h)
            {
                float2 uv=IN.worldPos.xz*.5;
                half3 baked=tex2D(_SoilAlbedo,uv).rgb;
                half rough=tex2D(_SoilRoughness,uv).r;
                o.Albedo=baked*(.94h+grain*.06h)*(1-.40h*wet);
                o.Smoothness=lerp(1-rough,.76h,wet*.65h);
            }
            o.Occlusion=lerp(.84h,1.0h,saturate(.5h+coarse*.5h));
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Standard"
}
