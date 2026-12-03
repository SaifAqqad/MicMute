using System.Collections.Concurrent;
using System.Globalization;

namespace MicMute.Core.Diagnostics;

public readonly record struct LogEntry(DateTimeOffset Time, LogLevel Level, string Source, string Message)
{
    public override string ToString() =>
        $"{Time.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} [{Level.ToString().ToUpperInvariant()[0]}] [{Source}] {Message}";
}
