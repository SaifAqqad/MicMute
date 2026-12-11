using Avalonia.Controls;
using Avalonia.Platform.Storage;
using MicMute.App.Hosting;
using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Resources;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.Settings;

/// <summary>File dialogs, folders, and the custom sounds and icons the settings window imports.</summary>
internal sealed partial class SettingsHost
{
    private static readonly string[] SoundExtensions = [".wav", ".mp3", ".ogg", ".flac"];
    private static readonly string[] IconExtensions = [".png", ".ico", ".jpg", ".jpeg"];

    public string SoundsDirectory => host.Paths.SoundsDirectory;

    public string IconsDirectory => host.Paths.IconsDirectory;

    public void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception ex)
        {
            Log.Warn("Settings", $"Can't create {path}: {ex.Message}");
        }

        AppHost.OpenPath(path);
    }

    public async Task<string?> PickFileAsync(string title, string fileTypeName, IReadOnlyList<string> patterns)
    {
        // The setup imports a MicMute 1.x config through here too.
        if (((TopLevel?)host.Settings ?? host.Setup)?.StorageProvider is not { CanOpen: true } storage)
        {
            return null;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(fileTypeName) { Patterns = [.. patterns] }, FilePickerFileTypes.All],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public string? FindCustomSound(SoundKind kind) =>
        BuiltInResources.FindCustomFile(host.Paths.AssetSearchDirectories, BuiltInResources.SoundName(kind), SoundExtensions);

    public string? ImportSound(SoundKind kind, string file) =>
        Import(file, SoundsDirectory, BuiltInResources.SoundName(kind), SoundExtensions, Localizer.Current.Get(StringsKeys.sounds_wrongType));

    public string? RemoveCustomSound(SoundKind kind) => Remove(SoundsDirectory, BuiltInResources.SoundName(kind), SoundExtensions);

    public string? FindCustomIcon(bool muted) =>
        BuiltInResources.FindCustomFile(host.Paths.AssetSearchDirectories, IconName(muted), IconExtensions);

    public string? ImportIcon(bool muted, string file) =>
        Import(file, IconsDirectory, IconName(muted), IconExtensions, Localizer.Current.Get(StringsKeys.icons_wrongType));

    public string? RemoveCustomIcon(bool muted) => Remove(IconsDirectory, IconName(muted), IconExtensions);

    /// <summary>The names MicMute 1.x used, so existing icon folders keep working.</summary>
    private static string IconName(bool muted) => muted ? "overlay_mute" : "overlay_unmute";

    /// <summary>Copies <paramref name="file"/> to <c>folder/name.ext</c>, replacing any earlier file of that name.</summary>
    private static string? Import(string file, string folder, string name, string[] extensions, string wrongTypeMessage)
    {
        var extension = Path.GetExtension(file).ToLowerInvariant();
        if (!extensions.Contains(extension))
        {
            return wrongTypeMessage;
        }

        try
        {
            var target = Path.Combine(folder, name + extension);
            if (Path.GetFullPath(file) == Path.GetFullPath(target))
            {
                return null;
            }

            Directory.CreateDirectory(folder);
            Delete(folder, name, extensions);
            File.Copy(file, target, overwrite: true);
            return null;
        }
        catch (Exception ex)
        {
            Log.Warn("Settings", $"Can't import {file}: {ex.Message}");
            return Localizer.Current.Get(StringsKeys.files_importFailed, MessageArguments.FromValues(ex.Message));
        }
    }

    private static string? Remove(string folder, string name, string[] extensions)
    {
        try
        {
            Delete(folder, name, extensions);
            return null;
        }
        catch (Exception ex)
        {
            Log.Warn("Settings", $"Can't remove {name}: {ex.Message}");
            return Localizer.Current.Get(StringsKeys.files_removeFailed, MessageArguments.FromValues(ex.Message));
        }
    }

    /// <summary>Only MicMute's own folder is touched; files a user keeps elsewhere are left alone.</summary>
    private static void Delete(string folder, string name, string[] extensions)
    {
        foreach (var extension in extensions)
        {
            var path = Path.Combine(folder, name + extension);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    public void PreviewSound(SoundKind kind, string? customFile, string? device, int volume) =>
        host.CoreDispatcher.Post(() => host.Services.Sound?.Play(kind, customFile, device, volume));
}