using System.Text;
using System.Text.Json;
using MicMute.Core.Diagnostics;

namespace MicMute.Core.Config;

public sealed record ConfigLoadResult(AppConfig Config, ConfigLoadStatus Status, string? Error = null, object? Migration = null);
