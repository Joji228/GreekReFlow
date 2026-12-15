using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Test helper: presses real keys (as a keyboard would), reads a window's text and keyboard layout.
public static class E2E
{
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public KEYBDINPUT ki; public long pad1; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string className, string title);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr LoadKeyboardLayout(string id, uint flags);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr w, StringBuilder l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int n, IntPtr[] list);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
    delegate bool EnumProc(IntPtr hWnd, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);

    public static int KeyDelay = 40;

    static void Key(ushort vk, bool up)
    {
        INPUT[] input = { new INPUT { type = 1, ki = new KEYBDINPUT { wVk = vk, wScan = (ushort)MapVirtualKey(vk, 0), dwFlags = up ? 2u : 0u } } };
        SendInput(1, input, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void Tap(ushort vk, bool shift)
    {
        if (shift) Key(0xA0, false);
        Key(vk, false); Key(vk, true);
        if (shift) Key(0xA0, true);
        Thread.Sleep(KeyDelay);
    }

    /// <summary>
    /// Presses the keys a US keyboard would need for each character. \b Backspace, \n Enter, § Shift twice,
    /// ¤ Alt+Shift twice (Alt held while Shift is tapped twice, as when switching keyboards).
    /// </summary>
    public static void Type(string keys)
    {
        foreach (char c in keys)
        {
            if (c == '¤') { Key(0xA4, false); Thread.Sleep(40); Key(0xA0, false); Key(0xA0, true); Thread.Sleep(60); Key(0xA0, false); Key(0xA0, true); Thread.Sleep(40); Key(0xA4, true); Thread.Sleep(300); continue; }
            if (c == '§') { Key(0xA0, false); Key(0xA0, true); Thread.Sleep(60); Key(0xA0, false); Key(0xA0, true); Thread.Sleep(200); continue; }
            if (c == '\b') { Tap(0x08, false); continue; }
            if (c == '\n') { Tap(0x0D, false); continue; }
            if (c == ' ') { Tap(0x20, false); continue; }
            if (c >= 'a' && c <= 'z') { Tap((ushort)char.ToUpperInvariant(c), false); continue; }
            if (c >= 'A' && c <= 'Z') { Tap((ushort)c, true); continue; }
            if (c >= '0' && c <= '9') { Tap((ushort)c, false); continue; }
            const string plain = ";=,-./`[\\]'", shifted = ":+<_>?~{|}\"";
            ushort[] oem = { 0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xC0, 0xDB, 0xDC, 0xDD, 0xDE };
            int i = plain.IndexOf(c);
            if (i >= 0) { Tap(oem[i], false); continue; }
            i = shifted.IndexOf(c);
            if (i >= 0) { Tap(oem[i], true); continue; }
            const string digitsShifted = ")!@#$%^&*(";
            i = digitsShifted.IndexOf(c);
            if (i >= 0) { Tap((ushort)('0' + i), true); continue; }
            throw new ArgumentException("No key for " + c);
        }
    }

    public static void CtrlA_Delete()
    {
        Key(0xA2, false); Key(0x41, false); Key(0x41, true); Key(0xA2, true); Thread.Sleep(50);
        Tap(0x2E, false); Thread.Sleep(100);
    }

    public static IntPtr EditOf(IntPtr notepad)
    {
        foreach (string cls in new[] { "Edit", "RichEditD2DPT" })
        {
            IntPtr edit = FindWindowEx(notepad, IntPtr.Zero, cls, null);
            if (edit != IntPtr.Zero) return edit;
        }
        // Windows 11 Notepad nests the edit box.
        IntPtr host = FindWindowEx(notepad, IntPtr.Zero, "NotepadTextBox", null);
        return host == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(host, IntPtr.Zero, "RichEditD2DPT", null);
    }

    public static string Text(IntPtr edit)
    {
        int length = (int)SendMessage(edit, 0x000E, IntPtr.Zero, IntPtr.Zero); // WM_GETTEXTLENGTH
        StringBuilder text = new StringBuilder(length + 1);
        SendMessage(edit, 0x000D, (IntPtr)(length + 1), text); // WM_GETTEXT
        return text.ToString();
    }

    public static string Title(IntPtr window)
    {
        StringBuilder text = new StringBuilder(4096);
        GetWindowText(window, text, text.Capacity);
        return text.ToString();
    }

    /// <summary>The window a WebView2 page types into (it belongs to the WebView2 program, not to the app), or zero.</summary>
    public static IntPtr WebTypingBox(IntPtr window)
    {
        IntPtr found = IntPtr.Zero;
        EnumChildWindows(window, (h, l) =>
        {
            StringBuilder name = new StringBuilder(64);
            GetClassName(h, name, name.Capacity);
            if (name.ToString() == "Chrome_RenderWidgetHostHWND") { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static string Layout(IntPtr window)
    {
        uint thread = GetWindowThreadProcessId(window, out _);
        return ((long)GetKeyboardLayout(thread) & 0xFFFF).ToString("X4");
    }

    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    /// <summary>Ctrl + a key, such as Ctrl+L (address bar), Ctrl+A, Ctrl+C.</summary>
    public static void Ctrl(ushort vk)
    {
        Key(0xA2, false); Key(vk, false); Key(vk, true); Key(0xA2, true);
        Thread.Sleep(150);
    }

    /// <summary>A left click at a point of the window, given as fractions of its width and height.</summary>
    public static void ClickIn(IntPtr window, double x, double y)
    {
        RECT r;
        GetWindowRect(window, out r);
        SetCursorPos(r.Left + (int)((r.Right - r.Left) * x), r.Top + (int)((r.Bottom - r.Top) * y));
        Thread.Sleep(100);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(300);
    }

    /// <summary>A child window (a link, a button) of the window with exactly this text, or zero.</summary>
    public static IntPtr ChildWithText(IntPtr window, string text)
    {
        IntPtr found = IntPtr.Zero;
        EnumChildWindows(window, (h, l) =>
        {
            if (Title(h) == text) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>
    /// A left click sent to a control itself, near its top left (where a link's text starts), without moving the
    /// mouse: it works even where the window isn't painted on screen. Posted, so a dialog it opens doesn't block.
    /// </summary>
    public static void PostClick(IntPtr control)
    {
        IntPtr at = (IntPtr)((8 << 16) | 6);
        PostMessage(control, 0x0200, IntPtr.Zero, at); // WM_MOUSEMOVE: a link only takes a click it is hovered
        Thread.Sleep(100);
        PostMessage(control, 0x0201, (IntPtr)1, at);   // WM_LBUTTONDOWN
        PostMessage(control, 0x0202, IntPtr.Zero, at); // WM_LBUTTONUP
        Thread.Sleep(300);
    }

    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint id, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);

    /// <summary>"Clicks" a link the way a screen reader does: the default action of its first link. Returns the error, if any.</summary>
    public static string AccessibleClick(IntPtr control)
    {
        try
        {
            Guid iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"); // IAccessible
            object acc;
            int hr = AccessibleObjectFromWindow(control, 0xFFFFFFFC, ref iid, out acc); // OBJID_CLIENT
            if (hr != 0 || acc == null) return "no accessible object " + hr;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try { acc.GetType().InvokeMember("accDoDefaultAction", System.Reflection.BindingFlags.InvokeMethod, null, acc, new object[] { 1 }); }
                catch { }
            });
            Thread.Sleep(300);
            return "";
        }
        catch (Exception e) { return e.GetType().Name + ": " + e.Message; }
    }

    /// <summary>The visible top-level windows of a process, as "class 'title'", for the log.</summary>
    public static string WindowsOf(int processId)
    {
        StringBuilder list = new StringBuilder();
        EnumWindows((h, l) =>
        {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (pid == processId && IsWindowVisible(h))
            {
                StringBuilder cls = new StringBuilder(64);
                GetClassName(h, cls, cls.Capacity);
                list.Append(cls).Append(" '").Append(Title(h)).Append("'; ");
            }
            return true;
        }, IntPtr.Zero);
        return list.ToString();
    }

    /// <summary>Presses a dialog button (BM_CLICK), posted so whatever it opens next doesn't block.</summary>
    public static void PressButton(IntPtr button)
    {
        PostMessage(button, 0x00F5, IntPtr.Zero, IntPtr.Zero);
        Thread.Sleep(300);
    }

    public static void SetLayout(IntPtr window, string id)
    {
        IntPtr hkl = LoadKeyboardLayout(id, 0);
        PostMessage(window, 0x0050, IntPtr.Zero, hkl);
        Thread.Sleep(300);
    }

    public static string Layouts()
    {
        IntPtr[] list = new IntPtr[16];
        int n = GetKeyboardLayoutList(16, list);
        StringBuilder all = new StringBuilder();
        for (int i = 0; i < n; i++) all.Append(((long)list[i]).ToString("X")).Append(' ');
        return all.ToString();
    }
}
