using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Bundled faces live in Resources/Type. Faces the player adds are copied
/// into the Fonts folder and show up on their own tab. An own id is "own:" plus the file name.
/// </summary>
public static class TypeShelf
{
    public const string OwnPrefix = "own:";

    static bool _ready;
    static Font[] _fonts = new Font[0];
    static bool _ownReady;
    static OwnFace[] _own = new OwnFace[0];
    static readonly Dictionary<string, Texture2D> Marks = new Dictionary<string, Texture2D>();
    static readonly HashSet<string> MarkMiss = new HashSet<string>();

    sealed class OwnFace
    {
        public string id;
        public string file;
        public string title;
    }

    public static int Count
    {
        get
        {
            Ensure();
            return _fonts.Length;
        }
    }

    public static int OwnCount
    {
        get
        {
            EnsureOwn();
            return _own.Length;
        }
    }

    public static void Ensure()
    {
        if (_ready && _fonts.Length > 0)
            return;
        Font[] found = Resources.LoadAll<Font>("Type");
        if (found == null || found.Length == 0)
        {
            _fonts = new Font[0];
            return;
        }
        Array.Sort(found, (a, b) => string.Compare(a != null ? a.name : "", b != null ? b.name : "", StringComparison.OrdinalIgnoreCase));
        int n = 0;
        for (int i = 0; i < found.Length; i++)
            if (found[i] != null)
                n++;
        _fonts = new Font[n];
        int w = 0;
        for (int i = 0; i < found.Length; i++)
            if (found[i] != null)
                _fonts[w++] = found[i];
        _ready = true;
    }

    public static bool IsOwn(string id)
    {
        return !string.IsNullOrEmpty(id) && id.StartsWith(OwnPrefix, StringComparison.Ordinal) && id.Length > OwnPrefix.Length;
    }

    public static string Id(int index)
    {
        Ensure();
        if (index < 0 || index >= _fonts.Length || _fonts[index] == null)
            return "";
        return _fonts[index].name;
    }

    public static Font Face(int index)
    {
        Ensure();
        if (index < 0 || index >= _fonts.Length)
            return null;
        return _fonts[index];
    }

    public static string OwnId(int index)
    {
        EnsureOwn();
        if (index < 0 || index >= _own.Length)
            return "";
        return _own[index].id;
    }

    public static string Title(string id)
    {
        if (IsOwn(id))
        {
            EnsureOwn();
            for (int i = 0; i < _own.Length; i++)
                if (_own[i].id == id)
                    return _own[i].title;
            return Path.GetFileNameWithoutExtension(id.Substring(OwnPrefix.Length));
        }
        Font font = Resolve(id);
        return font != null ? font.name : "";
    }

    public static Font Resolve(string id)
    {
        Ensure();
        if (!string.IsNullOrEmpty(id) && !IsOwn(id))
        {
            for (int i = 0; i < _fonts.Length; i++)
                if (_fonts[i] != null && _fonts[i].name == id)
                    return _fonts[i];
        }
        for (int i = 0; i < _fonts.Length; i++)
            if (_fonts[i] != null && _fonts[i].name == "Unbounded")
                return _fonts[i];
        if (_fonts.Length > 0)
            return _fonts[0];
        return UiText.Font;
    }

    public static string OwnPath(string id)
    {
        if (!IsOwn(id))
            return null;
        string name = id.Substring(OwnPrefix.Length);
        if (name != Path.GetFileName(name))
            return null;
        string path = Path.Combine(Folder(), name);
        return File.Exists(path) ? path : null;
    }

    public static Texture2D Mark(string id, Color ink)
    {
        string path = OwnPath(id);
        if (path == null)
            return null;
        string key = id + "\n" + (ink.r > 0.5f ? "w" : "k");
        if (Marks.TryGetValue(key, out Texture2D have))
            return have;
        if (MarkMiss.Contains(key))
            return null;
        string title = Title(id);
        if (string.IsNullOrWhiteSpace(title))
            title = "Abc";
        if (!TextRaster.BakeFile(path, null, title, ink, 72, 6, out Texture2D tex, out _, out _))
        {
            MarkMiss.Add(key);
            return null;
        }
        tex.name = "FontMark";
        tex.hideFlags = HideFlags.HideAndDontSave;
        Marks[key] = tex;
        return tex;
    }

