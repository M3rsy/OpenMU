// <copyright file="GuildPagesTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Guilds;

using System.Threading;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Models;
using MUnique.OpenMU.Web.Shared.Services;

using GuildPage = MUnique.OpenMU.Web.AdminPanel.Pages.Guild;

/// <summary>
/// Tests for the <see cref="Guilds"/>, <see cref="GuildPage"/> and <see cref="Alliance"/> pages.
/// </summary>
[TestFixture]
public class GuildPagesTests
{
    private InMemoryPersistenceContextProvider _persistence = null!;

    private Mock<IServerProvider> _serverProvider = null!;

    private Guid _alphaId;

    private Guid _bravoId;

    /// <summary>
    /// Sets up the guild data: "Alpha" heads an alliance with "Bravo".
    /// </summary>
    /// <returns>The task.</returns>
    [SetUp]
    public async Task SetupAsync()
    {
        this._persistence = new InMemoryPersistenceContextProvider();
        this._alphaId = await GuildTestData.CreateGuildAsync(this._persistence, "Alpha", score: 1500).ConfigureAwait(false);
        this._bravoId = await GuildTestData.CreateGuildAsync(this._persistence, "Bravo", allianceMasterId: this._alphaId).ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(this._persistence, this._alphaId, "AlphaBoss", GuildPosition.GuildMaster, 400, "bossaccount").ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(this._persistence, this._alphaId, "AlphaAssist", GuildPosition.AssistantMaster, 350, "assistaccount").ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(this._persistence, this._alphaId, "AlphaOne", GuildPosition.NormalMember, 100, "oneaccount").ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(this._persistence, this._bravoId, "BravoBoss", GuildPosition.GuildMaster, 300).ConfigureAwait(false);
        this._serverProvider = new Mock<IServerProvider>();
        this._serverProvider.SetupGet(p => p.Servers).Returns(new List<IManageableServer>());
    }

    /// <summary>
    /// The guild list shows the counts in the header and statistic strip, and the master and member count in each row.
    /// </summary>
    [Test]
    public void GuildsPage_ShowsStatisticsAndRows()
    {
        using var context = this.CreateContext();

        var page = context.Render<Guilds>();

        page.WaitForAssertion(() =>
        {
            Assert.That(page.Find(".guilds-count").TextContent, Is.EqualTo(string.Format(Resources.GuildsRegisteredCount, "2", "1")));
            var values = page.FindAll(".admin-stats .statistic-value").Select(v => v.TextContent.Trim()).ToList();
            Assert.That(values, Is.EqualTo(new[] { "2", "4", 2.0.ToString("N1") }), "Guilds, members, average members; no castle owner tile without castle siege.");
            var rows = page.FindAll("tbody tr");
            Assert.That(rows, Has.Count.EqualTo(2));
            Assert.That(rows[0].QuerySelector(".guilds-name .admin-subtle")!.TextContent, Is.EqualTo(string.Format(Resources.GuildsMasterAndMemberCount, "AlphaBoss", 3)));
            Assert.That(rows[0].QuerySelector("svg")!.GetAttribute("width"), Is.EqualTo("40"));
            Assert.That(rows[1].QuerySelectorAll("a").Select(a => a.GetAttribute("href")), Has.Some.EqualTo($"alliance/{this._alphaId}"));
            Assert.That(rows[1].QuerySelectorAll("a").Select(a => a.GetAttribute("href")), Has.Some.EqualTo($"guild/{this._bravoId}"));
            Assert.That(page.FindAll(".guilds-search"), Is.Not.Empty);
        });
    }

