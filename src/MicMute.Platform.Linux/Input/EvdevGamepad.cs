using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;
using MicMute.Platform.Linux.Input.Native;
using System.Runtime.InteropServices;
using static MicMute.Platform.Linux.Input.LibC;

namespace MicMute.Platform.Linux.Input;

/// <summary>One controller's /dev/input/event* device, read on its own thread.</summary>
internal sealed unsafe class EvdevGamepad(EvdevGamepadService owner, string path, int fd, GamepadState state, AnalogTriggers triggers) : IDisposable
{
    private Thread? _thread;
    private volatile bool _stop;

    public GamepadState State { get; } = state;

    public void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = $"gamepad {State.Info.Name}" };
        _thread.Start();
    }

    private void Run()
    {
        const int batch = 64;
        var buffer = stackalloc LinuxInputEvent[batch];
        var pfd = new PollFd { fd = fd, events = POLLIN };
        while (!_stop)
        {
            if (poll(&pfd, 1, 250) <= 0 || _stop)
            {
                continue;
            }

            var bytes = read(fd, buffer, sizeof(LinuxInputEvent) * batch);
            if (bytes <= 0)
            {
                if (Marshal.GetLastPInvokeError() is 11) // EAGAIN
                {
                    continue;
                }

                // Unplugged: the file watcher usually notices first, but not always (Bluetooth).
                if (!_stop)
                {
                    _ = Task.Run(() => owner.Close(path));
                }

                return;
            }

            var count = (int)(bytes / sizeof(LinuxInputEvent));
            for (var i = 0; i < count; i++)
            {
                try
                {
                    OnEvent(buffer[i]);
                }
                catch (Exception ex)
                {
                    Log.Error(EvdevGamepadService.Source, "Controller event handling failed", ex);
                }
            }
        }
    }

    private void OnEvent(in LinuxInputEvent ev)
    {
        var timestamp = (ev.tv_sec * 1000) + (ev.tv_usec / 1000);
        if (ev.type == EV_KEY && ev.value is 0 or 1)
        {
            State.Set(GamepadMaps.FromEvdev(ev.code), ev.value == 1, timestamp);
            return;
        }

        if (ev.type != EV_ABS)
        {
            return;
        }

        switch (ev.code)
        {
            case ABS_HAT0X:
                State.Set(Key.GamepadDpadLeft, ev.value < 0, timestamp);
                State.Set(Key.GamepadDpadRight, ev.value > 0, timestamp);
                break;
            case ABS_HAT0Y:
                State.Set(Key.GamepadDpadUp, ev.value < 0, timestamp);
                State.Set(Key.GamepadDpadDown, ev.value > 0, timestamp);
                break;
            case ABS_Z when triggers.Z is { } z:
                State.SetAnalog(Key.GamepadLeftTrigger, z.Normalize(ev.value), timestamp);
                break;
            case ABS_RZ when triggers.Rz is { } rz:
                State.SetAnalog(Key.GamepadRightTrigger, rz.Normalize(ev.value), timestamp);
                break;
            case ABS_BRAKE when triggers.Brake is { } brake:
                State.SetAnalog(Key.GamepadLeftTrigger, brake.Normalize(ev.value), timestamp);
                break;
            case ABS_GAS when triggers.Gas is { } gas:
                State.SetAnalog(Key.GamepadRightTrigger, gas.Normalize(ev.value), timestamp);
                break;
        }
    }

    public void Dispose()
    {
        _stop = true;
        if (Thread.CurrentThread != _thread)
        {
            _thread?.Join(500);
        }

        State.Disconnect();
        close(fd);
    }
}