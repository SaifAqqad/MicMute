using MicMute.Core.Diagnostics;
using System.Text;
using System.Text.Json;

namespace MicMute.Core.Config;

public sealed record ConfigLoadResult(AppConfig Config, ConfigLoadStatus Status, string? Error = null, object? Migration = null);