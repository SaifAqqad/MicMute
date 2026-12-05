using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Feedback;
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;

namespace MicMute.Integrations.OpenRgb;

/// <summary>
/// Sets RGB devices through the OpenRGB SDK server (TCP 6742). OpenRGB supports ASUS Aura and many
/// other brands on Windows, Linux and macOS. Latest color wins; never blocks the caller.
/// </summary>
public sealed class OpenRgbLighting : ILightingService
{
    private const string Source = "OpenRGB";
    private const uint RequestControllerCount = 0;
    private const uint RequestControllerData = 1;
    private const uint SetClientName = 50;
    private const uint UpdateLeds = 1050;
    private const uint SetCustomMode = 1100;

    private readonly string _host;
    private readonly int _port;
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _cts = new();
    private PendingColor? _pending;
    private TcpClient? _client;
    private NetworkStream? _stream;
    private List<(uint Index, string Name, int Leds)> _controllers = [];
    private DateTime _lastProbe = DateTime.MinValue;
    private bool _available;

    public OpenRgbLighting(string host = "127.0.0.1", int port = 6742)
    {
        _host = host;
        _port = port;
        _ = Task.Run(WorkerAsync);
    }

    public string Kind => "OpenRGB";

    /// <summary>True when an OpenRGB server answered recently (checked lazily, at most every 10 s).</summary>
    public bool IsAvailable
    {
        get
        {
            if (!_available && DateTime.UtcNow - _lastProbe > TimeSpan.FromSeconds(10))
            {
                _lastProbe = DateTime.UtcNow;
                _available = Probe();
            }
            return _available;
        }
    }

    public bool IsPaused { get; set; }

    public void SetColor(string hexColor, string? deviceFilter = null)
    {
        Volatile.Write(ref _pending, new PendingColor(hexColor, deviceFilter));
        if (_signal.CurrentCount == 0)
        {
            _signal.Release();
        }
    }

    public void Reset()
    {
        Disconnect();
        _controllers = [];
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

    private async Task WorkerAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            await _signal.WaitAsync(_cts.Token).ConfigureAwait(false);
            var pending = Interlocked.Exchange(ref _pending, null);
            if (pending is null)
            {
                continue;
            }

            var request = pending;
            try
            {
                await ApplyAsync(request.Color, request.Filter).ConfigureAwait(false);
                _available = true;
            }
            catch (Exception ex)
            {
                _available = false;
                Log.Debug(Source, $"Couldn't set color: {ex.Message}");
                Disconnect();
            }
        }
    }

    private async Task ApplyAsync(string hex, string? filter)
    {
        await EnsureConnectedAsync().ConfigureAwait(false);
        var (r, g, b) = ParseColor(hex);
        foreach (var (index, name, leds) in _controllers)
        {
            if (!string.IsNullOrEmpty(filter) && !name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            await SendAsync(index, SetCustomMode, []).ConfigureAwait(false);
            var payload = new byte[4 + 2 + (leds * 4)];
            BinaryPrimitives.WriteUInt32LittleEndian(payload, (uint)payload.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(4), (ushort)leds);
            for (var i = 0; i < leds; i++)
            {
                payload[6 + (i * 4)] = r;
                payload[7 + (i * 4)] = g;
                payload[8 + (i * 4)] = b;
            }
            await SendAsync(index, UpdateLeds, payload).ConfigureAwait(false);
        }
    }

    private async Task EnsureConnectedAsync()
    {
        if (_stream is not null && _client is { Connected: true })
        {
            return;
        }

        _client = new TcpClient { NoDelay = true };
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
        {
            await _client.ConnectAsync(_host, _port, timeout.Token).ConfigureAwait(false);
        }

        _stream = _client.GetStream();
        await SendAsync(0, SetClientName, Encoding.ASCII.GetBytes("MicMute\0")).ConfigureAwait(false);

        await SendAsync(0, RequestControllerCount, []).ConfigureAwait(false);
        var count = BinaryPrimitives.ReadUInt32LittleEndian(await ReceiveAsync(RequestControllerCount).ConfigureAwait(false));
        var controllers = new List<(uint, string, int)>();
        for (uint i = 0; i < count; i++)
        {
            await SendAsync(i, RequestControllerData, []).ConfigureAwait(false);
            var data = await ReceiveAsync(RequestControllerData).ConfigureAwait(false);
            controllers.Add((i, ReadName(data), CountLeds(data)));
        }
        _controllers = controllers;
        Log.Info(Source, $"Connected to OpenRGB ({controllers.Count} devices)");
    }

    /// <summary>Controller blob: u32 size, i32 type, u16 name length, name…</summary>
    private static string ReadName(byte[] data)
    {
        if (data.Length < 10)
        {
            return string.Empty;
        }

        var length = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(8));
        return Encoding.UTF8.GetString(data, 10, Math.Max(0, Math.Min(length, data.Length - 10) - 1));
    }

    /// <summary>The blob ends with u16 color count + 4 bytes per color (one per LED); find it from the end.</summary>
    private static int CountLeds(byte[] data)
    {
        for (var k = 0; k <= (data.Length - 2) / 4; k++)
        {
            var offset = data.Length - 2 - (k * 4);
            if (offset >= 0 && BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset)) == k)
            {
                return k;
            }
        }
        return 0;
    }

    private async Task SendAsync(uint device, uint packet, byte[] payload)
    {
        var header = new byte[16];
        "ORGB"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), device);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8), packet);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(12), (uint)payload.Length);
        await _stream!.WriteAsync(header).ConfigureAwait(false);
        if (payload.Length > 0)
        {
            await _stream.WriteAsync(payload).ConfigureAwait(false);
        }
    }

    private async Task<byte[]> ReceiveAsync(uint expectedPacket)
    {
        while (true)
        {
            var header = new byte[16];
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
            {
                await _stream!.ReadExactlyAsync(header, timeout.Token).ConfigureAwait(false);
            }

            var packet = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8));
            var size = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12));
            var payload = new byte[size];
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
            {
                await _stream.ReadExactlyAsync(payload, timeout.Token).ConfigureAwait(false);
            }

            if (packet == expectedPacket)
            {
                return payload;
            }
        }
    }

    public static (byte R, byte G, byte B) ParseColor(string hex)
    {
        hex = hex.TrimStart('#');
        if (hex.Length != 6 || !uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var value))
        {
            return (255, 87, 45);
        }

        return ((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    private void Disconnect()
    {
        _stream?.Dispose();
        _client?.Dispose();
        _stream = null;
        _client = null;
    }

    public void Dispose()
    {
        _cts.Cancel();
        Disconnect();
    }
}