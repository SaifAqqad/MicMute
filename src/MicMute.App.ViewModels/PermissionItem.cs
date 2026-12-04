using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;

namespace MicMute.App.ViewModels;

/// <summary>One row of the Permissions &amp; integrations page.</summary>
/// <param name="ActionText">Label of the main button, which runs the action <paramref name="Id"/>.</param>
/// <param name="SecondaryActionId">Action of an optional second, less prominent button.</param>
public sealed record PermissionItem(
    string Id,
    string Title,
    string Description,
    PermissionStatus Status,
    string? ActionText = null,
    string? SecondaryActionId = null,
    string? SecondaryActionText = null);