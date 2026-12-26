using UnityEngine;

namespace Aetherfall.World
{
    public static class WorldVisuals
    {
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorProperty = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapProperty = Shader.PropertyToID("_EmissionMap");
        private static readonly MaterialPropertyBlock Tint = new MaterialPropertyBlock();
        private static readonly System.Collections.Generic.Dictionary<Material,Material> Instances = new System.Collections.Generic.Dictionary<Material,Material>();
        private static readonly System.Collections.Generic.List<Renderer> FacadeRenderers = new System.Collections.Generic.List<Renderer>();
        private static Material windowGlassMaterial;
        private static Material splineSurfaceBase;
        private static readonly System.Collections.Generic.Dictionary<int,Material> WorldSignMaterials=
            new System.Collections.Generic.Dictionary<int,Material>();
        private static Texture2D facadeEmission;
        private static float facadeEmissionIntensity=-1f;

        internal static Material SharedPrimitive(Material material)
        {
            if (!material) return null;
            if(Instances.ContainsValue(material))return material;
            if (Instances.TryGetValue(material,out Material instance) && instance) return instance;
            instance = new Material(material) { name = material.name + " (world instances)", enableInstancing = true };
            Instances[material] = instance;
            return instance;
        }

        internal static Material WindowGlassMaterial
        {
            get
            {
                if(windowGlassMaterial)return windowGlassMaterial;
                Shader shader=Shader.Find("Standard");
                if(!shader)return null;
                windowGlassMaterial=new Material(shader){name="World Window Glass",enableInstancing=true};
                windowGlassMaterial.SetOverrideTag("RenderType","Transparent");
                windowGlassMaterial.SetFloat("_Mode",3f);
                windowGlassMaterial.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                windowGlassMaterial.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                windowGlassMaterial.SetInt("_ZWrite",0);
                windowGlassMaterial.DisableKeyword("_ALPHATEST_ON");
                windowGlassMaterial.EnableKeyword("_ALPHABLEND_ON");
                windowGlassMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                windowGlassMaterial.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
                windowGlassMaterial.SetFloat("_Glossiness",.92f);
                windowGlassMaterial.SetFloat("_Metallic",.08f);
                return windowGlassMaterial;
            }
        }

        internal static Material SplineSurfaceBase
        {
            get
            {
                if(splineSurfaceBase)return splineSurfaceBase;
                Shader shader=Shader.Find("Standard");
                if(!shader)return null;
                splineSurfaceBase=new Material(shader){name="World spline surface base",enableInstancing=true};
                splineSurfaceBase.color=Color.white;
                return splineSurfaceBase;
            }
        }

        internal static Material WorldSignMaterial(Font font)
        {
            if(!font||!font.material)return null;
            int key=font.GetInstanceID();
            if(WorldSignMaterials.TryGetValue(key,out Material existing)&&existing)return existing;
            Shader shader=Resources.Load<Shader>("WorldSign");
            if(!shader)return null;
            var material=new Material(shader){name="Depth-tested world sign "+font.name};
            material.SetTexture("_MainTex",font.material.mainTexture);
            material.SetColor("_Color",Color.white);
            WorldSignMaterials[key]=material;
            return material;
        }

        public static bool IsWindowGlassMaterial(Material material) =>
            windowGlassMaterial&&material==windowGlassMaterial;

        internal enum Surface { Concrete, Facade, Asphalt, Metal, Soil, Crystal, Wood, Rock, Sand, Grass, Bark, Leaf, DeerHide, Rubber, Fabric }
        private static readonly System.Collections.Generic.Dictionary<Surface,Texture2D> Textures =
            new System.Collections.Generic.Dictionary<Surface,Texture2D>();
        private static readonly System.Collections.Generic.Dictionary<(Material,Surface),Material> Surfaces =
            new System.Collections.Generic.Dictionary<(Material,Surface),Material>();

        private static readonly System.Collections.Generic.Dictionary<Surface,Texture2D> Normals =
            new System.Collections.Generic.Dictionary<Surface,Texture2D>();
        private static readonly System.Collections.Generic.Dictionary<Material,Material> BaseMaterials =
            new System.Collections.Generic.Dictionary<Material,Material>();
        private static readonly System.Collections.Generic.List<Renderer> AsphaltRenderers=new System.Collections.Generic.List<Renderer>();
        private static readonly System.Collections.Generic.Dictionary<Renderer,Color> AsphaltBaseColors=
            new System.Collections.Generic.Dictionary<Renderer,Color>();
        private static float asphaltWetness=-1f;

