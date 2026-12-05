using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.DBus;
using System.Text;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

/// <summary>Dark mode from the XDG Settings portal (GNOME, KDE, Cinnamon, …), with live updates.</summary>
public sealed class PortalTheme : IThemeService, IDisposable
{
    private IDisposable? _subscription;

    public bool IsDark { get; private set; } = true;

    public bool IsSystemDark => IsDark;

    public event Action? Changed;

    public async Task StartAsync()
    {
        try
        {
            var value = await Bus.CallAsync("org.freedesktop.portal.Desktop", "/org/freedesktop/portal/desktop", "org.freedesktop.portal.Settings", "ReadOne", "ss",
                (ref MessageWriter w) =>
                {
                    w.WriteString("org.freedesktop.appearance");
                    w.WriteString("color-scheme");
                }, m => m.GetBodyReader().ReadVariantValue()).ConfigureAwait(false);
            IsDark = Unwrap(value) == 1;
            _subscription = await Bus.WatchSignalAsync("org.freedesktop.portal.Desktop", "/org/freedesktop/portal/desktop", "org.freedesktop.portal.Settings", "SettingChanged", m =>
            {
                var reader = m.GetBodyReader();
                if (reader.ReadString() != "org.freedesktop.appearance" || reader.ReadString() != "color-scheme")
                {
                    return;
                }

                IsDark = Unwrap(reader.ReadVariantValue()) == 1;
                Changed?.Invoke();
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.Debug("Theme", $"Settings portal unavailable: {ex.Message}");
        }
    }

    private static uint Unwrap(VariantValue value) => value.Type == VariantValueType.Variant ? Unwrap(value.GetVariantValue()) : value.Type == VariantValueType.UInt32 ? value.GetUInt32() : 0;

    public void Dispose() => _subscription?.Dispose();
}