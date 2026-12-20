using UnityEditor;
using UnityEngine;
namespace Aetherfall.Editor {
    public static class LyraListMats {
        [MenuItem("Aetherfall/Lyra/List MPFB materials")]
        public static void List() {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab");
            if (!p) { Debug.LogError("prefab missing"); EditorApplication.Exit(1); return; }
            foreach (var sm in p.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                foreach (var m in sm.sharedMaterials)
                    Debug.Log("PREFABMAT: " + (m ? m.name + " shader=" + (m.shader ? m.shader.name : "None") : "None") + " on " + sm.name);
            }
            EditorApplication.Exit(0);
        }
    }
}