        internal static void ApplySurface(Renderer renderer, Surface surface)
        {
            if(!renderer)return;
            Material original=renderer.sharedMaterial;
            if(!original || !original.HasProperty("_MainTex"))return;
            if(BaseMaterials.TryGetValue(original,out var source))original=source;
            var key=(original,surface);
            if(!Surfaces.TryGetValue(key,out Material material)||!material)
            {
                if(surface==Surface.Asphalt)
                {
                    Shader roadShader=Resources.Load<Shader>("GroundRoad");
                    if(!roadShader)throw new System.InvalidOperationException("GroundRoad shader missing.");
                    material=new Material(roadShader){name="World Asphalt PBR",enableInstancing=true};
                    GroundMaterialLibrary.Bind(material);
                }
                else
                {
                    material=new Material(original){name="World "+surface,enableInstancing=true};
                    material.mainTexture=SurfaceTexture(surface);
                }
                if(material.HasProperty("_Glossiness"))material.SetFloat("_Glossiness",surface==Surface.Crystal?.72f:surface==Surface.Metal?.48f:surface==Surface.Facade?.31f:surface==Surface.Asphalt?.06f:surface==Surface.Wood?.19f:surface==Surface.Soil||surface==Surface.Grass||surface==Surface.Sand?.06f:surface==Surface.Bark?.09f:surface==Surface.Rubber?.12f:surface==Surface.Fabric?.10f:.15f);
                if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",surface==Surface.Metal?.55f:0f);
                if(surface==Surface.Facade&&material.HasProperty(EmissionMapProperty)&&material.HasProperty(EmissionColorProperty))
                {
                    material.SetTexture(EmissionMapProperty,FacadeEmissionTexture());
                    material.SetColor(EmissionColorProperty,Color.white);
                    material.EnableKeyword("_EMISSION");
                }
                if(!WorldRenderRange.LegacyMode&&material.HasProperty("_BumpMap"))
                {
                    material.SetTexture("_BumpMap",SurfaceNormal(surface));
                    material.EnableKeyword("_NORMALMAP");
                    if(material.HasProperty("_BumpScale"))material.SetFloat("_BumpScale",surface==Surface.Soil||surface==Surface.Rock||surface==Surface.Bark?.7f:surface==Surface.Metal?.22f:surface==Surface.Asphalt?.16f:surface==Surface.Facade?.48f:surface==Surface.Fabric?.22f:.35f);
                }
                Surfaces[key]=material;
                BaseMaterials[material]=original;
            }
            renderer.sharedMaterial=material;
            if(surface==Surface.Facade&&material.HasProperty(EmissionMapProperty)&&!FacadeRenderers.Contains(renderer))
            {
                FacadeRenderers.Add(renderer);
                ApplyFacadeEmission(renderer,Mathf.Max(0f,facadeEmissionIntensity));
            }
            if(surface==Surface.Asphalt)
            {
                if(!AsphaltRenderers.Contains(renderer))
                {
                    AsphaltRenderers.Add(renderer);
                    asphaltWetness=-1f;
                }
                Tint.Clear();
                renderer.GetPropertyBlock(Tint);
                AsphaltBaseColors[renderer]=Tint.HasColor(ColorProperty)?Tint.GetColor(ColorProperty):
                    material.HasProperty("_Color")?material.GetColor("_Color"):Color.white;
                Tint.Clear();
            }
        }

        public static float FacadeEmissionIntensity => Mathf.Max(0f,facadeEmissionIntensity);

        public static void SetFacadeEmission(float intensity)
        {
            intensity=Mathf.Clamp01(intensity);
            if(facadeEmissionIntensity>=0f&&Mathf.Abs(facadeEmissionIntensity-intensity)<.015f)return;
            facadeEmissionIntensity=intensity;
            for(int index=FacadeRenderers.Count-1;index>=0;index--)
            {
                Renderer renderer=FacadeRenderers[index];
                if(!renderer)
                {
                    FacadeRenderers.RemoveAt(index);
                    continue;
                }
                ApplyFacadeEmission(renderer,intensity);
            }
        }

