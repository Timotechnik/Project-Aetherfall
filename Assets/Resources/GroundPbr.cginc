#ifndef AETHERFALL_GROUND_PBR
#define AETHERFALL_GROUND_PBR
UNITY_DECLARE_TEX2DARRAY(_GroundColorRough);
UNITY_DECLARE_TEX2DARRAY(_GroundNormalHeightAO);
half _GroundNearScale;
half _AetherfallWeatherWetness;

float GroundHash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
float GroundNoise(float2 p)
{
    float2 i=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(GroundHash(i),GroundHash(i+float2(1,0)),f.x),
        lerp(GroundHash(i+float2(0,1)),GroundHash(i+1),f.x),f.y);
}
half3 GroundMean(int layer)
{
    // Linear approximations to the baked sRGB palette, for distant terrain only.
    if(layer==0)return half3(0.1964,0.1065,0.0488);
    if(layer==1)return half3(0.5330,0.3846,0.1876);
    if(layer==2)return half3(0.1456,0.1656,0.0404);
    if(layer==3)return half3(0.2436,0.2295,0.1957);
    if(layer==4)return half3(0.0999,0.0503,0.0246);
    if(layer==5)return half3(0.2420,0.2250,0.1859);
    if(layer==6)return half3(0.0983,0.1610,0.0283);
    if(layer==7)return half3(0.0574,0.0566,0.0535);
    return half3(0.1146,0.0496,0.0170);
}
half GroundRough(int layer)
{
    if(layer==0)return .86h; if(layer==1)return .83h; if(layer==2)return .91h;
    if(layer==3)return .79h; if(layer==4)return .69h; if(layer==5)return .84h;
    if(layer==6)return .94h; if(layer==7)return .88h; return .90h;
}
struct GroundPbrSample { half3 color; half rough; half ao; half3 gradient; half height; };

GroundPbrSample GroundAxis(float2 uv,int layer,half detail,half bump,float3 uAxis,float3 vAxis,float2 dx,float2 dy)
{
    GroundPbrSample s;
    s.color=GroundMean(layer); s.rough=GroundRough(layer); s.ao=1; s.gradient=0; s.height=.5h;
    if(detail>.001h)
    {
        // Explicit gradients remain valid inside data-dependent layer branches.
        float lod=clamp(log2(max(1e-6,max(length(dx),length(dy)))*1024.0),0,10);
        half4 cr=UNITY_SAMPLE_TEX2DARRAY_LOD(_GroundColorRough,float3(uv,layer),lod);
        s.color=lerp(s.color,cr.rgb,detail); s.rough=lerp(s.rough,cr.a,detail);
        if(bump>.001h)
        {
            half4 nh=UNITY_SAMPLE_TEX2DARRAY_LOD(_GroundNormalHeightAO,float3(uv,layer),lod);
            float2 xy=nh.rg*2.0-1.0;
            float nz=sqrt(max(.08,1.0-dot(xy,xy)));
            s.gradient=(uAxis*(-xy.x/nz)+vAxis*(-xy.y/nz))*bump;
            s.ao=lerp(1,nh.a,bump); s.height=nh.b;
        }
    }
    return s;
}
GroundPbrSample GroundMix(GroundPbrSample a,GroundPbrSample b,half t)
{
    GroundPbrSample s; s.color=lerp(a.color,b.color,t); s.rough=lerp(a.rough,b.rough,t);
    s.ao=lerp(a.ao,b.ao,t);s.gradient=lerp(a.gradient,b.gradient,t);s.height=lerp(a.height,b.height,t);
    return s;
}
GroundPbrSample GroundLayer(float3 p,float3 n,int layer,half detail,half bump,float3 qx,float3 qy)
{
    float3 q=p/3.5;
    // Keep xz projection on the flat ground; blend the vertical planes only on steep faces.
    half3 w=pow(abs(n),4);w/=max(.0001h,w.x+w.y+w.z);
    GroundPbrSample s=GroundAxis(q.xz,layer,detail,bump,float3(1,0,0),float3(0,0,1),qx.xz,qy.xz);
    half side=w.x+w.z;
    if(side>.015h && detail>.001h)
    {
        GroundPbrSample t=GroundAxis(q.zy,layer,detail,bump,float3(0,0,1),float3(0,1,0),qx.zy,qy.zy);
        if(w.z>.015h)t=GroundMix(t,GroundAxis(q.xy,layer,detail,bump,float3(1,0,0),float3(0,1,0),qx.xy,qy.xy),w.z/max(side,.0001h));
        s=GroundMix(s,t,side);
    }
    return s;
}
#endif
