using System.Collections.Generic;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.World
{
    internal sealed class WorldRenderRange : MonoBehaviour
    {
        private sealed class Group
        {
            internal Transform Root;
            internal Bounds Bounds;
            internal MeshRenderer[] Renderers;
            internal bool Visible;
            internal float Radius;
        }

        internal static WorldRenderRange Instance { get; private set; }
        private readonly List<Group> groups = new List<Group>();
        private float nextCheck;
        internal static bool LegacyMode { get; } = System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-aetherfall-legacy")>=0;
        internal static float DetailRadius => LegacyMode?280f:400f;
        internal int RegisteredGroups => groups.Count;
        internal int VisibleGroups { get; private set; }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        internal void Register(Transform root, float radius = 0f)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            groups.Add(new Group { Root = root, Bounds = bounds, Renderers = renderers, Visible = true, Radius = radius });
        }

        private void LateUpdate()
        {
            var player = PlayerController.Instance;
            if (!player || !player.playerCamera || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.24f;
            Vector3 eye = player.playerCamera.transform.position;
            float radius = LegacyMode ? 420f : Application.isMobilePlatform ? 670f : 1050f;
            VisibleGroups = 0;
            foreach (Group group in groups)
            {
                if (!group.Root) continue;
                float groupRadius=group.Radius>0f?Mathf.Min(radius,group.Radius):radius;
                float limit = group.Visible ? groupRadius + 65f : groupRadius;
                bool visible = group.Bounds.SqrDistance(eye) <= limit * limit;
                if (visible != group.Visible)
                {
                    group.Visible = visible;
                    foreach (MeshRenderer renderer in group.Renderers)
                        if (renderer) renderer.forceRenderingOff = !visible;
                }
                if (visible) VisibleGroups++;
            }
        }
    }
}
