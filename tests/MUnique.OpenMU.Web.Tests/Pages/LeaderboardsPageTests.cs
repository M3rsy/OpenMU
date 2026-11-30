// <copyright file="LeaderboardsPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.Globalization;
using System.Threading;
using Bunit;
using Bunit.Extensions.WaitForHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// Tests for the <see cref="Leaderboards"/> page.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LeaderboardsPageTests
{
    private readonly Queue<TaskCompletionSource<IReadOnlyList<MiniGameRankingSummary>>> _pendingLoads = new();

    private BunitContext _context = null!;

    private CultureInfo _previousUiCulture = null!;

    /// <summary>
    /// Sets up the test context with a Blood Castle which saves its ranking, and a player context
    /// whose leaderboard queries only complete when the test completes them.
    /// </summary>
    [SetUp]
    public void Setup()
    {
        this._previousUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        this._pendingLoads.Clear();

        var gameConfiguration = new Persistence.BasicModel.GameConfiguration();
        gameConfiguration.MiniGameDefinitions.Add(new Persistence.BasicModel.MiniGameDefinition
        {
            Id = Guid.NewGuid(),
            Type = MiniGameType.BloodCastle,
            SaveRankingStatistics = true,
        });
        var gameConfigurationSource = new Mock<IDataSource<GameConfiguration>>();
        gameConfigurationSource
            .Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(gameConfiguration);

        var playerContext = new Mock<IPlayerContext>();
        playerContext
            .Setup(c => c.GetMiniGameLeaderboardAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<DateTime?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                var load = new TaskCompletionSource<IReadOnlyList<MiniGameRankingSummary>>(TaskCreationOptions.RunContinuationsAsynchronously);
                this._pendingLoads.Enqueue(load);
                return new ValueTask<IReadOnlyList<MiniGameRankingSummary>>(load.Task);
            });
        playerContext
            .Setup(c => c.GetCharacterRankingAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Range(1, 4).Select(i => new CharacterSummary($"Hero{i}", "Soul Master", 400 - i, 100 - i, 5 - i)).ToList());

        var guildId = Guid.NewGuid();
        var guildContext = new Mock<IGuildServerContext>();
        guildContext
            .Setup(c => c.GetGuildMembershipAsync(It.IsAny<string>()))
            .Returns((string name) => ValueTask.FromResult(name is "P1" or "Hero1" ? new GuildMembership(Guid.NewGuid(), guildId, GuildPosition.NormalMember, null) : null));
        guildContext
            .Setup(c => c.GetPersistentGuildNamesAsync(It.IsAny<IReadOnlyCollection<Guid>>()))
            .ReturnsAsync(new Dictionary<Guid, string> { [guildId] = "Heroes" });

        var persistenceContextProvider = new Mock<IPersistenceContextProvider>();
        persistenceContextProvider.Setup(p => p.CreateNewPlayerContext(It.IsAny<GameConfiguration>())).Returns(playerContext.Object);
        persistenceContextProvider.Setup(p => p.CreateNewGuildContext()).Returns(guildContext.Object);

        this._context = new BunitContext();
        this._context.Services.AddSingleton(new MiniGameReadOperations(persistenceContextProvider.Object, gameConfigurationSource.Object));
        this._context.Services.AddSingleton(Mock.Of<IToastService>());
        this._context.Services.AddSingleton(Mock.Of<ILogger<Leaderboards>>());
        this._context.ComponentFactories.AddStub<MUnique.OpenMU.Web.Shared.Components.Breadcrumb>();
    }

    /// <summary>
    /// Restores the culture and disposes the test context.
    /// </summary>
    [TearDown]
    public void Teardown()
    {
        this._context.Dispose();
        CultureInfo.CurrentUICulture = this._previousUiCulture;
    }

    /// <summary>
    /// When the period is changed twice, and the load of the first change completes after the load
    /// of the second one, the leaderboard of the current selection stays shown.
    /// </summary>
    [Test]
    public void LateResultOfPreviousSelectionDoesNotOverwriteCurrentOne()
    {
        var cut = this._context.Render<Leaderboards>();
        this.CompleteNextLoad("Initial");
        cut.WaitForState(() => cut.Markup.Contains("Initial", StringComparison.Ordinal));

        cut.Find("select").Change(nameof(Leaderboards.LeaderboardPeriod.Last30Days));
        cut.Find("select").Change(nameof(Leaderboards.LeaderboardPeriod.Last7Days));
        Assert.That(this._pendingLoads, Has.Count.EqualTo(2));
        var previousLoad = this._pendingLoads.Dequeue();
        this.CompleteNextLoad("Current");
        cut.WaitForState(() => cut.Markup.Contains("Current", StringComparison.Ordinal));

        previousLoad.SetResult([new MiniGameRankingSummary(Guid.NewGuid(), "Previous", null, 10, 10, 1)]);

        // The ignored result causes no render, so give it some time to show up wrongly.
        Assert.Throws<WaitForFailedException>(() => cut.WaitForState(() => cut.Markup.Contains("Previous", StringComparison.Ordinal), TimeSpan.FromMilliseconds(500)));
        Assert.That(cut.Instance.Entries.Select(e => e.CharacterName), Is.EqualTo(new[] { "Current" }));
        Assert.That(cut.Markup, Does.Contain("Current"));
    }

    /// <summary>
    /// A Chinese admin interface shows the localized mini game name in the leaderboard tab.
    /// </summary>
    [Test]
    public void MiniGameTabUsesCurrentUiCulture()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");

        var cut = this._context.Render<Leaderboards>();
        this.CompleteNextLoad("Player");
        cut.WaitForState(() => cut.Markup.Contains("Player", StringComparison.Ordinal));

        Assert.That(cut.Find(".admin-tabs .nav-link").TextContent.Trim(), Is.EqualTo("血色城堡"));
    }

    /// <summary>
    /// The best three characters stand on the podium, with the first place marked and the guild of a character,
    /// and the other characters are listed in the table, which can be exported.
    /// </summary>
    [Test]
    public void PodiumShowsTheBestThreeAndTheTableTheOthers()
    {
        var cut = this._context.Render<Leaderboards>();
        this.CompleteNextLoad("P1", "P2", "P3", "P4", "P5");
        cut.WaitForState(() => cut.FindAll(".leaderboard-podium-place").Count == 3);

        var places = cut.FindAll(".leaderboard-podium-place");
        Assert.That(places[0].ClassList, Does.Contain("leaderboard-podium-place-1"));
        Assert.That(places[0].QuerySelector(".leaderboard-podium-name")!.TextContent, Is.EqualTo("P1"));
        Assert.That(places[0].QuerySelector(".leaderboard-podium-details")!.TextContent, Is.EqualTo("Heroes"));
        Assert.That(places[0].QuerySelector(".leaderboard-podium-values")!.TextContent, Does.Contain("Total score").And.Contain("500"));
        Assert.That(places[1].QuerySelector(".leaderboard-podium-details"), Is.Null);
        Assert.That(cut.FindAll(".leaderboards-card tbody tr").Select(row => row.QuerySelector(".leaderboards-rank")!.TextContent), Is.EqualTo(new[] { "4", "5" }));
        Assert.That(cut.Find(".leaderboards-card .card-header").TextContent, Is.EqualTo("Rankings 4 – 5"));
        Assert.That(cut.Find("a.leaderboards-export").GetAttribute("href"), Is.EqualTo("admin/leaderboards/export?type=BloodCastle"));
        Assert.That(cut.Find("select").GetAttribute("aria-label"), Is.EqualTo("Period"));
    }

    /// <summary>
    /// A leaderboard without results shows the empty state, and nothing can be exported.
    /// </summary>
    [Test]
    public void EmptyLeaderboardShowsEmptyState()
    {
        var cut = this._context.Render<Leaderboards>();
        Assert.That(this._pendingLoads, Is.Not.Empty);
        this._pendingLoads.Dequeue().SetResult([]);
        cut.WaitForState(() => !cut.Instance.IsLoading);

        Assert.That(cut.Find(".leaderboards-empty").TextContent, Does.Contain("No finished games yet."));
        Assert.That(cut.FindAll(".leaderboard-podium"), Is.Empty);
        Assert.That(cut.Find("button.leaderboards-export").HasAttribute("disabled"), Is.True);
    }

    /// <summary>
    /// The characters can be ranked by their level, which has no period, and its export has its own category.
    /// </summary>
    [Test]
    public void CharactersTabShowsRankingByLevel()
    {
        var cut = this._context.Render<Leaderboards>();
        this.CompleteNextLoad("Player");
        cut.WaitForState(() => cut.Markup.Contains("Player", StringComparison.Ordinal));

        cut.Find("#tab-characters").Click();
        cut.WaitForState(() => cut.FindAll(".leaderboard-podium-place").Count == 3);

        Assert.That(cut.Find("#tab-characters").GetAttribute("aria-selected"), Is.EqualTo("true"));
        Assert.That(cut.Find(".leaderboard-podium-place-1 .leaderboard-podium-details").TextContent, Is.EqualTo("Soul Master · Heroes"));
        Assert.That(cut.Find(".leaderboard-podium-place-1 .leaderboard-podium-values").TextContent, Does.Contain("Resets").And.Contain("399"));
        Assert.That(cut.FindAll(".leaderboards-card tbody tr").Select(row => row.QuerySelector(".leaderboards-rank")!.TextContent), Is.EqualTo(new[] { "4" }));
        Assert.That(cut.FindAll("select"), Is.Empty);
        Assert.That(cut.Find("a.leaderboards-export").GetAttribute("href"), Is.EqualTo("admin/leaderboards/export?category=characters"));
    }

    private void CompleteNextLoad(params string[] characterNames)
    {
        Assert.That(this._pendingLoads, Is.Not.Empty);
        this._pendingLoads.Dequeue().SetResult(characterNames
            .Select((name, index) => new MiniGameRankingSummary(Guid.NewGuid(), name, null, 100 * (characterNames.Length - index), 50, 2))
            .ToList());
    }
}
