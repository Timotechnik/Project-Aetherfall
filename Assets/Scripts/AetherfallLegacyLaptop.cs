using UnityEngine;

// Opt-in via -aetherfall-legacy. No campaign, collision or save changes.
internal static class AetherfallLegacyLaptop
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Configure()
    {
        if (Application.isMobilePlatform || Application.isEditor ||
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-aetherfall-legacy") < 0)
            return;

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 30;
        QualitySettings.antiAliasing = 0;
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.pixelLightCount = 1;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
        QualitySettings.lodBias = 0.7f;
        QualitySettings.realtimeReflectionProbes = false;
        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        Debug.Log("Aetherfall legacy laptop profile: 720p, 30 FPS target, no realtime shadows. Performance not certified.");
    }
}
