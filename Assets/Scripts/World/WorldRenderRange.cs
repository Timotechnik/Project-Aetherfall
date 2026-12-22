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
        private readonly List<MeshRenderer> atlasChanged = new List<MeshRenderer>();
        private bool renderingAtlas;
        internal static bool LegacyMode { get; } = System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-aetherfall-legacy")>=0;
        internal static float DetailRadius => LegacyMode?280f:400f;
        internal static float SettlementRadius => LegacyMode?620f:900f;
        internal int RegisteredGroups => groups.Count;
        internal int VisibleGroups { get; private set; }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            foreach(var group in groups)
                for(int i=0;i<group.Renderers.Length;i++)
                    if(group.Renderers[i])
                    {
                        group.Renderers[i].forceRenderingOff=false;
                        group.Renderers[i].shadowCastingMode=group.ShadowModes[i];
                    }
            groups.Clear();
            if (Instance == this) Instance = null;
        }

        internal void Register(Transform root, float radius = 0f)
        {
            if(!root)return;
            foreach(var group in groups)if(group.Root==root)return;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) return;
            // Inactive renderers may report empty world bounds. Transform their mesh bounds explicitly.
            Bounds MeshBounds(MeshRenderer renderer)
            {
                var filter=renderer.GetComponent<MeshFilter>();
                if(!filter||!filter.sharedMesh)return renderer.bounds;
                var local=filter.sharedMesh.bounds;
                var matrix=renderer.localToWorldMatrix;
                Vector3 e=local.extents;
                Vector3 x=matrix.MultiplyVector(new Vector3(e.x,0,0));
                Vector3 y=matrix.MultiplyVector(new Vector3(0,e.y,0));
                Vector3 z=matrix.MultiplyVector(new Vector3(0,0,e.z));
                Vector3 ext=new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z));
                return new Bounds(matrix.MultiplyPoint3x4(local.center),ext*2f);
            }
            Bounds bounds = MeshBounds(renderers[0]);
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(MeshBounds(renderers[i]));
            var modes = new UnityEngine.Rendering.ShadowCastingMode[renderers.Length];
            for(int i=0;i<renderers.Length;i++) modes[i]=renderers[i].shadowCastingMode;
            groups.Add(new Group { Root = root, Bounds = bounds, Renderers = renderers, Visible = true, Radius = radius, ShadowModes=modes });
        }

        internal void Unregister(Transform root)
        {
            for(int index=groups.Count-1;index>=0;index--)
            {
                Group group=groups[index];
                if(group.Root!=root)continue;
                for(int i=0;i<group.Renderers.Length;i++)
                {
                    if(!group.Renderers[i])continue;
                    group.Renderers[i].forceRenderingOff=false;
                    group.Renderers[i].shadowCastingMode=group.ShadowModes[i];
                }
                groups.RemoveAt(index);
            }
        }

        internal void RenderAtlas(Camera camera)
        {
            if(!camera||renderingAtlas)return;
            renderingAtlas=true;
            atlasChanged.Clear();
            try
            {
                foreach(var group in groups)
                    foreach(var renderer in group.Renderers)
                        if(renderer&&renderer.forceRenderingOff)
                        {
                            atlasChanged.Add(renderer);
                            renderer.forceRenderingOff=false;
                        }
                camera.Render();
            }
            finally
            {
                foreach(var renderer in atlasChanged)
                    if(renderer)renderer.forceRenderingOff=true;
                atlasChanged.Clear();
                renderingAtlas=false;
            }
        }

#if UNITY_EDITOR
        // For moved inspection cameras apply the normal gameplay distance and
        // shadow policy, then restore the player's exact renderer state.
        internal void RenderInspection(Camera camera)
        {
            if(!camera)throw new System.ArgumentNullException(nameof(camera));
            var changed=new List<(MeshRenderer renderer,bool off,UnityEngine.Rendering.ShadowCastingMode shadow)>();
            try
            {
                Vector3 eye=camera.transform.position;
                float radius=LegacyMode?420f:1050f,shadowRadius=LegacyMode?75f:160f;
                var frustum=GeometryUtility.CalculateFrustumPlanes(camera);
                foreach(var group in groups)
                {
                    if(!group.Root)continue;
                    float limit=group.Radius>0f?Mathf.Min(radius,group.Radius):radius;
                    float d=group.Bounds.SqrDistance(eye);
                    // Nearby off-screen objects may still cast visible shadows.
                    bool visible=d<=limit*limit&&(d<=shadowRadius*shadowRadius||GeometryUtility.TestPlanesAABB(frustum,group.Bounds));
                    for(int i=0;i<group.Renderers.Length;i++)
                    {
                        var renderer=group.Renderers[i];if(!renderer)continue;
                        changed.Add((renderer,renderer.forceRenderingOff,renderer.shadowCastingMode));
                        renderer.forceRenderingOff=!visible;
                        renderer.shadowCastingMode=visible&&d<=shadowRadius*shadowRadius?
                            group.ShadowModes[i]:UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                camera.Render();
            }
            finally
            {
                for(int i=changed.Count-1;i>=0;i--)
                {
                    var item=changed[i];if(!item.renderer)continue;
                    item.renderer.forceRenderingOff=item.off;item.renderer.shadowCastingMode=item.shadow;
                }
            }
        }
#endif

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
