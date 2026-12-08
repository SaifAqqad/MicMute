using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Feedback;
using System.Collections.Concurrent;
using System.Net.Sockets;

namespace MicMute.Integrations.OpenRgb;

/// <summary>
/// Sets RGB devices through the OpenRGB SDK server (TCP 6742). OpenRGB supports ASUS Aura and many
/// other brands on Windows, Linux and macOS. It keeps the colors the actions asked for and applies
/// them again when OpenRGB's device list changes (a device plugged back in, a rescan) or OpenRGB
/// restarts. Latest colors win; never blocks the caller.
/// </summary>
public sealed class OpenRgbLighting : ILightingService
{
    private const string Source = "OpenRGB";

    private readonly string _host;
    private readonly int _port;

    /// <summary>How often to try again while OpenRGB isn't running but colors are waiting.</summary>
    private readonly TimeSpan _retryInterval;

    /// <summary>How often to compare the device count, for servers that don't announce changes.</summary>
    private readonly TimeSpan _pollInterval;

    /// <summary>A rescan announces every device it finds; wait for the list to settle before re-reading it.</summary>
    private readonly TimeSpan _settleDelay;

    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentQueue<TaskCompletionSource<IReadOnlyList<LightingDevice>?>> _listRequests = new();
    private IReadOnlyList<LightingRequest> _requests = [];
    private volatile bool _dirty;
    private volatile bool _resetRequested;
    private volatile bool _paused;
    private volatile bool _connected;
    private bool _probed;
    private DateTime _lastProbe = DateTime.MinValue;

    // Owned by the worker.
    private OpenRgbConnection? _connection;
    private IReadOnlyList<OpenRgbController> _controllers = [];
    private DateTime _nextConnect = DateTime.MinValue;
    private DateTime _nextPoll;
    private DateTime? _listChangedAt;
    private bool _reapply;
    private bool _unreachableLogged;

    public OpenRgbLighting(string host = "127.0.0.1", int port = 6742)
        : this(host, port, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(750))
    {
    }

    /// <summary>With shorter waits, for tests.</summary>
    internal OpenRgbLighting(string host, int port, TimeSpan retryInterval, TimeSpan pollInterval, TimeSpan settleDelay)
    {
        _host = host;
        _port = port;
        _retryInterval = retryInterval;
        _pollInterval = pollInterval;
        _settleDelay = settleDelay;
        _ = Task.Run(RunAsync);
    }

    public string Kind => "OpenRGB";

    /// <summary>True while connected, or when an OpenRGB server answered a probe (at most every 10 s).</summary>
    public bool IsAvailable
    {
        get
        {
            if (_connected)
            {
                return true;
            }

            if (DateTime.UtcNow - _lastProbe > TimeSpan.FromSeconds(10))
            {
                _lastProbe = DateTime.UtcNow;
                _probed = Probe();
            }
            return _probed;
        }
    }

    public bool IsPaused
    {
        get => _paused;
        set
        {
            _paused = value;
            if (!value)
            {
                _dirty = true;
                Wake();
            }
        }
    }

    public void SetColors(IReadOnlyList<LightingRequest> requests)
    {
        Volatile.Write(ref _requests, [.. requests]);
        _dirty = true;
        Wake();
    }

    /// <summary>Reconnects, re-reads the devices and applies the colors again.</summary>
    public void Reset()
    {
        _resetRequested = true;
        Wake();
    }

