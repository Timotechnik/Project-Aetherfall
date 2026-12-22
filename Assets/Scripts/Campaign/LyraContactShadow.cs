using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Contact shadow projector for Lyra (PDF part 10). Projects a soft
    /// radial-gradient decal under each foot onto the ground to anchor the
    /// character where shadow maps leave gaps. Pooled quads, no per-frame
    /// allocation; size and opacity scale with foot height and ground slope.
    /// </summary>
    public sealed class LyraContactShadow : MonoBehaviour
    {
        public float maxHeight = 0.85f;
        public float baseSize = 0.30f;
        public float maxOpacity = 0.62f;
        public LayerMask groundMask = ~0;

        private Transform footL, footR;
        private MeshRenderer quadL, quadR;
        private Material matL, matR;
        private static Texture2D radial;

        private void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("Foot.Left")) footL = t;
                if (t.name.EndsWith("Foot.Right")) footR = t;
            }
            if (!radial) radial = BuildRadial();
            matL = BuildMaterial();
            matR = BuildMaterial();
            quadL = CreateQuad("ContactShadow_L", matL);
            quadR = CreateQuad("ContactShadow_R", matR);
        }

        private static Texture2D BuildRadial()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a *= a;
                px[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        private static Material BuildMaterial()
        {
            var mat = new Material(Shader.Find("Unlit/Transparent"));
            mat.mainTexture = radial;
            mat.SetColor("_Color", new Color(0f, 0f, 0f, 0.6f));
            mat.renderQueue = 3000;
            return mat;
        }

        private static MeshRenderer CreateQuad(string name, Material mat)
        {
            var go = new GameObject(name);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        private void LateUpdate()
        {
            UpdateQuad(footL, quadL, matL);
            UpdateQuad(footR, quadR, matR);
        }

        private void UpdateQuad(Transform foot, MeshRenderer quad, Material mat)
        {
            if (!foot || !quad) return;
            if (!Physics.Raycast(foot.position + Vector3.up * 0.15f, Vector3.down, out RaycastHit hit,
                    maxHeight + 0.25f, groundMask, QueryTriggerInteraction.Ignore))
            {
                quad.enabled = false;
                return;
            }
            quad.enabled = true;
            float footHeight = Mathf.Max(0f, foot.position.y - hit.point.y);
            float t = Mathf.Clamp01(footHeight / maxHeight);
            float size = baseSize * (1f + t * 1.4f);
            float opacity = maxOpacity * (1f - t) * (1f - t);
            quad.transform.position = hit.point + hit.normal * 0.0025f;
            quad.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) *
                                      Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(size, size, 1f);
            mat.SetColor("_Color", new Color(0f, 0f, 0f, opacity));
        }

        private void OnDestroy()
        {
            if (matL) Destroy(matL);
            if (matR) Destroy(matR);
        }
    }
}