        private static void ApplyFacadeEmission(Renderer renderer,float intensity)
        {
            Tint.Clear();
            renderer.GetPropertyBlock(Tint);
            Tint.SetColor(EmissionColorProperty,new Color(.58f,.78f,1f)*intensity);
            renderer.SetPropertyBlock(Tint);
            Tint.Clear();
        }

        private static Texture2D FacadeEmissionTexture()
        {
            if(facadeEmission)return facadeEmission;
            const int size=256;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float tileU=Mathf.Repeat((float)x/size*4f,1f),tileV=Mathf.Repeat((float)y/size*3f,1f);
                bool window=tileU>.18f&&tileU<.82f&&tileV>.22f&&tileV<.78f;
                bool frame=tileU<.21f||tileU>.79f||tileV<.25f||tileV>.75f||
                    Mathf.Abs(tileU-.5f)<.022f||Mathf.Abs(tileV-.5f)<.025f;
                pixels[y*size+x]=window&&!frame?new Color32(255,255,255,255):new Color32(0,0,0,255);
            }
            facadeEmission=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name="Procedural facade window emission",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
            facadeEmission.SetPixels32(pixels);
            facadeEmission.Apply(true,true);
            return facadeEmission;
        }

        internal static void SetAsphaltWetness(float wetness)
        {
            wetness=Mathf.Clamp01(wetness);
            if(asphaltWetness>=0f&&Mathf.Abs(asphaltWetness-wetness)<.03f)return;
            asphaltWetness=wetness;
            float gloss=Mathf.Lerp(.06f,.46f,wetness);
            foreach(var pair in Surfaces)
            {
                if(pair.Key.Item2!=Surface.Asphalt||!pair.Value||!pair.Value.HasProperty("_Glossiness"))continue;
                pair.Value.SetFloat("_Glossiness",gloss);
            }
            for(int index=AsphaltRenderers.Count-1;index>=0;index--)
            {
                Renderer renderer=AsphaltRenderers[index];
                if(!renderer)
                {
                    AsphaltBaseColors.Remove(renderer);
                    AsphaltRenderers.RemoveAt(index);
                    continue;
                }
                if(!AsphaltBaseColors.TryGetValue(renderer,out Color baseColor))baseColor=Color.white;
                Color wetColor=Color.Lerp(baseColor,baseColor*.58f,wetness*.72f);
                Tint.Clear();
                renderer.GetPropertyBlock(Tint);
                Tint.SetColor(ColorProperty,wetColor);
                renderer.SetPropertyBlock(Tint);
                Tint.Clear();
            }
        }

        internal static void SetRoadMarkings(Renderer renderer,bool enabled)
        {
            if(!renderer)return;
            Tint.Clear();renderer.GetPropertyBlock(Tint);
            Tint.SetFloat("_RoadMarkings",enabled?1f:0f);
            renderer.SetPropertyBlock(Tint);Tint.Clear();
        }

        internal static void SetAsphaltTextureScale(Renderer renderer,float routeLength)
        {
            if(!renderer)return;
            float repetitions=Mathf.Max(1f,routeLength/6f);
            Tint.Clear();
            renderer.GetPropertyBlock(Tint);
            Tint.SetVector("_MainTex_ST",new Vector4(1f,repetitions,0f,0f));
            Tint.SetVector("_BumpMap_ST",new Vector4(1f,repetitions,0f,0f));
            renderer.SetPropertyBlock(Tint);
            Tint.Clear();
        }

        private static float TileNoise(float u,float v,float scale,float seed)
        {
            float x=u*scale,y=v*scale;
            return Mathf.Lerp(
                Mathf.Lerp(Mathf.PerlinNoise(x+seed,y+seed),Mathf.PerlinNoise(x-scale+seed,y+seed),u),
                Mathf.Lerp(Mathf.PerlinNoise(x+seed,y-scale+seed),Mathf.PerlinNoise(x-scale+seed,y-scale+seed),u),v);
        }

