using UnityEditor;
using UnityEngine;
namespace Aetherfall.Editor {
    public static class LyraListMats {
        [MenuItem("Aetherfall/Lyra/List MPFB materials")]
        public static void List() {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab");
            if (!p) { Debug.LogError("prefab missing"); EditorApplication.Exit(1); return; }
            foreach (var sm in p.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                foreach (var m in sm.sharedMaterials) {
                    if (!m) { Debug.Log("MAT: None on " + sm.name); continue; }
                    Color c = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.magenta;
                    float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : -1;
                    float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1;
                    Debug.Log($"MAT: {m.name} shader={m.shader.name} color=({c.r:F2},{c.g:F2},{c.b:F2}) gloss={gloss:F2} metal={metal:F2} on {sm.name}");
                }
            }
            EditorApplication.Exit(0);
        }
    }
}
