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
        string[] many = PickMediaFiles();
        return many != null && many.Length > 0 ? many[0] : null;
    }

    public static string PickImageFile()
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        return RunMac(
            "try\n" +
            "POSIX path of (choose file of type {\"jpg\", \"jpeg\", \"png\", \"gif\", \"webp\"} with prompt \"" + UiText.T("pick_image") + "\")\n" +
            "on error\n" +
            "return \"\"\n" +
            "end try");
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        return PickWindowsDialog(false, "Image|*.jpg;*.jpeg;*.png;*.gif;*.webp", "", null, false, UiText.T("pick_image"));
#else
        UnityEngine.Debug.LogWarning("Native file picker not supported on this platform.");
        return null;
#endif
    }

    public static string[] PickMediaFiles()
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        return SplitLines(PickMacMedia());
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        return SplitLines(PickWindowsMedia());
#else
        UnityEngine.Debug.LogWarning("Native file picker not supported on this platform.");
        return null;
#endif
    }

    public static string[] PickFontFiles()
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        return SplitLines(PickMacFonts());
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        return SplitLines(PickWindowsDialog(false, "Font|*.ttf;*.otf;*.ttc;*.otc", "", null, true, UiText.T("font_pick")));
#else
        UnityEngine.Debug.LogWarning("Native file picker not supported on this platform.");
        return null;
#endif
    }

    public static string PickOpenProject()
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        return RunMac(
            "try\n" +
            "POSIX path of (choose file with prompt \"" + UiText.T("open_project") + "\")\n" +
            "on error\n" +
            "return \"\"\n" +
            "end try");
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        return PickWindowsDialog(false, "DropGlitch|*.dropglitch|JSON|*.json|All|*.*", "", null, false, UiText.T("open_project"));
#else
        return null;
#endif
    }

    public static string PickSaveProject(string directory, string fileName)
    {
        if (string.IsNullOrEmpty(fileName))
            fileName = UiText.T("default_project");
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        string picked = RunMac(
            "try\n" +
            "POSIX path of (choose file name with prompt \"" + UiText.T("save_project") + "\" default name \"" + fileName.Replace("\"", "") + "\")\n" +
            "on error\n" +
            "return \"\"\n" +
            "end try");
        return EnsureProjectExtension(picked);
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        return EnsureProjectExtension(PickWindowsDialog(true, "DropGlitch|*.dropglitch", fileName, directory, false, UiText.T("save_project")));
#else
        return null;
#endif
    }

    public static string EnsureProjectExtension(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        path = path.Trim();
        if (path.EndsWith(".dropglitch", StringComparison.OrdinalIgnoreCase))
            return path;
        return path + ".dropglitch";
    }

    static string PickMacFonts()
    {
        return RunMac(
            "try\n" +
            "set picks to choose file of type {\"ttf\", \"otf\", \"ttc\", \"otc\"} with prompt \"" + UiText.T("font_pick") + "\" with multiple selections allowed\n" +
            "set out to \"\"\n" +
            "repeat with f in picks\n" +
            "set out to out & POSIX path of f & linefeed\n" +
            "end repeat\n" +
            "return out\n" +
            "on error\n" +
            "return \"\"\n" +
            "end try");
    }

    static string PickMacMedia()
    {
        return RunMac(
            "try\n" +
            "set picks to choose file with prompt \"" + UiText.T("add_gallery") + "\" with multiple selections allowed\n" +
            "set out to \"\"\n" +
            "repeat with f in picks\n" +
            "set out to out & POSIX path of f & linefeed\n" +
            "end repeat\n" +
            "return out\n" +
            "on error\n" +
            "return \"\"\n" +
            "end try");
    }

    static string RunMac(string script)
    {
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
                return string.IsNullOrEmpty(output) ? null : output;
            }
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("File picker failed: " + e.Message);
            return null;
        }
    }

    static string PickWindowsMedia()
    {
        return PickWindowsDialog(false, "Media|*.jpg;*.jpeg;*.png;*.gif;*.webp;*.mp4;*.mov;*.webm;*.m4v|All|*.*", "", null, true, UiText.T("add_gallery"));
    }

    static string PickWindowsDialog(bool save, string filter, string fileName, string directory = null, bool multi = false, string title = null)
    {
        string kind = save ? "SaveFileDialog" : "OpenFileDialog";
        string ps =
            "Add-Type -AssemblyName System.Windows.Forms; " +
            "$d = New-Object System.Windows.Forms." + kind + "; " +
            "$d.Filter = '" + filter.Replace("'", "''") + "'; ";
        if (!string.IsNullOrEmpty(title))
            ps += "$d.Title = '" + title.Replace("'", "''") + "'; ";
        if (!string.IsNullOrEmpty(fileName))
            ps += "$d.FileName = '" + fileName.Replace("'", "''") + "'; ";
        if (!string.IsNullOrEmpty(directory))
            ps += "$d.InitialDirectory = '" + directory.Replace("'", "''") + "'; ";
        if (!save && multi)
            ps += "$d.Multiselect = $true; ";
        ps += "if ($d.ShowDialog() -eq 'OK') { " + (save || !multi ? "$d.FileName" : "$d.FileNames") + " }";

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

    static string[] SplitLines(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        string[] parts = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? null : parts;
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
