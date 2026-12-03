using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MicMute.App.ViewModels;

/// <summary>
/// One replaceable floating-indicator icon in the custom icons dialog. Icon files are shared by
/// all profiles; each profile only chooses whether to use them.
/// </summary>
public sealed partial class IconSlotViewModel : ObservableObject
{
    private static readonly string[] Patterns = ["*.png", "*.ico", "*.jpg", "*.jpeg"];
    private readonly ISettingsHost _host;
    private readonly ProfileViewModel _profile;

    public IconSlotViewModel(ISettingsHost host, ProfileViewModel profile, bool muted)
    {
        _host = host;
        _profile = profile;
        Muted = muted;
        Refresh();
    }

    public bool Muted { get; }

    public string Title => Muted ? "Muted" : "Live";

    public string Description => Muted ? "Shown while the microphone is muted" : "Shown while the microphone is live";

    /// <summary>The imported image, or null for MicMute's own icon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustom), nameof(Source), nameof(ImportText))]
    public partial string? File { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public bool IsCustom => File is not null;

    public string Source => File is null ? "Built-in icon" : Path.GetFileName(File);

    public string ImportText => IsCustom ? "Replace…" : "Import…";

    internal void Refresh() => File = _host.FindCustomIcon(Muted);

    [RelayCommand]
    private async Task Import()
    {
        var file = await _host.PickFileAsync($"Choose the “{Title}” icon", "Images", Patterns);
        if (file is null)
        {
            return;
        }

        Error = _host.ImportIcon(Muted, file);
        Refresh();
        if (Error is null)
        {
            _profile.OverlayCustomIcons = true;
        }

        _profile.IconsChanged();
    }

    [RelayCommand]
    private void Reset()
    {
        Error = _host.RemoveCustomIcon(Muted);
        Refresh();
        _profile.IconsChanged();
    }
}