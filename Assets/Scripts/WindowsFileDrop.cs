using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>
/// Accepts files dropped onto the player window. The editor uses its own drag-and-drop.
/// </summary>
public static class WindowsFileDrop
{
    static readonly List<string> Pending = new List<string>();

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    const uint WM_DROPFILES = 0x0233;
    const int GWLP_WNDPROC = -4;

    static IntPtr _hwnd;
    static IntPtr _previous;
    static WndProc _proc;
    static bool _ready;

    delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern IntPtr GetActiveWindow();

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr newProc);

    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
    static extern IntPtr CallWindowProc(IntPtr previous, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("shell32.dll")]
    static extern void DragAcceptFiles(IntPtr hWnd, bool accept);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern uint DragQueryFile(IntPtr hDrop, uint index, StringBuilder file, uint size);

    [DllImport("shell32.dll")]
    static extern void DragFinish(IntPtr hDrop);
#endif

    public static void Install()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (_ready)
            return;
        try
        {
            _hwnd = GetActiveWindow();
            if (_hwnd == IntPtr.Zero)
                return;
            _proc = Proc;
            _previous = SetWindowLongPtr64(_hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(_proc));
            if (_previous == IntPtr.Zero)
                return;
            DragAcceptFiles(_hwnd, true);
            _ready = true;
        }
        catch (Exception)
        {
            _ready = true;
        }
#endif
    }

    public static void Poll(List<string> into)
    {
        if (into == null || Pending.Count == 0)
            return;
        lock (Pending)
        {
            into.AddRange(Pending);
            Pending.Clear();
        }
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    static IntPtr Proc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_DROPFILES)
        {
            uint count = DragQueryFile(wParam, 0xFFFFFFFF, null, 0);
            lock (Pending)
            {
                for (uint i = 0; i < count; i++)
                {
                    var name = new StringBuilder(1024);
                    if (DragQueryFile(wParam, i, name, (uint)name.Capacity) > 0)
                        Pending.Add(name.ToString());
                }
            }
            DragFinish(wParam);
            return IntPtr.Zero;
        }
        return CallWindowProc(_previous, hWnd, msg, wParam, lParam);
    }
#endif
}
