using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;

namespace MicMute.App.ViewModels;

/// <summary>One row of the Permissions &amp; integrations page.</summary>
public sealed record PermissionItem(string Id, string Title, string Description, PermissionStatus Status, string? ActionText = null);