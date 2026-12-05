using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Audio;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.ViewModels;

/// <summary>
/// One replaceable sound in the custom sounds dialog. Sound files are shared by all profiles; each
/// profile only chooses whether to use them.
/// </summary>
public sealed partial class SoundSlotViewModel : ObservableObject
{
    private static readonly string[] Patterns = ["*.wav", "*.mp3", "*.ogg", "*.flac"];
    private readonly ISettingsHost _host;
    private readonly ProfileViewModel _profile;

    public SoundSlotViewModel(ISettingsHost host, ProfileViewModel profile, SoundKind kind, string title, string description)
    {
        _host = host;
        _profile = profile;
        Kind = kind;
        Title = title;
        Description = description;
        Refresh();
    }

    public SoundKind Kind { get; }

    public string Title { get; }

    public string Description { get; }

    /// <summary>The imported file, or null for the built-in sound.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustom), nameof(Source), nameof(ImportText))]
    public partial string? File { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public bool IsCustom => File is not null;

    public string Source => File is null ? Localizer.Current.Get(StringsKeys.sounds_builtIn) : Path.GetFileName(File);

    public string ImportText => Localizer.Current.Get(IsCustom ? StringsKeys.common_replace : StringsKeys.common_import);

    internal void Refresh() => File = _host.FindCustomSound(Kind);

    [RelayCommand]
    private void Play() => _host.PreviewSound(Kind, File, _profile.SoundDevice, _profile.Config.Sound.Volume);

    [RelayCommand]
    private async Task Import()
    {
        var file = await _host.PickFileAsync(Localizer.Current.Get(StringsKeys.sounds_pick, MessageArguments.FromValues(Title)), Localizer.Current.Get(StringsKeys.sounds_fileType), Patterns);
        if (file is null)
        {
            return;
        }

        Error = _host.ImportSound(Kind, file);
        Refresh();
        if (Error is null)
        {
            _profile.UseCustomSounds = true;
            Play();
        }

        _profile.SoundsChanged();
    }

    [RelayCommand]
    private void Reset()
    {
        Error = _host.RemoveCustomSound(Kind);
        Refresh();
        _profile.SoundsChanged();
    }
}