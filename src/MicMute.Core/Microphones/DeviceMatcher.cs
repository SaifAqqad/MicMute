using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Microphones;

/// <summary>Resolves configured device names to backend devices (v1 matching rules + cross-OS fallback).</summary>
public static class DeviceMatcher
{
    public static AudioDevice? Find(IReadOnlyList<AudioDevice> devices, DeviceSelector selector)
    {
        if (!string.IsNullOrEmpty(selector.Id) && devices.FirstOrDefault(d => d.Id == selector.Id) is { } byId)
        {
            return byId;
        }

        var name = selector.Name;
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return devices.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.Ordinal))
            ?? devices.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? devices.FirstOrDefault(d => d.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
            ?? devices.FirstOrDefault(d => d.Id.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? FindByProduct(devices, name);
    }

    /// <summary>"Headset Microphone (Razer Barracuda X)" from Windows → a macOS/Linux device containing "Razer Barracuda X".</summary>
    private static AudioDevice? FindByProduct(IReadOnlyList<AudioDevice> devices, string name)
    {
        var product = new AudioDevice(string.Empty, name, false).ProductName;
        if (string.IsNullOrWhiteSpace(product) || product.Length < 4)
        {
            return null;
        }

        return devices.FirstOrDefault(d => d.Name.Contains(product, StringComparison.OrdinalIgnoreCase));
    }
}