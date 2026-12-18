Shader "Aetherfall/GroundDebris"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        half _AetherfallWeatherWetness;
        struct Input { float3 worldPos; fixed4 color : COLOR; };
        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            float3 p=IN.worldPos*73.0;
            half grain=sin(p.x+sin(p.z*1.7))*sin(p.y*1.3+p.z);
            half wet=saturate(_AetherfallWeatherWetness);
            o.Albedo=IN.color.rgb*(.94h+grain*.06h)*(1.0h-wet*.28h);
            o.Metallic=0;
            o.Smoothness=.12h+wet*.38h;
            o.Occlusion=.94h;
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Standard"
}