    public static bool Install(string source, out string id)
    {
        id = null;
        if (string.IsNullOrEmpty(source) || !File.Exists(source) || !IsFontFile(source))
            return false;
        try
        {
            source = Path.GetFullPath(source);
        }
        catch (Exception)
        {
            return false;
        }
        string root = Path.GetFullPath(Folder());
        string rootPrefix = root.EndsWith(Path.DirectorySeparatorChar.ToString()) ? root : root + Path.DirectorySeparatorChar;
        if (source.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            id = OwnPrefix + Path.GetFileName(source);
            _ownReady = false;
            return true;
        }
        if (new FileInfo(source).Length < 100)
            return false;
        if (TextRaster.FamilyName(source) == null)
        {
            Debug.LogWarning("DropGlitch: не удалось прочитать шрифт. " + source);
            return false;
        }
        string dest = Path.Combine(root, Path.GetFileName(source));
        try
        {
            if (File.Exists(dest))
            {
                var srcInfo = new FileInfo(source);
                var dstInfo = new FileInfo(dest);
                if (srcInfo.Length == dstInfo.Length)
                {
                    id = OwnPrefix + Path.GetFileName(dest);
                    _ownReady = false;
                    return true;
                }
                string stem = Path.GetFileNameWithoutExtension(dest);
                string ext = Path.GetExtension(dest);
                int n = 2;
                do
                {
                    dest = Path.Combine(root, stem + " " + n + ext);
                    n++;
                }
                while (File.Exists(dest) && n < 1000);
            }
            File.Copy(source, dest);
            id = OwnPrefix + Path.GetFileName(dest);
            _ownReady = false;
            MarkMiss.Clear();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("DropGlitch: не удалось добавить шрифт. " + e.Message);
            return false;
        }
    }

    public static bool Remove(string id)
    {
        string path = OwnPath(id);
        if (path == null)
            return false;
        try
        {
            File.Delete(path);
        }
        catch (Exception e)
        {
            Debug.LogWarning("DropGlitch: не удалось убрать шрифт. " + e.Message);
            return false;
        }
        ForgetMarks(id);
        _ownReady = false;
        return true;
    }

    static void EnsureOwn()
    {
        if (_ownReady)
            return;
        _ownReady = true;
        string root = Folder();
        string[] files;
        try
        {
            files = Directory.GetFiles(root);
        }
        catch (Exception)
        {
            _own = new OwnFace[0];
            return;
        }
        var list = new List<OwnFace>();
        for (int i = 0; i < files.Length; i++)
        {
            if (!IsFontFile(files[i]))
                continue;
            string file = Path.GetFileName(files[i]);
            string title = null;
            try
            {
                title = TextRaster.FamilyName(files[i]);
            }
            catch (Exception)
            {
                title = null;
            }
            if (string.IsNullOrEmpty(title))
                title = Path.GetFileNameWithoutExtension(file);
            list.Add(new OwnFace { id = OwnPrefix + file, file = file, title = title });
        }
        list.Sort((a, b) => string.Compare(a.title, b.title, StringComparison.OrdinalIgnoreCase));
        _own = list.ToArray();
    }

    static string Folder()
    {
        string path = Path.Combine(Application.persistentDataPath, "Fonts");
        if (!Directory.Exists(path))
            Directory.CreateDirectory(path);
        return path;
    }

    static bool IsFontFile(string path)
    {
        string ext = Path.GetExtension(path);
        return ext.Equals(".ttf", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".otf", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".ttc", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".otc", StringComparison.OrdinalIgnoreCase);
    }

    static void ForgetMarks(string id)
    {
        var drop = new List<string>();
        foreach (var pair in Marks)
            if (pair.Key.StartsWith(id + "\n", StringComparison.Ordinal))
                drop.Add(pair.Key);
        for (int i = 0; i < drop.Count; i++)
        {
            if (Marks.TryGetValue(drop[i], out Texture2D tex) && tex != null)
                UnityEngine.Object.Destroy(tex);
            Marks.Remove(drop[i]);
        }
        MarkMiss.RemoveWhere(key => key.StartsWith(id + "\n", StringComparison.Ordinal));
    }
}
