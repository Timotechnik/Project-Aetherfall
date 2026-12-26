Shader "Aetherfall/GroundClutter"
{
    Properties
    {
        _GroundColorRough ("Ground color/roughness array",2DArray)="" {}
        _GroundNormalHeightAO ("Ground normal/height/AO array",2DArray)="" {}
        _GroundNearScale ("Near detail range scale",Float)=1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard noforwardadd
        #pragma target 3.5
        #pragma require 2darray
        #include "GroundPbr.cginc"
        struct Input { fixed4 color : COLOR; float3 worldPos; };
        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            half wet=saturate(_AetherfallWeatherWetness);
            o.Albedo=IN.color.rgb*(1-.28h*wet);
            o.Smoothness=.12h+.27h*wet;
            o.Metallic=0;
            o.Occlusion=1;
            if(IN.color.a>.5h)
            {
                half4 soil=UNITY_SAMPLE_TEX2DARRAY(_GroundColorRough,float3(IN.worldPos.xz/3.5,0));
                half4 relief=UNITY_SAMPLE_TEX2DARRAY(_GroundNormalHeightAO,float3(IN.worldPos.xz/3.5,0));
                half grain=.94h+.06h*sin(dot(IN.worldPos,float3(73,47,83)));
                o.Albedo=soil.rgb*grain*(1-.40h*wet);
                o.Smoothness=saturate(lerp(1-soil.a,.76h,wet*.65h));
                o.Occlusion=relief.a;
            }
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback Off
}
