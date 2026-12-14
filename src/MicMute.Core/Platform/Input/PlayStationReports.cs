using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Input;

/// <summary>
/// Reads buttons straight from DualShock 4 and DualSense input reports. Their HID descriptors
/// describe only the short report they start with: once a game or Steam switches them to full
/// reports (Bluetooth), only the raw bytes tell. Byte positions follow the reports' public layout.
/// </summary>
public static class PlayStationReports
{
    /// <summary>
    /// Adds the held buttons to <paramref name="pressed"/> and gives the D-pad direction (0 = up,
    /// clockwise in eighths; 8 = centered). False for reports it doesn't know.
    /// </summary>
    public static bool TryRead(ReadOnlySpan<byte> report, bool dualSense, List<Key> pressed, out int hat)
    {
        hat = 8;
        // Where the D-pad/face-button byte sits: short reports (USB DualShock 4, Bluetooth before
        // the switch) have it at 5; DualSense USB at 8; full Bluetooth reports after a header.
        int at;
        switch (report.Length > 0 ? report[0] : -1)
        {
            case 0x01 when dualSense && report.Length >= 64:
                at = 8;
                break;
            case 0x01 when report.Length >= 10:
                at = 5;
                break;
            case 0x11 when !dualSense && report.Length >= 10:
                at = 7;
                break;
            case 0x31 when dualSense && report.Length >= 13:
                at = 9;
                break;
            default:
                return false;
        }

        if (report.Length < at + 3)
        {
            return false;
        }

        var face = report[at];
        var shoulders = report[at + 1];
        var system = report[at + 2];
        hat = face & 0x0f;
        Add(face, 0x10, Key.GamepadWest);
        Add(face, 0x20, Key.GamepadSouth);
        Add(face, 0x40, Key.GamepadEast);
        Add(face, 0x80, Key.GamepadNorth);
        Add(shoulders, 0x01, Key.GamepadLeftShoulder);
        Add(shoulders, 0x02, Key.GamepadRightShoulder);
        Add(shoulders, 0x04, Key.GamepadLeftTrigger);
        Add(shoulders, 0x08, Key.GamepadRightTrigger);
        Add(shoulders, 0x10, Key.GamepadBack);
        Add(shoulders, 0x20, Key.GamepadStart);
        Add(shoulders, 0x40, Key.GamepadLeftStick);
        Add(shoulders, 0x80, Key.GamepadRightStick);
        Add(system, 0x01, Key.GamepadGuide);
        Add(system, 0x02, Key.GamepadTouchpad);
        if (dualSense)
        {
            Add(system, 0x04, Key.GamepadMisc);
        }

        return true;

        void Add(byte value, int bit, Key key)
        {
            if ((value & bit) != 0)
            {
                pressed.Add(key);
            }
        }
    }

    /// <summary>DualSense and DualSense Edge, whose reports differ from the DualShock 4's.</summary>
    public static bool IsDualSense(int vendorId, int productId) =>
        vendorId == GamepadMaps.VendorSony && productId is 0x0ce6 or 0x0df2;
}