    /// <summary>
    /// The guild detail page shows the facts, the role badges, the online state of the members and keeps the character links.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task GuildPage_ShowsFactsRolesAndOnlineStateAsync()
    {
        var gameContext = new Mock<IGameServerContext>();
        gameContext.SetupGet(c => c.LoggerFactory).Returns(NullLoggerFactory.Instance);
        gameContext.SetupGet(c => c.Configuration).Returns(new GameConfiguration());
        gameContext.SetupGet(c => c.PersistenceContextProvider).Returns(this._persistence);
        gameContext.SetupGet(c => c.PlugInManager).Returns(new PlugInManager(null, NullLoggerFactory.Instance, null, null));
        await using var player = new Player(gameContext.Object);
        gameContext.Setup(c => c.GetPlayerByCharacterName("AlphaOne")).Returns(player);
        var server = new Mock<IManageableServer>();
        server.As<IGameServerContextProvider>().SetupGet(s => s.Context).Returns(gameContext.Object);
        this._serverProvider.SetupGet(p => p.Servers).Returns(new List<IManageableServer> { server.Object });
        using var context = this.CreateContext();

        var page = context.Render<GuildPage>(parameters => parameters.Add(p => p.GuildId, this._alphaId));

        page.WaitForAssertion(() =>
        {
            Assert.That(page.Find("h1").TextContent, Is.EqualTo("Alpha"));
            Assert.That(page.Find(".guild-subtitle").TextContent, Does.Contain(string.Format(Resources.GuildsMaster, "AlphaBoss")));
            Assert.That(page.Find(".guild-subtitle").TextContent, Does.Contain(Resources.GuildsAllianceMaster));
            Assert.That(page.Find(".guild-score").TextContent, Is.EqualTo(1500.ToString("N0")));
            Assert.That(page.Find(".guild-member-count").TextContent, Is.EqualTo("3"));
            Assert.That(page.Find(".guild-online-count").TextContent, Is.EqualTo("1"));
            Assert.That(page.FindAll(".guild-castle-owner"), Is.Empty);

            var rows = page.FindAll("tbody tr");
            Assert.That(rows, Has.Count.EqualTo(3));
            Assert.That(rows[0].TextContent, Does.Contain("AlphaBoss"));
            Assert.That(rows[0].QuerySelector(".admin-badge-warning")!.TextContent, Is.EqualTo(GuildPosition.GuildMaster.GetEnumCaption()));
            Assert.That(rows[0].QuerySelector("a")!.GetAttribute("href"), Does.StartWith("edit-account/"));
            Assert.That(rows[0].TextContent, Does.Contain("bossaccount"));
            Assert.That(rows[1].QuerySelector(".admin-badge-info")!.TextContent, Is.EqualTo(GuildPosition.AssistantMaster.GetEnumCaption()));

            var onlineRow = rows.Single(r => r.TextContent.Contains("AlphaOne", StringComparison.Ordinal));
            Assert.That(onlineRow.QuerySelector(".admin-avatar")!.ClassList, Does.Contain("guild-avatar-online"));
            Assert.That(onlineRow.QuerySelector(".admin-badge-ok")!.TextContent, Is.EqualTo(Resources.GuildsOnline));
            Assert.That(rows[0].QuerySelector(".admin-badge-ok"), Is.Null);
            Assert.That(rows[0].TextContent, Does.Contain(Resources.GuildsOffline));
        });
    }

    /// <summary>
    /// A member guild of an alliance links to the alliance of its master.
    /// </summary>
    [Test]
    public void GuildPage_MemberGuildLinksToAlliance()
    {
        using var context = this.CreateContext();

        var page = context.Render<GuildPage>(parameters => parameters.Add(p => p.GuildId, this._bravoId));

        page.WaitForAssertion(() =>
        {
            Assert.That(page.Find(".guild-subtitle").TextContent, Does.Contain(Resources.GuildsAllianceWith));
            Assert.That(page.Find(".guild-subtitle a").GetAttribute("href"), Is.EqualTo($"alliance/{this._alphaId}"));
        });
    }

    /// <summary>
    /// The alliance page lists its guilds and marks the alliance master.
    /// </summary>
    [Test]
    public void AlliancePage_ListsGuildsAndMarksMaster()
    {
        using var context = this.CreateContext();

        var page = context.Render<Alliance>(parameters => parameters.Add(p => p.GuildId, this._bravoId));

        page.WaitForAssertion(() =>
        {
            var rows = page.FindAll("tbody tr");
            Assert.That(rows, Has.Count.EqualTo(2));
            var masterRow = rows.Single(r => r.TextContent.Contains("Alpha", StringComparison.Ordinal));
            Assert.That(masterRow.QuerySelector(".admin-badge-info")!.TextContent, Is.EqualTo(Resources.GuildsAllianceMaster));
        });
    }

    private BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.AddAuthorization().SetAuthorized("user");

        var configurationSource = new Mock<IDataSource<GameConfiguration>>();
        configurationSource.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new GameConfiguration());
        var enricher = new CharacterGuildMemberEnricher(this._persistence, configurationSource.Object, NullLogger<CharacterGuildMemberEnricher>.Instance);
        var guildService = new GuildService(this._persistence, enricher, NullLogger<GuildService>.Instance);
        context.Services.AddSingleton<IGuildService>(guildService);
        context.Services.AddSingleton<IDataService<GuildListItem>>(guildService);
        context.Services.AddSingleton<IPersistenceContextProvider>(this._persistence);
        context.Services.AddSingleton(this._serverProvider.Object);
        context.Services.AddSingleton<LoadingOverlayService>();
        context.Services.AddSingleton<NavigationHistory>();
        context.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        return context;
    }
}
