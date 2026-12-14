using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Input;

/// <summary>
/// Button numbering of the ways systems report controllers, mapped to <see cref="Key"/> positions.
/// Shared by the platform readers so they agree, and testable on any OS.
/// </summary>
public static class GamepadMaps
{
    public const int VendorMicrosoft = 0x045e;
    public const int VendorSony = 0x054c;
    public const int VendorNintendo = 0x057e;
    public const int VendorValve = 0x28de;

    /// <summary>Steam Input's virtual controller: it mirrors a real one, which is read directly.</summary>
    public const int ProductSteamVirtual = 0x11ff;

    /// <summary>Every button a controller hotkey can use.</summary>
    public static IReadOnlyList<Key> AllButtons { get; } =
        [.. Enumerable.Range((int)Key.GamepadSouth, Key.GamepadPaddle4 - Key.GamepadSouth + 1).Select(i => (Key)i)];

    public static GamepadLayout LayoutFor(int vendorId) => vendorId switch
    {
        VendorMicrosoft => GamepadLayout.Xbox,
        VendorSony => GamepadLayout.PlayStation,
        VendorNintendo => GamepadLayout.Nintendo,
        _ => GamepadLayout.Generic,
    };

    public static string HardwareId(int vendorId, int productId) => $"{vendorId:x4}:{productId:x4}";

    /// <summary>
    /// A readable name. Systems often call PlayStation controllers just "Wireless Controller", so
    /// well-known ones are named by their IDs; others keep the system's name.
    /// </summary>
    public static string FriendlyName(int vendorId, int productId, string? systemName)
    {
        var known = (vendorId, productId) switch
        {
            (VendorSony, 0x05c4 or 0x09cc or 0x0ba0) => "DualShock 4",
            (VendorSony, 0x0ce6) => "DualSense",
            (VendorSony, 0x0df2) => "DualSense Edge",
            (VendorMicrosoft, 0x028e or 0x028f or 0x0719) => "Xbox 360 Controller",
            (VendorMicrosoft, 0x02e3 or 0x0b00 or 0x0b05 or 0x0b22) => "Xbox Elite Controller",
            (VendorMicrosoft, 0x0b12 or 0x0b13 or 0x0b20 or 0x0b21) => "Xbox Series X|S Controller",
            (VendorMicrosoft, 0x02d1 or 0x02dd or 0x02e0 or 0x02ea or 0x02fd or 0x0b0a) => "Xbox One Controller",
            (VendorNintendo, 0x2009) => "Switch Pro Controller",
            (VendorNintendo, 0x2006) => "Joy-Con (L)",
            (VendorNintendo, 0x2007) => "Joy-Con (R)",
            (VendorValve, 0x1205) => "Steam Deck",
            _ => null,
        };
        if (known is not null)
        {
            return known;
        }

        var name = systemName?.Trim();
        return string.IsNullOrEmpty(name) ? "Game controller" : name;
    }

    /// <summary>Linux evdev button codes (linux/input-event-codes.h), as the kernel's controller drivers report them.</summary>
    public static Key FromEvdev(int code) => code switch
    {
        0x130 => Key.GamepadSouth,          // BTN_SOUTH (A, Cross)
        0x131 => Key.GamepadEast,           // BTN_EAST
        0x133 => Key.GamepadNorth,          // BTN_NORTH
        0x134 => Key.GamepadWest,           // BTN_WEST
        0x135 => Key.GamepadMisc,           // BTN_Z: Nintendo Capture
        0x136 => Key.GamepadLeftShoulder,   // BTN_TL
        0x137 => Key.GamepadRightShoulder,  // BTN_TR
        0x138 => Key.GamepadLeftTrigger,    // BTN_TL2
        0x139 => Key.GamepadRightTrigger,   // BTN_TR2
        0x13a => Key.GamepadBack,           // BTN_SELECT
        0x13b => Key.GamepadStart,          // BTN_START
        0x13c => Key.GamepadGuide,          // BTN_MODE
        0x13d => Key.GamepadLeftStick,      // BTN_THUMBL
        0x13e => Key.GamepadRightStick,     // BTN_THUMBR
        0x220 => Key.GamepadDpadUp,         // BTN_DPAD_*
        0x221 => Key.GamepadDpadDown,
        0x222 => Key.GamepadDpadLeft,
        0x223 => Key.GamepadDpadRight,
        0x2c0 => Key.GamepadDpadLeft,       // BTN_TRIGGER_HAPPY1-4: the Xbox driver's D-pad as buttons
        0x2c1 => Key.GamepadDpadRight,
        0x2c2 => Key.GamepadDpadUp,
        0x2c3 => Key.GamepadDpadDown,
        0x2c4 => Key.GamepadPaddle1,        // BTN_TRIGGER_HAPPY5-8: Elite paddles
        0x2c5 => Key.GamepadPaddle2,
        0x2c6 => Key.GamepadPaddle3,
        0x2c7 => Key.GamepadPaddle4,
        167 => Key.GamepadMisc,             // KEY_RECORD: Xbox Series Share
        >= 0x120 and <= 0x12f => FromHidButton(code - 0x120 + 1, GamepadLayout.Generic), // BTN_TRIGGER..: plain HID joysticks
        _ => Key.Unknown,
    };

