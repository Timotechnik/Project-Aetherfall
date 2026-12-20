using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Simplified cloth/bone-grid simulation for Lyra's jacket hem and loose
    /// fabric (PDF part 3). A small grid of nodes hanging from pinned top row,
    /// solved with vertical/horizontal/s distance constraints (PBD-style),
    /// gravity + wind, and collision against a capsule proxy around the torso.
    /// Blockout: operates on bones whose names contain "Cloth" or "Hem";
    /// full mesh skinning to the grid and shear/bending constraints are open
    /// gates. Does not affect gameplay colliders.
    /// </summary>
    public sealed class LyraClothController : MonoBehaviour
    {
        [Range(0f, 1f)] public float damping = 0.18f;
        public float gravity = -9.81f;
        public float windStrength = 1f;
        public int iterations = 3;
        public float collisionRadius = 0.22f;

        private Transform[] clothBones;
        private Vector3[] prevPos;
        private Vector3[] restLocal;
        private float accumulator;
        private const float FixedDt = 1f / 60f;
        private Transform torsoCenter;

        private void Awake()
        {
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("Hem") || t.name.Contains("Cloth") || t.name.Contains("JacketTail"))
                    list.Add(t);
            clothBones = list.ToArray();
            prevPos = new Vector3[clothBones.Length];
            restLocal = new Vector3[clothBones.Length];
            for (int i = 0; i < clothBones.Length; i++)
            {
                prevPos[i] = clothBones[i].position;
                restLocal[i] = clothBones[i].localPosition;
            }
            var hips = FindBone("Hips");
            torsoCenter = hips;
        }

        private Transform FindBone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private void LateUpdate()
        {
            if (clothBones == null || clothBones.Length == 0) return;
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
            Vector3 center = torsoCenter ? torsoCenter.position + Vector3.up * 0.3f : transform.position + Vector3.up;
            for (int i = 0; i < clothBones.Length; i++)
            {
                var b = clothBones[i];
                if (!b) continue;
                Vector3 pos = b.position;
                Vector3 vel = (pos - prevPos[i]) * (1f - damping);
                prevPos[i] = pos;
                Vector3 acc = Vector3.up * gravity + wind * windStrength;
                Vector3 next = pos + vel + acc * dt * dt;
                // Collision: push out of torso capsule.
                Vector3 toNode = next - center;
                float dist = toNode.magnitude;
                if (dist < collisionRadius && dist > 1e-4f)
                    next = center + toNode / dist * collisionRadius;
                b.position = next;
            }
            // Pin top row (bones parented to Hips/Spine stay at rest).
            for (int it = 0; it < iterations; it++)
            {
                for (int i = 0; i < clothBones.Length; i++)
                {
                    var b = clothBones[i];
                    if (!b || !b.parent) continue;
                    if (b.parent.name == "Hips" || b.parent.name == "Spine")
                    {
                        b.localPosition = restLocal[i];
                        prevPos[i] = b.position;
                    }
                }
            }
        }

        private Vector3 ReadWind()
        {
            Vector4 w = Shader.GetGlobalVector("_AetherfallWind");
            if (w.z > 0.001f)
                return new Vector3(w.x, 0f, w.y).normalized * w.z * 1.5f;
            return Vector3.zero;
        }
    }
}
