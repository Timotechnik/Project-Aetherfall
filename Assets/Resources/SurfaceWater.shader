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
            float4 _AetherfallWaterMotion;
            void EvaluateWaves(float2 p,float time,float2 wind,float windStrength,float storm,
                out float height,out float2 gradient,out float longPhase,out float shortPhase)
            {
                float2 acrossWind=float2(-wind.y,wind.x);
                float2 longDirection=normalize(wind*.9+acrossWind*.4358899);
                float2 shortDirection=normalize(-wind*.5+acrossWind*.8660254);
                float longK=6.28318530718/15.0,shortK=6.28318530718/5.5;
                float longOmega=sqrt(9.81*longK),shortOmega=sqrt(9.81*shortK);
                float longAmplitude=.035+.045*windStrength+.11*storm;
                float shortAmplitude=.012+.018*windStrength+.045*storm;
                longPhase=longK*dot(p,longDirection)-longOmega*time;
                shortPhase=shortK*dot(p,shortDirection)-shortOmega*time;
                height=longAmplitude*sin(longPhase)+shortAmplitude*sin(shortPhase);
                gradient=longAmplitude*longK*longDirection*cos(longPhase)+
                    shortAmplitude*shortK*shortDirection*cos(shortPhase);
                float2 rippleDirection=normalize(wind*.72+acrossWind*.693974);
                float rippleK=6.28318530718/1.7;
                float rippleAmplitude=.004+.009*windStrength+.012*storm;
                float ripplePhase=rippleK*dot(p,rippleDirection)-sqrt(9.81*rippleK)*time;
                height+=rippleAmplitude*sin(ripplePhase);
                gradient+=rippleAmplitude*rippleK*rippleDirection*cos(ripplePhase);
            }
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
                float windStrength=saturate(_AetherfallWind.z);
                float storm=saturate(_AetherfallWind.w);
                float height;
                float2 gradient;
                float longPhase,shortPhase;
                EvaluateWaves(p.xz,_Time.y,wind,windStrength,storm,height,gradient,longPhase,shortPhase);
                p.y+=saturate(o.depth)*height;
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
                float waveHeight;
                float2 waveGradient;
                float longPhase,shortPhase;
                EvaluateWaves(p,_Time.y,wind,windStrength,storm,waveHeight,waveGradient,longPhase,shortPhase);
                half a=sin(longPhase),b=sin(shortPhase);
                float depthFade=saturate(i.depth);
                float2 worldDx=ddx(p),worldDy=ddy(p);
                float determinant=worldDx.x*worldDy.y-worldDx.y*worldDy.x;
                float2 depthGradient=0;
                if(i.depth>0&&i.depth<1&&abs(determinant)>1e-8)
                {
                    float depthDx=ddx(i.depth),depthDy=ddy(i.depth);
                    depthGradient.x=(depthDx*worldDy.y-depthDy*worldDx.y)/determinant;
                    depthGradient.y=(worldDx.x*depthDy-worldDy.x*depthDx)/determinant;
                }
                float2 totalGradient=depthFade*waveGradient+waveHeight*depthGradient;
                half broadNoise=waterNoise(p*.17+wind*(_Time.y*.035));
                half detailNoise=waterNoise(p*.86-acrossWind*(_Time.y*.06));
                half shoreFade=smoothstep(.02,.35,i.depth);
                half3 n=normalize(half3(-totalGradient.x,1,-totalGradient.y)*half3(shoreFade,1,shoreFade));
                // Local wake only when the moving player's feet intersect the water surface.
                float2 wakeDelta=p-_AetherfallWaterMotion.xz;
                float wakeDistance=length(wakeDelta);
                float wakeContact=1-smoothstep(.15,.65,abs(i.world.y-_AetherfallWaterMotion.y));
                float wake=saturate(_AetherfallWaterMotion.w)*wakeContact*(1-smoothstep(.25,3.5,wakeDistance));
                float wakeWave=cos(wakeDistance*12-_Time.y*8)*wake*.16;
                n=normalize(n+half3(wakeDelta.x/max(wakeDistance,.08)*wakeWave,0,wakeDelta.y/max(wakeDistance,.08)*wakeWave));
                // Subpixel capillary waves affect reflections without moving the collision surface.
                float2 microUV=p*float2(7.1,9.3)+wind*_Time.y*.7;
                float footprint=max(length(ddx(microUV)),length(ddy(microUV)));
                float microFade=1-smoothstep(.35,1.3,footprint);
                float2 microSlope=float2(cos(dot(microUV,float2(1.7,.8))),sin(dot(microUV,float2(-.6,2.1))));
                n=normalize(n+half3(microSlope.x,0,microSlope.y)*(.025+.045*windStrength)*microFade*shoreFade);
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
                float2 causticUV=p*2.7+totalGradient*1.8;
                half caustic=pow(saturate(1-abs(sin(causticUV.x+sin(causticUV.y+_Time.y*.8)*1.6))),6);
                caustic*=pow(saturate(1-abs(sin(causticUV.y-sin(causticUV.x-_Time.y*.6)*1.3))),3);
                caustic*=1-smoothstep(.4,1.4,max(length(ddx(causticUV)),length(ddy(causticUV))));
                color+=body*lighting*caustic*(1-smoothstep(.08,.65,i.depth))*(1-fresnel)*.12h;
                color+=_LightColor0.rgb*pow(saturate(dot(reflection,normalize(_WorldSpaceLightPos0.xyz))),12)*(.03h+.06h*storm)*shoreFade;
                half edge=1-smoothstep(.05h,2.8h,i.shoreDistance);
                half crestShape=saturate(.5h+.32h*a+.18h*b);
                half foamCrest=smoothstep(.64h,.86h,crestShape+storm*.08h);
                half foamPattern=broadNoise*.28h+detailNoise*.72h;
                half foamBreakup=smoothstep(.31h,.73h,foamPattern+foamCrest*.12h);
                half foamCoverage=foamBreakup*lerp(.45h,1.0h,foamCrest);
                half wash=(1-smoothstep(.15h,1.8h,i.shoreDistance))*smoothstep(.38h,.78h,foamPattern+.12h*a);
                half whitecaps=smoothstep(.78h,.98h,crestShape)*foamBreakup*storm*shoreFade;
                half foam=saturate(wash*(.18h+.25h*windStrength)+edge*foamCoverage*storm+whitecaps*.38h);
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
