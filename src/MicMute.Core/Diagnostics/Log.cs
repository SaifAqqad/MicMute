using System.Collections.Concurrent;
using System.Globalization;

namespace MicMute.Core.Diagnostics;

/// <summary>
/// Minimal, allocation-light logger: keeps a ring buffer for the in-app log viewer and writes to
/// optional sinks (file, console). Thread-safe.
/// </summary>
public static class Log
{
    private const int Capacity = 5000;
    private static readonly ConcurrentQueue<LogEntry> RecentEntries = new();
    private static readonly Lock SinkLock = new();
    private static readonly List<Action<LogEntry>> Sinks = [];
    private static StreamWriter? FileWriter;

    public static LogLevel MinimumLevel { get; set; } = LogLevel.Info;

    public static event Action<LogEntry>? EntryAdded;

    public static IReadOnlyCollection<LogEntry> Entries => RecentEntries;

    public static void Debug(string source, string message) => Write(LogLevel.Debug, source, message);

    public static void Info(string source, string message) => Write(LogLevel.Info, source, message);

    public static void Warn(string source, string message) => Write(LogLevel.Warning, source, message);

    public static void Error(string source, string message, Exception? exception = null) =>
        Write(LogLevel.Error, source, exception is null ? message : $"{message}: {exception.GetType().Name}: {exception.Message}");

    public static void Write(LogLevel level, string source, string message)
    {
        if (level < MinimumLevel)
        {
            return;
        }

        var entry = new LogEntry(DateTimeOffset.Now, level, source, message);
        RecentEntries.Enqueue(entry);
        while (RecentEntries.Count > Capacity && RecentEntries.TryDequeue(out _))
        {
        }

        lock (SinkLock)
        {
            foreach (var sink in Sinks)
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
        lock (SinkLock)
        {
            Sinks.Add(sink);
        }
    }

    public static void AddConsoleSink() => AddSink(entry => Console.Error.WriteLine(entry.ToString()));

    /// <summary>Appends to a log file (v1: /logFile=). Keeps the previous run as *.1.log.</summary>
    public static void AddFileSink(string path, bool rotate = true)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            if (rotate && File.Exists(path) && new FileInfo(path).Length > 2 * 1024 * 1024)
            {
                File.Move(path, Path.ChangeExtension(path, ".1.log"), overwrite: true);
            }

            var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            var writer = new StreamWriter(stream) { AutoFlush = true };
            lock (SinkLock)
            {
                FileWriter?.Dispose();
                FileWriter = writer;
            }
            AddSink(entry =>
            {
                lock (writer)
                {
                    writer.WriteLine(entry.ToString());
                }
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
        var text = string.Join(Environment.NewLine, RecentEntries.Select(e => e.ToString()));
        var user = Environment.UserName;
        return maskUserName && user.Length > 1 ? text.Replace(user, "***", StringComparison.OrdinalIgnoreCase) : text;
    }
}