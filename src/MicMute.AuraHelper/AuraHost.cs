using System.Runtime.Versioning;
using System.Text.Json;

namespace MicMute.AuraHelper;

/// <summary>Runs Aura SDK commands on an STA thread; the latest color wins.</summary>
[SupportedOSPlatform("windows")]
internal static class AuraHost
{
    private static readonly Lock SyncRoot = new();
    private static string? PendingColorValue;
    private static string? PendingCommand;
    private static readonly AutoResetEvent Signal = new(false);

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
                lock (SyncRoot)
                {
                    if (cmd == "color")
                    {
                        PendingColorValue = doc.RootElement.GetProperty("color").GetString(); // latest wins
                    }
                    else
                    {
                        PendingCommand = cmd;
                    }
                }
                Signal.Set();
                if (cmd == "stop")
                {
                    break;
                }
            }
            catch (Exception ex)
            {
                Report("error " + ex.Message);
            }
        }

        lock (SyncRoot)
        {
            PendingCommand = "stop";
        }

        Signal.Set();
        worker.Join(3000);
        return 0;
    }

    private static void Report(string message)
    {
        lock (Console.Out)
        {
            Console.Out.WriteLine(message);
        }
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
            Signal.WaitOne();
            string? color, command;
            lock (SyncRoot)
            {
                color = PendingColorValue;
                command = PendingCommand;
                PendingColorValue = null;
                PendingCommand = null;
            }

            try
            {
                switch (command)
                {
                    case "stop":
                        if (controlled)
                        {
                            sdk.ReleaseControl(0);
                        }

                        return;
                    case "pause":
                        if (controlled)
                        {
                            sdk.ReleaseControl(0);
                        }

                        controlled = false;
                        break;
                    case "reset":
                        if (controlled)
                        {
                            sdk.ReleaseControl(0);
                        }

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
                        {
                            light.Color = bgr;
                        }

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