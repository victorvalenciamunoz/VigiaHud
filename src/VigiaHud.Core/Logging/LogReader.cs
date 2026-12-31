namespace VigiaHud.Core.Logging;

/// <summary>Reads back what <see cref="RotatingFileLog"/> wrote, oldest entry first, across the rotated files.</summary>
public static class LogReader
{
    /// <summary>Some 200 lines, in bytes: enough for the screen at the first try.</summary>
    private const int FirstBlock = 16 * 1024;

    /// <summary>Every parseable entry on disk. Torn or foreign lines are skipped, not thrown.</summary>
    public static IReadOnlyList<LogEntry> ReadAll(RotatingFileLogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var entries = new List<LogEntry>();
        for (var index = options.MaxFiles - 1; index >= 1; index--)
        {
            ReadFile(options.RotatedPath(index), entries);
        }

        ReadFile(options.CurrentPath, entries);
        return entries;
    }

    /// <summary>
    /// The last <paramref name="count"/> entries, oldest first. Reads each file from its end, and only as much as it
    /// takes: the screen shows a few lines of a log of megabytes.
    /// </summary>
    public static IReadOnlyList<LogEntry> ReadLast(RotatingFileLogOptions options, int count)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var entries = new List<LogEntry>();
        for (var index = 0; index < options.MaxFiles && entries.Count < count; index++)
        {
            entries.InsertRange(0, ReadEnd(index == 0 ? options.CurrentPath : options.RotatedPath(index), count - entries.Count));
        }

        return entries;
    }

    private static List<LogEntry> ReadEnd(string path, int count)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        for (long block = FirstBlock; ; block *= 4)
        {
            var from = Math.Max(0, file.Length - block);
            file.Position = from;
            var entries = new List<LogEntry>();
            using (var reader = new StreamReader(file, leaveOpen: true))
            {
                if (from > 0)
                {
                    // It may start in the middle of a line, or of a letter.
                    reader.ReadLine();
                }

                Read(reader, entries);
            }

            if (from == 0 || entries.Count >= count)
            {
                return entries.Count <= count ? entries : entries.GetRange(entries.Count - count, count);
            }
        }
    }

    private static void ReadFile(string path, List<LogEntry> entries)
    {
        if (!File.Exists(path))
        {
            return;
        }

        using var reader = new StreamReader(path);
        Read(reader, entries);
    }

    private static void Read(StreamReader reader, List<LogEntry> entries)
    {
        while (reader.ReadLine() is { } line)
        {
            if (LogLine.TryParse(line, out var entry))
            {
                entries.Add(entry);
            }
        }
    }
}
