using UnityEngine;

/// <summary>
/// Ensures the spectrum demo boots even if an empty/wrong scene is in Play Mode.
/// </summary>
public static class AutoStartSpectrumDemo
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Object.FindObjectOfType<SpectrumDemoBootstrap>() != null)
            return;

        Debug.Log("DropGlitch: no SpectrumDemoBootstrap in scene — creating one.");
        var go = new GameObject("SpectrumDemo");
        go.AddComponent<SpectrumDemoBootstrap>();
    }
}
