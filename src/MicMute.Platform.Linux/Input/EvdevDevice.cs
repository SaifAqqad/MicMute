using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.Input.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using static MicMute.Platform.Linux.Input.LibC;

namespace MicMute.Platform.Linux.Input;

/// <summary>
/// One /dev/input/event* device read on its own thread. A grabbed device's events reach other apps
/// only through <see cref="Output"/>: the shared virtual keyboard, or a virtual mouse of its own.
/// </summary>
internal sealed unsafe class EvdevDevice(EvdevInputBackend owner, string path, int fd, string name, EvdevDeviceKind kind, UinputDevice? output) : IDisposable
{
    private readonly Lock _grabLock = new();
    private Thread? _thread;
    private volatile bool _stop;
    private volatile UinputDevice? _output = output;
    private bool _ownsOutput;

    /// <summary>Where events go after the engine passes them; null when the device isn't grabbed.</summary>
    public UinputDevice? Output => _output;

    public EvdevDeviceKind Kind { get; } = kind;

    public string Path { get; } = path;

    /// <summary>Grabs a mouse so blocking mouse hotkeys work, re-emitting its other events through a virtual mouse.</summary>
    public void GrabMouse()
    {
        lock (_grabLock)
        {
            if (_output is not null || _stop)
            {
                return;
            }

            UinputDevice mouse;
            try
            {
                mouse = new UinputDevice(mouse: true);
            }
            catch (Exception ex)
            {
                Log.Warn(EvdevInputBackend.Source, $"Can't create a virtual mouse for {name}: {ex.Message}");
                return;
            }

            if (ioctl_int(fd, EVIOCGRAB, 1) != 0)
            {
                mouse.Dispose();
                return;
            }

            _ownsOutput = true;
            _output = mouse;
            Log.Debug(EvdevInputBackend.Source, $"Grabbed {name} for mouse hotkeys");
        }
    }

    /// <summary>Gives a mouse grabbed by <see cref="GrabMouse"/> back to the desktop.</summary>
    public void ReleaseMouse()
    {
        lock (_grabLock)
        {
            if (!_ownsOutput || _output is not { } mouse)
            {
                return;
            }

            ioctl_int(fd, EVIOCGRAB, 0);
            _output = null;
            _ownsOutput = false;
            mouse.Dispose();
            Log.Debug(EvdevInputBackend.Source, $"Released {name}");
        }
    }

    public void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = $"evdev {name}", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    private void Run()
    {
        const int batch = 64;
        var buffer = stackalloc LinuxInputEvent[batch];
        var pfd = new PollFd { fd = fd, events = POLLIN };
        while (!_stop)
        {
            var ready = poll(&pfd, 1, 250);
            if (ready <= 0 || _stop)
            {
                continue;
            }

            var bytes = read(fd, buffer, sizeof(LinuxInputEvent) * batch);
            if (bytes <= 0)
            {
                var errno = Marshal.GetLastPInvokeError();
                if (errno is 11) // EAGAIN
                {
                    continue;
                }

                break; // device gone
            }
            var count = (int)(bytes / sizeof(LinuxInputEvent));
            for (var i = 0; i < count; i++)
            {
                try
                {
                    owner.OnEvent(this, buffer[i]);
                }
                catch (Exception ex)
                {
                    Log.Error(EvdevInputBackend.Source, "Input event handling failed", ex);
                    _output?.Forward(buffer[i]); // never swallow keys because of a bug
                }
            }
        }
    }

    public void Dispose()
    {
        _stop = true;
        _thread?.Join(500);
        lock (_grabLock)
        {
            if (_output is not null)
            {
                ioctl_int(fd, EVIOCGRAB, 0);
            }

            if (_ownsOutput)
            {
                _output?.Dispose();
            }

            _output = null;
        }

        close(fd);
    }
}