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
            float4 _AetherfallPlayerMotion;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half depth : TEXCOORD1;
                half shoreDistance : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };
            float waterHash(float2 p)
            {
                float3 q=frac(float3(p.xyx)*.1031);
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float waterNoise(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3.0-2.0*f);
                return lerp(lerp(waterHash(i),waterHash(i+float2(1,0)),f.x),
                    lerp(waterHash(i+float2(0,1)),waterHash(i+1),f.x),f.y);
            }
            Varyings vert(appdata_base v)
            {
                Varyings o;
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.depth=v.texcoord.x;
                o.shoreDistance=v.texcoord.y;
                float2 wind=_AetherfallWind.xy;
                float windLength=length(wind);
                wind=windLength>.001?wind/windLength:float2(.6,.8);
                float2 acrossWind=float2(-wind.y,wind.x);
                float windStrength=saturate(_AetherfallWind.z);
                float storm=saturate(_AetherfallWind.w);
                float waveRate=.65+windStrength*1.35+storm*.55;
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
                half waveScale=.45h+windStrength*.25h+storm*.35h;
                half waveRate=.65h+windStrength*1.35h+storm*.55h;
                half a=cos(dot(p,wind*.91+acrossWind*.42)+_Time.y*waveRate);
                half b=cos(dot(p,-wind*.52+acrossWind*1.31)-_Time.y*waveRate*.7h);
                half ripple=cos(dot(p,wind*2.7-acrossWind*1.8)+_Time.y*waveRate*1.15h);
                half ripple2=cos(dot(p,wind*1.9+acrossWind*3.2)-_Time.y*waveRate*.9h);
                half broadNoise=waterNoise(p*.17+wind*(_Time.y*.035));
                half detailNoise=waterNoise(p*.86-acrossWind*(_Time.y*.06));
                half shoreFade=smoothstep(.02,.35,i.depth);
                half3 n=normalize(half3(-.12*a+.055*b+.026*ripple+(broadNoise-.5h)*.08h,1,
                    -.059*a-.13*b+.022*ripple2+(detailNoise-.5h)*.08h)*half3(shoreFade*waveScale,1,shoreFade*waveScale));
                // Local wake only when the moving player's feet intersect the water surface.
                float2 wakeDelta=p-_AetherfallPlayerMotion.xz;
                float wakeDistance=length(wakeDelta);
                float wakeContact=1-smoothstep(.15,.65,abs(i.world.y-_AetherfallPlayerMotion.y));
                float wake=saturate(_AetherfallPlayerMotion.w)*wakeContact*(1-smoothstep(.25,3.5,wakeDistance));
                float wakeWave=cos(wakeDistance*12-_Time.y*8)*wake*.16;
                n=normalize(n+half3(wakeDelta.x/max(wakeDistance,.08)*wakeWave,0,wakeDelta.y/max(wakeDistance,.08)*wakeWave));
                half3 view=normalize(_WorldSpaceCameraPos-i.world);
                half3 reflection=reflect(-view,n);
                half3 sky=DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0,reflection),unity_SpecCube0_HDR);
                half fresnel=.02+.98*pow(1-saturate(dot(view,n)),5);
                half3 transmission=exp(-max(0,i.depth)*half3(.95h,.38h,.23h));
                half3 body=lerp(half3(.035,.15,.19),half3(.22,.48,.39),transmission);
                body=lerp(body,body*half3(.74,.84,.92),storm*.42h);
                half3 lighting=max(.12h,ShadeSH9(half4(0,1,0,1))+.4*_LightColor0.rgb);
                half3 color=lerp(body*lighting,sky,fresnel);
                // Subtle moving light bands in shallow water; fade before deep water.
                half caustic=pow(saturate(.30h+.42h*broadNoise+.28h*detailNoise),1.5h);
                color+=body*lighting*caustic*(1-smoothstep(.08,.65,i.depth))*(1-fresnel)*.025h;
                color+=_LightColor0.rgb*pow(saturate(dot(reflection,normalize(_WorldSpaceLightPos0.xyz))),12)*(.03h+.06h*storm)*shoreFade;
                half edge=1-smoothstep(.05h,10.0h,i.shoreDistance);
                half crestShape=saturate(.5h+.32h*a+.18h*b);
                half foamCrest=smoothstep(.64h,.86h,crestShape+storm*.08h);
                half foamPattern=broadNoise*.28h+detailNoise*.72h;
                half foamBreakup=smoothstep(.31h,.73h,foamPattern+foamCrest*.12h);
                half foamCoverage=foamBreakup*lerp(.45h,1.0h,foamCrest);
                half wash=(1-smoothstep(.15h,1.8h,i.shoreDistance))*smoothstep(.38h,.78h,foamPattern+.12h*a);
                half foam=saturate(wash*(.18h+.25h*windStrength)+edge*foamCoverage*storm);
                foam=saturate(foam+wake*.15*smoothstep(.65,.95,cos(wakeDistance*12-_Time.y*8)));
                half3 foamColor=lerp(half3(.90h,.96h,.99h),lighting,.08h);
                color=lerp(color,foamColor,saturate(foam*1.4h));
                half waterDepth=1-exp(-max(0,i.depth)*1.25h);
                half waterAlpha=saturate(lerp(.12h,.98h,waterDepth)*(1-fresnel)+fresnel+foam*.55h);
                half4 result=half4(color,waterAlpha*lerp(.995h,1.0h,storm));
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
    }
}
