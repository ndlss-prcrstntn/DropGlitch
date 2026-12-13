using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Last setup: layers, intervals, cuts, view, and the open file.
/// </summary>
[Serializable]
public class DropGlitchSession
{
    public const int Current = 5;
    public int version = Current;
    public string projectPath;
    public string mediaPath;
    public float zoom = 1f;
    public float orbitYaw;
    public float orbitPitch;
    public bool cutWhite;
    public bool cutBlack;
    public bool whitePaper;
    public float cutThreshold = 0.77f;
    public int nextLayerId = 1;
    public int nextObjectId = 1;
    public EffectLayer[] layers = new EffectLayer[0];
    public VisualObject[] objects = new VisualObject[0];
    public AudioBandBinding[] bands = new AudioBandBinding[0];

    public static string FilePath => Path.Combine(Application.persistentDataPath, "session.json");

    public static DropGlitchSession TryRead()
    {
        try
        {
            string path = FilePath;
            if (!File.Exists(path))
                return null;
            var session = JsonUtility.FromJson<DropGlitchSession>(File.ReadAllText(path));
            if (session == null || session.version < 1)
                return null;
            return session;
        }
        catch (Exception e)
        {
            Debug.LogWarning("DropGlitch: не удалось прочитать сохранение. " + e.Message);
            return null;
        }
    }

    public void Write()
    {
        try
        {
            string path = FilePath;
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);
            File.WriteAllText(path, JsonUtility.ToJson(this, true));
        }
        catch (Exception e)
        {
            Debug.LogWarning("DropGlitch: не удалось записать сохранение. " + e.Message);
        }
    }
}
