using System.Buffers.Binary;
using System.Text;

namespace MicMute.Integrations.OpenRgb;

/// <summary>An OpenRGB device as the server last described it.</summary>
/// <param name="Index">Its position in the server's list, which changes when devices come and go.</param>
/// <param name="Type">OpenRGB's device type; -1 when unknown.</param>
internal sealed record OpenRgbController(uint Index, string Name, int Type, IReadOnlyList<OpenRgbZone> Zones, int LedCount)
{
    /// <summary>
    /// Reads a controller data packet in the protocol 0 layout, which every server sends when the
    /// request names no version. A packet it can't follow still yields the name and LED count, as
    /// one zone covering the whole device.
    /// </summary>
    public static OpenRgbController Parse(uint index, byte[] data)
    {
        try
        {
            return ParseFull(index, data);
        }
        catch (InvalidDataException)
        {
            var leds = CountLeds(data);
            return new OpenRgbController(index, ReadName(data), -1, [new OpenRgbZone(string.Empty, 0, leds)], leds);
        }
    }

    private static OpenRgbController ParseFull(uint index, byte[] data)
    {
        var reader = new OpenRgbReader(data);
        reader.U32(); // packet size
        var type = reader.I32();
        var name = reader.String();
        reader.String(); // description
        reader.String(); // version
        reader.String(); // serial
        reader.String(); // location

        var modes = reader.U16();
        reader.I32(); // active mode
        for (var i = 0; i < modes; i++)
        {
            reader.String();
            reader.Skip(4 * 9); // value, flags, speed min/max, colors min/max, speed, direction, color mode
            reader.Skip(reader.U16() * 4);
        }

        var zoneCount = reader.U16();
        var zones = new List<OpenRgbZone>(zoneCount);
        var start = 0;
        for (var i = 0; i < zoneCount; i++)
        {
            var zoneName = reader.String();
            reader.Skip(4 * 3); // type, LED min/max
            var leds = (int)reader.U32();
            reader.Skip(reader.U16()); // matrix map: height, width, cells
            zones.Add(new OpenRgbZone(zoneName, start, leds));
            start += leds;
        }

        var ledCount = reader.U16();
        if (ledCount != start && zoneCount > 0)
        {
            throw new InvalidDataException("Zone sizes don't add up to the LED count");
        }

        if (zoneCount == 0)
        {
            zones.Add(new OpenRgbZone(string.Empty, 0, ledCount));
        }

        return new OpenRgbController(index, name, type, zones, ledCount);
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
}