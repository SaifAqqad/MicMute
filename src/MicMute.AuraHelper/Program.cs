// MicMute.AuraHelper: hosts the ASUS Aura SDK (COM "aura.sdk.1" from Armoury Crate / Lighting
// Service) out of process. The SDK is slow, can hang, and needs late-bound COM, so it runs here,
// not in MicMute. Protocol: JSON lines on stdin ({"cmd":"color","color":"#RRGGBB"} | start | pause |
// reset | stop), status lines on stdout. Exits when stdin closes (MicMute exited).
using MicMute.AuraHelper;

if (!OperatingSystem.IsWindows())
{
    return 1;
}

return await AuraHost.RunAsync();