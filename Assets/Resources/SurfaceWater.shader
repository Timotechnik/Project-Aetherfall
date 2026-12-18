Shader "Aetherfall/SurfaceWater"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            float4 _AetherfallWind;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half depth : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.depth=v.texcoord.x;
                float2 wind=_AetherfallWind.xy;
                float windLength=length(wind);
                wind=windLength>.001?wind/windLength:float2(.6,.8);
                float2 acrossWind=float2(-wind.y,wind.x);
                float windStrength=saturate(_AetherfallWind.z);
                float storm=saturate(_AetherfallWind.w);
                float waveRate=.65+windStrength*1.35+storm*1.2;
                float gust=.82+windStrength*.3+storm*.55;
                float phase=_Time.y*waveRate;
                p.y+=saturate(o.depth)*gust*(.045*sin(dot(p.xz,wind*.31+acrossWind*.13)+phase)
                    +.022*sin(dot(p.xz,-wind*.09+acrossWind*.43)-phase*.62));
                o.world=p;
                o.pos=mul(UNITY_MATRIX_VP,float4(p,1));
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p=i.world.xz;
                float2 wind=_AetherfallWind.xy;
                float windLength=length(wind);
                wind=windLength>.001?wind/windLength:float2(.6,.8);
                float2 acrossWind=float2(-wind.y,wind.x);
                half windStrength=saturate(_AetherfallWind.z);
                half storm=saturate(_AetherfallWind.w);
                half waveScale=.78h+windStrength*.45h+storm*.65h;
                half waveRate=.65h+windStrength*1.35h+storm*1.2h;
                half a=cos(dot(p,wind*.91+acrossWind*.42)+_Time.y*waveRate);
                half b=cos(dot(p,-wind*.52+acrossWind*1.31)-_Time.y*waveRate*.7h);
                half ripple=cos(dot(p,wind*2.7-acrossWind*1.8)+_Time.y*waveRate*1.15h);
                half ripple2=cos(dot(p,wind*1.9+acrossWind*3.2)-_Time.y*waveRate*.9h);
                half shoreFade=smoothstep(.02,.35,i.depth);
                half3 n=normalize(half3(-.12*a+.055*b+.026*ripple,1,-.059*a-.13*b+.022*ripple2)*half3(shoreFade*waveScale,1,shoreFade*waveScale));
                half3 view=normalize(_WorldSpaceCameraPos-i.world);
                half3 reflection=reflect(-view,n);
                half3 sky=DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0,reflection),unity_SpecCube0_HDR);
                half fresnel=.09+.84*pow(1-saturate(dot(view,n)),4);
                half3 body=lerp(half3(.19,.46,.39),half3(.045,.19,.23),saturate(i.depth*.75));
                body=lerp(body,body*half3(.74,.84,.92),storm*.42h);
                half3 lighting=max(.12h,ShadeSH9(half4(0,1,0,1))+.4*_LightColor0.rgb);
                half3 color=lerp(body*lighting,sky,fresnel);
                // Subtle moving light bands in shallow water; fade before deep water.
                half caustic=pow(saturate(.5h+.23h*ripple+.17h*ripple2),2.0h);
                color+=body*lighting*caustic*(1-smoothstep(.08,.65,i.depth))*(1-fresnel)*.065h;
                color+=_LightColor0.rgb*pow(saturate(dot(reflection,normalize(_WorldSpaceLightPos0.xyz))),20)*(.08h+.12h*storm)*shoreFade;
                half edge=1-smoothstep(.025,.25,i.depth);
                half crest=smoothstep(.42,.88,.5+.28*a+.22*b);
                half broken=smoothstep(-.35,.65,ripple*ripple2);
                half foam=edge*crest*lerp(.35,1,broken);
                foam=saturate(foam+edge*(.12h+.18h*storm)*smoothstep(.4,.9,a));
                half waterDepth=saturate(i.depth*.8h+fresnel);
                half4 result=half4(lerp(color,lighting*.76,foam*.55),lerp(.90h,.995h,waterDepth)*lerp(.94h,1.0h,storm));
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
    }
}
