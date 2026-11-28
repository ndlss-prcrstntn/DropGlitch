using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

/// <summary>
/// Runtime file picker via osascript (macOS) or PowerShell (Windows).
/// </summary>
public static class NativeFilePicker
{
    public static string PickMediaFile()
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        return PickMac();
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        return PickWindows();
#else
        UnityEngine.Debug.LogWarning("Native file picker not supported on this platform.");
        return null;
#endif
    }

    static string PickMac()
    {
        string script =
            "try\n" +
            "POSIX path of (choose file with prompt \"Выбери медиафайл\" of type " +
            "{\"public.image\", \"public.movie\", \"public.jpeg\", \"public.png\", \"public.mpeg-4\"})\n" +
            "on error\n" +
            "return \"\"\n" +
            "end try";

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "/usr/bin/osascript",
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (var p = Process.Start(psi))
            {
                p.StandardInput.Write(script);
                p.StandardInput.Close();
                string output = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit(60000);
                if (string.IsNullOrEmpty(output))
                    return null;
                return output;
            }
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("File picker failed: " + e.Message);
            return null;
        }
    }

    static string PickWindows()
    {
        string ps =
            "Add-Type -AssemblyName System.Windows.Forms; " +
            "$d = New-Object System.Windows.Forms.OpenFileDialog; " +
            "$d.Filter = 'Media|*.jpg;*.jpeg;*.png;*.gif;*.mp4;*.mov;*.webm|All|*.*'; " +
            "if ($d.ShowDialog() -eq 'OK') { $d.FileName }";

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell",
                Arguments = "-NoProfile -STA -Command " + Quote(ps),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (var p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit(60000);
                return string.IsNullOrEmpty(output) ? null : output;
            }
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("File picker failed: " + e.Message);
            return null;
        }
    }

    static string Quote(string s)
    {
        return "\"" + s.Replace("\"", "\\\"") + "\"";
    }

    public static void EnsureMediaFolder(string folder)
    {
        if (!Directory.Exists(folder))
            Directory.CreateDirectory(folder);
    }
}
