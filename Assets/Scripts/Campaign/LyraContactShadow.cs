using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Contact shadow projector for Lyra (PDF part 10). Projects a soft dark
    /// quad decal under each foot onto the ground to anchor the character
    /// visually where shadow maps leave gaps. Uses the foot contact info from
    /// LyraFootstepSystem. Pooled quads, no per-frame allocation. Blockout:
    /// simple radial-gradient decal; size/opacity scale with foot height.
    /// </summary>
    public sealed class LyraContactShadow : MonoBehaviour
    {
        public float maxHeight = 0.85f;
        public float baseSize = 0.34f;
        public float maxOpacity = 0.68f;
        public LayerMask groundMask = 1;

        private Transform footL, footR;
        private MeshRenderer quadL, quadR;

        private void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("Foot.Left")) footL = t;
                if (t.name.EndsWith("Foot.Right")) footR = t;
            }
            quadL = CreateQuad("ContactShadow_L");
            quadR = CreateQuad("ContactShadow_R");
        }

        private MeshRenderer CreateQuad(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad");
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Unlit/Transparent"));
            mat.SetColor("_Color", new Color(0, 0, 0, maxOpacity));
            // Radial gradient via a generated texture would be ideal; blockout
            // uses flat transparent black quad scaled by foot height.
            mr.material = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        private void LateUpdate()
        {
            UpdateQuad(footL, quadL);
            UpdateQuad(footR, quadR);
        }

        private void UpdateQuad(Transform foot, MeshRenderer quad)
        {
            if (!foot || !quad) return;
            Ray ray = new Ray(foot.position + Vector3.up * 0.1f, Vector3.down);
            bool hit = Physics.Raycast(ray, out RaycastHit h, maxHeight + 0.2f, groundMask);
            if (!hit)
            {
                quad.enabled = false;
                return;
            }
            quad.enabled = true;
            float footHeight = Mathf.Max(0f, foot.position.y - h.point.y);
            float t = Mathf.Clamp01(footHeight / maxHeight);
            float size = baseSize * (1f + t * 1.5f);       // wider when lifted
            float opacity = maxOpacity * (1f - t);          // fainter when lifted
            quad.transform.position = h.point + Vector3.up * 0.002f;
            quad.transform.rotation = Quaternion.LookRotation(h.normal, Vector3.up) * Quaternion.Euler(90, 0, 0);
            quad.transform.localScale = Vector3.one * size;
            quad.material.SetColor("_Color", new Color(0, 0, 0, opacity));
        }

        private void OnDestroy()
        {
            if (quadL) Destroy(quadL.material);
            if (quadR) Destroy(quadR.material);
        }
    }
}
