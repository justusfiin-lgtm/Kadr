using System.Runtime.InteropServices;

namespace Kadr;

/// <summary>Функции Windows (user32.dll), которых нет в WPF.</summary>
internal static class NativeMethods
{
    public const int WS_CHILD = 0x40000000;
    public const int WS_VISIBLE = 0x10000000;
    public const int WS_CLIPCHILDREN = 0x02000000;
    public const int WS_CLIPSIBLINGS = 0x04000000;
    public const int SS_BLACKRECT = 0x00000004;

    private const uint MONITOR_DEFAULTTONULL = 0;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    // Для SetThreadExecutionState: «держать компьютер и экран включёнными».
    public const uint ES_CONTINUOUS = 0x80000000;
    public const uint ES_SYSTEM_REQUIRED = 0x00000001;
    public const uint ES_DISPLAY_REQUIRED = 0x00000002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;

    public const int WM_WINDOWPOSCHANGING = 0x0046;
    public static readonly IntPtr HWND_TOP = IntPtr.Zero;
    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new(-2);

    /// <summary>Что Windows собирается сделать с окном (WM_WINDOWPOSCHANGING).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPOS
    {
        public IntPtr hwnd;
        public IntPtr hwndInsertAfter;
        public int x, y, cx, cy;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    /// <summary>Границы окна в настоящих пикселях экрана (не в единицах WPF).</summary>
    public static RECT GetBounds(IntPtr hwnd)
    {
        GetWindowRect(hwnd, out var rect);
        return rect;
    }

    /// <summary>Поставить окно в заданное место и размер (в пикселях экрана).</summary>
    public static void SetBounds(IntPtr hwnd, int x, int y, int width, int height) =>
        SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE);

    /// <summary>
    /// Переставить окно в стопке окон, не трогая размер, место и фокус: поставить сразу под
    /// <paramref name="insertAfter"/> или наверх (<see cref="HWND_TOP"/>).
    /// </summary>
    public static void SetZOrder(IntPtr hwnd, IntPtr insertAfter) =>
        SetWindowPos(hwnd, insertAfter, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    /// <summary>Весь экран и рабочая область (без панели задач) монитора, где сейчас окно.</summary>
    public static (RECT Monitor, RECT WorkArea) GetMonitorOf(IntPtr hwnd)
    {
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), ref info);
        return (info.rcMonitor, info.rcWork);
    }

    /// <summary>
    /// Нажата физическая клавиша I/Ш вместе с Alt (скан-код 0x17, не автоповтор).
    /// По скан-коду, а не по букве: так сочетание работает в любой раскладке.
    /// Два случая (2026-12-19):
    /// - левый Alt (и правый в английской раскладке) — Windows присылает WM_SYSKEYDOWN;
    /// - правый Alt в русской раскладке — это AltGr (Ctrl+Alt, через него набирается ₽), и Windows
    ///   присылает обычный WM_KEYDOWN, поэтому смотрим, зажат ли правый Alt.
    /// </summary>
    public static bool IsAltIKeyDown(int msg, IntPtr lParam)
    {
        const int WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104, VK_RMENU = 0xA5;
        var bits = lParam.ToInt64();
        var scanCode = (bits >> 16) & 0xFF;
        var altDown = ((bits >> 29) & 1) == 1;
        var repeat = ((bits >> 30) & 1) == 1;
        if (scanCode != 0x17 || repeat)
            return false;
        return (msg == WM_SYSKEYDOWN && altDown)
            || (msg == WM_KEYDOWN && GetKeyState(VK_RMENU) < 0);
    }

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);

    /// <summary>
    /// Символ, который Windows присылает после Alt+I (WM_SYSCHAR с «i» или «ш» в русской раскладке).
    /// Если его не поглотить, Windows считает Alt+I несработавшим сочетанием и издаёт звук «бум».
    /// </summary>
    public static bool IsAltIChar(int msg, IntPtr wParam)
    {
        const int WM_SYSCHAR = 0x0106;
        return msg == WM_SYSCHAR && char.ToLowerInvariant((char)wParam.ToInt64()) is 'i' or 'ш';
    }

    /// <summary>Окно принадлежит этой же программе (этому процессу).</summary>
    public static bool IsWindowOfThisProcess(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        return pid == Environment.ProcessId;
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    /// <summary>Попадает ли прямоугольник хоть на один монитор (монитор могли отключить).</summary>
    public static bool IsOnAnyMonitor(int left, int top, int width, int height)
    {
        var rect = new RECT { Left = left, Top = top, Right = left + width, Bottom = top + height };
        return MonitorFromRect(ref rect, MONITOR_DEFAULTTONULL) != IntPtr.Zero;
    }

    /// <summary>
    /// Открыть папку файла в проводнике и выделить в ней сам файл (как «Открыть расположение файла»
    /// в проводнике). Если окно этой папки уже открыто — используется оно. false — не получилось.
    /// </summary>
    /// <remarks>
    /// «explorer.exe /select,…» для этого ненадёжен: проводник открывал папку, но файл не выделял.
    /// </remarks>
    public static bool ShowInExplorer(string file)
    {
        var pidl = ILCreateFromPathW(file);
        if (pidl == IntPtr.Zero)
            return false;
        try
        {
            // Передан сам файл и 0 элементов — Windows откроет его папку и выделит этот файл.
            return SHOpenFolderAndSelectItems(pidl, 0, null, 0) == 0;
        }
        finally
        {
            ILFree(pidl);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ILCreateFromPathW(string path);

    [DllImport("shell32.dll")]
    private static extern void ILFree(IntPtr pidl);

    [DllImport("shell32.dll")]
    private static extern int SHOpenFolderAndSelectItems(IntPtr folder, uint count, IntPtr[]? items, uint flags);

    /// <summary>Отключить все дочерние окна: щелчки мыши по ним уйдут родителю.</summary>
    public static void DisableChildWindows(IntPtr parent) =>
        EnumChildWindows(parent, (child, _) =>
        {
            EnableWindow(child, false);
            return true;
        }, IntPtr.Zero);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName, int style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    public static extern bool DestroyWindow(IntPtr hwnd);

    /// <summary>Сравнение имён файлов как в проводнике («Серия 2» раньше «Серия 10»).</summary>
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    public static extern int StrCmpLogicalW(string x, string y);

    /// <summary>Сколько миллисекунд Windows ждёт второго щелчка, чтобы засчитать двойной.</summary>
    [DllImport("user32.dll")]
    public static extern uint GetDoubleClickTime();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref RECT rect, uint flags);

    /// <summary>Сообщить Windows, что программе нужен включённый компьютер/экран (см. ES_*).</summary>
    [DllImport("kernel32.dll")]
    public static extern uint SetThreadExecutionState(uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool EnableWindow(IntPtr hwnd, bool enable);
}
