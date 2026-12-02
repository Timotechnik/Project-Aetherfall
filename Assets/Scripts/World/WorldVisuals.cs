using UnityEngine;

namespace Aetherfall.World
{
    internal static class WorldVisuals
    {
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");
        private static readonly MaterialPropertyBlock Tint = new MaterialPropertyBlock();
        private static Material source;
        private static Material instanced;

        internal static Material SharedPrimitive(Material material)
        {
            if (!material) return null;
            if (source == material && instanced) return instanced;
            if (instanced) Object.Destroy(instanced);
            source = material;
            instanced = new Material(material) { name = material.name + " (world instances)", enableInstancing = true };
            return instanced;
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
            if (instanced) Object.Destroy(instanced);
            source = null;
            instanced = null;
            Tint.Clear();
        }
    }
}
