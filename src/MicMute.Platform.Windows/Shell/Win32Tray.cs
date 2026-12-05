using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Resources;
using MicMute.Platform.Windows.Native;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Shell;

/// <summary>
/// Notification-area icon with a native Win32 menu (Windows 11 styles it automatically). Left click
/// toggles; Shift-click on "Settings…"/"Help" opens the alternate action, as in v1. Also shows
/// balloon notifications (rendered as toasts on Windows 10/11).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class Win32Tray : ITrayService, INotificationService
{
    private const string Source = "Tray";
    private const uint CallbackMessage = WM_APP + 1;
    private const uint UpdateMessage = WM_APP + 2;
    private const uint NotifyMessage = WM_APP + 3;

    private static Win32Tray? Current;
    private readonly Lock _lock = new();
    private readonly Dictionary<int, TrayMenuItem> _commands = [];
    private readonly Queue<(string Title, string Message)> _notifications = new();
    private readonly Func<bool> _isTaskbarDark;
    private TrayState _state = new(null, "MicMute", [], false);
    private Thread? _thread;
    private nint _hwnd;
    private uint _taskbarCreated;
    private bool _added;
    private nint _icon;
    private bool _menuOpen;
    private long _lastKeySelect;

    /// <param name="isTaskbarDark">Taskbar theme (white icons on a dark taskbar, as in v1).</param>
    public Win32Tray(Func<bool> isTaskbarDark)
    {
        _isTaskbarDark = isTaskbarDark;
        Current = this;
        var ready = new ManualResetEventSlim();
        _thread = new Thread(() => Run(ready)) { IsBackground = true, Name = "Tray" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait(TimeSpan.FromSeconds(5));
    }

    public bool IsAvailable => _hwnd != 0;

    public event Action<string, bool>? ItemInvoked;

    public event Action? Activated;

    /// <summary>The system resumed from sleep (WM_POWERBROADCAST / PBT_APMRESUMEAUTOMATIC).</summary>
    public event Action? Resumed;

    public void Update(TrayState state)
    {
        lock (_lock)
        {
            _state = state;
        }

        PostMessageW(_hwnd, UpdateMessage, 0, 0);
    }

    public void Notify(string title, string message)
    {
        lock (_lock)
        {
            _notifications.Enqueue((title, message));
        }

        PostMessageW(_hwnd, NotifyMessage, 0, 0);
    }

    /// <summary>Re-reads the taskbar theme and redraws the icon.</summary>
    public void RefreshTheme() => PostMessageW(_hwnd, UpdateMessage, 0, 0);

    private void Run(ManualResetEventSlim ready)
    {
        var instance = GetModuleHandleW(null);
        var className = Marshal.StringToHGlobalUni("MicMuteTray");
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&WndProcStatic,
            hInstance = instance,
            lpszClassName = className,
        };
        RegisterClassExW(wc);
        // A real (hidden) top-level window: message-only windows don't receive TaskbarCreated.
        _hwnd = CreateWindowExW(0, "MicMuteTray", "MicMute", 0, 0, 0, 0, 0, 0, 0, instance, 0);
        _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        ready.Set();

        AddIcon();
        while (GetMessageW(out var msg, 0, 0, 0) > 0)
        {
            TranslateMessage(msg);
            DispatchMessageW(msg);
        }
        RemoveIcon();
    }

    [UnmanagedCallersOnly]
    private static nint WndProcStatic(nint hwnd, uint msg, nint wParam, nint lParam) =>
        Current?.WndProc(hwnd, msg, wParam, lParam) ?? DefWindowProcW(hwnd, msg, wParam, lParam);

    private nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        try
        {
            if (msg == _taskbarCreated && _taskbarCreated != 0)
            {
                _added = false; // Explorer restarted
                AddIcon();
                return 0;
            }

            switch (msg)
            {
                case CallbackMessage:
                    // NOTIFYICON_VERSION_4 sends both the raw mouse message and the semantic one for a
                    // single click (WM_LBUTTONUP + NIN_SELECT, WM_RBUTTONUP + WM_CONTEXTMENU). React to
                    // the semantic one only, or a click toggles twice and the menu opens inside itself.
                    var evt = (uint)(lParam & 0xFFFF);
                    if (_menuOpen)
                    {
                        return 0;
                    }

                    if (evt is NIN_SELECT or NIN_KEYSELECT)
                    {
                        // Enter sends NIN_KEYSELECT twice.
                        var now = Environment.TickCount64;
                        if (evt == NIN_KEYSELECT && now - _lastKeySelect < 300)
                        {
                            return 0;
                        }

                        if (evt == NIN_KEYSELECT)
                        {
                            _lastKeySelect = now;
                        }

                        bool toggles;
                        lock (_lock)
                        {
                            toggles = _state.ClickToggles;
                        }

                        if (toggles)
                        {
                            Activated?.Invoke();
                        }
                        else
                        {
                            ShowMenu();
                        }
                    }
                    else if (evt == WM_CONTEXTMENU)
                    {
                        ShowMenu();
                    }
                    return 0;
                case UpdateMessage:
                    UpdateIcon();
                    return 0;
                case NotifyMessage:
                    FlushNotifications();
                    return 0;
                case WM_SETTINGCHANGE:
                    UpdateIcon();
                    return 0;
                case WM_POWERBROADCAST when wParam == 0x12:
                    ThreadPool.QueueUserWorkItem(_ => Resumed?.Invoke());
                    return 1;
            }
        }
        catch (Exception ex)
        {
            Log.Error(Source, "Tray message failed", ex);
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private NOTIFYICONDATAW Data(uint flags)
    {
        var data = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _hwnd,
            uID = 1,
            uFlags = flags,
            uCallbackMessage = CallbackMessage,
            hIcon = _icon,
            uVersion = NOTIFYICON_VERSION_4,
        };
        string tooltip;
        lock (_lock)
        {
            tooltip = _state.Tooltip;
        }

        Copy(tooltip, data.szTip, 127);
        return data;
    }

    private static void Copy(string text, char* destination, int max)
    {
        var length = Math.Min(text.Length, max);
        for (var i = 0; i < length; i++)
        {
            destination[i] = text[i];
        }

        destination[length] = '\0';
    }

    private void AddIcon()
    {
        LoadStateIcon();
        var data = Data(NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP);
        _added = Shell_NotifyIconW(NIM_ADD, &data);
        if (_added)
        {
            Shell_NotifyIconW(NIM_SETVERSION, &data);
        }
    }

    private void UpdateIcon()
    {
        if (!_added)
        {
            AddIcon();
            return;
        }
        LoadStateIcon();
        var data = Data(NIF_ICON | NIF_TIP | NIF_SHOWTIP);
        Shell_NotifyIconW(NIM_MODIFY, &data);
    }

    private void RemoveIcon()
    {
        var data = Data(0);
        Shell_NotifyIconW(NIM_DELETE, &data);
        _added = false;
    }

    private void LoadStateIcon()
    {
        MicState? state;
        lock (_lock)
        {
            state = _state.State;
        }

        var color = _isTaskbarDark() ? "white" : "black";
        var file = state switch
        {
            MicState.Muted => $"tray_muted_{color}.ico",
            MicState.Online => $"tray_online_{color}.ico",
            _ => "app.ico",
        };
        var path = IconCache.Extract(file);
        var size = GetSystemMetrics(SM_CXSMICON);
        var icon = LoadImageW(0, path, IMAGE_ICON, size, size, LR_LOADFROMFILE);
        if (icon == 0)
        {
            return;
        }

        if (_icon != 0)
        {
            DestroyIcon(_icon);
        }

        _icon = icon;
    }

    private void FlushNotifications()
    {
        while (true)
        {
            (string Title, string Message) next;
            lock (_lock)
            {
                if (!_notifications.TryDequeue(out next))
                {
                    return;
                }
            }
            var data = Data(NIF_INFO);
            Copy(next.Title, data.szInfoTitle, 63);
            Copy(next.Message, data.szInfo, 255);
            data.dwInfoFlags = NIIF_INFO;
            Shell_NotifyIconW(NIM_MODIFY, &data);
        }
    }

    private void ShowMenu()
    {
        IReadOnlyList<TrayMenuItem> items;
        lock (_lock)
        {
            items = _state.Menu;
        }

        _commands.Clear();
        var nextId = 1;
        var menu = Build(items);
        GetCursorPos(out var point);
        SetForegroundWindow(_hwnd); // required for the menu to close when clicking elsewhere (v1 #108)
        int command;
        _menuOpen = true; // the menu's modal loop still dispatches tray callbacks to this window
        try
        {
            command = TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_NONOTIFY, point.X, point.Y, _hwnd, 0);
        }
        finally
        {
            _menuOpen = false;
        }

        PostMessageW(_hwnd, WM_NULL, 0, 0);
        DestroyMenu(menu);

        if (command > 0 && _commands.TryGetValue(command, out var item))
        {
            var shift = (GetKeyState(0x10) & 0x8000) != 0;
            var invoked = shift && item.Alternate is { } alternate ? alternate : item;
            ItemInvoked?.Invoke(invoked.Id, shift && item.Alternate is not null);
        }

        nint Build(IReadOnlyList<TrayMenuItem> list)
        {
            var handle = CreatePopupMenu();
            foreach (var item in list)
            {
                if (item.IsSeparator)
                {
                    AppendMenuW(handle, MF_SEPARATOR, 0, null);
                    continue;
                }
                if (item.Children is { Count: > 0 } children)
                {
                    AppendMenuW(handle, MF_POPUP | (item.Enabled ? 0 : MF_GRAYED), (nuint)Build(children), item.Text);
                    continue;
                }
                var id = nextId++;
                _commands[id] = item;
                var flags = MF_STRING | (item.Enabled ? 0 : MF_GRAYED) | (item.Checked == true ? MF_CHECKED : 0) | (item.Radio ? MFT_RADIOCHECK : 0);
                AppendMenuW(handle, flags, (nuint)id, item.Text);
                if (item.IsDefault)
                {
                    SetMenuDefaultItem(handle, (uint)id, 0);
                }
            }
            return handle;
        }
    }

    public void Dispose()
    {
        PostMessageW(_hwnd, WM_CLOSE, 0, 0);
        PostMessageW(_hwnd, WM_QUIT, 0, 0);
        _thread?.Join(1000);
        if (_icon != 0)
        {
            DestroyIcon(_icon);
        }
    }
}