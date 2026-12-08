using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MicMute.Integrations.Tests.OpenRgb;

/// <summary>
/// Just enough of the OpenRGB SDK server: protocol negotiation, controller data in the protocol 0
/// layout, LED updates (recorded) and device list announcements.
/// </summary>
internal sealed class FakeOpenRgbServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cts = new();
    private readonly Lock _lock = new();
    private readonly List<LedWrite> _writes = [];
    private readonly Task _accepting;
    private NetworkStream? _client;
    private List<FakeDevice> _devices;

    public FakeOpenRgbServer(params FakeDevice[] devices)
    {
        _devices = [.. devices];
        _listener.Start();
        _accepting = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Like a server older than protocol 1: no version reply, no announcements.</summary>
    public bool Announces { get; init; } = true;

    public int Connections { get; private set; }

    public IReadOnlyList<LedWrite> Writes
    {
        get
        {
            lock (_lock)
            {
                return [.. _writes];
            }
        }
    }

    public void ClearWrites()
    {
        lock (_lock)
        {
            _writes.Clear();
        }
    }

    /// <summary>Replaces the device list and, like OpenRGB after a rescan, tells the client.</summary>
    public async Task SetDevicesAsync(params FakeDevice[] devices)
    {
        lock (_lock)
        {
            _devices = [.. devices];
        }

        if (Announces && _client is { } client)
        {
            await SendAsync(client, 0, 100, []);
        }
    }

    /// <summary>Drops the client, as when OpenRGB quits; the listener stays, as when it starts again.</summary>
    public void DropClient()
    {
        _client?.Socket.Close();
        _client = null;
    }

    public async Task<LedWrite> WaitForWriteAsync(Func<LedWrite, bool> match)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (Writes.FirstOrDefault(match) is { } write)
            {
                return write;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException("No matching LED update");
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                var socket = await _listener.AcceptTcpClientAsync(_cts.Token);
                Connections++;
                _client = socket.GetStream();
                _ = ServeAsync(_client);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task ServeAsync(NetworkStream stream)
    {
        try
        {
            var header = new byte[16];
            while (true)
            {
                await stream.ReadExactlyAsync(header, _cts.Token);
                var device = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
                var packet = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8));
                var payload = new byte[BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12))];
                await stream.ReadExactlyAsync(payload, _cts.Token);
                await HandleAsync(stream, device, packet, payload);
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException or SocketException)
        {
        }
    }

    private async Task HandleAsync(NetworkStream stream, uint device, uint packet, byte[] payload)
    {
        List<FakeDevice> devices;
        lock (_lock)
        {
            devices = _devices;
        }

        switch (packet)
        {
            case 0:
                await SendAsync(stream, 0, 0, U32((uint)devices.Count));
                break;
            case 1:
                await SendAsync(stream, device, 1, Describe(devices[(int)device]));
                break;
            case 40 when Announces:
                await SendAsync(stream, 0, 40, U32(4));
                break;
            case 1050:
                Record(devices[(int)device].Name, null, payload.AsSpan(6));
                break;
            case 1051:
                Record(devices[(int)device].Name, (int)BinaryPrimitives.ReadUInt32LittleEndian(payload.AsSpan(4)), payload.AsSpan(10));
                break;
        }
    }

    private void Record(string device, int? zone, ReadOnlySpan<byte> colors)
    {
        var values = new uint[colors.Length / 4];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = BinaryPrimitives.ReadUInt32LittleEndian(colors[(i * 4)..]);
        }

        lock (_lock)
        {
            _writes.Add(new LedWrite(device, zone, values));
        }
    }

    private static async Task SendAsync(NetworkStream stream, uint device, uint packet, byte[] payload)
    {
        var buffer = new byte[16 + payload.Length];
        "ORGB"u8.CopyTo(buffer);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4), device);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(8), packet);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(12), (uint)payload.Length);
        payload.CopyTo(buffer, 16);
        await stream.WriteAsync(buffer);
    }

    /// <summary>Controller data, protocol 0 layout.</summary>
    internal static byte[] Describe(FakeDevice device)
    {
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        writer.Write(0u); // size, patched below
        writer.Write(device.Type);
        foreach (var text in new[] { device.Name, "A test device", "1.0", string.Empty, "HID: /dev/hidraw0" })
        {
            WriteString(writer, text);
        }

        writer.Write((ushort)1); // modes
        writer.Write(0); // active mode
        WriteString(writer, "Direct");
        for (var i = 0; i < 9; i++)
        {
            writer.Write(0u);
        }

        writer.Write((ushort)0); // mode colors

        writer.Write((ushort)device.Zones.Length);
        foreach (var (name, leds) in device.Zones)
        {
            WriteString(writer, name);
            writer.Write(0); // type
            writer.Write((uint)leds);
            writer.Write((uint)leds);
            writer.Write((uint)leds);
            writer.Write((ushort)0); // no matrix
        }

        var total = device.Zones.Sum(z => z.Leds);
        writer.Write((ushort)total);
        for (var i = 0; i < total; i++)
        {
            WriteString(writer, $"LED {i}");
            writer.Write(0u);
        }

        writer.Write((ushort)total);
        for (var i = 0; i < total; i++)
        {
            writer.Write(0u);
        }

        writer.Flush();
        var bytes = data.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)bytes.Length);
        return bytes;
    }

    private static void WriteString(BinaryWriter writer, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text + "\0");
        writer.Write((ushort)bytes.Length);
        writer.Write(bytes);
    }

    private static byte[] U32(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return bytes;
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();
        _listener.Stop();
        DropClient();
        await _accepting;
        _cts.Dispose();
    }
}