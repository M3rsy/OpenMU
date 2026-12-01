// <copyright file="LogFilesPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Logs;

using System.Globalization;
using System.IO;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.Tests.Dashboard;

/// <summary>
/// Tests for the <see cref="LogFiles"/> page.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LogFilesPageTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.FromHours(1));

    private BunitContext _context = null!;
    private CultureInfo _previousUiCulture = null!;
    private CultureInfo _previousCulture = null!;
    private string _directory = string.Empty;

    /// <summary>
    /// Sets up the test context with a log directory containing two files.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._previousUiCulture = CultureInfo.CurrentUICulture;
        this._previousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        this._directory = Directory.CreateTempSubdirectory("openmu-logs-").FullName;
        var oldFile = Path.Combine(this._directory, "log20261129.txt");
        File.WriteAllText(oldFile, "2026-11-29 10:00:00.000 +01:00 [Information] [Old] [] Old entry\n");
        File.SetLastWriteTimeUtc(oldFile, DateTime.UtcNow.AddDays(-1));
        File.WriteAllLines(Path.Combine(this._directory, "log20261130.txt"),
        [
            "2026-11-30 11:50:00.000 +01:00 [Information] [MUnique.OpenMU.GameServer.GameServer] [] Server started",
            "2026-11-30 11:59:30.000 +01:00 [Warning] [MUnique.OpenMU.GameServer.GameServer] [] Slow tick",
            "2026-11-30 11:59:40.000 +01:00 [Error] [MUnique.OpenMU.Startup] [] Failed to connect",
            "System.InvalidOperationException: boom",
        ]);

        this._context = new BunitContext();
        this._context.JSInterop.Mode = JSRuntimeMode.Loose;
        this._context.Services.AddSingleton(Mock.Of<ILogger<LogFiles>>());
        this._context.ComponentFactories.AddStub<MUnique.OpenMU.Web.Shared.Components.Breadcrumb>();
    }

    /// <summary>
    /// Restores the culture and disposes the context.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        this._context.Dispose();
        Directory.Delete(this._directory, true);
        CultureInfo.CurrentUICulture = this._previousUiCulture;
        CultureInfo.CurrentCulture = this._previousCulture;
    }

    /// <summary>
    /// The newest file is selected and its lines are shown with their parsed parts, statistics and the download action.
    /// </summary>
    [Test]
    public void ShowsNewestFileWithParsedLinesAndStatistics()
    {
        var page = this.Render();

        Assert.Multiple(() =>
        {
            Assert.That(page.Find(".log-console-file").TextContent, Is.EqualTo("log20261130.txt"));
            Assert.That(page.Find(".log-entry-count").TextContent, Is.EqualTo("3 entries"));
            Assert.That(page.FindAll(".log-line"), Has.Count.EqualTo(4));
            Assert.That(page.Find(".log-line.log-error .log-level").TextContent, Is.EqualTo("ERR"));
            Assert.That(page.Find(".log-line.log-warning .log-source").TextContent, Is.EqualTo("GameServer"));
            Assert.That(page.Find(".log-line.log-info .log-time").TextContent, Is.EqualTo("11:50:00.000"));
            Assert.That(page.Find("a.log-download").GetAttribute("href"), Is.EqualTo("logs/log20261130.txt"));
            Assert.That(page.Find(".log-file.is-selected").TextContent, Does.Contain("log20261130.txt"));
            Assert.That(page.FindAll(".log-file"), Has.Count.EqualTo(2));
            Assert.That(page.FindAll(".log-count dd").Select(e => e.TextContent), Is.EqualTo(new[] { "1", "1", "1" }));
            Assert.That(page.Find(".log-live-indicator").TextContent.Trim(), Is.EqualTo("Live · 2 lines/min"));
            Assert.That(page.Find(".log-stream-toggle").TextContent.Trim(), Is.EqualTo("Pause stream"));
        });
    }

    /// <summary>
    /// The level filter and the search reduce the visible lines.
    /// </summary>
    [Test]
    public void FiltersByLevelAndSearch()
    {
        var page = this.Render();

        page.FindAll(".admin-tabs .nav-link").Single(b => b.TextContent == "Error").Click();
        Assert.That(page.FindAll(".log-line").Select(l => l.TextContent.Trim()), Has.Exactly(2).Items);
        Assert.That(page.Find(".log-entry-count").TextContent, Is.EqualTo("1 entries"));

        page.FindAll(".admin-tabs .nav-link").Single(b => b.TextContent == "All").Click();
        page.Find(".log-search input").Input("SLOW");
        Assert.That(page.FindAll(".log-line").Single().TextContent, Does.Contain("Slow tick"));
    }

    /// <summary>
    /// The stream can be paused and resumed, and another file can be selected.
    /// </summary>
    [Test]
    public void PausesStreamAndSelectsOtherFile()
    {
        var page = this.Render();

        page.Find(".log-stream-toggle").Click();
        Assert.Multiple(() =>
        {
            Assert.That(page.Find(".log-stream-toggle").TextContent.Trim(), Is.EqualTo("Resume stream"));
            Assert.That(page.Find(".log-live-indicator").TextContent.Trim(), Is.EqualTo("Paused"));
        });

        page.FindAll(".log-file").Single(f => f.TextContent.Contains("log20261129.txt", StringComparison.Ordinal)).Click();
        Assert.Multiple(() =>
        {
            Assert.That(page.Find(".log-console-file").TextContent, Is.EqualTo("log20261129.txt"));
            Assert.That(page.Find(".log-line .log-message").TextContent, Is.EqualTo("Old entry"));
            Assert.That(page.FindAll(".log-count dd").Select(e => e.TextContent), Is.EqualTo(new[] { "0", "0", "0" }));
        });
    }

    /// <summary>
    /// Without log files, a hint is shown instead of the console lines.
    /// </summary>
    [Test]
    public void ShowsHintWithoutFiles()
    {
        var page = this._context.Render<LogFiles>(parameters => parameters
            .Add(p => p.LogsDirectory, Path.Combine(this._directory, "missing"))
            .Add(p => p.TimeProvider, new ManualTimeProvider { UtcNow = Now.ToUniversalTime() }));

        Assert.That(page.Find(".log-console-body .log-empty").TextContent, Is.EqualTo("No log files found."));
    }

    private IRenderedComponent<LogFiles> Render()
    {
        return this._context.Render<LogFiles>(parameters => parameters
            .Add(p => p.LogsDirectory, this._directory)
            .Add(p => p.TimeProvider, new ManualTimeProvider { UtcNow = Now.ToUniversalTime() }));
    }
}
