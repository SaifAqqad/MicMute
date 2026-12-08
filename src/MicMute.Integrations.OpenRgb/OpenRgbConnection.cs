using System.Buffers.Binary;
using System.Net.Sockets;

namespace MicMute.Integrations.OpenRgb;

/// <summary>One session with an OpenRGB SDK server. Only the lighting worker uses it, one call at a time.</summary>
internal sealed class OpenRgbConnection : IDisposable
{
    private const uint RequestControllerCount = 0;
    private const uint RequestControllerData = 1;
    private const uint RequestProtocolVersion = 40;
    private const uint SetClientName = 50;
    private const uint DeviceListUpdated = 100;
    private const uint UpdateLeds = 1050;
    private const uint UpdateZoneLeds = 1051;
    private const uint SetCustomMode = 1100;

    /// <summary>
    /// Protocol 1 is the first where the server announces device list changes. Controller data is
    /// still requested in the protocol 0 layout, so nothing newer needs reading.
    /// </summary>
    private const uint ClientProtocol = 1;

    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(3);

    private readonly TcpClient _client;
    private readonly NetworkStream _stream;

    private OpenRgbConnection(TcpClient client)
    {
        _client = client;
        _stream = client.GetStream();
    }

    /// <summary>Set when the server said its device list changed; the worker clears it after re-reading.</summary>
    public bool DeviceListChanged { get; set; }

    public static async Task<OpenRgbConnection> ConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        var client = new TcpClient { NoDelay = true };
        try
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(2));
                await client.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false);
            }

            var connection = new OpenRgbConnection(client);
            await connection.HandshakeAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private async Task HandshakeAsync(CancellationToken cancellationToken)
    {
        await SendAsync(0, SetClientName, "MicMute\0"u8.ToArray(), cancellationToken).ConfigureAwait(false);

        var version = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(version, ClientProtocol);
        await SendAsync(0, RequestProtocolVersion, version, cancellationToken).ConfigureAwait(false);

        // Servers older than protocol 1 don't answer; they work, they just never announce changes.
        if (await WaitForDataAsync(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false))
        {
            await ReceiveAsync(RequestProtocolVersion, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<int> GetControllerCountAsync(CancellationToken cancellationToken)
    {
        await SendAsync(0, RequestControllerCount, [], cancellationToken).ConfigureAwait(false);
        var reply = await ReceiveAsync(RequestControllerCount, cancellationToken).ConfigureAwait(false);
        return (int)BinaryPrimitives.ReadUInt32LittleEndian(reply);
    }

    public async Task<IReadOnlyList<OpenRgbController>> GetControllersAsync(CancellationToken cancellationToken)
    {
        var count = await GetControllerCountAsync(cancellationToken).ConfigureAwait(false);
        var controllers = new List<OpenRgbController>(count);
        for (uint i = 0; i < count; i++)
        {
            // No version in the request: the reply uses the protocol 0 layout.
            await SendAsync(i, RequestControllerData, [], cancellationToken).ConfigureAwait(false);
            var data = await ReceiveAsync(RequestControllerData, cancellationToken).ConfigureAwait(false);
            controllers.Add(OpenRgbController.Parse(i, data));
        }

        return controllers;
    }

    public Task SetCustomModeAsync(uint controller, CancellationToken cancellationToken) =>
        SendAsync(controller, SetCustomMode, [], cancellationToken);

    /// <summary>Sets every LED of a controller: u32 size, u16 count, then RGBx per LED.</summary>
    public Task UpdateLedsAsync(uint controller, ReadOnlySpan<uint> colors, CancellationToken cancellationToken)
    {
        var payload = new byte[4 + 2 + (colors.Length * 4)];
        BinaryPrimitives.WriteUInt32LittleEndian(payload, (uint)payload.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(4), (ushort)colors.Length);
        for (var i = 0; i < colors.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(6 + (i * 4)), colors[i]);
        }

        return SendAsync(controller, UpdateLeds, payload, cancellationToken);
    }

    /// <summary>Sets one zone to one color: u32 size, u32 zone, u16 count, then RGBx per LED.</summary>
    public Task UpdateZoneLedsAsync(uint controller, int zone, int leds, uint color, CancellationToken cancellationToken)
    {
        var payload = new byte[4 + 4 + 2 + (leds * 4)];
        BinaryPrimitives.WriteUInt32LittleEndian(payload, (uint)payload.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(4), (uint)zone);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(8), (ushort)leds);
        for (var i = 0; i < leds; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(10 + (i * 4)), color);
        }

        return SendAsync(controller, UpdateZoneLeds, payload, cancellationToken);
    }

    /// <summary>Reads whatever the server sent on its own, which is only ever change announcements.</summary>
    public async Task DrainAsync(CancellationToken cancellationToken)
    {
        while (_client.Available >= 16)
        {
            await ReadPacketAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<bool> WaitForDataAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (_client.Available == 0)
        {
            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            await Task.Delay(20, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    private async Task SendAsync(uint device, uint packet, byte[] payload, CancellationToken cancellationToken)
    {
        // Header and payload in one write, so the server never sees half a packet.
        var buffer = new byte[16 + payload.Length];
        "ORGB"u8.CopyTo(buffer);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4), device);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(8), packet);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(12), (uint)payload.Length);
        payload.CopyTo(buffer, 16);
        await _stream.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
    }

    private async Task<byte[]> ReceiveAsync(uint expectedPacket, CancellationToken cancellationToken)
    {
        while (true)
        {
            var (packet, payload) = await ReadPacketAsync(cancellationToken).ConfigureAwait(false);
            if (packet == expectedPacket)
            {
                return payload;
            }
        }
    }

    private async Task<(uint Packet, byte[] Payload)> ReadPacketAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ReplyTimeout);

        var header = new byte[16];
        await _stream.ReadExactlyAsync(header, timeout.Token).ConfigureAwait(false);
        if (!header.AsSpan(0, 4).SequenceEqual("ORGB"u8))
        {
            throw new InvalidDataException("Not an OpenRGB packet");
        }

        var packet = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8));
        var size = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12));
        var payload = new byte[size];
        await _stream.ReadExactlyAsync(payload, timeout.Token).ConfigureAwait(false);
        if (packet == DeviceListUpdated)
        {
            DeviceListChanged = true;
        }

        return (packet, payload);
    }

    public void Dispose()
    {
        _stream.Dispose();
        _client.Dispose();
    }
}