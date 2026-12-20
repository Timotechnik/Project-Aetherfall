Shader "Aetherfall/WildlifeSurface"
{
 Properties
 {
  _Color ("Tint", Color) = (1,1,1,1)
  _MainTex ("Fur detail", 2D) = "white" {}
  _BumpMap ("Fur normal", 2D) = "bump" {}
  _FurStrength ("Fur detail strength", Range(0,1)) = .65
  _Glossiness ("Smoothness", Range(0,1)) = .24
  _Metallic ("Metallic", Range(0,1)) = 0
 }
 SubShader
 {
  Tags { "RenderType"="Opaque" }
  LOD 250
  CGPROGRAM
  #pragma surface surf Standard fullforwardshadows addshadow
  #pragma target 3.0
  sampler2D _MainTex,_BumpMap;
  fixed4 _Color;
  half _FurStrength,_Glossiness,_Metallic;
  struct Input { float2 uv_MainTex; fixed4 color : COLOR; };
  void surf(Input IN,inout SurfaceOutputStandard o)
  {
   half3 detail=tex2D(_MainTex,IN.uv_MainTex).rgb;
   o.Albedo=IN.color.rgb*_Color.rgb*lerp(half3(1,1,1),detail,_FurStrength);
   o.Normal=normalize(lerp(half3(0,0,1),UnpackNormal(tex2D(_BumpMap,IN.uv_MainTex)),_FurStrength));
   o.Smoothness=_Glossiness;
   o.Metallic=_Metallic;
   o.Alpha=1;
  }
  ENDCG
 }
 Fallback Off
}
