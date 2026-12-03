using System.Text;
using System.Text.Json;
using MicMute.Core.Diagnostics;

namespace MicMute.Core.Config;

public enum ConfigLoadStatus
{
    /// <summary>An existing v2 config was loaded.</summary>
    Loaded,

    /// <summary>No config existed; a default one was created (first run).</summary>
    Created,

    /// <summary>A MicMute 1.x config was converted; see <see cref="ConfigLoadResult.Migration"/>.</summary>
    Migrated,

    /// <summary>The file couldn't be parsed; defaults are in use and the file was left untouched.</summary>
    Failed,
}
