// <copyright file="LogLineParser.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

/// <summary>
/// Parses the lines written by the Serilog sinks of OpenMU, e.g.
/// <c>{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level}] [{SourceContext}] [{EventId}] {Message}</c>,
/// and filters and counts them for the log viewer.
/// </summary>
public static partial class LogLineParser
{
    private static readonly string[] TimestampFormats =
    [
        "yyyy-MM-dd HH:mm:ss.fff zzz",
        "yyyy-MM-dd HH:mm:ss zzz",
        "yyyy-MM-dd HH:mm:ss.fff",
        "yyyy-MM-dd HH:mm:ss",
    ];

    /// <summary>
    /// The level filter of the log viewer.
    /// </summary>
    public enum LogLevelFilter
    {
        /// <summary>
        /// All lines are shown.
        /// </summary>
        All,

        /// <summary>
        /// Only information entries are shown.
        /// </summary>
        Information,

        /// <summary>
        /// Only warning entries are shown.
        /// </summary>
        Warning,

        /// <summary>
        /// Only error and fatal entries are shown.
        /// </summary>
        Error,
    }

    /// <summary>
    /// Parses the specified lines. Lines which don't start a log entry continue the previous one.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <returns>The parsed lines.</returns>
    public static List<LogLine> Parse(IEnumerable<string> lines)
    {
        var result = new List<LogLine>();
        LogLevel? currentLevel = null;
        foreach (var line in lines)
        {
            var parsed = ParseLine(line, currentLevel);
            currentLevel = parsed.Level;
            result.Add(parsed);
        }

        return result;
    }

