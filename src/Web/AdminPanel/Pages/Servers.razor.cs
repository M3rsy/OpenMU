// <copyright file="Servers.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.ComponentModel;
using System.Threading;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// The page which lists the game servers, connect servers and the chat server.
/// </summary>
public partial class Servers
{
    /// <summary>
    /// The interval in which the page is refreshed to update the uptime of the servers.
    /// </summary>
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(30);

    private readonly CancellationTokenSource _disposeCts = new();

    private readonly Dictionary<int, ServerDetails> _gameServerDetails = new();

    private readonly Dictionary<Guid, ServerDetails> _connectServerDetails = new();

    private readonly List<(Guid Id, ServerDetails Details)> _chatServerDetails = new();

    private IList<IManageableServer>? _servers;

    private bool _isRestarting;

    /// <summary>
    /// The game servers, resolved optionally: the dictionary is only registered in the
    /// single-process host, so it is null on the distributed (Dapr) admin panel host. When
    /// null, the global message card is not rendered (graceful degradation).
    /// </summary>
    private IDictionary<int, IGameServer>? _gameServers;

    /// <summary>
    /// Gets or sets the <see cref="IServerProvider"/>.
    /// </summary>
    [Inject]
    public IServerProvider ServerProvider { get; set; } = null!;

    /// <summary>
    /// Gets or sets the <see cref="IGameServerInstanceManager"/>.
    /// </summary>
    [Inject]
    public IGameServerInstanceManager? ServerInstanceManager { get; set; }

    /// <summary>
    /// Gets or sets the service provider, used to optionally resolve the game server dictionary.
    /// </summary>
    [Inject]
    public IServiceProvider ServiceProvider { get; set; } = null!;

    /// <summary>
    /// Gets or sets the tracker of the uptime of the servers.
    /// </summary>
    [Inject]
    public ServerUptimeTracker UptimeTracker { get; set; } = null!;

    /// <summary>
    /// Gets or sets the persistence context provider, which provides the configured endpoints of the servers.
    /// </summary>
    [Inject]
    public IPersistenceContextProvider PersistenceContextProvider { get; set; } = null!;

    [Inject]
    private ILogger<Servers> Logger { get; set; } = null!;

    /// <inheritdoc />
    public void Dispose()
    {
        this.ServerProvider.PropertyChanged -= this.OnServersChanged;
        this._disposeCts.Cancel();
        this._disposeCts.Dispose();
    }

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);
        this._servers = this.ServerProvider.Servers;
        this._gameServers = this.ServiceProvider.GetService<IDictionary<int, IGameServer>>();
        this.ServerProvider.PropertyChanged += this.OnServersChanged;
        _ = this.RefreshPeriodicallyAsync(this._disposeCts.Token);
        await this.LoadServerDetailsAsync().ConfigureAwait(true);
    }

    private static string? JoinClients(IEnumerable<GameClientDefinition?> clients)
    {
        var descriptions = clients
            .Select(c => c?.Description)
            .Where(d => !string.IsNullOrEmpty(d))
            .Distinct()
            .ToList();
        return descriptions.Count > 0 ? string.Join(", ", descriptions) : null;
    }

    private List<IManageableServer> GetServers(ServerType type)
    {
        return this._servers?.Where(s => s.Type == type).OrderBy(s => s.Id).ThenBy(s => s.Description).ToList() ?? [];
    }

    private IEnumerable<IManageableServer> GetOtherServers()
    {
        return this._servers?
            .Where(s => s.Type is not (ServerType.GameServer or ServerType.ConnectServer or ServerType.ChatServer))
            .OrderBy(s => s.Type)
            .ThenBy(s => s.Description)
            ?? Enumerable.Empty<IManageableServer>();
    }

    private ServerDetails? GetDetails(IManageableServer server)
    {
        switch (server.Type)
        {
            case ServerType.GameServer:
                return this._gameServerDetails.GetValueOrDefault(server.Id);
            case ServerType.ConnectServer:
                return this._connectServerDetails.GetValueOrDefault(server.ConfigurationId);
            case ServerType.ChatServer:
                var match = this._chatServerDetails.FirstOrDefault(c => c.Id == server.ConfigurationId);
                if (match.Details is not null)
                {
                    return match.Details;
                }

                // Only one chat server is started, from the first chat server definition.
                return this._chatServerDetails.Count > 0 ? this._chatServerDetails[0].Details : null;
            default:
                return null;
        }
    }

    private string? GetConnectServerSummary(IEnumerable<IManageableServer> connectServers)
    {
        var summaries = connectServers
            .Select(this.GetDetails)
            .OfType<ServerDetails>()
            .Select(details => string.Join(" · ", new[] { details.Client, details.Ports.Count > 0 ? $"{Resources.ServersPort} {string.Join(", ", details.Ports)}" : null }.Where(s => !string.IsNullOrEmpty(s))))
            .Where(s => s.Length > 0)
            .Distinct()
            .ToList();
        return summaries.Count > 0 ? string.Join(", ", summaries) : null;
    }

    private async Task LoadServerDetailsAsync()
    {
        try
        {
            using var context = this.PersistenceContextProvider.CreateNewConfigurationContext();
            foreach (var definition in await context.GetAsync<GameServerDefinition>(this._disposeCts.Token).ConfigureAwait(true))
            {
                var endpoints = definition.Endpoints.OrderBy(e => e.NetworkPort).ToList();
                this._gameServerDetails[definition.ServerID] = new ServerDetails(
                    endpoints.Select(e => e.NetworkPort).ToList(),
                    JoinClients(endpoints.Select(e => e.Client)));
            }

            foreach (var definition in await context.GetAsync<ConnectServerDefinition>(this._disposeCts.Token).ConfigureAwait(true))
            {
                this._connectServerDetails[definition.ConfigurationId] = new ServerDetails(
                    [definition.ClientListenerPort],
                    definition.Client?.Description);
            }

            foreach (var definition in await context.GetAsync<ChatServerDefinition>(this._disposeCts.Token).ConfigureAwait(true))
            {
                var endpoints = definition.Endpoints.OrderBy(e => e.NetworkPort).ToList();
                this._chatServerDetails.Add((definition.GetId(), new ServerDetails(
                    endpoints.Select(e => e.NetworkPort).ToList(),
                    JoinClients(endpoints.Select(e => e.Client)))));
            }
        }
        catch (OperationCanceledException)
        {
            // The page was closed in the meantime.
        }
        catch (Exception ex)
        {
            this.Logger.LogWarning(ex, "Couldn't load the configured endpoints of the servers.");
        }
    }

    private async Task RefreshPeriodicallyAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(RefreshInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The page was closed.
        }
        catch (ObjectDisposedException)
        {
            // The page was closed.
        }
    }

    private void OnServersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IServerProvider.Servers))
        {
            this._servers = this.ServerProvider.Servers;
            _ = this.InvokeAsync(this.StateHasChanged);
        }
    }

    private async Task OnReloadAndRestartClickAsync()
    {
        this._isRestarting = true;
        try
        {
            await this.ServerInstanceManager!.RestartAllAsync(false).ConfigureAwait(true);
        }
        finally
        {
            this._isRestarting = false;
        }
    }

    /// <summary>
    /// The configured details of a server.
    /// </summary>
    /// <param name="Ports">The configured network ports.</param>
    /// <param name="Client">The description of the expected game client.</param>
    private sealed record ServerDetails(IReadOnlyList<int> Ports, string? Client);
}
