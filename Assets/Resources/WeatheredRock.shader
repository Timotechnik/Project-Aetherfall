Shader "Aetherfall/WeatheredRock"
{
    Properties
    {
        _Color ("Regional stone", Color) = (.35,.33,.31,1)
        _Grain ("Mineral relief", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _Grain;
        fixed4 _Color;
        half _AetherfallWeatherWetness;
        struct Input { float3 worldPos; float3 worldNormal; INTERNAL_DATA };
        float mineralHeight(float3 p, float3 w)
        {
            float4 g=tex2D(_Grain,p.zy*.53)*w.x+tex2D(_Grain,p.xz*.53)*w.y+tex2D(_Grain,p.xy*.53)*w.z;
            float bedding=sin(p.y*18+p.x*.74+p.z*.38+g.r*2.7);
            float fracture=1-smoothstep(.025,.13,abs(sin(p.x*2.1+p.z*1.3+p.y*.46+g.g*3.1)));
            return .018*g.r+.012*smoothstep(.44,.90,bedding)-.015*fracture+.004*g.b;
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.worldPos;
            half3 n = normalize(WorldNormalVector(IN,half3(0,0,1)));
            half3 w = abs(n);
            w *= w;
            w /= max(.001h,w.x+w.y+w.z);
            half4 grain = tex2D(_Grain,p.zy*.53)*w.x + tex2D(_Grain,p.xz*.53)*w.y + tex2D(_Grain,p.xy*.53)*w.z;
            float bedding = sin(p.y*18 + p.x*.74 + p.z*.38 + grain.r*2.7);
            half fracture = 1-smoothstep(.025h,.13h,abs(sin(p.x*2.1+p.z*1.3+p.y*.46+grain.g*3.1)));
            half layer = smoothstep(.44h,.90h,bedding);
            half cracks = max(1-smoothstep(.19h,.42h,grain.a),fracture*.72h);
            half wear = smoothstep(.36h,.75h,grain.r);
            half3 stone = lerp(_Color.rgb,half3(.45,.40,.34),.32h);
            half mineral=smoothstep(.58h,.83h,grain.g)*smoothstep(.42h,.76h,grain.b);
            stone=lerp(stone,stone*1.35h,mineral*.48h);
            stone *= (.76h + .26h*wear + .21h*layer) * (1-.52h*cracks);
            half moisture=tex2D(_Grain,p.xz*.16).r;
            half surfaceWetness=saturate(max(moisture*.42h,_AetherfallWeatherWetness*.86h));
            half runoff=smoothstep(.36h,.78h,surfaceWetness)*(1-abs(n.y));
            stone*=1-.24h*runoff-surfaceWetness*.08h;
            half moss = smoothstep(.15h,.89h,n.y)*smoothstep(.28h,.65h,surfaceWetness+.30h*cracks);
            half lichen=smoothstep(.57h,.78h,grain.g)*smoothstep(.28h,.55h,grain.b)*(1.0h-moss);
            stone=lerp(stone,half3(.43,.46,.32),lichen*.42h);
            moss *= .65h+.35h*grain.b;
            o.Albedo = lerp(stone,half3(.18,.28,.11)*(.69h+.7h*grain.b),moss*.87h);
            // Derivative-based relief in the surface tangent frame, without UV seams.
            float h=mineralHeight(p,w);
            float3 dx=ddx(p),dy=ddy(p);
            float3 rx=cross(dy,n),ry=cross(n,dx);
            float det=dot(dx,rx);
            float3 gradient=(rx*ddx(h)+ry*ddy(h))*sign(det)/max(abs(det),1e-6);
            float3 perturbed=normalize(n-gradient);
            // Convert the world-space slope to a stable local tangent basis.
            // Surface shader normals remain unchanged where the mesh has no tangent frame.
            float3 tangent=normalize(WorldNormalVector(IN,half3(1,0,0)));
            float3 bitangent=normalize(WorldNormalVector(IN,half3(0,1,0)));
            o.Normal=normalize(half3(dot(perturbed,tangent),dot(perturbed,bitangent),max(.05,dot(perturbed,n))));
            o.Metallic=.018h+mineral*.035h;
            o.Smoothness=lerp(.08h+surfaceWetness*.35h+mineral*.08h,.06h+surfaceWetness*.12h,moss);
            o.Occlusion=lerp(.74h,1.0h,grain.a)*lerp(1.0h,.92h,runoff);
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
