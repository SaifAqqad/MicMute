using System.Collections.Concurrent;
using System.Globalization;

namespace MicMute.Core.Diagnostics;

public enum LogLevel
{
    Debug,
    Info,
    Warning,
    Error,
}

public readonly record struct LogEntry(DateTimeOffset Time, LogLevel Level, string Source, string Message)
{
    public override string ToString() =>
        $"{Time.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} [{Level.ToString().ToUpperInvariant()[0]}] [{Source}] {Message}";
}

/// <summary>
/// Minimal, allocation-light logger: keeps a ring buffer for the in-app log viewer and writes to
/// optional sinks (file, console). Thread-safe.
/// </summary>
public static class Log
{
    private const int Capacity = 5000;
    private static readonly ConcurrentQueue<LogEntry> s_buffer = new();
    private static readonly Lock s_sinkLock = new();
    private static readonly List<Action<LogEntry>> s_sinks = [];
    private static StreamWriter? s_file;

    public static LogLevel MinimumLevel { get; set; } = LogLevel.Info;

    public static event Action<LogEntry>? EntryAdded;

    public static IReadOnlyCollection<LogEntry> Entries => s_buffer;

    public static void Debug(string source, string message) => Write(LogLevel.Debug, source, message);

    public static void Info(string source, string message) => Write(LogLevel.Info, source, message);

    public static void Warn(string source, string message) => Write(LogLevel.Warning, source, message);

    public static void Error(string source, string message, Exception? exception = null) =>
        Write(LogLevel.Error, source, exception is null ? message : $"{message}: {exception.GetType().Name}: {exception.Message}");

    public static void Write(LogLevel level, string source, string message)
    {
        if (level < MinimumLevel)
            return;

        var entry = new LogEntry(DateTimeOffset.Now, level, source, message);
        s_buffer.Enqueue(entry);
        while (s_buffer.Count > Capacity && s_buffer.TryDequeue(out _))
        {
        }

        lock (s_sinkLock)
        {
            foreach (var sink in s_sinks)
            {
                try
                {
                    sink(entry);
                }
                catch
                {
                    // A broken sink must never take the app down.
                }
            }
        }

        EntryAdded?.Invoke(entry);
    }

    public static void AddSink(Action<LogEntry> sink)
    {
        lock (s_sinkLock)
            s_sinks.Add(sink);
    }

    public static void AddConsoleSink() => AddSink(entry => Console.Error.WriteLine(entry.ToString()));

    /// <summary>Appends to a log file (v1: /logFile=). Keeps the previous run as *.1.log.</summary>
    public static void AddFileSink(string path, bool rotate = true)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            if (rotate && File.Exists(path) && new FileInfo(path).Length > 2 * 1024 * 1024)
                File.Move(path, Path.ChangeExtension(path, ".1.log"), overwrite: true);

            var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            var writer = new StreamWriter(stream) { AutoFlush = true };
            lock (s_sinkLock)
            {
                s_file?.Dispose();
                s_file = writer;
            }
            AddSink(entry =>
            {
                lock (writer)
                    writer.WriteLine(entry.ToString());
            });
        }
        catch (Exception ex)
        {
            Warn("Log", $"Can't open log file '{path}': {ex.Message}");
        }
    }

    /// <summary>Log text for copying/sharing, with the user name masked (as v1 did).</summary>
    public static string ExportText(bool maskUserName = true)
    {
        var text = string.Join(Environment.NewLine, s_buffer.Select(e => e.ToString()));
        var user = Environment.UserName;
        return maskUserName && user.Length > 1 ? text.Replace(user, "***", StringComparison.OrdinalIgnoreCase) : text;
    }
}