    /// <summary>
    /// Filters the lines by level and search text.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="levelFilter">The level filter. Continuation lines are filtered by the level of their entry.</param>
    /// <param name="searchText">The search text, compared case-insensitive with the whole line.</param>
    /// <returns>The matching lines.</returns>
    public static List<LogLine> Filter(IEnumerable<LogLine> lines, LogLevelFilter levelFilter, string? searchText)
    {
        return lines
            .Where(line => MatchesLevel(line.Level, levelFilter))
            .Where(line => string.IsNullOrWhiteSpace(searchText) || line.Raw.Contains(searchText, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// Counts the entries per level within the time window before <paramref name="now"/>.
    /// When no entry has a timestamp, all entries are counted.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="now">The current time.</param>
    /// <param name="window">The time window.</param>
    /// <returns>The counts.</returns>
    public static LogLevelCounts CountLevels(IEnumerable<LogLine> lines, DateTimeOffset now, TimeSpan window)
    {
        var entries = lines.Where(line => !line.IsContinuation).ToList();
        var isTimeWindowed = entries.Any(entry => entry.Timestamp is not null);
        if (isTimeWindowed)
        {
            var since = now - window;
            entries = entries.Where(entry => entry.Timestamp >= since && entry.Timestamp <= now).ToList();
        }

        return new LogLevelCounts(
            entries.Count(entry => MatchesLevel(entry.Level, LogLevelFilter.Information)),
            entries.Count(entry => MatchesLevel(entry.Level, LogLevelFilter.Warning)),
            entries.Count(entry => MatchesLevel(entry.Level, LogLevelFilter.Error)),
            isTimeWindowed);
    }

    /// <summary>
    /// Counts the entries with a timestamp at or after <paramref name="since"/>.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="since">The start of the time span.</param>
    /// <returns>The number of entries.</returns>
    public static int CountEntriesSince(IEnumerable<LogLine> lines, DateTimeOffset since)
    {
        return lines.Count(line => !line.IsContinuation && line.Timestamp >= since);
    }

    /// <summary>
    /// Gets the three letter code of a level, e.g. <c>INF</c>.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>The code, or an empty string if the level is unknown.</returns>
    internal static string GetLevelCode(LogLevel? level) => level switch
    {
        LogLevel.Trace => "VRB",
        LogLevel.Debug => "DBG",
        LogLevel.Information => "INF",
        LogLevel.Warning => "WRN",
        LogLevel.Error => "ERR",
        LogLevel.Critical => "FTL",
        _ => string.Empty,
    };

    private static bool MatchesLevel(LogLevel? level, LogLevelFilter filter) => filter switch
    {
        LogLevelFilter.All => true,
        LogLevelFilter.Information => level == LogLevel.Information,
        LogLevelFilter.Warning => level == LogLevel.Warning,
        LogLevelFilter.Error => level is LogLevel.Error or LogLevel.Critical,
        _ => false,
    };

    private static LogLine ParseLine(string line, LogLevel? previousLevel)
    {
        var match = EntryHeaderRegex().Match(line);
        if (!match.Success || ParseLevel(match.Groups["level"].Value) is not { } level)
        {
            return new LogLine(line, null, previousLevel, null, line, true);
        }

        var source = match.Groups["source"].Success ? match.Groups["source"].Value : null;
        return new LogLine(line, ParseTimestamp(match.Groups["timestamp"]), level, source, match.Groups["message"].Value, false);
    }

    private static DateTimeOffset? ParseTimestamp(Group group)
    {
        if (!group.Success)
        {
            return null;
        }

        return DateTimeOffset.TryParseExact(group.Value, TimestampFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var timestamp)
            ? timestamp
            : null;
    }

    private static LogLevel? ParseLevel(string text) => text.ToUpperInvariant() switch
    {
        "VERBOSE" or "VRB" or "TRACE" or "TRC" => LogLevel.Trace,
        "DEBUG" or "DBG" => LogLevel.Debug,
        "INFORMATION" or "INF" or "INFO" => LogLevel.Information,
        "WARNING" or "WRN" or "WARN" => LogLevel.Warning,
        "ERROR" or "ERR" or "EROR" => LogLevel.Error,
        "FATAL" or "FTL" or "CRITICAL" or "CRIT" => LogLevel.Critical,
        _ => null,
    };

    /// <summary>
    /// Matches the header of a log entry: an optional timestamp, the level, an optional source context
    /// and an optional event id, which is either empty, a number or a structure like <c>{ Id: 1 }</c>.
    /// </summary>
    [GeneratedRegex(@"^(?:(?<timestamp>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}(?:\.\d+)?(?: [+-]\d{2}:\d{2})?)\s+)?\[(?<level>[A-Za-z]+)\]\s*(?:\[(?<source>[^\]]*)\]\s*)?(?:\[(?:\{[^\]]*\}|\d*)\]\s*)?(?<message>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex EntryHeaderRegex();

    /// <summary>
    /// The number of log entries per level.
    /// </summary>
    /// <param name="Information">The number of information entries.</param>
    /// <param name="Warnings">The number of warning entries.</param>
    /// <param name="Errors">The number of error and fatal entries.</param>
    /// <param name="IsTimeWindowed">
    /// If set to <c>true</c>, only the entries within the requested time window were counted;
    /// otherwise, no entry had a timestamp and all loaded entries were counted.
    /// </param>
    public readonly record struct LogLevelCounts(int Information, int Warnings, int Errors, bool IsTimeWindowed);

    /// <summary>
    /// A parsed line of a log file.
    /// </summary>
    /// <param name="Raw">The raw text of the line.</param>
    /// <param name="Timestamp">The timestamp of the entry, if the line starts an entry with a timestamp.</param>
    /// <param name="Level">The level of the entry; continuation lines take over the level of their entry.</param>
    /// <param name="Source">The source context of the entry.</param>
    /// <param name="Message">The message; for continuation lines, the whole line.</param>
    /// <param name="IsContinuation">If set to <c>true</c>, the line doesn't start a new entry, e.g. a line of a stack trace.</param>
    public sealed record LogLine(string Raw, DateTimeOffset? Timestamp, LogLevel? Level, string? Source, string Message, bool IsContinuation)
    {
        /// <summary>
        /// Gets the three letter code of the <see cref="Level"/>, e.g. <c>INF</c>.
        /// </summary>
        public string LevelCode => LogLineParser.GetLevelCode(this.Level);
    }
}
