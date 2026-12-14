using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Native.GamepadNative;

namespace MicMute.Platform.Windows.Input;

/// <summary>
/// A HID controller read through Raw Input. PlayStation controllers are read from their report
/// bytes; others through the device's own report description (buttons, hat switch, Xbox-style
/// brake/accelerator triggers).
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class HidPad : IDisposable
{
    private const ushort GenericDesktop = 0x01;
    private const ushort Simulation = 0x02;
    private const ushort Buttons = 0x09;
    private const ushort HatSwitch = 0x39;
    private const ushort Accelerator = 0xc4;
    private const ushort Brake = 0xc5;
    private const int MaxButtons = 32;

    private readonly void* _preparsed;
    private readonly bool _sony;
    private readonly bool _dualSense;
    private readonly (int Min, int Max)? _hat;
    private readonly (int Min, int Max)? _brake;
    private readonly (int Min, int Max)? _accelerator;
    private readonly IReadOnlyList<Key> _scope;

    private HidPad(GamepadState state, void* preparsed, int vendor, int product)
    {
        State = state;
        _preparsed = preparsed;
        _sony = vendor == GamepadMaps.VendorSony;
        _dualSense = PlayStationReports.IsDualSense(vendor, product);
        _hat = Range(GenericDesktop, HatSwitch);
        _brake = Range(Simulation, Brake);
        _accelerator = Range(Simulation, Accelerator);
        var layout = state.Info.Layout;
        _scope = _sony
            ? GamepadMaps.AllButtons
            : [.. Enumerable.Range(1, MaxButtons).Select(b => GamepadMaps.FromHidButton(b, layout)).Where(k => k != Key.Unknown).Distinct()];
    }

    public GamepadState State { get; }

    /// <summary>Opens a Raw Input device if it's a controller that XInput doesn't already read.</summary>
    public static HidPad? TryOpen(nint device, HotkeyEngine engine, Func<int> nextId)
    {
        RID_DEVICE_INFO info = default;
        info.Size = (uint)sizeof(RID_DEVICE_INFO);
        var size = info.Size;
        if (GetRawInputDeviceInfo(device, RIDI_DEVICEINFO, &info, &size) == unchecked((uint)-1)
            || info.Type != RIM_TYPEHID || info.UsagePage != 0x01 || info.Usage is not (0x04 or 0x05))
        {
            return null;
        }

        var path = DevicePath(device);
        if (path is null || path.Contains("IG_", StringComparison.OrdinalIgnoreCase))
        {
            return null; // an XInput controller: XInput reads it, with its triggers and Guide button
        }

        var vendor = (int)info.VendorId;
        var product = (int)info.ProductId;
        if (vendor == GamepadMaps.VendorValve && product == GamepadMaps.ProductSteamVirtual)
        {
            return null;
        }

        uint dataSize = 0;
        GetRawInputDeviceInfo(device, RIDI_PREPARSEDDATA, null, &dataSize);
        if (dataSize == 0)
        {
            return null;
        }

        var preparsed = NativeMemory.Alloc(dataSize);
        if (GetRawInputDeviceInfo(device, RIDI_PREPARSEDDATA, preparsed, &dataSize) == unchecked((uint)-1))
        {
            NativeMemory.Free(preparsed);
            return null;
        }

        var gamepad = new GamepadInfo(
            nextId(),
            GamepadMaps.FriendlyName(vendor, product, ProductName(path)),
            GamepadMaps.HardwareId(vendor, product),
            GamepadMaps.LayoutFor(vendor));
        return new HidPad(new GamepadState(gamepad, engine), preparsed, vendor, product);
    }

    /// <summary>Reads one input report.</summary>
    public void Read(byte* report, uint length, List<Key> pressed, long timestampMs)
    {
        if (_sony && PlayStationReports.TryRead(new ReadOnlySpan<byte>(report, (int)length), _dualSense, pressed, out var direction))
        {
            State.SetAll(pressed, _scope, timestampMs);
            State.SetHat(direction, timestampMs);
            return;
        }

        var usages = stackalloc ushort[MaxButtons];
        var count = (uint)MaxButtons;
        // Reports the description doesn't cover (vendor reports) fail here and change nothing.
        if (HidP_GetUsages(HidP_Input, Buttons, 0, usages, &count, _preparsed, report, length) != HIDP_STATUS_SUCCESS)
        {
            return;
        }

        for (var i = 0; i < count; i++)
        {
            pressed.Add(GamepadMaps.FromHidButton(usages[i], State.Info.Layout));
        }

        State.SetAll(pressed, _scope, timestampMs);
        if (_hat is { } hat && Value(GenericDesktop, HatSwitch, report, length) is { } value)
        {
            State.SetHat(value >= hat.Min && value <= hat.Max ? value - hat.Min : -1, timestampMs);
        }

        if (_brake is { } brake && Value(Simulation, Brake, report, length) is { } left)
        {
            State.SetAnalog(Key.GamepadLeftTrigger, (left - brake.Min) / (double)(brake.Max - brake.Min), timestampMs);
        }

        if (_accelerator is { } accelerator && Value(Simulation, Accelerator, report, length) is { } right)
        {
            State.SetAnalog(Key.GamepadRightTrigger, (right - accelerator.Min) / (double)(accelerator.Max - accelerator.Min), timestampMs);
        }
    }

    private int? Value(ushort page, ushort usage, byte* report, uint length)
    {
        uint value;
        return HidP_GetUsageValue(HidP_Input, page, 0, usage, &value, _preparsed, report, length) == HIDP_STATUS_SUCCESS ? (int)value : null;
    }

    private (int Min, int Max)? Range(ushort page, ushort usage)
    {
        var caps = stackalloc HIDP_VALUE_CAPS[4];
        ushort count = 4;
        return HidP_GetSpecificValueCaps(HidP_Input, page, 0, usage, caps, &count, _preparsed) == HIDP_STATUS_SUCCESS
            && count > 0 && caps[0].LogicalMax > caps[0].LogicalMin
            ? (caps[0].LogicalMin, caps[0].LogicalMax)
            : null;
    }

    private static string? DevicePath(nint device)
    {
        uint chars = 0;
        GetRawInputDeviceInfo(device, RIDI_DEVICENAME, null, &chars);
        if (chars is 0 or > 1024)
        {
            return null;
        }

        var buffer = stackalloc char[(int)chars];
        return GetRawInputDeviceInfo(device, RIDI_DEVICENAME, buffer, &chars) == unchecked((uint)-1) ? null : new string(buffer);
    }

    private static string? ProductName(string path)
    {
        const uint ShareReadWrite = 3;
        const uint OpenExisting = 3;
        var file = CreateFile(path, 0, ShareReadWrite, 0, OpenExisting, 0, 0);
        if (file is 0 or -1)
        {
            return null;
        }

        try
        {
            var buffer = stackalloc char[128];
            return HidD_GetProductString(file, buffer, 256) ? new string(buffer).TrimEnd('\0') : null;
        }
        catch (Exception ex)
        {
            Log.Debug("Gamepads", $"No product name for {path}: {ex.Message}");
            return null;
        }
        finally
        {
            CloseHandle(file);
        }
    }

    public void Dispose() => NativeMemory.Free(_preparsed);
}