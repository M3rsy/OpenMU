// <copyright file="GuildStatisticsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Guilds;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Services.Guilds;

/// <summary>
/// Tests for the <see cref="GuildStatistics"/> which provides the figures of the admin panel guild pages.
/// </summary>
[TestFixture]
public class GuildStatisticsTests
{
    /// <summary>
    /// The statistics count the guilds, alliances and the members of all guilds, and resolve the guild masters.
    /// </summary>
    [Test]
    public async Task LoadAsync_CountsGuildsAlliancesAndMembersAsync()
    {
        var persistence = new InMemoryPersistenceContextProvider();
        var alphaId = await GuildTestData.CreateGuildAsync(persistence, "Alpha").ConfigureAwait(false);
        var bravoId = await GuildTestData.CreateGuildAsync(persistence, "Bravo", allianceMasterId: alphaId).ConfigureAwait(false);
        await GuildTestData.CreateGuildAsync(persistence, "Charlie").ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(persistence, alphaId, "AlphaBoss", GuildPosition.GuildMaster).ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(persistence, alphaId, "AlphaOne", GuildPosition.NormalMember).ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(persistence, alphaId, "AlphaTwo", GuildPosition.NormalMember).ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(persistence, bravoId, "BravoBoss", GuildPosition.GuildMaster).ConfigureAwait(false);

        var statistics = await GuildStatistics.LoadAsync(persistence, CreateServerProvider()).ConfigureAwait(false);

        Assert.That(statistics.GuildCount, Is.EqualTo(3));
        Assert.That(statistics.AllianceCount, Is.EqualTo(1));
        Assert.That(statistics.MemberCount, Is.EqualTo(4));
        Assert.That(statistics.AverageMemberCount, Is.EqualTo(4.0 / 3).Within(0.001));
        Assert.That(statistics.GuildMasterNames[alphaId], Is.EqualTo("AlphaBoss"));
        Assert.That(statistics.GuildMasterNames[bravoId], Is.EqualTo("BravoBoss"));
    }

    /// <summary>
    /// Without guilds, the average is zero instead of a division by zero.
    /// </summary>
    [Test]
    public async Task LoadAsync_WithoutGuilds_ReturnsZeroAverageAsync()
    {
        var statistics = await GuildStatistics.LoadAsync(new InMemoryPersistenceContextProvider(), CreateServerProvider()).ConfigureAwait(false);

        Assert.That(statistics.GuildCount, Is.Zero);
        Assert.That(statistics.MemberCount, Is.Zero);
        Assert.That(statistics.AverageMemberCount, Is.Zero);
    }

    /// <summary>
    /// When no game server provides the castle siege, the castle owner is not available.
    /// </summary>
    [Test]
    public async Task LoadAsync_WithoutCastleSiege_HasNoCastleOwnerAsync()
    {
        var statistics = await GuildStatistics.LoadAsync(new InMemoryPersistenceContextProvider(), CreateServerProvider()).ConfigureAwait(false);

        Assert.That(statistics.IsCastleSiegeAvailable, Is.False);
        Assert.That(statistics.CastleOwnerGuildId, Is.Null);
    }

    /// <summary>
    /// Only the characters which are currently playing on one of the game servers are reported as online.
    /// </summary>
    [Test]
    public async Task GetOnlineCharacterNames_ReturnsPlayingCharactersAsync()
    {
        var persistence = new InMemoryPersistenceContextProvider();
        var gameContext = new Mock<IGameServerContext>();
        gameContext.SetupGet(c => c.LoggerFactory).Returns(NullLoggerFactory.Instance);
        gameContext.SetupGet(c => c.Configuration).Returns(new GameConfiguration());
        gameContext.SetupGet(c => c.PersistenceContextProvider).Returns(persistence);
        gameContext.SetupGet(c => c.PlugInManager).Returns(new PlugInManager(null, NullLoggerFactory.Instance, null, null));
        await using var player = new Player(gameContext.Object);
        gameContext.Setup(c => c.GetPlayerByCharacterName("Playing")).Returns(player);
        var server = new Mock<IManageableServer>();
        server.As<IGameServerContextProvider>().SetupGet(s => s.Context).Returns(gameContext.Object);

        var online = GuildStatistics.GetOnlineCharacterNames(CreateServerProvider(server.Object), ["Playing", "Sleeping"]);

        Assert.That(online, Is.EquivalentTo(new[] { "Playing" }));
    }

    /// <summary>
    /// Without game servers, nobody is online.
    /// </summary>
    [Test]
    public void GetOnlineCharacterNames_WithoutGameServers_ReturnsEmpty()
    {
        var online = GuildStatistics.GetOnlineCharacterNames(CreateServerProvider(), ["Playing"]);

        Assert.That(online, Is.Empty);
    }

    private static IServerProvider CreateServerProvider(params IManageableServer[] servers)
    {
        var provider = new Mock<IServerProvider>();
        provider.SetupGet(p => p.Servers).Returns(servers.ToList());
        return provider.Object;
    }
}