    /// <summary>
    /// A HID button number (usage page 9, from 1) as Windows and macOS report it. The numbering
    /// follows the controller's own report, which differs per brand.
    /// </summary>
    public static Key FromHidButton(int button, GamepadLayout layout) => layout switch
    {
        GamepadLayout.PlayStation => button switch
        {
            1 => Key.GamepadWest,       // Square
            2 => Key.GamepadSouth,      // Cross
            3 => Key.GamepadEast,       // Circle
            4 => Key.GamepadNorth,      // Triangle
            5 => Key.GamepadLeftShoulder,
            6 => Key.GamepadRightShoulder,
            7 => Key.GamepadLeftTrigger,
            8 => Key.GamepadRightTrigger,
            9 => Key.GamepadBack,       // Share / Create
            10 => Key.GamepadStart,     // Options
            11 => Key.GamepadLeftStick,
            12 => Key.GamepadRightStick,
            13 => Key.GamepadGuide,     // PS
            14 => Key.GamepadTouchpad,
            15 => Key.GamepadMisc,      // DualSense mute
            _ => Key.Unknown,
        },

        // Xbox controllers over Bluetooth leave gaps in their numbering.
        GamepadLayout.Xbox => button switch
        {
            1 => Key.GamepadSouth,
            2 => Key.GamepadEast,
            4 => Key.GamepadWest,
            5 => Key.GamepadNorth,
            7 => Key.GamepadLeftShoulder,
            8 => Key.GamepadRightShoulder,
            11 => Key.GamepadBack,
            12 => Key.GamepadStart,
            13 => Key.GamepadGuide,
            14 => Key.GamepadLeftStick,
            15 => Key.GamepadRightStick,
            16 => Key.GamepadMisc,
            _ => Key.Unknown,
        },

        // Nintendo's and most third-party controllers: bottom, right, left, top, then shoulders.
        _ => button switch
        {
            1 => Key.GamepadSouth,
            2 => Key.GamepadEast,
            3 => Key.GamepadWest,
            4 => Key.GamepadNorth,
            5 => Key.GamepadLeftShoulder,
            6 => Key.GamepadRightShoulder,
            7 => Key.GamepadLeftTrigger,
            8 => Key.GamepadRightTrigger,
            9 => Key.GamepadBack,
            10 => Key.GamepadStart,
            11 => Key.GamepadLeftStick,
            12 => Key.GamepadRightStick,
            13 => Key.GamepadGuide,
            14 => Key.GamepadMisc,
            15 => Key.GamepadPaddle1,
            16 => Key.GamepadPaddle2,
            17 => Key.GamepadPaddle3,
            18 => Key.GamepadPaddle4,
            _ => Key.Unknown,
        },
    };

    /// <summary>XInput's button bits (XINPUT_GAMEPAD_*); 0x0400 is the Guide button, reported only by XInputGetStateEx.</summary>
    public static IEnumerable<Key> FromXInput(ushort buttons)
    {
        foreach (var (bit, key) in XInputBits)
        {
            if ((buttons & bit) != 0)
            {
                yield return key;
            }
        }
    }

    private static readonly (ushort Bit, Key Key)[] XInputBits =
    [
        (0x0001, Key.GamepadDpadUp), (0x0002, Key.GamepadDpadDown), (0x0004, Key.GamepadDpadLeft), (0x0008, Key.GamepadDpadRight),
        (0x0010, Key.GamepadStart), (0x0020, Key.GamepadBack), (0x0040, Key.GamepadLeftStick), (0x0080, Key.GamepadRightStick),
        (0x0100, Key.GamepadLeftShoulder), (0x0200, Key.GamepadRightShoulder), (0x0400, Key.GamepadGuide),
        (0x1000, Key.GamepadSouth), (0x2000, Key.GamepadEast), (0x4000, Key.GamepadWest), (0x8000, Key.GamepadNorth),
    ];

    /// <summary>A hat switch direction (0 = up, clockwise in eighths; anything else = centered) as D-pad buttons.</summary>
    public static (bool Up, bool Right, bool Down, bool Left) HatToDpad(int direction) => direction switch
    {
        0 => (true, false, false, false),
        1 => (true, true, false, false),
        2 => (false, true, false, false),
        3 => (false, true, true, false),
        4 => (false, false, true, false),
        5 => (false, false, true, true),
        6 => (false, false, false, true),
        7 => (true, false, false, true),
        _ => (false, false, false, false),
    };
}