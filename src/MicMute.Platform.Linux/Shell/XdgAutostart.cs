using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.DBus;
using System.Text;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

/// <summary>XDG Autostart (~/.config/autostart), honored by GNOME, KDE, Cinnamon, Xfce, MATE, Budgie.</summary>
public sealed class XdgAutostart : IAutostartService
{
    private static string FilePath => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } c ? c : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"),
        "autostart", AppPaths.AppId + ".desktop");

    public bool IsEnabled => File.Exists(FilePath) && !File.ReadAllText(FilePath).Contains("Hidden=true", StringComparison.Ordinal);

    public bool SupportsElevated => false;

    public bool IsElevated => false;

    public string? SetEnabled(bool enabled, bool elevated, string arguments)
    {
        try
        {
            if (!enabled)
            {
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }

                return null;
            }

            var exe = Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } appImage ? appImage : Environment.ProcessPath ?? "micmute";
            var exec = LinuxSession.IsFlatpak ? $"flatpak run {AppPaths.AppId} {arguments}" : $"\"{exe}\" {arguments}";
            var content = new StringBuilder()
                .AppendLine("[Desktop Entry]")
                .AppendLine("Type=Application")
                .AppendLine("Name=MicMute")
                .AppendLine("Comment=Microphone mute control")
                .AppendLine($"Exec={exec}")
                .AppendLine($"Icon={AppPaths.AppId}")
                .AppendLine("Terminal=false")
                .AppendLine("X-GNOME-Autostart-enabled=true")
                .AppendLine("X-GNOME-Autostart-Delay=3")
                .AppendLine("X-KDE-autostart-after=panel")
                .ToString();
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, content);
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }
}