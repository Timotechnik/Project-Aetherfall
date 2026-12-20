using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Simplified position-based hair solver (PDF part 2) for Lyra's hair
    /// bone chains. Verlet integration with fixed timestep, damping, gravity,
    /// wind from the existing weather adapter, and root anchoring. Operates
    /// on bones whose names contain "Hair". Blockout-level; production needs
    /// guide-curve binding and collision proxies.
    /// </summary>
    public sealed class LyraHairPhysics : MonoBehaviour
    {
        [Range(0f, 1f)] public float damping = 0.14f;
        public float gravity = -9.81f;
        public float windStrength = 1f;
        public int iterations = 3;

        private Transform[] hairBones;
        private Vector3[] prevPos;
        private Vector3[] restLocal;
        private float accumulator;
        private const float FixedDt = 1f / 60f;

        private void Awake()
        {
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("Hair") && t.parent != null && t.parent.name.Contains("Head") == false)
                    list.Add(t);
            // Also include bones directly under Head that look like hair chains.
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Hair") && !list.Contains(t)) list.Add(t);
            hairBones = list.ToArray();
            prevPos = new Vector3[hairBones.Length];
            restLocal = new Vector3[hairBones.Length];
            for (int i = 0; i < hairBones.Length; i++)
            {
                prevPos[i] = hairBones[i].position;
                restLocal[i] = hairBones[i].localPosition;
            }
        }

        private void LateUpdate()
        {
            if (hairBones == null || hairBones.Length == 0) return;
            accumulator += Time.deltaTime;
            while (accumulator >= FixedDt)
            {
                Solve(FixedDt);
                accumulator -= FixedDt;
            }
        }

        private void Solve(float dt)
        {
            Vector3 wind = ReadWind();
            for (int i = 0; i < hairBones.Length; i++)
            {
                var b = hairBones[i];
                if (!b) continue;
                Vector3 pos = b.position;
                Vector3 vel = (pos - prevPos[i]) * (1f - damping);
                prevPos[i] = pos;
                Vector3 acc = Vector3.up * gravity + wind * windStrength;
                Vector3 next = pos + vel + acc * dt * dt;
                b.position = next;
            }
            // Constraint iterations: keep roots anchored (bones parented to Head
            // are not moved; only free chain bones simulate).
            for (int it = 0; it < iterations; it++)
            {
                for (int i = 0; i < hairBones.Length; i++)
                {
                    var b = hairBones[i];
                    if (!b || b.parent == null) continue;
                    // Anchor: if parent is Head/Neck, reset to rest local position.
                    if (b.parent.name == "Head" || b.parent.name == "Neck")
                    {
                        b.localPosition = restLocal[i];
                        prevPos[i] = b.position;
                    }
                }
            }
        }

        private Vector3 ReadWind()
        {
            // Read existing weather wind if available via Shader global
            // _AetherfallWind (x/z dir, z strength) set by DynamicWeatherAndZones.
            Vector4 w = Shader.GetGlobalVector("_AetherfallWind");
            if (w.z > 0.001f)
                return new Vector3(w.x, 0f, w.y).normalized * w.z * 2f;
            return Vector3.zero;
        }
    }
}
