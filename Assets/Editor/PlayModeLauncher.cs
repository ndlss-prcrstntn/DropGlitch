using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlayModeLauncher
{
    const string DemoScene = "Assets/Scenes/SpectrumDemo.unity";

    public static void EnterPlayMode()
    {
        if (EditorApplication.isPlaying)
            return;

        if (EditorSceneManager.GetActiveScene().path != DemoScene)
            EditorSceneManager.OpenScene(DemoScene);

        EditorApplication.delayCall += () =>
        {
            EditorApplication.isPlaying = true;
            Debug.Log("DropGlitch: entered Play Mode (SpectrumDemo).");
        };
    }
}