    public async Task<IReadOnlyList<LightingDevice>?> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        var request = new TaskCompletionSource<IReadOnlyList<LightingDevice>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _listRequests.Enqueue(request);
        Wake();
        using (cancellationToken.Register(() => request.TrySetCanceled(cancellationToken)))
        {
            return await request.Task.ConfigureAwait(false);
        }
    }

    private void Wake()
    {
        if (_signal.CurrentCount == 0)
        {
            _signal.Release();
        }
    }

    private bool Probe()
    {
        try
        {
            // Cancel rather than abandon the connect: a timed-out connect that's left running faults
            // with "I/O aborted" once the socket is disposed, and nothing would observe it.
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
            using var client = new TcpClient();
            client.ConnectAsync(_host, _port, timeout.Token).AsTask().GetAwaiter().GetResult();
            return client.Connected;
        }
        catch
        {
            return false;
        }
    }

    private async Task RunAsync()
    {
        var cancellationToken = _cts.Token;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await _signal.WaitAsync(NextWait(), cancellationToken).ConfigureAwait(false);
                await StepAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                OnFailure(ex);
            }
        }

        Disconnect();
    }

    private TimeSpan NextWait()
    {
        if (_listChangedAt is not null)
        {
            return _settleDelay / 3;
        }

        if (_connection is not null)
        {
            return TimeSpan.FromSeconds(1); // to read change announcements
        }

        return Volatile.Read(ref _requests).Count > 0 ? _retryInterval : Timeout.InfiniteTimeSpan;
    }

    private async Task StepAsync(CancellationToken cancellationToken)
    {
        // Cleared before reading the requests, so colors set meanwhile are never lost.
        var dirty = _dirty;
        _dirty = false;
        var wanted = Volatile.Read(ref _requests);
        var listing = !_listRequests.IsEmpty;

        if (_resetRequested)
        {
            _resetRequested = false;
            Disconnect();
            _nextConnect = DateTime.MinValue;
        }

        if (wanted.Count == 0 && !listing)
        {
            // Nothing to keep up: let OpenRGB go until an action or the settings need it again.
            Disconnect();
            return;
        }

        var now = DateTime.UtcNow;
        if (_connection is null)
        {
            if (!listing && now < _nextConnect)
            {
                return;
            }

            _nextConnect = now + _retryInterval;
            _connection = await OpenRgbConnection.ConnectAsync(_host, _port, cancellationToken).ConfigureAwait(false);
            _controllers = await _connection.GetControllersAsync(cancellationToken).ConfigureAwait(false);
            _connected = true;
            _unreachableLogged = false;
            _reapply = true;
            _nextPoll = now + _pollInterval;
            Log.Info(Source, $"Connected to OpenRGB ({_controllers.Count} devices)");
        }

        await _connection.DrainAsync(cancellationToken).ConfigureAwait(false);
        if (_connection.DeviceListChanged)
        {
            _connection.DeviceListChanged = false;
            _listChangedAt = now;
        }

        if (_listChangedAt is { } changedAt && now - changedAt >= _settleDelay)
        {
            _listChangedAt = null;
            _controllers = await _connection.GetControllersAsync(cancellationToken).ConfigureAwait(false);
            _reapply = true;
            Log.Info(Source, $"OpenRGB's devices changed ({_controllers.Count} devices)");
        }
        else if (wanted.Count > 0 && _listChangedAt is null && now >= _nextPoll)
        {
            _nextPoll = now + _pollInterval;
            if (await _connection.GetControllerCountAsync(cancellationToken).ConfigureAwait(false) != _controllers.Count)
            {
                _listChangedAt = now;
            }
        }

        if (listing)
        {
            var before = Describe(_controllers);
            _controllers = await _connection.GetControllersAsync(cancellationToken).ConfigureAwait(false);
            _reapply |= Describe(_controllers) != before;
            var devices = ToDevices(_controllers);
            while (_listRequests.TryDequeue(out var request))
            {
                request.TrySetResult(devices);
            }
        }

        if ((dirty || _reapply) && wanted.Count > 0 && !_paused)
        {
            _reapply = false;
            await ApplyAsync(_connection, _controllers, wanted, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Colors each device zone by zone; the last request that covers a zone wins.</summary>
    private static async Task ApplyAsync(OpenRgbConnection connection, IReadOnlyList<OpenRgbController> controllers, IReadOnlyList<LightingRequest> requests, CancellationToken cancellationToken)
    {
        foreach (var controller in controllers)
        {
            var colors = new uint?[controller.Zones.Count];
            var whole = true;
            var any = false;
            for (var z = 0; z < controller.Zones.Count; z++)
            {
                var zone = controller.Zones[z];
                foreach (var request in requests)
                {
                    if (request.Covers(controller.Name, zone.Name))
                    {
                        colors[z] = PackColor(request.Color);
                    }
                }

                any |= colors[z] is not null && zone.LedCount > 0;
                whole &= colors[z] is not null || zone.LedCount == 0;
            }

            if (!any)
            {
                continue;
            }

            await connection.SetCustomModeAsync(controller.Index, cancellationToken).ConfigureAwait(false);
            if (whole)
            {
                var leds = new uint[controller.LedCount];
                for (var z = 0; z < controller.Zones.Count; z++)
                {
                    var zone = controller.Zones[z];
                    var end = Math.Min(zone.Start + zone.LedCount, leds.Length);
                    for (var i = zone.Start; i < end; i++)
                    {
                        leds[i] = colors[z] ?? 0;
                    }
                }

                await connection.UpdateLedsAsync(controller.Index, leds, cancellationToken).ConfigureAwait(false);
                continue;
            }

            for (var z = 0; z < controller.Zones.Count; z++)
            {
                if (colors[z] is { } color && controller.Zones[z].LedCount > 0)
                {
                    await connection.UpdateZoneLedsAsync(controller.Index, z, controller.Zones[z].LedCount, color, cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }

    private void OnFailure(Exception ex)
    {
        if (_connection is not null)
        {
            Log.Info(Source, $"Lost the connection to OpenRGB: {ex.Message}");
        }
        else if (!_unreachableLogged)
        {
            _unreachableLogged = true;
            Log.Debug(Source, $"Can't reach OpenRGB: {ex.Message}");
        }

        Disconnect();
        _listChangedAt = null;
        while (_listRequests.TryDequeue(out var request))
        {
            request.TrySetResult(null);
        }
    }

    /// <summary>Devices by name, as actions store them; devices sharing a name (two RAM sticks) are one entry.</summary>
    internal static IReadOnlyList<LightingDevice> ToDevices(IReadOnlyList<OpenRgbController> controllers) => controllers
        .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
        .Select(g => new LightingDevice(
            g.First().Name,
            KindOf(g.First().Type),
            g.SelectMany(c => c.Zones).Select(z => z.Name).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList()))
        .ToList();

    private static string Describe(IReadOnlyList<OpenRgbController> controllers) =>
        string.Join('\n', controllers.Select(c => c.Name + ":" + string.Join(',', c.Zones.Select(z => $"{z.Name}={z.LedCount}"))));

    /// <summary>OpenRGB's device_type numbers.</summary>
    private static LightingDeviceKind KindOf(int type) => type switch
    {
        0 or 1 or 2 or 3 or 14 or 15 => LightingDeviceKind.Component,
        4 or 11 => LightingDeviceKind.Light,
        5 or 18 => LightingDeviceKind.Keyboard,
        6 => LightingDeviceKind.Mouse,
        8 or 9 => LightingDeviceKind.Headset,
        12 => LightingDeviceKind.Speaker,
        16 => LightingDeviceKind.Microphone,
        20 => LightingDeviceKind.Monitor,
        _ => LightingDeviceKind.Other,
    };

    public static (byte R, byte G, byte B) ParseColor(string hex)
    {
        hex = hex.TrimStart('#');
        if (hex.Length != 6 || !uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var value))
        {
            return (255, 87, 45);
        }

        return ((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    /// <summary>OpenRGB's RGBColor: red in the low byte.</summary>
    private static uint PackColor(string hex)
    {
        var (r, g, b) = ParseColor(hex);
        return r | ((uint)g << 8) | ((uint)b << 16);
    }

    private void Disconnect()
    {
        _connection?.Dispose();
        _connection = null;
        _connected = false;
    }

    public void Dispose() => _cts.Cancel();
}