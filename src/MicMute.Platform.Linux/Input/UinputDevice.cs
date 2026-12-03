using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.Input.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using static MicMute.Platform.Linux.Input.LibC;

namespace MicMute.Platform.Linux.Input;

/// <summary>Virtual keyboard/mouse used to re-emit events from grabbed devices.</summary>
internal sealed unsafe class UinputDevice : IDisposable
{
    private readonly int _fd;
    private readonly Lock _writeLock = new();
    private bool _disposed;

    /// <param name="mouse">
    /// A virtual mouse for one grabbed mouse: only mouse buttons, so desktops treat it as a pointer
    /// (with pointer acceleration) rather than a keyboard.
    /// </param>
    public UinputDevice(bool mouse = false)
    {
        _fd = open("/dev/uinput", O_WRONLY | O_NONBLOCK | O_CLOEXEC);
        if (_fd < 0)
        {
            throw new IOException($"open(/dev/uinput) failed: errno {Marshal.GetLastPInvokeError()}");
        }

        ioctl_int(_fd, UI_SET_EVBIT, EV_KEY);
        ioctl_int(_fd, UI_SET_EVBIT, EV_REL);
        ioctl_int(_fd, UI_SET_EVBIT, EV_SYN);
        ioctl_int(_fd, UI_SET_EVBIT, EV_MSC);
        for (var code = mouse ? BTN_LEFT : 1; code < (mouse ? BTN_LEFT + 8 : 0x300); code++)
        {
            ioctl_int(_fd, UI_SET_KEYBIT, code);
        }

        foreach (var rel in new[] { REL_X, REL_Y, REL_WHEEL, REL_HWHEEL, REL_WHEEL_HI_RES, REL_HWHEEL_HI_RES })
        {
            ioctl_int(_fd, UI_SET_RELBIT, rel);
        }

        var setup = new UinputSetup { bustype = 0x06 /* BUS_VIRTUAL */, vendor = 0x4d4d, product = 0x0001, version = 1 };
        var name = Encoding.ASCII.GetBytes(mouse ? "MicMute virtual mouse" : "MicMute virtual keyboard");
        for (var i = 0; i < name.Length; i++)
        {
            setup.name[i] = name[i];
        }

        if (ioctl(_fd, UI_DEV_SETUP, &setup) < 0 || ioctl_int(_fd, UI_DEV_CREATE, 0) < 0)
        {
            close(_fd);
            throw new IOException("uinput device creation failed");
        }
    }

    public void Forward(in LinuxInputEvent ev)
    {
        var copy = ev;
        copy.tv_sec = 0;
        copy.tv_usec = 0;
        lock (_writeLock)
        {
            // A device thread may still hold this device after a mouse is released; never write
            // to a closed (and possibly reused) descriptor.
            if (!_disposed)
            {
                write(_fd, &copy, sizeof(LinuxInputEvent));
            }
        }
    }

    public void Dispose()
    {
        lock (_writeLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ioctl_int(_fd, UI_DEV_DESTROY, 0);
            close(_fd);
        }
    }
}