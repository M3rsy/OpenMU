// <copyright file="LoggedIn.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network.Analyzer;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// The page which shows the accounts which are currently online, including offlevel players and bots.
/// </summary>
public partial class LoggedIn : IDisposable
{
    private static readonly IReadOnlyDictionary<string, LoggedInAccountService.CharacterDetails> NoDetails =
        new Dictionary<string, LoggedInAccountService.CharacterDetails>();

    private Tab _activeTab = Tab.Players;

    private bool _showOfflevel;

    private bool _showBots;

    private IServerProvider? _serverProvider;

    private OnlineSessionTracker? _sessionTracker;

    private OnlinePlayerHistory? _history;

    private TimeProvider _timeProvider = TimeProvider.System;

    private IReadOnlyDictionary<string, LoggedInAccountService.CharacterDetails> _details = NoDetails;

    private int? _playerCount;

    private int? _offlevelCount;

    private int? _botCount;

    private bool _isDisposed;

    private enum Tab
    {
        Players,
        Offlevel,
        Bots,
    }

    [Inject]
    private LoggedInAccountService AccountService { get; set; } = null!;

    [Inject]
    private IDataService<LoggedInAccount> PlayerData { get; set; } = null!;

    [Inject]
    private OfflineAccountService OfflineService { get; set; } = null!;

    [Inject]
    private BotAccountService BotService { get; set; } = null!;

    [Inject]
    private AdminPolicyGuard PolicyGuard { get; set; } = null!;

    [Inject]
    private IServiceProvider ServiceProvider { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    /// <summary>
    /// Gets a value indicating whether the network analyzer is available. It needs the servers
    /// in the same process, so it's only registered in the all-in-one deployment.
    /// </summary>
    private bool IsNetworkAnalyzerAvailable => this.ServiceProvider.GetService(typeof(IPacketCaptureService)) is not null;

    /// <summary>
    /// Gets a value indicating whether a message can be broadcast. Like on the servers page, the game servers
    /// are only available in the all-in-one deployment.
    /// </summary>
    private bool CanBroadcast => this._serverProvider is not null
                                 && this.ServiceProvider.GetService<IDictionary<int, IGameServer>>() is not null
                                 && this.ServiceProvider.GetService<IModalService>() is not null;

    /// <summary>
    /// Gets a value indicating whether the IP addresses of the connections are known.
    /// </summary>
    private bool HasIpAddresses => this._details.Values.Any(d => d.IpAddress is not null);

    /// <inheritdoc />
    public void Dispose()
    {
        if (this._isDisposed)
        {
            return;
        }

        this._isDisposed = true;
        this.AccountService.DataChanged -= this.OnDataChanged;
        this.OfflineService.DataChanged -= this.OnDataChanged;
    }

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);

        // Tabs are only shown when the corresponding feature plugin is active on an in-process game server.
        // In a distributed deployment the contexts aren't available, so the tabs stay hidden.
        // An active plugin with no sessions renders as an empty list, so "disabled" (no tab)
        // stays distinguishable from "enabled but idle" (empty tab).
        this._showOfflevel = this.OfflineService.IsOfflevelFeatureAvailable();
        this._showBots = this.BotService.IsBotFeatureAvailable();

        // These services are optional, so that the page still works when a host doesn't register them.
        this._serverProvider = this.ServiceProvider.GetService<IServerProvider>();
        this._sessionTracker = this.ServiceProvider.GetService<OnlineSessionTracker>();
        this._history = this.ServiceProvider.GetService<OnlinePlayerHistory>();
        this._timeProvider = this.ServiceProvider.GetService<TimeProvider>() ?? TimeProvider.System;

        this.AccountService.DataChanged += this.OnDataChanged;
        this.OfflineService.DataChanged += this.OnDataChanged;
        await this.LoadStatisticsAsync().ConfigureAwait(true);
    }

    private static string GetTabCaption(string caption, int? count)
    {
        return count is { } value ? $"{caption} ({value})" : caption;
    }

    private async Task LoadStatisticsAsync()
    {
        var players = await this.PlayerData.GetAsync(0, int.MaxValue).ConfigureAwait(true);
        this._playerCount = players.Count;
        this._sessionTracker?.Update(players.Select(p => p.LoginName));
        this._details = await this.AccountService.GetCharacterDetailsAsync().ConfigureAwait(true);
        this._offlevelCount = this._showOfflevel ? (await this.OfflineService.GetAsync(0, int.MaxValue).ConfigureAwait(true)).Count : null;
        this._botCount = this._showBots ? (await this.BotService.GetAsync(0, int.MaxValue).ConfigureAwait(true)).Count : null;
    }

    private void OnDataChanged(object? sender, EventArgs e)
    {
        _ = this.InvokeAsync(async () =>
        {
            if (this._isDisposed)
            {
                return;
            }

            await this.LoadStatisticsAsync().ConfigureAwait(true);
            this.StateHasChanged();
        });
    }

    private int GetStartedGameServerCount()
    {
        return this._serverProvider?.Servers.Count(s => s.Type == ServerType.GameServer && s.ServerState == ServerState.Started) ?? 0;
    }

    private OnlinePlayerSample GetPeakToday()
    {
        var now = this._timeProvider.GetUtcNow();
        var startOfDay = OnlineAccountStatistics.GetStartOfLocalDayUtc(now, this._timeProvider.LocalTimeZone);
        var current = new OnlinePlayerSample(now.UtcDateTime, this._playerCount ?? 0);
        return OnlineAccountStatistics.GetPeak(this._history?.GetSamples() ?? [], current, startOfDay);
    }

    private string ToLocalTime(DateTime utcTime)
    {
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcTime, DateTimeKind.Utc), this._timeProvider.LocalTimeZone).ToString("HH:mm");
    }

    private LoggedInAccountService.CharacterDetails? GetDetails(string loginName)
    {
        return this._details.TryGetValue(loginName, out var details) ? details : null;
    }

    private IManageableServer? GetGameServer(byte serverId)
    {
        return this._serverProvider?.Servers.FirstOrDefault(s => s.Type == ServerType.GameServer && s.Id == serverId);
    }

    private void ShowBroadcastDialog()
    {
        if (this._serverProvider is not { } serverProvider || this.ServiceProvider.GetService<IModalService>() is not { } modalService)
        {
            return;
        }

        var parameters = new ModalParameters();
        parameters.Add(nameof(GlobalMessageForm.Servers), serverProvider.Servers);
        parameters.Add(nameof(GlobalMessageForm.Compact), true);
        modalService.Show<GlobalMessageForm>(Resources.GlobalMessage, parameters);
    }

    private async Task StopOfflinePlayerAsync(OfflineAccount account)
    {
        // Stopping the session disconnects the player, which is up to an operator.
        if (!await this.PolicyGuard.IsAuthorizedAsync(AdminPolicies.Operator).ConfigureAwait(true))
        {
            this.ToastService.ShowError(Resources.ChangeNotPermitted);
            return;
        }

        await this.OfflineService.StopOfflinePlayerAsync(account).ConfigureAwait(true);
    }

    private async Task SetAccountOfflineAsync(LoggedInAccount account)
    {
        try
        {
            await this.AccountService.SetAccountOfflineAsync(account).ConfigureAwait(true);
        }
        catch (AdminOperationException ex)
        {
            this.ToastService.ShowError(ex.Message);
        }
    }
}
