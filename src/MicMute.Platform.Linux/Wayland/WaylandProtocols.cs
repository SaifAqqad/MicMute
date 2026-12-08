using MicMute.Platform.Linux.Wayland.Native;
using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Wayland;

/// <summary>
/// The <c>wl_interface</c> descriptions the client uses. Core ones come from libwayland-client's
/// exports; the extension ones (layer shell, xdg-output, viewporter, fractional scale, cursor shape)
/// are built here the way wayland-scanner's C output would define them. They live for the process.
/// </summary>
internal static unsafe class WaylandProtocols
{
    private static readonly Lazy<nint> Library = new(() => NativeLibrary.Load(WaylandNative.Lib));

    public static nint Registry => Core("wl_registry_interface");
    public static nint Callback => Core("wl_callback_interface");
    public static nint Compositor => Core("wl_compositor_interface");
    public static nint Surface => Core("wl_surface_interface");
    public static nint Region => Core("wl_region_interface");
    public static nint Shm => Core("wl_shm_interface");
    public static nint ShmPool => Core("wl_shm_pool_interface");
    public static nint Buffer => Core("wl_buffer_interface");
    public static nint Output => Core("wl_output_interface");
    public static nint Seat => Core("wl_seat_interface");
    public static nint Pointer => Core("wl_pointer_interface");

    public static readonly nint LayerSurface = Define("zwlr_layer_surface_v1", 4,
        ["set_size:uu", "set_anchor:u", "set_exclusive_zone:i", "set_margin:iiii", "set_keyboard_interactivity:u", "get_popup:o", "ack_configure:u", "destroy:", "set_layer:2u"],
        ["configure:uuu", "closed:"]);

    public static readonly nint LayerShell = Define("zwlr_layer_shell_v1", 4, ["get_layer_surface:no?ous", "destroy:3"], []);

    public static readonly nint XdgOutput = Define("zxdg_output_v1", 3, ["destroy:"],
        ["logical_position:ii", "logical_size:ii", "done:", "name:2s", "description:2s"]);

    public static readonly nint XdgOutputManager = Define("zxdg_output_manager_v1", 3, ["destroy:", "get_xdg_output:no"], []);

    public static readonly nint Viewport = Define("wp_viewport", 1, ["destroy:", "set_source:ffff", "set_destination:ii"], []);

    public static readonly nint Viewporter = Define("wp_viewporter", 1, ["destroy:", "get_viewport:no"], []);

    public static readonly nint FractionalScale = Define("wp_fractional_scale_v1", 1, ["destroy:"], ["preferred_scale:u"]);

    public static readonly nint FractionalScaleManager = Define("wp_fractional_scale_manager_v1", 1, ["destroy:", "get_fractional_scale:no"], []);

    public static readonly nint RelativePointer = Define("zwp_relative_pointer_v1", 1, ["destroy:"], ["relative_motion:uuffff"]);

    public static readonly nint RelativePointerManager = Define("zwp_relative_pointer_manager_v1", 1, ["destroy:", "get_relative_pointer:no"], []);

    public static readonly nint CursorShapeDevice = Define("wp_cursor_shape_device_v1", 1, ["destroy:", "set_shape:uu"], []);

    public static readonly nint CursorShapeManager = Define("wp_cursor_shape_manager_v1", 1, ["destroy:", "get_pointer:no", "get_tablet_tool_v2:no"], []);

    private static nint Core(string symbol) => NativeLibrary.GetExport(Library.Value, symbol);

    /// <summary>
    /// Messages are "name:signature". Argument interfaces are left null: libwayland only needs them to
    /// type-check object arguments in events and to name new objects in WAYLAND_DEBUG output.
    /// </summary>
    private static nint Define(string name, int version, string[] requests, string[] events)
    {
        var iface = (WlInterface*)NativeMemory.AllocZeroed((nuint)sizeof(WlInterface));
        iface->Name = Marshal.StringToCoTaskMemUTF8(name);
        iface->Version = version;
        iface->MethodCount = requests.Length;
        iface->Methods = Messages(requests);
        iface->EventCount = events.Length;
        iface->Events = Messages(events);
        return (nint)iface;
    }

    private static nint Messages(string[] messages)
    {
        if (messages.Length == 0)
        {
            return 0;
        }

        var array = (WlMessage*)NativeMemory.AllocZeroed((nuint)(sizeof(WlMessage) * messages.Length));
        for (var i = 0; i < messages.Length; i++)
        {
            var (name, signature) = (messages[i][..messages[i].IndexOf(':', StringComparison.Ordinal)], messages[i][(messages[i].IndexOf(':', StringComparison.Ordinal) + 1)..]);
            var argumentCount = Math.Max(1, signature.Count(char.IsLetter));
            array[i].Name = Marshal.StringToCoTaskMemUTF8(name);
            array[i].Signature = Marshal.StringToCoTaskMemUTF8(signature);
            array[i].Types = (nint)NativeMemory.AllocZeroed((nuint)(sizeof(nint) * argumentCount));
        }
        return (nint)array;
    }
}