// <copyright file="GuildStatistics.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services.Guilds;

using System.Threading;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;

/// <summary>
/// The figures and the runtime state which are shown on the guild pages of the admin panel.
/// The figures are read from the persisted guild data; the castle owner and the online state
/// of members come from the game servers which run in the same process (all-in-one deployment).
/// It lives in its own namespace, so that it doesn't clash with <see cref="Persistence.GuildStatistics"/>.
/// </summary>
public sealed class GuildStatistics
{
    private const int PageSize = 500;

    /// <summary>
    /// Gets the number of guilds.
    /// </summary>
    public int GuildCount { get; init; }

    /// <summary>
    /// Gets the number of alliances.
    /// </summary>
    public int AllianceCount { get; init; }

    /// <summary>
    /// Gets the number of members of all guilds.
    /// </summary>
    public int MemberCount { get; init; }

    /// <summary>
    /// Gets the average number of members per guild.
    /// </summary>
    public double AverageMemberCount => this.GuildCount == 0 ? 0 : (double)this.MemberCount / this.GuildCount;

    /// <summary>
    /// Gets the names of the guild masters by the identifiers of their guilds.
    /// </summary>
    public IReadOnlyDictionary<Guid, string> GuildMasterNames { get; init; } = new Dictionary<Guid, string>();

    /// <summary>
    /// Gets a value indicating whether a game server provides the castle siege state.
    /// </summary>
    public bool IsCastleSiegeAvailable { get; init; }

    /// <summary>
    /// Gets the identifier of the guild which owns the castle, if the castle is occupied.
    /// </summary>
    public Guid? CastleOwnerGuildId { get; init; }

    /// <summary>
    /// Gets the name of the guild which owns the castle, if the castle is occupied.
    /// </summary>
    public string? CastleOwnerGuildName { get; init; }

    /// <summary>
    /// Loads the statistics.
    /// </summary>
    /// <param name="contextProvider">The persistence context provider.</param>
    /// <param name="serverProvider">The server provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The loaded statistics.</returns>
    public static async Task<GuildStatistics> LoadAsync(IPersistenceContextProvider contextProvider, IServerProvider serverProvider, CancellationToken cancellationToken = default)
    {
        using var context = contextProvider.CreateNewGuildContext();
        var counts = await context.GetGuildStatisticsAsync(cancellationToken).ConfigureAwait(false);
        var masterNames = await context.GetGuildMasterNamesAsync(cancellationToken).ConfigureAwait(false);

        var memberCount = 0;
        for (var skip = 0; ; skip += PageSize)
        {
            var guilds = await context.GetGuildsOrderedByNameAsync(skip, PageSize, cancellationToken).ConfigureAwait(false);
            memberCount += guilds.Sum(guild => guild.Members?.Count ?? 0);
            if (guilds.Count < PageSize)
            {
                break;
            }
        }

        var (isCastleSiegeAvailable, ownerGuildId, ownerGuildName) = await GetCastleOwnerAsync(serverProvider).ConfigureAwait(false);
        return new GuildStatistics
        {
            GuildCount = counts.GuildCount,
            AllianceCount = counts.AllianceCount,
            MemberCount = memberCount,
            GuildMasterNames = masterNames,
            IsCastleSiegeAvailable = isCastleSiegeAvailable,
            CastleOwnerGuildId = ownerGuildId,
            CastleOwnerGuildName = ownerGuildName,
        };
    }

    /// <summary>
    /// Gets the guild which owns the castle, from the first game server which provides the castle siege.
    /// </summary>
    /// <param name="serverProvider">The server provider.</param>
    /// <returns>
    /// If a game server provides the castle siege, and the identifier and name of the owning guild,
    /// if the castle is occupied.
    /// </returns>
    public static async Task<(bool IsAvailable, Guid? OwnerGuildId, string? OwnerGuildName)> GetCastleOwnerAsync(IServerProvider serverProvider)
    {
        var castleSiegeService = new CastleSiegeManagementService(serverProvider);
        foreach (var server in castleSiegeService.AvailableGameServers)
        {
            try
            {
                var result = await castleSiegeService.GetSnapshotAsync(server.Id).ConfigureAwait(false);
                if (result.Snapshot is { } snapshot)
                {
                    return snapshot.IsOccupied
                        ? (true, snapshot.OwnerGuildId, snapshot.OwnerGuildName)
                        : (true, null, null);
                }
            }
            catch
            {
                // The server may not be started; try the next one.
            }
        }

        return (false, null, null);
    }

    /// <summary>
    /// Gets the names of the characters which are currently playing on one of the game servers.
    /// </summary>
    /// <param name="serverProvider">The server provider.</param>
    /// <param name="characterNames">The names of the characters to check.</param>
    /// <returns>The names of the characters of <paramref name="characterNames"/> which are online.</returns>
    public static IReadOnlySet<string> GetOnlineCharacterNames(IServerProvider serverProvider, IEnumerable<string> characterNames)
    {
        var gameContexts = new List<IGameServerContext>();
        foreach (var provider in serverProvider.Servers.OfType<IGameServerContextProvider>())
        {
            try
            {
                gameContexts.Add(provider.Context);
            }
            catch
            {
                // The server may not be initialized; it has no players then.
            }
        }

        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (gameContexts.Count == 0)
        {
            return result;
        }

        foreach (var name in characterNames)
        {
            if (gameContexts.Any(context => context.GetPlayerByCharacterName(name) is not null))
            {
                result.Add(name);
            }
        }

        return result;
    }
}
