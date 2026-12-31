using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace RSBot.Manager;

/// <summary>
///     Shows, hides and closes the windows of bots and game clients.
/// </summary>
internal static class WindowControl
{
    private const string BotTitle = "OasisBot";
    private const int Hide = 0;
    private const int Show = 5;
    private const int Minimize = 6;
    private const int Restore = 9;
    private const int CloseMessage = 0x0010;
    private const uint Owner = 4;

    // Helper windows of a game client are tiny, its main window is not.
    private const int MinimumClientSize = 200;

    /// <summary>
    ///     Finds the main windows of several bots in one pass. Bots that are still loading have
    ///     no entry.
    /// </summary>
    public static Dictionary<int, IntPtr> FindBotWindows(ICollection<int> processIds)
    {
        var windows = new Dictionary<int, IntPtr>();
        if (processIds.Count == 0)
            return windows;

        ForEachTopLevelWindow(
            (window, processId) =>
            {
                if (processIds.Contains(processId) && IsBotWindow(window))
                    windows.TryAdd(processId, window);
            }
        );

        return windows;
    }

    /// <summary>
    ///     Returns <see cref="IntPtr.Zero" /> while the bot is still loading.
    /// </summary>
    public static IntPtr FindBotWindow(int processId) => FindBotWindows([processId]).GetValueOrDefault(processId);

    /// <summary>
    ///     Also finds a hidden client. Returns <see cref="IntPtr.Zero" /> if there is no game window.
    /// </summary>
    public static IntPtr FindClientWindow(int processId)
    {
        var windows = new List<IntPtr>();
        ForEachTopLevelWindow(
            (window, owningProcess) =>
            {
                if (owningProcess == processId)
                    windows.Add(window);
            }
        );

        var hidden = IntPtr.Zero;
        var largestArea = 0;

        foreach (var window in windows)
        {
            if (IsIconic(window) && GetTitle(window).Length > 0)
                return window;

            if (!GetWindowRect(window, out var rect))
                continue;

            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            if (width < MinimumClientSize || height < MinimumClientSize)
                continue;

            if (IsWindowVisible(window))
                return window;

            if (width * height > largestArea)
            {
                largestArea = width * height;
                hidden = window;
            }
        }

        return hidden;
    }

    public static bool IsShown(IntPtr window) => IsWindowVisible(window) && !IsIconic(window);

    public static void ShowWindow(IntPtr window)
    {
        ShowWindowAsync(window, IsIconic(window) ? Restore : Show);
        SetForegroundWindow(window);
    }

    /// <summary>
    ///     Minimizing first lets the bot move to the notification area itself, so its icon can
    ///     bring it back without the manager.
    /// </summary>
    public static void HideBot(IntPtr window)
    {
        ShowWindowAsync(window, Minimize);
        ShowWindowAsync(window, Hide);
    }

    public static void HideClient(IntPtr window) => ShowWindowAsync(window, Hide);

    /// <summary>
    ///     Returns <c>false</c> if the close request could not be delivered.
    /// </summary>
    public static bool Close(Process process)
    {
        var window = FindBotWindow(process.Id);
        if (window == IntPtr.Zero)
        {
            process.Refresh();
            return process.CloseMainWindow();
        }

        // Bring it back first, the bot may ask for confirmation.
        ShowWindow(window);

        // A disabled window has an open dialog, which the user now sees.
        return IsWindowEnabled(window) && PostMessage(window, CloseMessage, IntPtr.Zero, IntPtr.Zero);
    }

    private static bool IsBotWindow(IntPtr window)
    {
        // Hidden but not minimized means it has not been shown yet.
        if (!IsWindowVisible(window) && !IsIconic(window))
            return false;

        var title = GetTitle(window);
        return title == BotTitle || title.StartsWith(BotTitle + " - ", StringComparison.Ordinal);
    }

    // Owned windows such as dialogs are skipped.
    private static void ForEachTopLevelWindow(Action<IntPtr, int> action) =>
        EnumWindows(
            (window, _) =>
            {
                if (GetWindow(window, Owner) == IntPtr.Zero)
                {
                    GetWindowThreadProcessId(window, out var processId);
                    action(window, processId);
                }

                return true;
            },
            IntPtr.Zero
        );

    private static string GetTitle(IntPtr window)
    {
        var title = new StringBuilder(256);
        GetWindowText(window, title, title.Capacity);

        return title.ToString();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint command);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out Rect rect);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool IsWindowEnabled(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(IntPtr window, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
