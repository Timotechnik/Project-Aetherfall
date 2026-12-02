using Aetherfall.Audio;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Aetherfall.Editor
{
    public sealed class RequireVoiceAssets : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report)
        {
            // Applies to manual editor exports as well as CI; never silently ship a text-only game.
            DialogueVoice.ValidatePackagedVoices();
        }
    }
}
