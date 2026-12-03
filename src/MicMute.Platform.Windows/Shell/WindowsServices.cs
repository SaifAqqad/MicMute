using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Core.Resources;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Shell;

/// <summary>Foreground app tracking via SetWinEventHook, visible windows via EnumWindows.</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class WindowsWindowTracker : IWindowTracker
{
    private static WindowsWindowTracker? s_instance;
    private readonly Thread _thread;
    private uint _threadId;
    private uint _lastPid;

    public WindowsWindowTracker()
    {
        s_instance = this;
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
        if (s_instance is not { } self || idObject != 0)
            return;
        var app = self.GetForegroundApp();
        if (eventType == EVENT_SYSTEM_FOREGROUND && app?.ProcessId == (int)self._lastPid)
            return;
        self._lastPid = (uint)(app?.ProcessId ?? 0);
        ThreadPool.QueueUserWorkItem(_ => self.ForegroundChanged?.Invoke(app));
    }

    public AppInfo? GetForegroundApp() => Describe(GetForegroundWindow());

    private static AppInfo? Describe(nint hwnd)
    {
        if (hwnd == 0)
            return null;
        GetWindowThreadProcessId(hwnd, out var pid);
        var path = ProcessPath(pid);
        if (path is null)
            return null;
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

        s_windows = [];
        EnumWindows((nint)(delegate* unmanaged<nint, nint, int>)&EnumCallback, 0);
        var apps = new Dictionary<uint, AppInfo>();
        foreach (var hwnd in s_windows)
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (apps.ContainsKey(pid))
                continue;
            if (Describe(hwnd) is { } app)
                apps[pid] = app;
        }
        return [.. apps.Values];
    }

    [ThreadStatic]
    private static List<nint>? s_windows;

    [UnmanagedCallersOnly]
    private static int EnumCallback(nint hwnd, nint lParam)
    {
        // Visible, not minimized, not a tool window, no owner: an app window (v1 "foreground only").
        if (IsWindowVisible(hwnd) && !IsIconic(hwnd) && GetWindow(hwnd, 4 /* GW_OWNER */) == 0
            && (GetWindowLongPtr(hwnd, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) == 0)
            s_windows?.Add(hwnd);
        return 1;
    }

    public bool IsForegroundFullscreen()
    {
        // D3D exclusive fullscreen / presentation mode.
        if (SHQueryUserNotificationState(out var state) == 0 && state is 3 or 4)
            return true;

        var hwnd = GetForegroundWindow();
        if (hwnd == 0 || hwnd == GetShellWindow() || hwnd == GetDesktopWindow())
            return false;
        var cls = ClassName(hwnd);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd")
            return false;
        if (!GetWindowRect(hwnd, out var rect))
            return false;
        var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        if (!GetMonitorInfoW(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), ref info))
            return false;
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
            PostThreadMessageW(_threadId, WM_QUIT, 0, 0);
    }
}

/// <summary>Light/dark from the registry (apps theme for UI/OSD, system theme for the taskbar icon).</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsTheme : IThemeService, IDisposable
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private readonly Timer _timer;

    public WindowsTheme()
    {
        Read();
        _timer = new Timer(_ =>
        {
            var (dark, systemDark) = (IsDark, IsSystemDark);
            Read();
            if (dark != IsDark || systemDark != IsSystemDark)
                Changed?.Invoke();
        }, null, 2000, 2000);
    }

    public bool IsDark { get; private set; }

    public bool IsSystemDark { get; private set; }

    public event Action? Changed;

    private void Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        IsDark = key?.GetValue("AppsUseLightTheme") is int apps ? apps == 0 : false;
        IsSystemDark = key?.GetValue("SystemUsesLightTheme") is int system ? system == 0 : true;
    }

    public void Dispose() => _timer.Dispose();
}

