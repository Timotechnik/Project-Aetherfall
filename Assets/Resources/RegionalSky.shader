Shader "Aetherfall/RegionalSky"
{
 Properties {
 _SkyTint ("Sky", Color) = (.35,.55,.8,1)
 _GroundColor ("Horizon", Color) = (.3,.35,.4,1)
 _Exposure ("Exposure", Float) = 1
 _CloudCover ("Cloud cover", Range(0,1)) = .3
 _CloudOffset ("Cloud offset", Vector) = (0,0,0,0)
 _SunDirection ("Sun direction", Vector) = (0,1,0,0)
 }
 SubShader {
 Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
 Cull Off ZWrite Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct v2f { float4 pos:SV_POSITION; float3 dir:TEXCOORD0; };
 float4 _SkyTint,_GroundColor,_CloudOffset,_SunDirection;
 float _Exposure,_CloudCover;
 v2f vert(appdata_base v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.dir=v.vertex.xyz; return o; }
 float hash(float2 p) { float3 q=frac(float3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return frac((q.x+q.y)*q.z); }
 float noise2(float2 p) {
 float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
 return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
 }
 half4 frag(v2f i):SV_Target {
 float3 d=normalize(i.dir);
 float h=saturate(d.y);
 float3 sky=lerp(_GroundColor.rgb,_SkyTint.rgb,pow(h,.55));
 float2 p=d.xz/max(.16,d.y+.2)*3+_CloudOffset.xy;
 float n=noise2(p)*.57+noise2(p*2.03)*.28+noise2(p*4.07)*.15;
 float cloud=smoothstep(.72-_CloudCover*.38,.87-_CloudCover*.38,n)*smoothstep(.02,.23,h);
 float3 sunDir=normalize(_SunDirection.xyz);
 float alignment=saturate(dot(d,sunDir));
 float daylight=smoothstep(-.12,.12,sunDir.y);
 float twilight=1-smoothstep(.02,.30,abs(sunDir.y));
 float sun=pow(alignment,256)*daylight;
 float halo=pow(alignment,12)*daylight;
 sky+=float3(.32,.13,.045)*halo*twilight*(1-h);
 float3 cloudColor=lerp(float3(.055,.065,.09),lerp(float3(.3,.34,.4),float3(.88,.9,.94),n),daylight);
 cloudColor+=float3(.25,.10,.035)*halo*twilight;
 sky=lerp(sky,cloudColor,cloud*.85);
 sky+=sun*float3(1,.8,.55)*(1-cloud);
 // Stable sparse stars, faded by daylight, horizon haze and clouds.
 float2 starUV=float2(atan2(d.z,d.x)*.15915494+.5,asin(clamp(d.y,-1,1))*.31830989+.5)*float2(512,256);
 float2 cell=floor(starUV);
 float seed=hash(cell);
 float2 center=float2(hash(cell+17),hash(cell+39))*.6+.2;
 float star=(1-smoothstep(.025,.12,length(frac(starUV)-center)))*step(.985,seed);
 sky+=star*(1-daylight)*(1-cloud)*smoothstep(.05,.35,h)*float3(.65,.75,.9);
 return float4(sky*_Exposure,1);
 }
 ENDCG
 }
 }
 Fallback Off
}
