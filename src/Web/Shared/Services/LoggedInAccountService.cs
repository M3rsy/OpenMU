// <copyright file="LoggedInAccountService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Services;

using Microsoft.Extensions.Caching.Memory;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>
/// Services for the <see cref="LoggedInAccount"/> page.
/// </summary>
public class LoggedInAccountService : IDataService<LoggedInAccount>, ISupportDataChangedNotification
{
    private const string LookupCacheKey = "LoggedInAccountService.PlayerLookup";

    private static readonly TimeSpan LookupCacheLifetime = TimeSpan.FromSeconds(5);

    private readonly AdminOperationExecutor _executor;

    private readonly ILoginServer _loginServer;
    private readonly IServerProvider _serverProvider;
    private readonly IMemoryCache _cache;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoggedInAccountService"/> class.
    /// </summary>
    /// <param name="loginServer">The login server.</param>
    /// <param name="serverProvider">The server provider.</param>
    /// <param name="executor">The shared audit executor.</param>
    /// <param name="cache">The memory cache.</param>
    public LoggedInAccountService(ILoginServer loginServer, IServerProvider serverProvider, IMemoryCache cache, AdminOperationExecutor executor)
    {
        this._loginServer = loginServer;
        this._serverProvider = serverProvider;
        this._cache = cache;
        this._executor = executor;
    }

    /// <summary>
    /// Event raised when the data has changed.
    /// </summary>
    public event EventHandler? DataChanged;

    /// <summary>
    /// Sets the account offline.
    /// </summary>
    /// <param name="account">The account.</param>
    public async Task SetAccountOfflineAsync(LoggedInAccount account)
    {
        await this._executor.ExecuteAsync(
            AdminRoles.Operator,
            "players_set_offline",
            new { account.LoginName, account.Server },
            async _ =>
            {
                await this._loginServer.LogOffAsync(account.LoginName, account.Server).ConfigureAwait(false);
                var server = this._serverProvider.Servers.OfType<IGameServer>().FirstOrDefault(s => s.Id == account.Server);
                if (server is IGameServer gameServer)
                {
                    await gameServer.DisconnectAccountAsync(account.LoginName).ConfigureAwait(false);
                }

                return true;
            },
            default).ConfigureAwait(false);

        this._cache.Remove(LookupCacheKey);
        this.DataChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public async Task<List<LoggedInAccount>> GetAsync(int offset, int count)
    {
        var snapshot = await this._loginServer.GetSnapshotAsync().ConfigureAwait(false);
        var playerLookup = await this.GetPlayerLookupAsync().ConfigureAwait(false);
        return snapshot
            .Select(entry =>
            {
                if (playerLookup.TryGetValue(entry.Key, out var playerInfo))
                {
                    return new LoggedInAccount(entry.Key, entry.Value, playerInfo.CharacterName, playerInfo.Guild?.Name, playerInfo.PartyMaster, playerInfo.PartySize, playerInfo.Guild?.PersistentId);
                }

                return new LoggedInAccount(entry.Key, entry.Value);
            })
            .OrderPartyGrouped()
            .Skip(offset)
            .Take(count)
            .ToList();
    }

    /// <summary>
    /// Gets the details of the selected characters and connections of the accounts which are online
    /// on the in-process game servers, by login name (case-insensitive).
    /// Empty when the servers run in another process (distributed deployment).
    /// </summary>
    /// <returns>The details by login name.</returns>
    public async Task<IReadOnlyDictionary<string, CharacterDetails>> GetCharacterDetailsAsync()
    {
        var playerLookup = await this.GetPlayerLookupAsync().ConfigureAwait(false);
        return playerLookup.ToDictionary(entry => entry.Key, entry => entry.Value.Details, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Builds a lookup of account login name to character, guild and party info from the in-process game servers.
    /// Empty when the servers run in another process (distributed deployment).
    /// The lookup is cached for a few seconds: building it copies the whole player list of every
    /// game server, while the table only renders one page. External changes (logins, party changes)
    /// become visible with a short delay; the service's own mutations invalidate the cache.
    /// </summary>
    private async Task<Dictionary<string, PlayerInfo>> GetPlayerLookupAsync()
    {
        if (this._cache.TryGetValue<Dictionary<string, PlayerInfo>>(LookupCacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var result = new Dictionary<string, PlayerInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var context in this._serverProvider.Servers.OfType<IGameServerContextProvider>().Select(s => s.Context))
        {
            var players = await context.GetPlayersAsync().ConfigureAwait(false);
            foreach (var player in players)
            {
                if (player is OfflinePlayer)
                {
                    // Defensive only: offline sessions are logged off from the login server when they start,
                    // so their accounts are normally absent from the snapshot. Bots never log in at all.
                    continue;
                }

                var loginName = player.Account?.LoginName;
                if (string.IsNullOrEmpty(loginName))
                {
                    continue;
                }

                var (partyMaster, partySize) = PartyDisplay.From(player.Party);
                var character = player.SelectedCharacter;
                var details = new CharacterDetails(
                    character?.CharacterClass?.Name.ToString(),
                    character is null ? 0 : player.Level,
                    character is null ? null : (player.CurrentMap?.Definition ?? character.CurrentMap)?.Name.ToString(),
                    character?.PositionX ?? 0,
                    character?.PositionY ?? 0,
                    (player as IHasIpAddress)?.IpAddress);
                result.TryAdd(loginName, new PlayerInfo(character?.Name, partyMaster, partySize, player.GuildStatus?.GuildId, details));
            }
        }

        var guildIds = result.Values.Select(v => v.GuildId).OfType<uint>().ToList();
        var guilds = await GuildNames.ResolveAsync(GuildNames.FindServer(this._serverProvider), guildIds).ConfigureAwait(false);
        foreach (var key in result.Keys.ToList())
        {
            var info = result[key];
            if (info.GuildId is { } guildId)
            {
                result[key] = info with { Guild = guilds.GetValueOrDefault(guildId) };
            }
        }

        this._cache.Set(LookupCacheKey, result, LookupCacheLifetime);
        return result;
    }

    /// <summary>
    /// The details of the selected character and the connection of an online account.
    /// </summary>
    /// <param name="ClassName">The name of the character class, if a character is selected.</param>
    /// <param name="Level">The level of the character; 0 if no character is selected.</param>
    /// <param name="MapName">The name of the map on which the character is, if a character is selected.</param>
    /// <param name="X">The x coordinate of the character on the map.</param>
    /// <param name="Y">The y coordinate of the character on the map.</param>
    /// <param name="IpAddress">The IP address of the connection, if available.</param>
    public sealed record CharacterDetails(LocalizedString? ClassName, int Level, LocalizedString? MapName, byte X, byte Y, string? IpAddress);

    private sealed record PlayerInfo(string? CharacterName, string? PartyMaster, int PartySize, uint? GuildId, CharacterDetails Details, GuildNames.GuildInfo? Guild = null);
}
