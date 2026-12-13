using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>
/// One readable text file per launch.
/// While debugging, every user action is written as it happens.
/// An error or warning is written together with the actions that led up to it.
/// Set <see cref="ErrorsOnly"/> when debugging is finished: actions stay in memory
/// and are written only as the trail of an error.
/// Session files older than one day are deleted on the next launch.
/// </summary>
public static class SessionLog
{
    // Flip to true when debugging is done. The file will then contain only errors,
    // each followed by the actions that led to it.
    public const bool ErrorsOnly = false;

    const int TrailLimit = 16;
    const string FolderName = "Logs";

    static readonly object Gate = new object();
    static readonly Queue<string> Trail = new Queue<string>();
    static StreamWriter _writer;
    static string _path;
    static bool _ready;
    static int _mirror;
    static string _lastProblem;
    static DateTime _lastProblemAt;

    public static string FilePath => _path;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (_ready)
            return;
        try
        {
            string folder = Path.Combine(Application.persistentDataPath, FolderName);
            Directory.CreateDirectory(folder);
            PurgeOld(folder);

            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            _path = Path.Combine(folder, "session-" + stamp + ".log");
            int n = 2;
            while (File.Exists(_path) && n < 100)
            {
                _path = Path.Combine(folder, "session-" + stamp + "-" + n + ".log");
                n++;
            }

            _writer = new StreamWriter(_path, false, new UTF8Encoding(true)) { AutoFlush = true };
            _ready = true;
            lock (Gate)
                WriteHeader();
            Application.logMessageReceivedThreaded += OnUnityLog;
            Application.quitting += Close;
            Debug.Log("DropGlitch: лог сессии " + _path);
        }
        catch (Exception e)
        {
            Debug.LogWarning("DropGlitch: лог сессии не открылся. " + e.Message);
        }
    }

    public static void Action(string message)
    {
        if (string.IsNullOrEmpty(message))
            return;
        string text = OneLine(message);
        string clock = Clock();
        lock (Gate)
        {
            Remember(clock + "   " + text);
            if (!ErrorsOnly)
                WriteRaw(clock + "   действие    " + text);
        }
    }

    /// <summary>
    /// A failure that did not go through Debug.LogError. Written even in ErrorsOnly mode,
    /// together with the actions that led to it. Also shown in the Unity console.
    /// </summary>
    public static void Fail(string message)
    {
        if (string.IsNullOrEmpty(message))
            return;
        WriteProblem("ошибка", message, null);
        if (Interlocked.CompareExchange(ref _mirror, 1, 0) != 0)
            return;
        try
        {
            Debug.LogError("DropGlitch: " + message);
        }
        finally
        {
            Interlocked.Exchange(ref _mirror, 0);
        }
    }

    static void OnUnityLog(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert && type != LogType.Warning)
            return;
        if (Interlocked.CompareExchange(ref _mirror, 1, 0) != 0)
            return;
        try
        {
            bool error = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
            if (!error && ErrorsOnly)
                return;
            string kind = error ? "ошибка" : "предупреждение";
            if (type == LogType.Exception)
                kind = "исключение";
            WriteProblem(kind, condition, error ? stackTrace : null);
        }
        finally
        {
            Interlocked.Exchange(ref _mirror, 0);
        }
    }

    static void WriteProblem(string kind, string message, string stackTrace)
    {
        message = OneLine(message);
        if (message.Length == 0)
            return;

        lock (Gate)
        {
            DateTime now = DateTime.UtcNow;
            if (string.Equals(_lastProblem, kind + "\n" + message, StringComparison.Ordinal)
                && (now - _lastProblemAt).TotalSeconds < 2.0)
                return;
            _lastProblem = kind + "\n" + message;
            _lastProblemAt = now;

            WriteRaw("");
            WriteRaw(Clock() + "   " + kind.ToUpperInvariant());
            WriteRaw(message);
            WriteRaw("перед этим:");
            if (Trail.Count == 0)
                WriteRaw("    нет записанных действий");
            else
            {
                foreach (string step in Trail)
                    WriteRaw("    " + step);
            }

            string stack = TrimStack(stackTrace);
            if (!string.IsNullOrEmpty(stack))
            {
                WriteRaw("откуда:");
                WriteRaw(stack);
            }
            WriteRaw("");
        }
    }

    static void WriteHeader()
    {
        string when = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        WriteRaw("DropGlitch");
        WriteRaw("Сессия    " + when);
        WriteRaw("Режим     " + (ErrorsOnly ? "только ошибки" : "все действия"));
        WriteRaw("Файл      " + _path);
        WriteRaw("Файлы сессий старше суток удаляются при следующем запуске.");
        if (!ErrorsOnly)
            WriteRaw("Когда отладка закончится, в Assets/Scripts/SessionLog.cs поставь ErrorsOnly = true.");
        WriteRaw("");
    }

    static void Close()
    {
        Application.logMessageReceivedThreaded -= OnUnityLog;
        lock (Gate)
        {
            if (!_ready)
                return;
            WriteRaw(Clock() + "   сессия закрыта");
            _ready = false;
            try
            {
                _writer.Flush();
                _writer.Dispose();
            }
            catch (Exception)
            {
            }
            _writer = null;
        }
    }

    static void Remember(string line)
    {
        Trail.Enqueue(line);
        while (Trail.Count > TrailLimit)
            Trail.Dequeue();
    }

    static void WriteRaw(string text)
    {
        if (_writer == null)
            return;
        try
        {
            _writer.WriteLine(text);
        }
        catch (Exception)
        {
        }
    }

    static void PurgeOld(string folder)
    {
        string[] files;
        try
        {
            files = Directory.GetFiles(folder, "session-*.log");
        }
        catch (Exception)
        {
            return;
        }

        DateTime cutoff = DateTime.UtcNow.AddDays(-1);
        for (int i = 0; i < files.Length; i++)
        {
            try
            {
                if (File.GetLastWriteTimeUtc(files[i]) < cutoff)
                    File.Delete(files[i]);
            }
            catch (Exception)
            {
            }
        }
    }

    static string TrimStack(string stack)
    {
        if (string.IsNullOrEmpty(stack))
            return null;
        string[] lines = stack.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var kept = new StringBuilder();
        int count = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0)
                continue;
            if (line.StartsWith("UnityEngine.Debug", StringComparison.Ordinal))
                continue;
            if (line.StartsWith("SessionLog", StringComparison.Ordinal))
                continue;
            if (count > 0)
                kept.AppendLine();
            kept.Append(line);
            count++;
            if (count == 8)
                break;
        }
        return count == 0 ? null : kept.ToString();
    }

    static string Clock()
    {
        return DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
    }

    static string OneLine(string message)
    {
        if (string.IsNullOrEmpty(message))
            return "";
        return message.Replace("\r", " ").Replace("\n", " ").Trim();
    }
}
