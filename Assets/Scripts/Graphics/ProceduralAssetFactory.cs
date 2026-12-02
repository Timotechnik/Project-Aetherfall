using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Graphics
{
    public static class ProceduralAssetFactory
    {
        public static Texture2D CreateTechGridTexture(Color baseCol, Color lineCol, int size = 256)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool border = (x % 32 == 0) || (y % 32 == 0);
                    float noise = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.12f;
                    Color c = border ? lineCol : new Color(baseCol.r + noise, baseCol.g + noise, baseCol.b +
noise, 1f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static GameObject BuildViewmodelWeapon(Transform cameraParent)
        {
            GameObject root = new GameObject("PlayerViewmodelRig");
            root.transform.SetParent(cameraParent, false);

            // Rechte Hand: Modulares Gewehr
            GameObject gunBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gunBody.name = "ModularRifleMesh";
            Object.Destroy(gunBody.GetComponent<Collider>());
            gunBody.transform.SetParent(root.transform, false);
            gunBody.transform.localPosition = new Vector3(0.32f, -0.26f, 0.55f);
            gunBody.transform.localScale = new Vector3(0.09f, 0.12f, 0.52f);
            WorldVisuals.SetColor(gunBody.GetComponent<Renderer>(), new Color(0.18f, 0.2f, 0.24f));

            GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(barrel.GetComponent<Collider>());
            barrel.transform.SetParent(gunBody.transform, false);
            barrel.transform.localPosition = new Vector3(0f, 0.2f, 0.65f);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.35f, 0.4f, 0.35f);
            WorldVisuals.SetColor(barrel.GetComponent<Renderer>(), new Color(0.95f, 0.55f, 0.1f));

            // Linke Hand: Kinetik-Handschuh Emitter
            GameObject glove = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glove.name = "KineticGloveEmitter";
            Object.Destroy(glove.GetComponent<Collider>());
            glove.transform.SetParent(root.transform, false);
            glove.transform.localPosition = new Vector3(-0.34f, -0.28f, 0.48f);
            glove.transform.localScale = new Vector3(0.14f, 0.14f, 0.18f);
            Material gloveMat = glove.GetComponent<Renderer>().material;
            gloveMat.color = new Color(0.1f, 0.8f, 1f);
            gloveMat.EnableKeyword("_EMISSION");
            gloveMat.SetColor("_EmissionColor", new Color(0f, 0.6f, 0.9f) * 1.5f);

            return root;
        }
    }
}
