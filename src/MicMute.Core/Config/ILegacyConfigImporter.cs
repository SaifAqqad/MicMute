using System.Text;
using System.Text.Json;
using MicMute.Core.Diagnostics;

namespace MicMute.Core.Config;

/// <summary>
/// Converts a legacy (MicMute 1.x) config document into a v2 config. Implemented by the migration layer.
/// </summary>
public interface ILegacyConfigImporter
{
    /// <summary>True when the text/file looks like a MicMute 1.x config (JSON without SchemaVersion, or INI).</summary>
    bool IsLegacy(string text, string path);

    /// <returns>The converted config plus a report object describing what changed.</returns>
    (AppConfig Config, object Report) Import(string text, string path);
}
