using System.Runtime.InteropServices;

namespace MicMute.Platform.Windows.Native;

/// <summary>Configuration Manager (cfgmgr32) declarations for reading device-node properties.</summary>
internal static unsafe partial class ConfigManager
{
    public const uint CR_SUCCESS = 0x00;
    public const uint CR_BUFFER_SMALL = 0x1A;
    public const uint CM_GETIDLIST_FILTER_PRESENT = 0x100;
    public const uint DEVPROP_TYPE_GUID = 0x0D;
    public const uint DEVPROP_TYPE_BOOLEAN = 0x11;

    /// <summary>DEVPKEY_Device_ClassGuid.</summary>
    public static DEVPROPKEY ClassGuid => new() { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 10 };

    /// <summary>DEVPKEY_Device_ContainerId: the physical device a device node belongs to.</summary>
    public static DEVPROPKEY ContainerId => new() { fmtid = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), pid = 2 };

    /// <summary>DEVPKEY_Device_InLocalMachineContainer: part of the computer itself.</summary>
    public static DEVPROPKEY InLocalMachineContainer => new() { fmtid = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), pid = 4 };

    [LibraryImport("cfgmgr32.dll")]
    public static partial uint CM_Get_Device_ID_List_SizeW(out uint length, nint filter, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    public static partial uint CM_Get_Device_ID_ListW(nint filter, char* buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint CM_Locate_DevNodeW(out uint node, string id, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    public static partial uint CM_Get_DevNode_PropertyW(uint node, in DEVPROPKEY key, out uint type, byte* buffer, ref uint size, uint flags);
}