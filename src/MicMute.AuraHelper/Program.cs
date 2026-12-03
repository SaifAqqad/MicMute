// MicMute.AuraHelper: hosts the ASUS Aura SDK (COM "aura.sdk.1" from Armoury Crate / Lighting
// Service) out of process. The SDK is slow, can hang, and needs late-bound COM, so it runs here,
// not in MicMute. Protocol: JSON lines on stdin ({"cmd":"color","color":"#RRGGBB"} | start | pause |
// reset | stop), status lines on stdout. Exits when stdin closes (MicMute exited).
using System.Runtime.Versioning;
using System.Text.Json;

if (!OperatingSystem.IsWindows())
    return 1;

return await AuraHost.RunAsync();

[SupportedOSPlatform("windows")]
internal static class AuraHost
{
    private static readonly Lock s_lock = new();
    private static string? s_pendingColor;
    private static string? s_pendingCommand;
    private static readonly AutoResetEvent s_signal = new(false);

    public static async Task<int> RunAsync()
    {
        var worker = new Thread(Work) { IsBackground = true };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();

        while (await Console.In.ReadLineAsync() is { } line)
        {
            try
            {
                using var doc = JsonDocument.Parse(line);
                var cmd = doc.RootElement.GetProperty("cmd").GetString();
                lock (s_lock)
                {
                    if (cmd == "color")
                        s_pendingColor = doc.RootElement.GetProperty("color").GetString(); // latest wins
                    else
                        s_pendingCommand = cmd;
                }
                s_signal.Set();
                if (cmd == "stop")
                    break;
            }
            catch (Exception ex)
            {
                Report("error " + ex.Message);
            }
        }

        lock (s_lock)
            s_pendingCommand = "stop";
        s_signal.Set();
        worker.Join(3000);
        return 0;
    }

    private static void Report(string message)
    {
        lock (Console.Out)
            Console.Out.WriteLine(message);
    }

    private static void Work()
    {
        dynamic? sdk = null;
        var controlled = false;
        try
        {
            var type = Type.GetTypeFromProgID("aura.sdk.1");
            if (type is null)
            {
                Report("unavailable Aura SDK is not installed");
                return;
            }
            sdk = Activator.CreateInstance(type)!;
            Report("ready");
        }
        catch (Exception ex)
        {
            Report("unavailable " + ex.Message);
            return;
        }

        while (true)
        {
            s_signal.WaitOne();
            string? color, command;
            lock (s_lock)
            {
                color = s_pendingColor;
                command = s_pendingCommand;
                s_pendingColor = null;
                s_pendingCommand = null;
            }

            try
            {
                switch (command)
                {
                    case "stop":
                        if (controlled)
                            sdk.ReleaseControl(0);
                        return;
                    case "pause":
                        if (controlled)
                            sdk.ReleaseControl(0);
                        controlled = false;
                        break;
                    case "reset":
                        if (controlled)
                            sdk.ReleaseControl(0);
                        controlled = false;
                        Thread.Sleep(100);
                        break;
                }

                if (color is not null)
                {
                    if (!controlled)
                    {
                        sdk.SwitchMode();
                        controlled = true;
                    }
                    var bgr = ToBgr(color);
                    foreach (dynamic device in sdk.Enumerate(0))
                    {
                        foreach (dynamic light in device.Lights)
                            light.Color = bgr;
                        device.Apply();
                    }
                    Report("applied " + color);
                }
            }
            catch (Exception ex)
            {
                Report("error " + ex.Message);
                controlled = false;
            }
        }
    }

    /// <summary>Aura uses 0x00BBGGRR.</summary>
    private static uint ToBgr(string hex)
    {
        var value = Convert.ToUInt32(hex.TrimStart('#'), 16);
        var r = (value >> 16) & 0xFF;
        var g = (value >> 8) & 0xFF;
        var b = value & 0xFF;
        return (b << 16) | (g << 8) | r;
    }
}
