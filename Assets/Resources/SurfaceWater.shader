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
                p.y+=saturate(o.depth)*(.055*sin(p.x*.31+p.z*.19+_Time.y*1.6)+.025*sin(p.z*.41-_Time.y));
                o.world=p;
                o.pos=mul(UNITY_MATRIX_VP,float4(p,1));
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p=i.world.xz;
                half a=cos(dot(p,float2(.91,.42))+_Time.y*2.7);
                half b=cos(dot(p,float2(-.52,1.31))-_Time.y*1.9);
                half ripple=cos(dot(p,float2(2.7,-1.8))+_Time.y*3.1);
                half ripple2=cos(dot(p,float2(1.9,3.2))-_Time.y*2.4);
                half shoreFade=smoothstep(.02,.35,i.depth);
                half3 n=normalize(half3(-.12*a+.055*b+.026*ripple,1,-.059*a-.13*b+.022*ripple2)*half3(shoreFade,1,shoreFade));
                half3 view=normalize(_WorldSpaceCameraPos-i.world);
                half3 reflection=reflect(-view,n);
                half3 sky=DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0,reflection),unity_SpecCube0_HDR);
                half fresnel=.09+.84*pow(1-saturate(dot(view,n)),4);
                half3 body=lerp(half3(.19,.46,.39),half3(.045,.19,.23),saturate(i.depth*.75));
                half3 lighting=max(.12h,ShadeSH9(half4(0,1,0,1))+.4*_LightColor0.rgb);
                half3 color=lerp(body*lighting,sky,fresnel);
                // Subtle moving light bands in shallow water; fade before deep water.
                half caustic=pow(saturate(.5+.25*ripple+.25*ripple2),3);
                color+=body*lighting*caustic*(1-smoothstep(.08,.65,i.depth))*(1-fresnel)*.22;
                color+=_LightColor0.rgb*pow(saturate(dot(reflection,normalize(_WorldSpaceLightPos0.xyz))),72)*.75*shoreFade;
                half edge=1-smoothstep(.025,.25,i.depth);
                half crest=smoothstep(.42,.88,.5+.28*a+.22*b);
                half broken=smoothstep(-.35,.65,ripple*ripple2);
                half foam=edge*crest*lerp(.35,1,broken);
                foam=saturate(foam+edge*.12*smoothstep(.4,.9,a));
                half4 result=half4(lerp(color,lighting*.76,foam*.55),lerp(.48,.90,saturate(i.depth+fresnel)));
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
    }
}
