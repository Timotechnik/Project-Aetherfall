Shader "Aetherfall/AerialFauna"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        #pragma target 3.0
        #pragma multi_compile_instancing
        struct Input { fixed4 color : COLOR; };
        void surf(Input IN,inout SurfaceOutput o)
        {
            o.Albedo=IN.color.rgb;
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
