using UnityEngine;

namespace Aetherfall.World
{
    internal static class WorldVisuals
    {
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");
        private static readonly MaterialPropertyBlock Tint = new MaterialPropertyBlock();
        private static readonly System.Collections.Generic.Dictionary<Material,Material> Instances = new System.Collections.Generic.Dictionary<Material,Material>();

        internal static Material SharedPrimitive(Material material)
        {
            if (!material) return null;
            if (Instances.TryGetValue(material,out Material instance) && instance) return instance;
            instance = new Material(material) { name = material.name + " (world instances)", enableInstancing = true };
            Instances[material] = instance;
            return instance;
        }

        internal enum Surface { Concrete, Metal, Soil, Crystal, Wood }
        private static readonly System.Collections.Generic.Dictionary<Surface,Texture2D> Textures =
            new System.Collections.Generic.Dictionary<Surface,Texture2D>();
        private static readonly System.Collections.Generic.Dictionary<(Material,Surface),Material> Surfaces =
            new System.Collections.Generic.Dictionary<(Material,Surface),Material>();

        private static readonly System.Collections.Generic.Dictionary<Surface,Texture2D> Normals =
            new System.Collections.Generic.Dictionary<Surface,Texture2D>();
        private static readonly System.Collections.Generic.Dictionary<Material,Material> BaseMaterials =
            new System.Collections.Generic.Dictionary<Material,Material>();

        internal static void ApplySurface(Renderer renderer, Surface surface)
        {
            Material original=renderer.sharedMaterial;
            if(!original || !original.HasProperty("_MainTex"))return;
            if(BaseMaterials.TryGetValue(original,out var source))original=source;
            var key=(original,surface);
            if(!Surfaces.TryGetValue(key,out Material material)||!material)
            {
                material=new Material(original){name="World "+surface,enableInstancing=true};
                material.mainTexture=SurfaceTexture(surface);
                if(material.HasProperty("_Glossiness"))material.SetFloat("_Glossiness",surface==Surface.Crystal?.65f:surface==Surface.Metal?.38f:.12f);
                if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",surface==Surface.Metal?.35f:0f);
                if(!WorldRenderRange.LegacyMode&&material.HasProperty("_BumpMap"))
                {
                    material.SetTexture("_BumpMap",SurfaceNormal(surface));
                    material.EnableKeyword("_NORMALMAP");
                    if(material.HasProperty("_BumpScale"))material.SetFloat("_BumpScale",surface==Surface.Soil?.7f:.35f);
                }
                Surfaces[key]=material;
                BaseMaterials[material]=original;
            }
            renderer.sharedMaterial=material;
        }

        private static Texture2D SurfaceTexture(Surface surface)
        {
            if(Textures.TryGetValue(surface,out Texture2D existing)&&existing)return existing;
            const int size=128;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true){name="Procedural "+surface,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
            var pixels=new Color32[size*size];
            var random=new System.Random(179+(int)surface*37);
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float noise=(float)random.NextDouble();
                float value=.8f+noise*.2f;
                switch(surface)
                {
                    case Surface.Concrete: value=.72f+noise*.25f;if(x%64==0||y%64==0)value*=.75f;break;
                    case Surface.Metal: value=.83f+noise*.12f;if(y%32==0)value*=.65f;break;
                    case Surface.Soil: value=.62f+noise*.36f;break;
                    case Surface.Crystal: value=.8f+.17f*Mathf.Sin((x+y*2)*Mathf.PI/32f)+noise*.03f;break;
                    case Surface.Wood: value=.74f+.18f*Mathf.Sin(x*Mathf.PI/8f)+noise*.08f;if(x%32==0)value*=.7f;break;
                }
                byte v=(byte)Mathf.RoundToInt(Mathf.Clamp01(value)*255f);
                pixels[y*size+x]=new Color32(v,v,v,255);
            }
            texture.SetPixels32(pixels);texture.Apply(true,true);
            Textures[surface]=texture;
            return texture;
        }

        private static Texture2D SurfaceNormal(Surface surface)
        {
            if(Normals.TryGetValue(surface,out var existing)&&existing)return existing;
            const int size=128;
            var height=new float[size*size];
            var random=new System.Random(179+(int)surface*37);
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float n=(float)random.NextDouble();
                height[y*size+x]=surface==Surface.Metal?(y%32==0?-.3f:n*.025f):
                    surface==Surface.Concrete?(x%64==0||y%64==0?-.2f:n*.12f):
                    surface==Surface.Wood?Mathf.Sin(x*Mathf.PI/8f)*.1f+n*.04f:
                    surface==Surface.Crystal?Mathf.Sin((x+y*2)*Mathf.PI/32f)*.18f:n*.24f;
            }
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float dx=height[y*size+(x+1)%size]-height[y*size+(x+size-1)%size];
                float dy=height[((y+1)%size)*size+x]-height[((y+size-1)%size)*size+x];
                Vector3 n=new Vector3(-dx,-dy,1f).normalized;
                pixels[y*size+x]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,n.x*.5f+.5f);
            }
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name="Normal "+surface,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
            texture.SetPixels32(pixels);texture.Apply(true,true);Normals[surface]=texture;
            return texture;
        }

        internal static void SetColor(Renderer renderer, Color color)
        {
            renderer.GetPropertyBlock(Tint);
            Tint.SetColor(ColorProperty, color);
            renderer.SetPropertyBlock(Tint);
            Tint.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach(Material instance in Instances.Values)
                if(instance) Object.Destroy(instance);
            Instances.Clear();
            foreach(var material in Surfaces.Values)if(material)Object.Destroy(material);
            foreach(var texture in Textures.Values)if(texture)Object.Destroy(texture);
            foreach(var texture in Normals.Values)if(texture)Object.Destroy(texture);
            Normals.Clear();BaseMaterials.Clear();Surfaces.Clear();Textures.Clear();
            Tint.Clear();
        }
    }
}
