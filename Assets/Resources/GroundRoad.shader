Shader "Aetherfall/GroundRoad"
{
    Properties
    {
        _MainTex ("Road UV reference",2D)="white" {}
        _Color ("Road tint",Color)=(1,1,1,1)
        _Glossiness ("Wet surface",Range(0,1))=.06
        _GroundColorRough ("Ground color/roughness array",2DArray)="" {}
        _GroundNormalHeightAO ("Ground normal/height/AO array",2DArray)="" {}
        _GroundNearScale ("Near detail range scale",Float)=1
        _RoadMarkings ("Lane marking enable",Float)=1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5
        #pragma require 2darray
        #include "GroundPbr.cginc"
        half4 _Color;
        half _Glossiness, _RoadMarkings;
        struct Input { float2 uv_MainTex; float3 worldPos; float3 worldNormal; INTERNAL_DATA };
        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            float dist=distance(_WorldSpaceCameraPos,IN.worldPos)/max(.5h,_GroundNearScale);
            half detail=1-smoothstep(42,95,dist);
            half bump=(1-smoothstep(14,32,dist))*step(.8h,_GroundNearScale);
            float3 n=normalize(WorldNormalVector(IN,float3(0,0,1)));
            float3 qx=ddx(IN.worldPos)/3.5,qy=ddy(IN.worldPos)/3.5;
            GroundPbrSample s=GroundLayer(IN.worldPos,n,7,detail,bump,qx,qy);
            float lane=abs(IN.uv_MainTex.x-.5);
            half center=(1-smoothstep(.010,.014,lane))*smoothstep(.20,.30,sin(IN.uv_MainTex.y*6.2831853));
            float edge=min(abs(IN.uv_MainTex.x-.06),abs(IN.uv_MainTex.x-.94));
            half marking=saturate(max(center,1-smoothstep(.006,.010,edge))*_RoadMarkings);
            half3 pigment=lerp(s.color,lerp(half3(.64,.68,.65),half3(.78,.55,.18),center),marking*.87h);
            o.Albedo=pigment*_Color.rgb;
            o.Smoothness=saturate(1-s.rough+max(0,_Glossiness-.06h));
            o.Occlusion=s.ao;
            float3 perturbed=normalize(n-(s.gradient-n*dot(n,s.gradient)));
            float3 tangent=normalize(WorldNormalVector(IN,float3(1,0,0)));
            float3 bitangent=normalize(WorldNormalVector(IN,float3(0,1,0)));
            o.Normal=normalize(float3(dot(perturbed,tangent),dot(perturbed,bitangent),dot(perturbed,n)));
            o.Metallic=0;o.Alpha=1;
        }
        ENDCG
    }
    Fallback Off
}
