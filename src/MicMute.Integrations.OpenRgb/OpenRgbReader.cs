using System.Buffers.Binary;
using System.Text;

namespace MicMute.Integrations.OpenRgb;

/// <summary>Reads the little-endian fields of an OpenRGB packet; throws once it runs past the end.</summary>
internal sealed class OpenRgbReader(byte[] data)
{
    private int _position;

    public ushort U16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

    public uint U32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

    public int I32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    /// <summary>A u16 byte count, then that many bytes ending in a NUL.</summary>
    public string String()
    {
        var bytes = Take(U16());
        return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
    }

    public void Skip(int count) => Take(count);

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count < 0 || _position + count > data.Length)
        {
            throw new InvalidDataException("OpenRGB packet ended early");
        }

        var span = data.AsSpan(_position, count);
        _position += count;
        return span;
    }
}