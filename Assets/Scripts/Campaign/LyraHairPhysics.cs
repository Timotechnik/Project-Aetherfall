using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Position-based hair solver for Lyra's hair bone chains. Verlet
    /// integration with head-motion inertia, gravity, wind from the existing
    /// weather adapter, damping, root anchoring and parent-distance
    /// constraints so chains stay attached while tips follow the head.
    /// </summary>
    public sealed class LyraHairPhysics : MonoBehaviour
    {
        [Range(0f, 1f)] public float damping = 0.16f;
        public float gravity = -9.81f;
        public float windStrength = 1f;
        public int iterations = 4;
        public float maxStretch = 1.08f;

        private Transform[] hairBones;
        private float[] restDist;
        private Vector3[] prevPos;
        private Vector3[] restLocal;
        private bool[] isRoot;
        private float accumulator;
        private Transform head;
        private Vector3 lastHeadPos;
        private Vector3 headVelocity;
        private const float FixedDt = 1f / 60f;

        private void Awake()
        {
            head = Find("Head");
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Hair") && !list.Contains(t)) list.Add(t);
            hairBones = list.ToArray();
            prevPos = new Vector3[hairBones.Length];
            restLocal = new Vector3[hairBones.Length];
            restDist = new float[hairBones.Length];
            isRoot = new bool[hairBones.Length];
            for (int i = 0; i < hairBones.Length; i++)
            {
                var b = hairBones[i];
                prevPos[i] = b.position;
                restLocal[i] = b.localPosition;
                isRoot[i] = b.parent != null && (b.parent.name == "Head" || b.parent.name == "Neck" || b.parent.name.Contains("Head"));
                restDist[i] = b.parent ? Vector3.Distance(b.position, b.parent.position) : 0f;
            }
            if (head) lastHeadPos = head.position;
            Shader.SetGlobalFloat("_LyraHairSwayScale", 1f);
            Shader.SetGlobalVector("_LyraWindDir", new Vector4(0.7f, 0f, 0.3f, 0f));
            Shader.SetGlobalFloat("_LyraWindStrength", 0.5f);
        }

        private void LateUpdate()
        {
            if (hairBones == null || hairBones.Length == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (head)
            {
                Vector3 hp = head.position;
                headVelocity = (hp - lastHeadPos) / Mathf.Max(dt, 1e-4f);
                lastHeadPos = hp;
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
            Vector3 inertia = Vector3.ClampMagnitude(-headVelocity / Mathf.Max(dt, 1e-4f), 40f) * 0.02f;
            Shader.SetGlobalVector("_LyraHairInertia", new Vector4(inertia.x, inertia.y, inertia.z, 0f));
            for (int i = 0; i < hairBones.Length; i++)
            {
                var b = hairBones[i];
                if (!b) continue;
                if (isRoot[i])
                {
                    b.localPosition = restLocal[i];
                    prevPos[i] = b.position;
                    continue;
                }
                Vector3 pos = b.position;
                Vector3 vel = (pos - prevPos[i]) * (1f - damping);
                prevPos[i] = pos;
                Vector3 acc = Vector3.up * gravity + wind * windStrength + inertia;
                b.position = pos + vel + acc * dt * dt;
            }
            for (int it = 0; it < iterations; it++)
            {
                for (int i = 0; i < hairBones.Length; i++)
                {
                    var b = hairBones[i];
                    if (!b || isRoot[i] || b.parent == null) continue;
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
            if (w.z > 0.001f) return new Vector3(w.x, 0f, w.y).normalized * w.z * 2f;
            return new Vector3(0.15f, 0f, 0.05f);
        }

        private Transform Find(string n)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == n || t.name.EndsWith("." + n)) return t;
            return null;
        }
    }
}