/// <summary>
/// Start on boot: the HKCU Run key by default (shows in Task Manager ▸ Startup apps), or a Task
/// Scheduler task with highest privileges for "Start as administrator" (the reason v1 used tasks).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsAutostart : IAutostartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "MicMute";
    private const string TaskName = "MicMute";

    public bool IsEnabled => (RunKeyPresent() && !DisabledInTaskManager()) || TaskExists();

    public bool SupportsElevated => true;

    public bool IsElevated => TaskExists();

    public static bool IsProcessElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static bool RunKeyPresent()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    /// <summary>Task Manager stores "disabled" as a StartupApproved value whose first byte is odd.</summary>
    private static bool DisabledInTaskManager()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ApprovedKey);
        return key?.GetValue(ValueName) is byte[] { Length: > 0 } data && (data[0] & 1) == 1;
    }

    private static bool TaskExists() => RunSchtasks($"/Query /TN \"{TaskName}\"", out _) == 0;

    public string? SetEnabled(bool enabled, bool elevated, string arguments)
    {
        var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "MicMute.exe");
        try
        {
            // Only one mechanism at a time.
            using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
                run.DeleteValue(ValueName, throwOnMissingValue: false);
            if (TaskExists())
                RunSchtasks($"/Delete /TN \"{TaskName}\" /F", out _);
            if (!enabled)
                return null;

            if (!elevated)
            {
                using var run = Registry.CurrentUser.CreateSubKey(RunKey);
                run.SetValue(ValueName, $"\"{exe}\" {arguments}".Trim());
                using var approved = Registry.CurrentUser.CreateSubKey(ApprovedKey);
                approved.SetValue(ValueName, new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                return null;
            }

            var xml = $"""
                <?xml version="1.0" encoding="UTF-16"?>
                <Task version="1.3" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
                  <RegistrationInfo><Description>Start MicMute at sign-in (as administrator)</Description></RegistrationInfo>
                  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{WindowsIdentity.GetCurrent().Name}</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>
                  <Principals><Principal id="Author"><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
                  <Settings>
                    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                    <Priority>4</Priority>
                  </Settings>
                  <Actions Context="Author"><Exec><Command>{System.Security.SecurityElement.Escape(exe)}</Command><Arguments>{System.Security.SecurityElement.Escape(arguments)}</Arguments><WorkingDirectory>{System.Security.SecurityElement.Escape(Path.GetDirectoryName(exe))}</WorkingDirectory></Exec></Actions>
                </Task>
                """;
            var file = Path.Combine(Path.GetTempPath(), $"micmute-task-{Environment.ProcessId}.xml");
            File.WriteAllText(file, xml, Encoding.Unicode);
            try
            {
                // Creating a highest-privileges task needs elevation: schtasks runs through UAC if we aren't elevated.
                var code = IsProcessElevated()
                    ? RunSchtasks($"/Create /TN \"{TaskName}\" /XML \"{file}\" /F", out var output)
                    : RunElevated("schtasks.exe", $"/Create /TN \"{TaskName}\" /XML \"{file}\" /F", out output);
                return code == 0 ? null : $"schtasks failed ({code}): {output}";
            }
            finally
            {
                File.Delete(file);
            }
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    private static int RunSchtasks(string args, out string output)
    {
        var info = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        using var process = Process.Start(info)!;
        output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(10_000);
        return process.ExitCode;
    }

    private static int RunElevated(string file, string args, out string output)
    {
        output = string.Empty;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })!;
            process.WaitForExit(30_000);
            return process.ExitCode;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            output = "The administrator prompt was cancelled.";
            return 1223;
        }
    }

    /// <summary>Folders of the exe referenced by v1's scheduled task or Startup shortcut (to find old configs).</summary>
    public static IEnumerable<string> FindLegacyInstallDirectories()
    {
        if (RunSchtasks($"/Query /TN \"{TaskName}\" /XML", out var xml) == 0)
        {
            var start = xml.IndexOf("<Command>", StringComparison.Ordinal);
            var end = xml.IndexOf("</Command>", StringComparison.Ordinal);
            if (start >= 0 && end > start)
            {
                var command = xml[(start + 9)..end].Trim('"');
                if (Path.GetDirectoryName(command) is { } dir)
                    yield return dir;
            }
        }
        var shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "MicMute.lnk");
        if (File.Exists(shortcut) && ShortcutTarget(shortcut) is { } target && Path.GetDirectoryName(target) is { } shortcutDir)
            yield return shortcutDir;
    }

    /// <summary>Reads the target path from a .lnk file (LinkInfo local base path).</summary>
    private static string? ShortcutTarget(string lnk)
    {
        try
        {
            var bytes = File.ReadAllBytes(lnk);
            var flags = BitConverter.ToUInt32(bytes, 0x14);
            var offset = 0x4C;
            if ((flags & 0x1) != 0)
                offset += 2 + BitConverter.ToUInt16(bytes, offset); // skip IDList
            if ((flags & 0x2) == 0)
                return null;
            var localPathOffset = BitConverter.ToUInt32(bytes, offset + 0x10);
            var start = offset + (int)localPathOffset;
            var end = Array.IndexOf(bytes, (byte)0, start);
            return Encoding.Default.GetString(bytes, start, end - start);
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>Feedback sounds via waveOut (selectable output device, embedded or custom WAV files).</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe partial class WaveOutSoundPlayer : ISoundPlayer
{
    private readonly Dictionary<string, WavFile> _cache = [];
    private nint _device;
    private string? _deviceName;
    private readonly Lock _lock = new();

    public void Prepare(string? device)
    {
        foreach (var kind in Enum.GetValues<SoundKind>())
            Load(kind, null);
    }

    public void Play(SoundKind kind, string? customFile, string? device, int volume)
    {
        var wav = Load(kind, customFile);
        if (wav is null)
            return;
        ThreadPool.QueueUserWorkItem(_ => PlayBlocking(wav, device, volume));
    }

    private WavFile? Load(SoundKind kind, string? customFile)
    {
        var key = customFile ?? kind.ToString();
        lock (_lock)
        {
            if (_cache.TryGetValue(key, out var cached))
                return cached;
        }
        try
        {
            var bytes = customFile is not null && customFile.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                ? File.ReadAllBytes(customFile)
                : BuiltInResources.ReadSound(kind);
            var wav = WavFile.Parse(bytes);
            lock (_lock)
                _cache[key] = wav;
            return wav;
        }
        catch (Exception ex)
        {
            Log.Warn("Sound", $"Can't load sound: {ex.Message}");
            return null;
        }
    }

    private void PlayBlocking(WavFile wav, string? device, int volume)
    {
        lock (_lock)
        {
            var pcm = wav.ToPcm16();
            var scale = Math.Clamp(volume, 0, 100) / 100.0;
            if (scale < 1)
            {
                for (var i = 0; i < pcm.Length; i++)
                    pcm[i] = (short)(pcm[i] * scale);
            }

            if (_device != 0 && _deviceName != device)
            {
                waveOutReset(_device);
                waveOutClose(_device);
                _device = 0;
            }

            var format = new WAVEFORMATEX
            {
                wFormatTag = 1,
                nChannels = (ushort)wav.Channels,
                nSamplesPerSec = (uint)wav.SampleRate,
                wBitsPerSample = 16,
                nBlockAlign = (ushort)(wav.Channels * 2),
                nAvgBytesPerSec = (uint)(wav.SampleRate * wav.Channels * 2),
            };
            if (_device != 0)
            {
                waveOutReset(_device); // a new sound silences the previous one (v1)
                waveOutClose(_device);
                _device = 0;
            }
            nint opened;
            if (waveOutOpen(&opened, FindDevice(device), &format, 0, 0, 0) != 0)
                return;
            var handle = opened;
            _device = handle;
            _deviceName = device;

            var buffer = Marshal.AllocHGlobal(pcm.Length * 2);
            Marshal.Copy(pcm, 0, buffer, pcm.Length);
            var header = (WAVEHDR*)NativeMemory.AllocZeroed((nuint)sizeof(WAVEHDR));
            header->lpData = buffer;
            header->dwBufferLength = (uint)(pcm.Length * 2);
            waveOutPrepareHeader(handle, header, (uint)sizeof(WAVEHDR));
            waveOutWrite(handle, header, (uint)sizeof(WAVEHDR));
            var duration = pcm.Length * 1000 / Math.Max(1, wav.SampleRate * wav.Channels);
            Task.Delay(duration + 200).ContinueWith(_ =>
            {
                waveOutUnprepareHeader(handle, header, (uint)sizeof(WAVEHDR));
                NativeMemory.Free(header);
                Marshal.FreeHGlobal(buffer);
            });
        }
    }

    private static uint FindDevice(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return uint.MaxValue; // WAVE_MAPPER
        var count = waveOutGetNumDevs();
        for (uint i = 0; i < count; i++)
        {
            WAVEOUTCAPSW caps;
            if (waveOutGetDevCapsW(i, &caps, (uint)sizeof(WAVEOUTCAPSW)) != 0)
                continue;
            var deviceName = new string(caps.szPname);
            // MME names are cut to 31 characters, so match either way round.
            if (name.Contains(deviceName, StringComparison.OrdinalIgnoreCase) || deviceName.Contains(name, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return uint.MaxValue;
    }

    public void Dispose()
    {
        if (_device != 0)
            waveOutClose(_device);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEHDR
    {
        public nint lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public nint dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public nint lpNext;
        public nint reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WAVEOUTCAPSW
    {
        public ushort wMid;
        public ushort wPid;
        public uint vDriverVersion;
        public fixed char szPname[32];
        public uint dwFormats;
        public ushort wChannels;
        public ushort wReserved1;
        public uint dwSupport;
    }

    [LibraryImport("winmm.dll")] private static partial uint waveOutGetNumDevs();
    [LibraryImport("winmm.dll")] private static partial uint waveOutGetDevCapsW(nuint device, WAVEOUTCAPSW* caps, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutOpen(nint* handle, uint device, WAVEFORMATEX* format, nint callback, nint instance, uint flags);
    [LibraryImport("winmm.dll")] private static partial uint waveOutPrepareHeader(nint handle, WAVEHDR* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutUnprepareHeader(nint handle, WAVEHDR* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutWrite(nint handle, WAVEHDR* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutReset(nint handle);
    [LibraryImport("winmm.dll")] private static partial uint waveOutClose(nint handle);
}
