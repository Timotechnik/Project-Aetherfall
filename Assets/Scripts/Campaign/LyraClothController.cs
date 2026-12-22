using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Position-based cloth solver for Lyra's jacket hem and loose fabric
    /// (PDF part 3). Verlet nodes with parent-distance constraints, gravity,
    /// wind, damping and a capsule collision proxy around the torso. Pinned
    /// rows follow the character; free nodes keep their chain length.
    /// Does not affect gameplay colliders.
    /// </summary>
    public sealed class LyraClothController : MonoBehaviour
    {
        [Range(0f, 1f)] public float damping = 0.2f;
        public float gravity = -9.81f;
        public float windStrength = 1f;
        public int iterations = 4;
        public float collisionRadius = 0.18f;
        public float maxStretch = 1.1f;

        private Transform[] clothBones;
        private float[] restDist;
        private bool[] isPinned;
        private Vector3[] prevPos;
        private Vector3[] restLocal;
        private float accumulator;
        private const float FixedDt = 1f / 60f;
        private Transform hips;
        private Vector3 lastHipsPos;
        private Vector3 hipsVelocity;

        private void Awake()
        {
            hips = FindBone("Hips");
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("Hem") || t.name.Contains("Cloth") || t.name.Contains("JacketTail"))
                    list.Add(t);
            clothBones = list.ToArray();
            prevPos = new Vector3[clothBones.Length];
            restLocal = new Vector3[clothBones.Length];
            restDist = new float[clothBones.Length];
            isPinned = new bool[clothBones.Length];
            for (int i = 0; i < clothBones.Length; i++)
            {
                var b = clothBones[i];
                prevPos[i] = b.position;
                restLocal[i] = b.localPosition;
                isPinned[i] = b.parent != null && (b.parent.name == "Hips" || b.parent.name == "Spine");
                restDist[i] = b.parent ? Vector3.Distance(b.position, b.parent.position) : 0f;
            }
            if (hips) lastHipsPos = hips.position;
            Shader.SetGlobalFloat("_LyraClothSwayScale", 1f);
            Shader.SetGlobalVector("_LyraWindDir", new Vector4(0.7f, 0f, 0.3f, 0f));
            Shader.SetGlobalFloat("_LyraWindStrength", 0.5f);
        }

        private void LateUpdate()
        {
            if (clothBones == null || clothBones.Length == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (hips)
            {
                hipsVelocity = (hips.position - lastHipsPos) / Mathf.Max(dt, 1e-4f);
                lastHipsPos = hips.position;
            }
            accumulator += dt;
            int guard = 0;
            while (accumulator >= FixedDt && guard++ < 6)
            {
                Solve(FixedDt);
                accumulator -= FixedDt;
            }
        }

        private void Solve(float dt)
        {
            Vector3 wind = ReadWind();
            Vector3 inertia = Vector3.ClampMagnitude(-hipsVelocity / Mathf.Max(dt, 1e-4f), 30f) * 0.015f;
            Shader.SetGlobalVector("_LyraClothInertia", new Vector4(inertia.x, inertia.y, inertia.z, 0f));
            Vector3 center = hips ? hips.position + Vector3.up * 0.3f : transform.position + Vector3.up;
            for (int i = 0; i < clothBones.Length; i++)
            {
                var b = clothBones[i];
                if (!b) continue;
                if (isPinned[i])
                {
                    b.localPosition = restLocal[i];
                    prevPos[i] = b.position;
                    continue;
                }
                Vector3 pos = b.position;
                Vector3 vel = (pos - prevPos[i]) * (1f - damping);
                prevPos[i] = pos;
                Vector3 next = pos + vel + (Vector3.up * gravity + wind * windStrength + inertia) * dt * dt;
                Vector3 toNode = next - center;
                float dist = toNode.magnitude;
                if (dist < collisionRadius && dist > 1e-4f)
                    next = center + toNode / dist * collisionRadius;
                b.position = next;
            }
            for (int it = 0; it < iterations; it++)
            {
                for (int i = 0; i < clothBones.Length; i++)
                {
                    var b = clothBones[i];
                    if (!b || isPinned[i] || b.parent == null) continue;
                    float target = Mathf.Min(restDist[i] * maxStretch, Mathf.Max(restDist[i] * 0.85f,
                        Vector3.Distance(b.position, b.parent.position)));
                    Vector3 dir = b.position - b.parent.position;
                    if (dir.sqrMagnitude < 1e-8f) continue;
                    b.position = b.parent.position + dir.normalized * target;
                }
            }
        }

        private Vector3 ReadWind()
        {
            Vector4 w = Shader.GetGlobalVector("_AetherfallWind");
            if (w.z > 0.001f) return new Vector3(w.x, 0f, w.y).normalized * w.z * 1.5f;
            return new Vector3(0.1f, 0f, 0.04f);
        }

        private Transform FindBone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.EndsWith("." + name)) return t;
            return null;
        }
    }
}
