// <copyright file="LogLineParserTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Logs;

using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Web.AdminPanel.Services;
using static MUnique.OpenMU.Web.AdminPanel.Services.LogLineParser;

/// <summary>
/// Tests for the <see cref="LogLineParser"/>.
/// </summary>
[TestFixture]
public class LogLineParserTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.FromHours(1));

    /// <summary>
    /// A line written by the file sink of OpenMU (see <c>src/Startup/appsettings.json</c>) is split into its parts.
    /// </summary>
    [Test]
    public void ParsesFileSinkLine()
    {
        var entry = LogLineParser.Parse(["2026-11-30 11:58:01.123 +01:00 [Warning] [MUnique.OpenMU.GameServer.GameServer] [] Player was disconnected."]).Single();

        Assert.Multiple(() =>
        {
            Assert.That(entry.Timestamp, Is.EqualTo(new DateTimeOffset(2026, 11, 30, 11, 58, 1, 123, TimeSpan.FromHours(1))));
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(entry.LevelCode, Is.EqualTo("WRN"));
            Assert.That(entry.Source, Is.EqualTo("MUnique.OpenMU.GameServer.GameServer"));
            Assert.That(entry.Message, Is.EqualTo("Player was disconnected."));
            Assert.That(entry.IsContinuation, Is.False);
        });
    }

    /// <summary>
    /// An event id of Microsoft.Extensions.Logging is skipped, and the console format without an event id is supported, too.
    /// </summary>
    [Test]
    public void ParsesEventIdAndConsoleFormat()
    {
        var entries = LogLineParser.Parse(
        [
            "2026-11-30 11:58:01.123 +01:00 [Information] [Microsoft.Hosting.Lifetime] [{ Id: 14, Name: \"ListeningOnAddress\" }] Now listening.",
            "2026-11-30 11:58:02.000 +01:00 [Error] [MUnique.OpenMU.Startup] [Brackets] in the message",
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(entries[0].Level, Is.EqualTo(LogLevel.Information));
            Assert.That(entries[0].Message, Is.EqualTo("Now listening."));
            Assert.That(entries[1].Level, Is.EqualTo(LogLevel.Error));
            Assert.That(entries[1].Source, Is.EqualTo("MUnique.OpenMU.Startup"));
            Assert.That(entries[1].Message, Is.EqualTo("[Brackets] in the message"));
        });
    }

    /// <summary>
    /// All Serilog level names and their short codes are recognized.
    /// </summary>
    /// <param name="levelText">The level text in the line.</param>
    /// <param name="expected">The expected level.</param>
    /// <param name="code">The expected level code.</param>
    [TestCase("Verbose", LogLevel.Trace, "VRB")]
    [TestCase("Debug", LogLevel.Debug, "DBG")]
    [TestCase("Information", LogLevel.Information, "INF")]
    [TestCase("INF", LogLevel.Information, "INF")]
    [TestCase("Warning", LogLevel.Warning, "WRN")]
    [TestCase("Error", LogLevel.Error, "ERR")]
    [TestCase("Fatal", LogLevel.Critical, "FTL")]
    public void ParsesLevels(string levelText, LogLevel expected, string code)
    {
        var entry = LogLineParser.Parse([$"2026-11-30 11:58:01.123 +01:00 [{levelText}] [Source] [] Message"]).Single();

        Assert.Multiple(() =>
        {
            Assert.That(entry.Level, Is.EqualTo(expected));
            Assert.That(entry.LevelCode, Is.EqualTo(code));
        });
    }

    /// <summary>
    /// Lines which don't start with a log entry header (e.g. stack traces) continue the previous entry and take over its level.
    /// </summary>
    [Test]
    public void ContinuationLinesInheritTheLevel()
    {
        var entries = LogLineParser.Parse(
        [
            "Header without timestamp",
            "2026-11-30 11:58:01.123 +01:00 [Error] [Source] [] Failed",
            "System.InvalidOperationException: boom",
            "   at Foo.Bar()",
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(entries[0].Level, Is.Null);
            Assert.That(entries[0].IsContinuation, Is.True);
            Assert.That(entries[2].IsContinuation, Is.True);
            Assert.That(entries[2].Level, Is.EqualTo(LogLevel.Error));
            Assert.That(entries[3].Message, Is.EqualTo("   at Foo.Bar()"));
            Assert.That(entries[3].Timestamp, Is.Null);
        });
    }

    /// <summary>
    /// The level filter keeps continuation lines with their entry; errors include fatal entries; the search is case-insensitive.
    /// </summary>
    [Test]
    public void FiltersByLevelAndSearchText()
    {
        var entries = LogLineParser.Parse(
        [
            "2026-11-30 11:58:01.000 +01:00 [Information] [Source] [] Server started",
            "2026-11-30 11:58:02.000 +01:00 [Error] [Source] [] Failed",
            "   at Foo.Bar()",
            "2026-11-30 11:58:03.000 +01:00 [Fatal] [Source] [] Crashed",
            "2026-11-30 11:58:04.000 +01:00 [Warning] [Source] [] Slow SERVER",
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(LogLineParser.Filter(entries, LogLevelFilter.All, null), Has.Count.EqualTo(5));
            Assert.That(LogLineParser.Filter(entries, LogLevelFilter.Error, null).Select(e => e.Message), Is.EqualTo(new[] { "Failed", "   at Foo.Bar()", "Crashed" }));
            Assert.That(LogLineParser.Filter(entries, LogLevelFilter.Information, null).Select(e => e.Message), Is.EqualTo(new[] { "Server started" }));
            Assert.That(LogLineParser.Filter(entries, LogLevelFilter.Warning, null).Select(e => e.Message), Is.EqualTo(new[] { "Slow SERVER" }));
            Assert.That(LogLineParser.Filter(entries, LogLevelFilter.All, "server").Select(e => e.Message), Is.EqualTo(new[] { "Server started", "Slow SERVER" }));
            Assert.That(LogLineParser.Filter(entries, LogLevelFilter.Information, "slow"), Is.Empty);
        });
    }

    /// <summary>
    /// Only the entries of the last hour are counted, continuation lines are not counted as entries.
    /// </summary>
    [Test]
    public void CountsLevelsOfTheLastHour()
    {
        var entries = LogLineParser.Parse(
        [
            "2026-11-30 10:30:00.000 +01:00 [Error] [Source] [] Too old",
            "2026-11-30 11:10:00.000 +01:00 [Information] [Source] [] A",
            "2026-11-30 11:20:00.000 +01:00 [Information] [Source] [] B",
            "2026-11-30 11:30:00.000 +01:00 [Debug] [Source] [] C",
            "2026-11-30 11:40:00.000 +01:00 [Warning] [Source] [] D",
            "2026-11-30 11:50:00.000 +01:00 [Error] [Source] [] E",
            "   at Foo.Bar()",
            "2026-11-30 10:59:30.000 +00:00 [Fatal] [Source] [] F (in another time zone, 30 seconds ago)",
        ]);

        var counts = LogLineParser.CountLevels(entries, Now, TimeSpan.FromHours(1));

        Assert.That(counts, Is.EqualTo(new LogLevelCounts(2, 1, 2, IsTimeWindowed: true)));
    }

    /// <summary>
    /// When no entry has a timestamp, all loaded entries are counted.
    /// </summary>
    [Test]
    public void CountsAllEntriesWithoutTimestamps()
    {
        var entries = LogLineParser.Parse(["[INF] [Source] A", "[ERR] [Source] B", "   at Foo.Bar()", "[WRN] [Source] C"]);

        var counts = LogLineParser.CountLevels(entries, Now, TimeSpan.FromHours(1));

        Assert.That(counts, Is.EqualTo(new LogLevelCounts(1, 1, 1, IsTimeWindowed: false)));
    }

    /// <summary>
    /// The rate counts the entries of the last minute.
    /// </summary>
    [Test]
    public void CountsEntriesOfTheLastMinute()
    {
        var entries = LogLineParser.Parse(
        [
            "2026-11-30 11:58:30.000 +01:00 [Information] [Source] [] Too old",
            "2026-11-30 11:59:10.000 +01:00 [Information] [Source] [] A",
            "   continuation",
            "2026-11-30 11:59:50.000 +01:00 [Error] [Source] [] B",
        ]);

        Assert.That(LogLineParser.CountEntriesSince(entries, Now - TimeSpan.FromMinutes(1)), Is.EqualTo(2));
    }
}
