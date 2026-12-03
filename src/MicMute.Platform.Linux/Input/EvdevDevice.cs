using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.Input.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using static MicMute.Platform.Linux.Input.LibC;

namespace MicMute.Platform.Linux.Input;

internal sealed unsafe class EvdevDevice(EvdevInputBackend owner, string path, int fd, string name, bool grabbed) : IDisposable
{
    private Thread? _thread;
    private volatile bool _stop;

    public bool Grabbed { get; } = grabbed;

    public string Path { get; } = path;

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
                    if (Grabbed)
                    {
                        owner.Uinput?.Forward(buffer[i]); // never swallow keys because of a bug
                    }
                }
            }
        }
    }

    public void Dispose()
    {
        _stop = true;
        _thread?.Join(500);
        if (Grabbed)
        {
            ioctl_int(fd, EVIOCGRAB, 0);
        }

        close(fd);
    }
}