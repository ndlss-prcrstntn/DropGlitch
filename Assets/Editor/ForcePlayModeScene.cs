using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Always start Play Mode from SpectrumDemo, even if another scene tab is open.
/// </summary>
[InitializeOnLoad]
public static class ForcePlayModeScene
{
    const string DemoScene = "Assets/Scenes/SpectrumDemo.unity";

    static ForcePlayModeScene()
    {
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoScene);
        if (scene != null)
            EditorSceneManager.playModeStartScene = scene;
    }

    [MenuItem("DropGlitch/Open Spectrum Demo Scene")]
    static void OpenDemoScene()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(DemoScene);
    }

    [MenuItem("DropGlitch/Play Spectrum Demo")]
    static void PlayDemo()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            EditorSceneManager.OpenScene(DemoScene);
            EditorApplication.isPlaying = true;
        }
    }
}
