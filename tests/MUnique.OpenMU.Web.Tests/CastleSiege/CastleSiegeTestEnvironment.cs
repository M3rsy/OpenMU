// <copyright file="CastleSiegeTestEnvironment.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.CastleSiege;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.CastleSiege;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>
/// An in-process game server with an initialized Castle Siege event for admin panel tests.
/// </summary>
internal sealed class CastleSiegeTestEnvironment : IAsyncDisposable
{
    /// <summary>
    /// The game server identifier used by the environment.
    /// </summary>
    public const int ServerId = 4;

    private readonly ILoggerFactory _loggers;

    private CastleSiegeTestEnvironment(
        InMemoryPersistenceContextProvider persistence,
        GameServerContext game,
        CastleSiegePlugIn plugIn,
        CastleSiegeManagementService management,
        ILoggerFactory loggers)
    {
        this.Persistence = persistence;
        this.Game = game;
        this.PlugIn = plugIn;
        this.Management = management;
        this._loggers = loggers;
    }

    /// <summary>
    /// Gets the persistence.
    /// </summary>
    public InMemoryPersistenceContextProvider Persistence { get; }

    /// <summary>
    /// Gets the game server context.
    /// </summary>
    public GameServerContext Game { get; }

    /// <summary>
    /// Gets the castle siege plug-in.
    /// </summary>
    public CastleSiegePlugIn PlugIn { get; }

    /// <summary>
    /// Gets the management service.
    /// </summary>
    public CastleSiegeManagementService Management { get; }

    /// <summary>
    /// Gets the initialized castle siege context.
    /// </summary>
    public CastleSiegeContext Context => this.PlugIn.GetContext(this.Game)!;

    /// <summary>
    /// Creates an environment whose schedule starts the registration yesterday, the battle in two days and ends after it.
    /// </summary>
    /// <param name="persistence">The persistence, which may already contain guilds.</param>
    /// <param name="mapName">The name of the configured siege map.</param>
    /// <returns>The created environment.</returns>
    public static async Task<CastleSiegeTestEnvironment> CreateAsync(InMemoryPersistenceContextProvider persistence, string? mapName = null)
    {
        GameConfiguration configuration;
        var calendarDay = DateTime.UtcNow.Date;
        using (var storage = persistence.CreateNewContext())
        {
            configuration = storage.CreateNew<GameConfiguration>();
            var siege = storage.CreateNew<CastleSiegeConfiguration>();
            siege.Enabled = true;
            configuration.CastleSiegeConfiguration = siege;
            if (mapName is not null)
            {
                var map = storage.CreateNew<GameMapDefinition>();
                map.Name = mapName;
                siege.CastleSiegeMapDefinition = map;
            }

            AddEntry(storage, siege, CastleSiegeState.RegisterGuild, calendarDay.AddDays(-1).DayOfWeek, 0);
            AddEntry(storage, siege, CastleSiegeState.Start, calendarDay.AddDays(2).DayOfWeek, 20);
            AddEntry(storage, siege, CastleSiegeState.End, calendarDay.AddDays(2).DayOfWeek, 22);
            await storage.SaveChangesAsync().ConfigureAwait(false);
        }

        var loggers = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Warning));
        var plugIn = new CastleSiegePlugIn();
        var plugIns = new PlugInManager(null, loggers, null, null);
        plugIns.RegisterPlugInAtPlugInPoint<IPeriodicTaskPlugIn>(plugIn);
        var guildServer = new Mock<IGuildServer>();
        guildServer
            .Setup(g => g.GetPersistentGuildNamesAsync(It.IsAny<IReadOnlyCollection<Guid>>()))
            .Returns<IReadOnlyCollection<Guid>>(async ids =>
            {
                using var guildContext = persistence.CreateNewGuildContext();
                return await guildContext.GetPersistentGuildNamesAsync(ids).ConfigureAwait(false);
            });
        var initializer = new MapInitializer(configuration, NullLogger<MapInitializer>.Instance, NullDropGenerator.Instance, null);
        var game = new GameServerContext(
            new MUnique.OpenMU.Persistence.BasicModel.GameServerDefinition { ServerID = ServerId, GameConfiguration = configuration, ServerConfiguration = new MUnique.OpenMU.Persistence.BasicModel.GameServerConfiguration() },
            guildServer.Object,
            Mock.Of<IEventPublisher>(),
            Mock.Of<ILoginServer>(),
            Mock.Of<IFriendServer>(),
            persistence,
            initializer,
            loggers,
            plugIns,
            NullDropGenerator.Instance,
            new ConfigurationChangeMediator())
        {
            ServerTimeZone = TimeZoneInfo.Utc,
        };
        game.StopPeriodicTasks();
        await plugIn.ExecuteTaskAsync(game).ConfigureAwait(false);
        var server = new Mock<IGameServer>();
        server.As<IGameServerContextProvider>().SetupGet(s => s.Context).Returns(game);
        server.SetupGet(s => s.Id).Returns(ServerId);
        server.SetupGet(s => s.Description).Returns("Test server");
        server.SetupGet(s => s.Type).Returns(ServerType.GameServer);
        var provider = new Mock<IServerProvider>();
        provider.SetupGet(p => p.Servers).Returns(new List<IManageableServer> { server.Object });
        return new CastleSiegeTestEnvironment(persistence, game, plugIn, new CastleSiegeManagementService(provider.Object), loggers);
    }

    /// <summary>
    /// Registers a guild for the siege in the runtime state.
    /// </summary>
    /// <param name="guildId">The guild identifier.</param>
    /// <param name="guildName">The guild name.</param>
    /// <param name="marks">The registered marks.</param>
    /// <param name="order">The registration order.</param>
    public void Register(Guid guildId, string guildName, int marks, int order)
    {
        this.Context.RegisteredGuilds[guildId] = new CastleSiegeGuildRegistration
        {
            Id = Guid.NewGuid(),
            GuildId = guildId,
            GuildName = guildName,
            Marks = marks,
            RegistrationOrder = order,
        };
    }

    /// <summary>
    /// Sets the owner of the castle in the runtime state.
    /// </summary>
    /// <param name="guildId">The owner guild identifier.</param>
    public void SetOwner(Guid guildId)
    {
        this.Context.SiegeData.OwnerGuildId = guildId;
        this.Context.SiegeData.IsOccupied = true;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await this.Game.DisposeAsync().ConfigureAwait(false);
        this._loggers.Dispose();
    }

    private static void AddEntry(MUnique.OpenMU.Persistence.IContext storage, CastleSiegeConfiguration siege, CastleSiegeState state, DayOfWeek day, byte hour)
    {
        var entry = storage.CreateNew<CastleSiegeStateScheduleEntry>();
        entry.State = state;
        entry.DayOfWeek = day;
        entry.Hour = hour;
        siege.StateSchedule.Add(entry);
    }
}
