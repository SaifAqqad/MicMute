using Avalonia.Platform.Storage;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Core.Resources;

namespace MicMute.App.Services;

/// <summary>File dialogs, folders and the custom sounds the settings window imports.</summary>
internal sealed partial class SettingsHost
{
    private static readonly string[] SoundExtensions = [".wav", ".mp3", ".ogg", ".flac"];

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
        if (host.Settings?.StorageProvider is not { CanOpen: true } storage)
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

    public string? ImportSound(SoundKind kind, string file)
    {
        var extension = Path.GetExtension(file).ToLowerInvariant();
        if (!SoundExtensions.Contains(extension))
        {
            return "Choose a WAV, MP3, OGG or FLAC file.";
        }

        try
        {
            var target = Path.Combine(SoundsDirectory, BuiltInResources.SoundName(kind) + extension);
            if (Path.GetFullPath(file) == Path.GetFullPath(target))
            {
                return null;
            }

            Directory.CreateDirectory(SoundsDirectory);
            DeleteSound(kind);
            File.Copy(file, target, overwrite: true);
            return null;
        }
        catch (Exception ex)
        {
            Log.Warn("Settings", $"Can't import {file}: {ex.Message}");
            return $"Couldn't import the file: {ex.Message}";
        }
    }

    public string? RemoveCustomSound(SoundKind kind)
    {
        try
        {
            DeleteSound(kind);
            return null;
        }
        catch (Exception ex)
        {
            Log.Warn("Settings", $"Can't remove a custom sound: {ex.Message}");
            return $"Couldn't remove the file: {ex.Message}";
        }
    }

    /// <summary>Only the sounds folder is touched; files a user keeps elsewhere are left alone.</summary>
    private void DeleteSound(SoundKind kind)
    {
        foreach (var extension in SoundExtensions)
        {
            var path = Path.Combine(SoundsDirectory, BuiltInResources.SoundName(kind) + extension);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    public void PreviewSound(SoundKind kind, string? customFile, string? device, int volume) =>
        host.CoreDispatcher.Post(() => host.Services.Sound?.Play(kind, customFile, device, volume));
}