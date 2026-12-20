using UnityEditor;
using UnityEngine;
namespace Aetherfall.Editor {
    public static class LyraMpfbBundle {
        [MenuItem("Aetherfall/Lyra/Bundle: rebuild+fix+capture")]
        public static void Run() {
            LyraMpfbPrefabBuilder.Build();
            LyraMpfbMaterialFix.Fix();
            LyraMpfbComparisonCapture.Run();
        }
    }
}
