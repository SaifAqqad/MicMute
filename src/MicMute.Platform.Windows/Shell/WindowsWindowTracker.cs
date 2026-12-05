using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Resources;
using MicMute.Platform.Windows.Native;
using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Shell;

/// <summary>Foreground app tracking via SetWinEventHook, visible windows via EnumWindows.</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class WindowsWindowTracker : IWindowTracker
{
    private static WindowsWindowTracker? Current;
    private readonly Thread _thread;
    private uint _threadId;
    private uint _lastPid;

    public WindowsWindowTracker()
    {
        Current = this;
        _thread = new Thread(Run) { IsBackground = true, Name = "Window tracker" };
        _thread.Start();
    }

    public bool CanTrackForeground => true;

    public event Action<AppInfo?>? ForegroundChanged;

    private void Run()
    {
        _threadId = GetCurrentThreadId();
        var hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0,
            (nint)(delegate* unmanaged<nint, uint, nint, int, int, uint, uint, void>)&OnWinEvent, 0, 0, WINEVENT_OUTOFCONTEXT);
        var hook2 = SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND, 0,
            (nint)(delegate* unmanaged<nint, uint, nint, int, int, uint, uint, void>)&OnWinEvent, 0, 0, WINEVENT_OUTOFCONTEXT);
        while (GetMessageW(out var msg, 0, 0, 0) > 0)
        {
            TranslateMessage(msg);
            DispatchMessageW(msg);
        }
        UnhookWinEvent(hook);
        UnhookWinEvent(hook2);
    }

    [UnmanagedCallersOnly]
    private static void OnWinEvent(nint hook, uint eventType, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (Current is not { } self || idObject != 0)
        {
            return;
        }

        var app = self.GetForegroundApp();
        if (eventType == EVENT_SYSTEM_FOREGROUND && app?.ProcessId == (int)self._lastPid)
        {
            return;
        }

        self._lastPid = (uint)(app?.ProcessId ?? 0);
        ThreadPool.QueueUserWorkItem(_ => self.ForegroundChanged?.Invoke(app));
    }

    public AppInfo? GetForegroundApp() => Describe(GetForegroundWindow());

    private static AppInfo? Describe(nint hwnd)
    {
        if (hwnd == 0)
        {
            return null;
        }

        GetWindowThreadProcessId(hwnd, out var pid);
        var path = ProcessPath(pid);
        if (path is null)
        {
            return null;
        }

        return new AppInfo(Path.GetFileName(path), (int)pid)
        {
            Path = path,
            IsElevated = IsProcessElevated(pid),
            Description = FileDescription(path),
        };
    }

    public IReadOnlyList<AppInfo> GetRunningApps(bool includeBackground)
    {
        if (includeBackground)
        {
            var result = new List<AppInfo>();
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    result.Add(new AppInfo(process.ProcessName + ".exe", process.Id));
                }
            }
            return result;
        }

        TrackedWindows = [];
        EnumWindows((nint)(delegate* unmanaged<nint, nint, int>)&EnumCallback, 0);
        var apps = new Dictionary<uint, AppInfo>();
        foreach (var hwnd in TrackedWindows)
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (apps.ContainsKey(pid))
            {
                continue;
            }

            if (Describe(hwnd) is { } app)
            {
                apps[pid] = app;
            }
        }
        return [.. apps.Values];
    }

    [ThreadStatic]
    private static List<nint>? TrackedWindows;

    [UnmanagedCallersOnly]
    private static int EnumCallback(nint hwnd, nint lParam)
    {
        // Visible, not minimized, not a tool window, no owner: an app window (v1 "foreground only").
        if (IsWindowVisible(hwnd) && !IsIconic(hwnd) && GetWindow(hwnd, 4 /* GW_OWNER */) == 0
            && (GetWindowLongPtr(hwnd, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) == 0)
        {
            TrackedWindows?.Add(hwnd);
        }

        return 1;
    }

    public bool IsForegroundFullscreen()
    {
        // D3D exclusive fullscreen / presentation mode.
        if (SHQueryUserNotificationState(out var state) == 0 && state is 3 or 4)
        {
            return true;
        }

        var hwnd = GetForegroundWindow();
        if (hwnd == 0 || hwnd == GetShellWindow() || hwnd == GetDesktopWindow())
        {
            return false;
        }

        var cls = ClassName(hwnd);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd")
        {
            return false;
        }

        if (!GetWindowRect(hwnd, out var rect))
        {
            return false;
        }

        var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        if (!GetMonitorInfoW(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), ref info))
        {
            return false;
        }

        return rect.Left <= info.rcMonitor.Left && rect.Top <= info.rcMonitor.Top
            && rect.Right >= info.rcMonitor.Right && rect.Bottom >= info.rcMonitor.Bottom;
    }

    private static string? FileDescription(string path)
    {
        try
        {
            return FileVersionInfo.GetVersionInfo(path).FileDescription;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, WM_QUIT, 0, 0);
        }
    }
}