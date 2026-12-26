using UnityEditor;

namespace Aetherfall.Editor
{
    public static class LyraMpfbBundle
    {
        [MenuItem("Aetherfall/Lyra/Bundle: rebuild+fix+capture")]
        public static void Run()
        {
            LyraPipelineAcceptance.Run();
        }
    }
}
