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
            internal UnityEngine.Rendering.ShadowCastingMode[] ShadowModes;
            internal bool ShadowsVisible = true;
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
            if(!root)return;
            foreach(var group in groups)if(group.Root==root)return;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            var modes = new UnityEngine.Rendering.ShadowCastingMode[renderers.Length];
            for(int i=0;i<renderers.Length;i++) modes[i]=renderers[i].shadowCastingMode;
            groups.Add(new Group { Root = root, Bounds = bounds, Renderers = renderers, Visible = true, Radius = radius, ShadowModes=modes });
        }

        internal void RenderAtlas(Camera camera)
        {
            if(!camera)return;
            var changed=new List<MeshRenderer>();
            try
            {
                foreach(var group in groups)
                    foreach(var renderer in group.Renderers)
                        if(renderer&&renderer.forceRenderingOff)
                        {
                            changed.Add(renderer);
                            renderer.forceRenderingOff=false;
                        }
                camera.Render();
            }
            finally
            {
                foreach(var renderer in changed)
                    if(renderer)renderer.forceRenderingOff=true;
            }
        }

        private void LateUpdate()
        {
            var player = PlayerController.Instance;
            if (!player || !player.playerCamera || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.24f;
            Vector3 eye = player.playerCamera.transform.position;
            float radius = LegacyMode ? 420f : 1050f;
            VisibleGroups = 0;
            for(int index=groups.Count-1;index>=0;index--)
            {
                Group group=groups[index];
                if (!group.Root) { groups.RemoveAt(index); continue; }
                float groupRadius=group.Radius>0f?Mathf.Min(radius,group.Radius):radius;
                float limit = group.Visible ? groupRadius + 65f : groupRadius;
                float distanceSquared=group.Bounds.SqrDistance(eye);
                bool visible = distanceSquared <= limit * limit;
                if (visible != group.Visible)
                {
                    group.Visible = visible;
                    foreach (MeshRenderer renderer in group.Renderers)
                        if (renderer) renderer.forceRenderingOff = !visible;
                }
                float shadowRadius=LegacyMode?75f:160f;
                if(group.ShadowsVisible)shadowRadius+=20f;
                bool shadows=visible && distanceSquared<=shadowRadius*shadowRadius;
                if(shadows!=group.ShadowsVisible)
                {
                    group.ShadowsVisible=shadows;
                    for(int i=0;i<group.Renderers.Length;i++)
                        if(group.Renderers[i])group.Renderers[i].shadowCastingMode=shadows?group.ShadowModes[i]:UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                if (visible) VisibleGroups++;
            }
        }
    }
}