        // Albedo and normal maps derive from the same periodic relief.
        private static float AsphaltCracks(float u,float v)
        {
            const float tau=6.28318530718f;
            float warp=TileNoise(u,v,7f,813f)-.5f;
            float a=Mathf.Abs(Mathf.Sin(tau*(u*3f+v*2f+warp*.45f)));
            float b=Mathf.Abs(Mathf.Sin(tau*(u*2f-v*5f+warp*.38f)));
            float main=(1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(a/.055f)));
            float branch=(1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(b/.035f)));
            return Mathf.Max(main,branch*.65f)*Mathf.SmoothStep(0f,1f,Mathf.Clamp01((TileNoise(u,v,5f,821f)-.28f)*3f));
        }

        private static float AsphaltPatch(float u,float v)
        {
            return Mathf.SmoothStep(0f,1f,Mathf.Clamp01((TileNoise(u,v,4f,839f)-.66f)*18f));
        }

        private static float SurfaceHeight(Surface surface,float u,float v)
        {
            float seed=19f+(int)surface*37f;
            float broad=TileNoise(u,v,5f,seed);
            float fine=TileNoise(u,v,48f,seed+11f);
            float tau=2f*Mathf.PI;
            switch(surface)
            {
                case Surface.Concrete:
                    return .55f+broad*.18f+fine*.12f-.22f*Mathf.Pow(Mathf.Max(Mathf.Abs(Mathf.Cos(tau*u)),Mathf.Abs(Mathf.Cos(tau*v))),80f);
                case Surface.Facade:
                {
                    float tileU=Mathf.Repeat(u*4f,1f),tileV=Mathf.Repeat(v*3f,1f);
                    bool window=tileU>.18f&&tileU<.82f&&tileV>.22f&&tileV<.78f;
                    if(!window)return .50f+broad*.18f+fine*.10f;
                    bool frame=tileU<.21f||tileU>.79f||tileV<.25f||tileV>.75f||
                        Mathf.Abs(tileU-.5f)<.022f||Mathf.Abs(tileV-.5f)<.025f;
                    return frame?.79f+fine*.04f:.18f+fine*.025f;
                }
                case Surface.Asphalt:
                    return .24f+broad*.09f+fine*.10f+TileNoise(u,v,160f,853f)*.09f-AsphaltCracks(u,v)*.17f+AsphaltPatch(u,v)*.035f;
                case Surface.Metal:
                    return .65f+fine*.035f-.18f*Mathf.Pow(Mathf.Abs(Mathf.Cos(tau*v*2f)),90f);
                case Surface.Soil:
                    return .28f+broad*.35f+fine*.27f;
                case Surface.Rock:
                    return .35f+broad*.35f+fine*.16f-.14f*Mathf.Pow(Mathf.Abs(Mathf.Cos(tau*(v*5f+TileNoise(u,v,4f,seed+23f)*.7f))),18f);
                case Surface.Sand:
                    return .45f+broad*.12f+fine*.09f+.07f*Mathf.Sin(tau*(v*9f+TileNoise(u,v,3f,seed+23f)*.4f));
                case Surface.Grass:
                    return .32f+broad*.18f+fine*.35f;
                case Surface.Bark:
                    return .38f+broad*.15f+fine*.12f+.22f*Mathf.Pow(Mathf.Abs(Mathf.Sin(tau*(u*11f+TileNoise(u,v,4f,seed+23f)*.35f))),3f);
                case Surface.Leaf:
                {
                    float centerVein=1f-Mathf.SmoothStep(0f,.035f,Mathf.Abs(u-.5f));
                    float lateral=1f-Mathf.SmoothStep(0f,.018f,Mathf.Abs(Mathf.Sin((u-.5f)*18f+v*3.2f)));
                    return .34f+broad*.12f+fine*.07f+centerVein*.24f+lateral*.075f;
                }
                case Surface.DeerHide:
                {
                    float spots=TileNoise(u,v,17f,seed+29f);
                    return .32f+broad*.12f+fine*.08f+Mathf.SmoothStep(.70f,.84f,spots)*.22f;
                }
                case Surface.Rubber:
                    return .20f+broad*.08f+fine*.12f;
                case Surface.Fabric:
                    return .42f+broad*.12f+fine*.08f+.055f*Mathf.Sin(tau*(u*24f+TileNoise(u,v,4f,seed+23f)*.2f));
                case Surface.Crystal:
                    return .55f+.22f*Mathf.Sin(tau*(u*2f+v*3f+broad*.25f))+fine*.06f;
                default:
                    return .52f+.18f*Mathf.Sin(tau*(u*8f+broad*.45f))+fine*.08f;
            }
        }

        internal static Texture2D SurfaceTexture(Surface surface)
        {
            if(Textures.TryGetValue(surface,out Texture2D existing)&&existing)return existing;
            int size=surface==Surface.Asphalt?2048:(WorldRenderRange.LegacyMode?128:256);
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true){name="Procedural "+surface,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=WorldRenderRange.LegacyMode?1:4};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float h=SurfaceHeight(surface,(float)x/size,(float)y/size);
                byte value=(byte)Mathf.RoundToInt(Mathf.Clamp01(.48f+h*.62f)*255f);
                float u=(float)x/size,v=(float)y/size;
                float seed=19f+(int)surface*37f;
                float variation=TileNoise(u,v,11f,71f+(int)surface*19f);
                Color tint=Color.white;
                bool roadCenter=false,roadEdge=false;
                switch(surface)
                {
                    case Surface.Concrete:tint=Color.Lerp(new Color(.83f,.85f,.86f),Color.white,variation);break;
                    case Surface.Facade:
                    {
                        float tileU=Mathf.Repeat(u*4f,1f),tileV=Mathf.Repeat(v*3f,1f);
                        bool window=tileU>.18f&&tileU<.82f&&tileV>.22f&&tileV<.78f;
                        if(!window)tint=Color.Lerp(new Color(.68f,.70f,.69f),new Color(.83f,.84f,.81f),variation*.55f);
                        else
                        {
                            bool frame=tileU<.21f||tileU>.79f||tileV<.25f||tileV>.75f||
                                Mathf.Abs(tileU-.5f)<.022f||Mathf.Abs(tileV-.5f)<.025f;
                            tint=frame?Color.Lerp(new Color(.19f,.24f,.27f),new Color(.35f,.39f,.41f),variation*.3f):
                                Color.Lerp(new Color(.09f,.23f,.30f),new Color(.32f,.63f,.69f),variation*.6f);
                        }
                        break;
                    }
                    case Surface.Asphalt:
                    {
                        float crack=AsphaltCracks(u,v),patch=AsphaltPatch(u,v);
                        float aggregate=TileNoise(u,v,160f,853f);
                        tint=Color.Lerp(new Color(.16f,.165f,.17f),new Color(.38f,.37f,.35f),aggregate*.65f+variation*.25f);
                        tint=Color.Lerp(tint,new Color(.105f,.11f,.115f),patch*.7f);
                        tint=Color.Lerp(tint,new Color(.035f,.032f,.029f),crack*.85f);
                        break;
                    }
                    case Surface.Metal:tint=Color.Lerp(new Color(.78f,.84f,.88f),Color.white,variation);break;
                    case Surface.Soil:tint=Color.Lerp(new Color(.82f,.72f,.60f),Color.white,variation);break;
                    case Surface.Crystal:tint=Color.Lerp(new Color(.76f,.86f,1f),Color.white,variation);break;
                    case Surface.Rock:tint=Color.Lerp(new Color(.66f,.69f,.70f),Color.white,variation);break;
                    case Surface.Sand:tint=Color.Lerp(new Color(.85f,.74f,.56f),Color.white,variation);break;
                    case Surface.Grass:tint=Color.Lerp(new Color(.55f,.70f,.38f),new Color(.92f,.98f,.77f),variation);break;
                    case Surface.Bark:tint=Color.Lerp(new Color(.49f,.39f,.29f),new Color(.88f,.79f,.65f),variation);break;
                    case Surface.Leaf:
                    {
                        float centerVein=1f-Mathf.SmoothStep(0f,.035f,Mathf.Abs(u-.5f));
                        float lateral=1f-Mathf.SmoothStep(0f,.018f,Mathf.Abs(Mathf.Sin((u-.5f)*18f+v*3.2f)));
                        tint=Color.Lerp(new Color(.24f,.38f,.16f),new Color(.43f,.57f,.27f),variation*.45f+centerVein*.32f+lateral*.12f);
                        break;
                    }
                    case Surface.DeerHide:
                    {
                        float spots=TileNoise(u,v,17f,seed+29f);
                        tint=Color.Lerp(new Color(.42f,.28f,.14f),new Color(.68f,.51f,.30f),variation*.55f);
                        tint=Color.Lerp(tint,new Color(.82f,.73f,.58f),Mathf.SmoothStep(.72f,.86f,spots)*.32f);
                        break;
                    }
                    case Surface.Wood:tint=Color.Lerp(new Color(.86f,.72f,.57f),Color.white,variation);break;
                    case Surface.Rubber:tint=Color.Lerp(new Color(.12f,.13f,.14f),new Color(.25f,.26f,.27f),variation*.35f);break;
                    case Surface.Fabric:tint=Color.Lerp(new Color(.62f,.64f,.65f),new Color(.88f,.89f,.88f),variation*.4f);break;
                }
                if(surface==Surface.Asphalt)
                {
                    float tau=2f*Mathf.PI;
                    roadCenter=Mathf.Abs(u-.5f)<.012f&&Mathf.Sin(tau*v)>.25f;
                    roadEdge=Mathf.Abs(u-.06f)<.009f||Mathf.Abs(u-.94f)<.009f;
                    if(roadCenter)tint=Color.Lerp(new Color(.72f,.57f,.27f),new Color(.94f,.82f,.48f),variation*.25f);
                    else if(roadEdge)tint=Color.Lerp(new Color(.68f,.73f,.70f),Color.white,variation*.25f);
                    if(roadCenter||roadEdge)value=(byte)Mathf.Max(value,209);
                }
                pixels[y*size+x]=new Color32((byte)Mathf.RoundToInt(value*tint.r),(byte)Mathf.RoundToInt(value*tint.g),(byte)Mathf.RoundToInt(value*tint.b),255);
            }
            texture.SetPixels32(pixels);texture.Apply(true,true);
            Textures[surface]=texture;
            return texture;
        }

        internal static Texture2D SurfaceNormal(Surface surface)
        {
            if(Normals.TryGetValue(surface,out var existing)&&existing)return existing;
            int size=surface==Surface.Asphalt?2048:256;
            var height=new float[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                height[y*size+x]=SurfaceHeight(surface,(float)x/size,(float)y/size);
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float dx=height[y*size+(x+1)%size]-height[y*size+(x+size-1)%size];
                float dy=height[((y+1)%size)*size+x]-height[((y+size-1)%size)*size+x];
                Vector3 n=new Vector3(-dx*2f,-dy*2f,1f).normalized;
                pixels[y*size+x]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1f);
            }
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name="Normal "+surface,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
            texture.SetPixels32(pixels);texture.Apply(true,true);Normals[surface]=texture;
            return texture;
        }

        internal static void SetColor(Renderer renderer, Color color)
        {
            if(!renderer)return;
            Tint.Clear();
            renderer.GetPropertyBlock(Tint);
            Tint.SetColor(ColorProperty, color);
            renderer.SetPropertyBlock(Tint);
            if(AsphaltBaseColors.ContainsKey(renderer))AsphaltBaseColors[renderer]=color;
            Tint.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach(Material instance in Instances.Values)
                if(instance) Object.Destroy(instance);
            Instances.Clear();
            if(windowGlassMaterial)Object.Destroy(windowGlassMaterial);
            windowGlassMaterial=null;
            foreach(var material in Surfaces.Values)if(material)Object.Destroy(material);
            foreach(var texture in Textures.Values)if(texture)Object.Destroy(texture);
            foreach(var texture in Normals.Values)if(texture)Object.Destroy(texture);
            if(splineSurfaceBase)Object.Destroy(splineSurfaceBase);
            splineSurfaceBase=null;
            foreach(Material signMaterial in WorldSignMaterials.Values)if(signMaterial)Object.Destroy(signMaterial);
            WorldSignMaterials.Clear();
            if(facadeEmission)Object.Destroy(facadeEmission);
            facadeEmission=null;FacadeRenderers.Clear();facadeEmissionIntensity=-1f;
            Normals.Clear();BaseMaterials.Clear();Surfaces.Clear();Textures.Clear();
            AsphaltRenderers.Clear();AsphaltBaseColors.Clear();asphaltWetness=-1f;
            Tint.Clear();
        }
    }
}