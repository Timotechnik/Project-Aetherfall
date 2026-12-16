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
            Tint.Clear();
        }
    }
}
