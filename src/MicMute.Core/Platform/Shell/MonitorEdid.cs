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

        var model = ModelName((uint)((edid[8] << 8) | edid[9]), (uint)((edid[11] << 8) | edid[10]));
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

        return new MonitorEdid(model, serial);
    }

    /// <summary>From the same fields as numbers, for systems that only give out those.</summary>
    public static MonitorEdid FromNumbers(uint vendor, uint product, uint serial) =>
        new(ModelName(vendor, product), serial.ToString(CultureInfo.InvariantCulture));

    /// <summary>The identity of this monitor.</summary>
    /// <param name="port">Where it's connected, to tell monitors apart that share a serial or have none.</param>
    /// <param name="name">What older versions saved positions under.</param>
    /// <param name="legacyId">1.x's ID, if the platform had one.</param>
    public DisplayIdentity Identify(string port, string? name, string? legacyId = null) =>
        new($"{DisplayIdentity.EdidPrefix}{(Serial is null ? Model : $"{Model}-{Serial}")}{DisplayIdentity.PortSeparator}{port}", name, legacyId);

    private static string ModelName(uint vendor, uint product)
    {
        // Three letters of five bits each; virtual displays can have anything here.
        char[] letters = [Letter(vendor >> 10), Letter(vendor >> 5), Letter(vendor)];
        return vendor <= 0x7FFF && letters.All(char.IsAsciiLetterUpper) ? $"{new string(letters)}-{product:X4}" : $"{vendor:X4}-{product:X4}";
    }

    private static char Letter(uint bits) => (char)('A' - 1 + (bits & 0x1F));
}