Shader "Aetherfall/GroundClutter"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard noforwardadd
        #pragma target 3.0
        half _AetherfallWeatherWetness;
        struct Input { fixed4 color : COLOR; };
        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            half wet=saturate(_AetherfallWeatherWetness);
            o.Albedo=IN.color.rgb*(1-.28h*wet);
            o.Smoothness=.12h+.27h*wet;
            o.Metallic=0;
            o.Occlusion=1;
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback Off
}
