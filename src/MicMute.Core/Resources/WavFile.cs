using MicMute.Core.Platform;
using System.Reflection;

namespace MicMute.Core.Resources;

/// <summary>Minimal RIFF/WAVE reader (PCM 8/16/24/32-bit and IEEE float).</summary>
public sealed class WavFile
{
    public int Channels { get; private init; }

    public int SampleRate { get; private init; }

    public int BitsPerSample { get; private init; }

    public bool IsFloat { get; private init; }

    public byte[] Data { get; private init; } = [];

    public static WavFile Parse(byte[] bytes)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        if (new string(reader.ReadChars(4)) != "RIFF")
        {
            throw new InvalidDataException("Not a RIFF file");
        }

        reader.ReadInt32();
        if (new string(reader.ReadChars(4)) != "WAVE")
        {
            throw new InvalidDataException("Not a WAVE file");
        }

        int channels = 0, rate = 0, bits = 0, format = 0;
        byte[]? data = null;
        while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
        {
            var id = new string(reader.ReadChars(4));
            var size = reader.ReadInt32();
            var next = reader.BaseStream.Position + size + (size & 1);
            if (id == "fmt ")
            {
                format = reader.ReadUInt16();
                channels = reader.ReadUInt16();
                rate = reader.ReadInt32();
                reader.ReadInt32();
                reader.ReadUInt16();
                bits = reader.ReadUInt16();
                if (format == 0xFFFE && size >= 40)
                {
                    reader.ReadUInt16();
                    reader.ReadUInt16();
                    reader.ReadUInt32();
                    format = reader.ReadUInt16(); // sub-format GUID's first 2 bytes
                }
            }
            else if (id == "data")
            {
                data = reader.ReadBytes(Math.Min(size, (int)(reader.BaseStream.Length - reader.BaseStream.Position)));
            }
            reader.BaseStream.Position = Math.Min(next, reader.BaseStream.Length);
        }

        if (data is null || channels == 0 || format is not (1 or 3))
        {
            throw new InvalidDataException("Unsupported WAVE format");
        }

        return new WavFile { Channels = channels, SampleRate = rate, BitsPerSample = bits, IsFloat = format == 3, Data = data };
    }

    /// <summary>Converts to interleaved 16-bit PCM.</summary>
    public short[] ToPcm16()
    {
        var bytesPerSample = BitsPerSample / 8;
        var count = Data.Length / bytesPerSample;
        var result = new short[count];
        for (var i = 0; i < count; i++)
        {
            var o = i * bytesPerSample;
            result[i] = (IsFloat, BitsPerSample) switch
            {
                (true, 32) => (short)Math.Clamp(BitConverter.ToSingle(Data, o) * short.MaxValue, short.MinValue, short.MaxValue),
                (_, 8) => (short)((Data[o] - 128) << 8),
                (_, 16) => BitConverter.ToInt16(Data, o),
                (_, 24) => (short)((Data[o + 2] << 8) | Data[o + 1]),
                (_, 32) => (short)(BitConverter.ToInt32(Data, o) >> 16),
                _ => 0,
            };
        }
        return result;
    }
}