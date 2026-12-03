using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Platform;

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

    public string Source => File is null ? "Built-in sound" : Path.GetFileName(File);

    public string ImportText => IsCustom ? "Replace…" : "Import…";

    internal void Refresh() => File = _host.FindCustomSound(Kind);

    [RelayCommand]
    private void Play() => _host.PreviewSound(Kind, File, _profile.SoundDevice, _profile.Config.Sound.Volume);

    [RelayCommand]
    private async Task Import()
    {
        var file = await _host.PickFileAsync($"Choose a sound for “{Title}”", "Audio files", Patterns);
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