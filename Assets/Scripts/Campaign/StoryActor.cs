using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal static class StoryActor
    {
        internal static Transform Create(Transform parent, string name, Vector3 position)
        {
            Color clothing = Clothing(name);
            var root = new GameObject(name).transform;
            root.position = position;
            root.SetParent(parent, true);
            Add(root, PrimitiveType.Capsule, "Jacke", new Vector3(0, 0.39f, 0),
                new Vector3(0.7f, 0.72f, 0.55f), clothing, true);
            var skin = new Color(0.54f, 0.35f, 0.25f);
            Add(root, PrimitiveType.Sphere, "Kopf", new Vector3(0, 1.20f, 0),
                new Vector3(0.36f, 0.42f, 0.35f), skin);
            Add(root, PrimitiveType.Cube, "Funkabzeichen", new Vector3(-0.15f, 0.82f, -0.25f),
                new Vector3(0.15f, 0.11f, 0.04f), clothing * 1.5f);
            Add(root, PrimitiveType.Cube, "Gurt", new Vector3(0, 0.2f, 0),
                new Vector3(0.62f, 0.11f, 0.51f), new Color(0.2f, 0.21f, 0.23f));
            var boots = new Color(0.13f, 0.15f, 0.16f);
            Add(root, PrimitiveType.Capsule, "Linker Stiefel", new Vector3(-0.19f, -0.38f, 0),
                new Vector3(0.19f, 0.36f, 0.21f), boots);
            Add(root, PrimitiveType.Capsule, "Rechter Stiefel", new Vector3(0.19f, -0.38f, 0),
                new Vector3(0.19f, 0.36f, 0.21f), boots);
            if (name == "Imani" || name == "Vex" || name == "Yara")
                Add(root, PrimitiveType.Cylinder, "Kopfschutz", new Vector3(0, 1.36f, 0),
                    new Vector3(0.43f, 0.10f, 0.43f), clothing * 1.12f);
            return root;
        }

        private static void Add(Transform root, PrimitiveType type, string name, Vector3 offset, Vector3 scale,
            Color color, bool hasCollider = false)
        {
            var part = WorldGenerator.Primitive(type, name, root.position + offset, scale, color);
            part.transform.SetParent(root, true);
            if (!hasCollider) part.GetComponent<Collider>().enabled = false;
        }

        private static Color Clothing(string name)
        {
            switch (name)
            {
                case "Lyra": return new Color(0.15f, 0.48f, 0.57f);
                case "Nera": return new Color(0.35f, 0.59f, 0.62f);
                case "Selin": return new Color(0.65f, 0.43f, 0.26f);
                case "Yara": return new Color(0.65f, 0.28f, 0.24f);
                case "Meret": return new Color(0.42f, 0.36f, 0.56f);
                case "Bo": return new Color(0.64f, 0.49f, 0.18f);
                case "Imani": return new Color(0.62f, 0.72f, 0.62f);
                case "Mara": return new Color(0.27f, 0.44f, 0.75f);
                case "Vex": return new Color(0.38f, 0.23f, 0.30f);
                default: return new Color(0.42f, 0.47f, 0.48f);
            }
        }
    }
}
