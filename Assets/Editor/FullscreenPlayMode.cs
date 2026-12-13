using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Play in the editor ignores Screen.fullScreen and stays inside the Game tab.
/// This turns on Maximize on Play so that tab fills the Unity window, then restores the layout.
/// </summary>
[InitializeOnLoad]
public static class FullscreenPlayMode
{
    static bool _forcedMaximize;
    static bool _savedGizmos;
    static bool _gizmosWereOn;

    static FullscreenPlayMode()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
            SetMaximizeOnPlay(true);

        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            EditorWindow view = GetGameView();
            if (view == null)
                return;

            if (!view.maximized)
            {
                view.maximized = true;
                _forcedMaximize = true;
            }

            view.Focus();
            HideGameViewGizmos(view);
        }

        if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorWindow view = GetGameView();
            if (_forcedMaximize)
            {
                if (view != null && view.maximized)
                    view.maximized = false;
                _forcedMaximize = false;
            }
            RestoreGameViewGizmos(view);
        }
    }

    static void HideGameViewGizmos(EditorWindow view)
    {
        if (!TryGetGizmos(view, out bool on))
            return;
        _gizmosWereOn = on;
        _savedGizmos = true;
        TrySetGizmos(view, false);
        view.Repaint();
    }

    static void RestoreGameViewGizmos(EditorWindow view)
    {
        if (!_savedGizmos || view == null)
            return;
        TrySetGizmos(view, _gizmosWereOn);
        _savedGizmos = false;
        view.Repaint();
    }

    static bool TryGetGizmos(EditorWindow view, out bool enabled)
    {
        enabled = false;
        MemberInfo member = GizmoMember(view);
        object value = null;
        if (member is PropertyInfo prop)
            value = prop.GetValue(view);
        else if (member is FieldInfo field)
            value = field.GetValue(view);
        if (value is bool on)
        {
            enabled = on;
            return true;
        }
        return false;
    }

    static void TrySetGizmos(EditorWindow view, bool enabled)
    {
        MemberInfo member = GizmoMember(view);
        if (member is PropertyInfo prop && prop.CanWrite)
            prop.SetValue(view, enabled);
        else if (member is FieldInfo field)
            field.SetValue(view, enabled);
    }

    static MemberInfo GizmoMember(EditorWindow view)
    {
        if (view == null)
            return null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        System.Type type = view.GetType();
        PropertyInfo prop = type.GetProperty("drawGizmos", flags) ?? type.GetProperty("showGizmos", flags);
        if (prop != null)
            return prop;
        return type.GetField("m_Gizmos", flags);
    }

    static void SetMaximizeOnPlay(bool enabled)
    {
        EditorWindow view = GetGameView();
        if (view == null)
            return;

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        PropertyInfo prop = view.GetType().GetProperty("maximizeOnPlay", flags);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(view, enabled);
            return;
        }

        FieldInfo field = view.GetType().GetField("m_MaximizeOnPlay", flags);
        field?.SetValue(view, enabled);
    }

    static EditorWindow GetGameView()
    {
        System.Type type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (type == null)
            return null;
        return EditorWindow.GetWindow(type, false, "Game", false);
    }
}
