// <copyright file="CastleSiegeManagementService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Globalization;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.CastleSiege;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Provides the administration panel with safe access to in-process Castle Siege game servers.
/// </summary>
/// <remarks>
/// Runtime Castle Siege state is not transported over the public administration API. Therefore this service
/// intentionally only exposes game servers that provide their local <see cref="IGameServerContext"/>.
/// </remarks>
public sealed class CastleSiegeManagementService
{
    private readonly IServerProvider _serverProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="CastleSiegeManagementService"/> class.
    /// </summary>
    /// <param name="serverProvider">The provider of manageable servers.</param>
    public CastleSiegeManagementService(IServerProvider serverProvider)
    {
        this._serverProvider = serverProvider;
        this.AvailableGameServers = serverProvider.Servers
            .OfType<IGameServer>()
            .Where(server => server is IGameServerContextProvider)
            .OrderBy(server => server.Id)
            .Select(server => new CastleSiegeManagementGameServer(server.Id, server.Description))
            .ToList();
    }

    /// <summary>
    /// Gets the game servers which can provide direct Castle Siege runtime access.
    /// </summary>
    /// <returns>The available game servers.</returns>
    public IReadOnlyList<CastleSiegeManagementGameServer> AvailableGameServers { get; }

    /// <summary>
    /// Gets the current Castle Siege snapshot for a game server.
    /// </summary>
    /// <param name="gameServerId">The game-server identifier.</param>
    /// <returns>The status result.</returns>
    public async ValueTask<CastleSiegeManagementSnapshotResult> GetSnapshotAsync(int gameServerId)
    {
        var (administration, context, error) = this.Resolve(gameServerId);
        if (administration is null || context is null)
        {
            return new(null, error);
        }

        var snapshot = await administration.GetSnapshotAsync(context).ConfigureAwait(false);
        return snapshot is null
            ? new(null, CastleSiegeAdministrationError.NotInitialized)
            : new(snapshot, CastleSiegeAdministrationError.None);
    }

    /// <summary>
    /// Requests a Castle Siege state transition.
    /// </summary>
    /// <param name="gameServerId">The game-server identifier.</param>
    /// <param name="state">The requested state.</param>
    /// <returns>The operation result.</returns>
    public ValueTask<CastleSiegeAdministrationResult> ForceStateAsync(int gameServerId, CastleSiegeState state)
    {
        var (administration, context, error) = this.Resolve(gameServerId);
        return ValueTask.FromResult(administration is null || context is null
            ? CastleSiegeAdministrationResult.Failed(error)
            : administration.ForceState(context, state));
    }

    /// <summary>
    /// Assigns the castle to a guild.
    /// </summary>
    /// <param name="gameServerId">The game-server identifier.</param>
    /// <param name="guildName">The guild name.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public ValueTask<CastleSiegeAdministrationResult> SetOwnerAsync(int gameServerId, string guildName)
    {
        var (administration, context, error) = this.Resolve(gameServerId);
        return administration is null || context is null
            ? ValueTask.FromResult(CastleSiegeAdministrationResult.Failed(error))
            : administration.SetOwnerAsync(context, guildName);
    }

    /// <summary>
    /// Clears registrations and resets the current Castle Siege cycle.
    /// </summary>
    /// <param name="gameServerId">The game-server identifier.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public ValueTask<CastleSiegeAdministrationResult> ResetCycleAsync(int gameServerId)
    {
        var (administration, context, error) = this.Resolve(gameServerId);
        return administration is null || context is null
            ? ValueTask.FromResult(CastleSiegeAdministrationResult.Failed(error))
            : administration.ResetCycleAsync(context);
    }

