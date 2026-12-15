using MicMute.Platform.Windows.Audio.Interop;
using MicMute.Platform.Windows.Native;
using static MicMute.Platform.Windows.Native.ConfigManager;

namespace MicMute.Platform.Windows.Audio;

/// <summary>
/// Tells whether an audio endpoint belongs to a Bluetooth headset. The endpoint's container ID names
/// the physical device behind it, and a headset's container always holds its Bluetooth device node,
/// also when its audio runs through the sound chip (Intel offload) rather than the Bluetooth stack.
/// </summary>
internal static unsafe class BluetoothEndpoint
{
    /// <summary>GUID_DEVCLASS_BLUETOOTH.</summary>
    private static readonly Guid BluetoothClass = new("e0cbf06c-cd8b-4647-bb8a-263b43f0f974");

    /// <summary>
    /// Built-in devices share the computer's own container, with its Bluetooth radio, so a laptop's
    /// microphone would otherwise count as Bluetooth.
    /// </summary>
    private static readonly Guid LocalMachineContainer = new("00000000-0000-0000-ffff-ffffffffffff");

    public static bool Is(IMMDevice device)
    {
        if (CoreAudioBackend.ContainerId(device) is not { } container || container == LocalMachineContainer)
        {
            return false;
        }

        foreach (var id in PresentDevices())
        {
            if (CM_Locate_DevNodeW(out var node, id, 0) == CR_SUCCESS
                && GuidProperty(node, ContainerId) == container
                && GuidProperty(node, ClassGuid) == BluetoothClass
                && !BooleanProperty(node, InLocalMachineContainer))
            {
                return true;
            }
        }

        return false;
    }

    private static string[] PresentDevices()
    {
        // The list can grow between the two calls; try again if it did.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (CM_Get_Device_ID_List_SizeW(out var length, 0, CM_GETIDLIST_FILTER_PRESENT) != CR_SUCCESS)
            {
                return [];
            }

            var buffer = new char[length];
            fixed (char* chars = buffer)
            {
                var result = CM_Get_Device_ID_ListW(0, chars, length, CM_GETIDLIST_FILTER_PRESENT);
                if (result == CR_BUFFER_SMALL)
                {
                    continue;
                }

                if (result != CR_SUCCESS)
                {
                    return [];
                }
            }

            return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }

        return [];
    }

    private static Guid? GuidProperty(uint node, DEVPROPKEY key)
    {
        Guid value;
        var size = (uint)sizeof(Guid);
        return CM_Get_DevNode_PropertyW(node, key, out var type, (byte*)&value, ref size, 0) == CR_SUCCESS && type == DEVPROP_TYPE_GUID
            ? value
            : null;
    }

    private static bool BooleanProperty(uint node, DEVPROPKEY key)
    {
        byte value;
        var size = 1u;
        return CM_Get_DevNode_PropertyW(node, key, out var type, &value, ref size, 0) == CR_SUCCESS && type == DEVPROP_TYPE_BOOLEAN && value != 0;
    }
}