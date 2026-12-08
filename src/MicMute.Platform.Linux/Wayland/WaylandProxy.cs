using MicMute.Core.Diagnostics;
using MicMute.Platform.Linux.Wayland.Native;
using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Wayland;

/// <summary>
/// A Wayland object (<c>wl_proxy</c>) and the handler for its events. Only touch it on the thread that
/// runs <see cref="WaylandConnection"/>.
/// </summary>
internal sealed unsafe class WaylandProxy
{
    private GCHandle _self;

    public WaylandProxy(nint handle, WaylandEventHandler? events = null)
    {
        Handle = handle;
        if (events is not null)
        {
            Events = events;
            _self = GCHandle.Alloc(this);
            WaylandNative.wl_proxy_add_dispatcher(handle, &Dispatch, GCHandle.ToIntPtr(_self), 0);
        }
    }

    public nint Handle { get; private set; }

    public bool IsAlive => Handle != 0;

    public uint Version => WaylandNative.wl_proxy_get_version(Handle);

    private WaylandEventHandler? Events { get; }

    /// <summary>
    /// Sends a request that makes a new object, which gets this object's version. <paramref name="args"/>
    /// must hold a <see cref="WlArgument.NewId"/> slot where the signature has one: libwayland writes the
    /// new object there.
    /// </summary>
    public nint Create(uint opcode, nint newInterface, params ReadOnlySpan<WlArgument> args) => Marshal(opcode, newInterface, Version, args);

    /// <summary>Sends <c>wl_registry.bind</c>-style requests, where the new object's version is chosen.</summary>
    public nint CreateVersioned(uint opcode, nint newInterface, uint version, params ReadOnlySpan<WlArgument> args) => Marshal(opcode, newInterface, version, args);

    public void Send(uint opcode, params ReadOnlySpan<WlArgument> args) => Marshal(opcode, 0, Version, args);

    private nint Marshal(uint opcode, nint newInterface, uint version, ReadOnlySpan<WlArgument> args)
    {
        fixed (WlArgument* p = args)
        {
            return WaylandNative.wl_proxy_marshal_array_flags(Handle, opcode, newInterface, version, 0, p);
        }
    }

    /// <summary>Sends the object's destructor request (or just frees the proxy if it has none) and forgets it.</summary>
    public void Destroy(uint? destructor)
    {
        if (Handle == 0)
        {
            return;
        }

        if (destructor is { } opcode)
        {
            WaylandNative.wl_proxy_marshal_array_flags(Handle, opcode, 0, Version, WaylandNative.MarshalDestroy, null);
        }
        else
        {
            WaylandNative.wl_proxy_destroy(Handle);
        }

        Handle = 0;
        if (_self.IsAllocated)
        {
            _self.Free();
        }
    }

    [UnmanagedCallersOnly]
    private static int Dispatch(nint implementation, nint proxy, uint opcode, nint message, WlArgument* args)
    {
        try
        {
            if (GCHandle.FromIntPtr(implementation).Target is WaylandProxy { IsAlive: true } target)
            {
                target.Events?.Invoke(opcode, args);
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Wayland", $"Event handler failed: {ex}");
        }
        return 0;
    }
}