    /// <summary>
    /// Updates the Castle Siege tax rates.
    /// </summary>
    /// <param name="gameServerId">The game-server identifier.</param>
    /// <param name="chaosTax">The Chaos Machine tax percentage.</param>
    /// <param name="storeTax">The personal-store tax percentage.</param>
    /// <param name="huntTax">The Land of Trials entrance fee.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public ValueTask<CastleSiegeAdministrationResult> SetTaxesAsync(
        int gameServerId,
        byte chaosTax,
        byte storeTax,
        int huntTax)
    {
        var (administration, context, error) = this.Resolve(gameServerId);
        return administration is null || context is null
            ? ValueTask.FromResult(CastleSiegeAdministrationResult.Failed(error))
            : administration.SetTaxesAsync(context, chaosTax, storeTax, huntTax);
    }

    /// <summary>
    /// Clears the accumulated Castle Siege tribute.
    /// </summary>
    /// <param name="gameServerId">The game-server identifier.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public ValueTask<CastleSiegeAdministrationResult> ClearTributeAsync(int gameServerId)
    {
        var (administration, context, error) = this.Resolve(gameServerId);
        return administration is null || context is null
            ? ValueTask.FromResult(CastleSiegeAdministrationResult.Failed(error))
            : administration.ClearTributeAsync(context);
    }

    /// <summary>
    /// Removes one Castle Siege guild registration.
    /// </summary>
    /// <param name="gameServerId">The game-server identifier.</param>
    /// <param name="guildId">The persistent guild identifier.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public ValueTask<CastleSiegeAdministrationResult> RemoveRegistrationAsync(int gameServerId, Guid guildId)
    {
        var (administration, context, error) = this.Resolve(gameServerId);
        return administration is null || context is null
            ? ValueTask.FromResult(CastleSiegeAdministrationResult.Failed(error))
            : administration.RemoveRegistrationAsync(context, guildId);
    }

    /// <summary>
    /// Gets the Castle Siege configuration of a game server for display, e.g. the siege map and the weekly schedule.
    /// </summary>
    /// <param name="gameServerId">The game-server identifier.</param>
    /// <returns>The configuration; or <see langword="null"/>, if the game server or its Castle Siege configuration isn't available.</returns>
    public CastleSiegeConfigurationInfo? GetConfiguration(int gameServerId)
    {
        var (_, context, _) = this.Resolve(gameServerId);
        if (context?.Configuration.CastleSiegeConfiguration is not { } configuration)
        {
            return null;
        }

        return new CastleSiegeConfigurationInfo(
            configuration.CastleSiegeMapDefinition?.Name.GetTranslation(CultureInfo.CurrentUICulture),
            context.ServerTimeZone,
            configuration.StateSchedule.ToList());
    }

    /// <summary>
    /// Gets display details of guilds, like the guild master, the alliance and the logo.
    /// </summary>
    /// <param name="gameServerId">The game-server identifier.</param>
    /// <param name="guildIds">The persistent guild identifiers.</param>
    /// <returns>The details by guild identifier. Unknown guilds are omitted.</returns>
    public async ValueTask<IReadOnlyDictionary<Guid, CastleSiegeGuildDetails>> GetGuildDetailsAsync(int gameServerId, IReadOnlyCollection<Guid> guildIds)
    {
        var (_, context, _) = this.Resolve(gameServerId);
        if (context is null || guildIds.Count == 0)
        {
            return new Dictionary<Guid, CastleSiegeGuildDetails>();
        }

        using var guildContext = context.PersistenceContextProvider.CreateNewGuildContext();
        var masterNames = await guildContext.GetGuildMasterNamesAsync().ConfigureAwait(false);
        var guilds = new List<DataModel.Entities.Guild>();
        foreach (var guildId in guildIds.Distinct())
        {
            if (await guildContext.GetByIdAsync<DataModel.Entities.Guild>(guildId).ConfigureAwait(false) is { } guild)
            {
                guilds.Add(guild);
            }
        }

        var allianceMasterIds = await guildContext
            .GetAllianceMasterIdsAsync(guilds.Where(guild => guild.AllianceGuild is null).Select(guild => guild.Id).ToList())
            .ConfigureAwait(false);
        return guilds.ToDictionary(
            guild => guild.Id,
            guild =>
            {
                var alliance = guild.AllianceGuild as DataModel.Entities.Guild
                               ?? (allianceMasterIds.Contains(guild.Id) ? guild : null);
                return new CastleSiegeGuildDetails(
                    guild.Id,
                    guild.Name,
                    masterNames.GetValueOrDefault(guild.Id),
                    alliance?.Id,
                    alliance?.Name,
                    guild.Logo);
            });
    }

    private (CastleSiegeAdministration? Administration, IGameServerContext? Context, CastleSiegeAdministrationError Error) Resolve(int gameServerId)
    {
        var server = this._serverProvider.Servers
            .OfType<IGameServer>()
            .FirstOrDefault(candidate => candidate.Id == gameServerId);
        if (server is null)
        {
            return (null, null, CastleSiegeAdministrationError.GameServerUnavailable);
        }

        if (server is not IGameServerContextProvider contextProvider)
        {
            return (null, null, CastleSiegeAdministrationError.AllInOneDeploymentRequired);
        }

        var plugIn = contextProvider.Context.PlugInManager
            .GetActivePlugInsOf<IPeriodicTaskPlugIn>()
            .OfType<CastleSiegePlugIn>()
            .FirstOrDefault();
        return plugIn is null
            ? (null, contextProvider.Context, CastleSiegeAdministrationError.PlugInInactive)
            : (new CastleSiegeAdministration(plugIn), contextProvider.Context, CastleSiegeAdministrationError.None);
    }

    /// <summary>
    /// The Castle Siege configuration of a game server, for display.
    /// </summary>
    /// <param name="MapName">The name of the map on which the siege takes place.</param>
    /// <param name="ServerTimeZone">The server time zone in which the schedule is interpreted.</param>
    /// <param name="Schedule">The configured weekly state schedule.</param>
    public sealed record CastleSiegeConfigurationInfo(
        string? MapName,
        TimeZoneInfo ServerTimeZone,
        IReadOnlyList<CastleSiegeStateScheduleEntry> Schedule);

    /// <summary>
    /// Display details of a guild which takes part in the Castle Siege.
    /// </summary>
    /// <param name="GuildId">The persistent guild identifier.</param>
    /// <param name="GuildName">The guild name.</param>
    /// <param name="MasterName">The name of the guild master, if known.</param>
    /// <param name="AllianceGuildId">The identifier of the alliance master guild, if the guild belongs to an alliance.</param>
    /// <param name="AllianceName">The name of the alliance master guild, if the guild belongs to an alliance.</param>
    /// <param name="Logo">The guild logo.</param>
    public sealed record CastleSiegeGuildDetails(
        Guid GuildId,
        string? GuildName,
        string? MasterName,
        Guid? AllianceGuildId,
        string? AllianceName,
        byte[]? Logo);
}
