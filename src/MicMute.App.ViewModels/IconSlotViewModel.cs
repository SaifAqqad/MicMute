using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;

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

    public string Title => Localizer.Current.Get(Muted ? StringsKeys.state_muted : StringsKeys.state_live);

    public string Description => Localizer.Current.Get(Muted ? StringsKeys.icons_slot_muted_desc : StringsKeys.icons_slot_live_desc);

    /// <summary>The imported image, or null for MicMute's own icon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustom), nameof(Source), nameof(ImportText))]
    public partial string? File { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public bool IsCustom => File is not null;

    public string Source => File is null ? Localizer.Current.Get(StringsKeys.icons_builtIn) : Path.GetFileName(File);

    public string ImportText => Localizer.Current.Get(IsCustom ? StringsKeys.common_replace : StringsKeys.common_import);

    internal void Refresh() => File = _host.FindCustomIcon(Muted);

    [RelayCommand]
    private async Task Import()
    {
        var file = await _host.PickFileAsync(Localizer.Current.Get(StringsKeys.icons_pick, MessageArguments.FromValues(Title)), Localizer.Current.Get(StringsKeys.icons_fileType), Patterns);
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