using System.Globalization;
using System.Text;

namespace MicMute.Core.Platform.Shell;

/// <summary>The parts of a monitor's EDID that identify it.</summary>
/// <param name="Model">Manufacturer and product, like <c>DEL-41B0</c>.</param>
/// <param name="RawSerial">The serial as 1.x read it: the text one, or the number when there's no text.</param>
public sealed record MonitorEdid(string Model, string RawSerial)
{
    /// <summary>The serial, or null when it's only a placeholder that every unit of the model shares.</summary>
    public string? Serial => RawSerial.Trim('0').Length == 0 || RawSerial is "1" or "16843009" /* 0x01010101 */ ? null : RawSerial;

    /// <summary>Reads the base EDID block; null if there isn't a complete one.</summary>
    public static MonitorEdid? Parse(byte[]? edid)
    {
        if (edid is null || edid.Length < 128)
        {
            return null;
        }

        var mfg = (edid[8] << 8) | edid[9];
        var vendor = new string([Letter(mfg >> 10), Letter(mfg >> 5), Letter(mfg)]);
        var product = (edid[11] << 8) | edid[10];
        var serial = string.Empty;
        for (var offset = 54; offset <= 108; offset += 18)
        {
            if (edid[offset] == 0 && edid[offset + 1] == 0 && edid[offset + 3] == 0xFF)
            {
                serial = Encoding.ASCII.GetString(edid, offset + 5, 13).Split('\n')[0].Trim('\0', ' ');
            }
        }

        if (serial.Length == 0)
        {
            serial = BitConverter.ToUInt32(edid, 12).ToString(CultureInfo.InvariantCulture);
        }

        return new MonitorEdid($"{vendor}-{product:X4}", serial);
    }

    private static char Letter(int bits) => (char)('A' - 1 + (bits & 0x1F));
}