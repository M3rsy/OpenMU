// <copyright file="CastleSiegeManagement.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.CastleSiege;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Displays and administers the local Castle Siege runtime.
/// </summary>
public partial class CastleSiegeManagement : ComponentBase
{
    private IReadOnlyList<CastleSiegeManagementGameServer> _servers = [];
    private CastleSiegeAdministrationSnapshot? _snapshot;
    private CastleSiegeManagementService.CastleSiegeConfigurationInfo? _configuration;
    private CastleSiegeSchedule? _schedule;
    private IReadOnlyDictionary<Guid, CastleSiegeManagementService.CastleSiegeGuildDetails> _guildDetails = new Dictionary<Guid, CastleSiegeManagementService.CastleSiegeGuildDetails>();
    private DateTime _utcNow = DateTime.UtcNow;
    private string? _statusMessage;
    private int? _selectedGameServerId;
    private CastleSiegeState _forcedState;
    private byte _chaosTax;
    private byte _storeTax;
    private int _huntTax;
    private bool _isWorking;

    /// <summary>
    /// Gets or sets the Castle Siege management service.
    /// </summary>
    [Inject]
    public CastleSiegeManagementService ManagementService { get; set; } = null!;

    /// <summary>
    /// Gets or sets the toast service.
    /// </summary>
    [Inject]
    public IToastService ToastService { get; set; } = null!;

    /// <summary>
    /// Gets or sets the modal service.
    /// </summary>
    [Inject]
    public IModalService ModalService { get; set; } = null!;

    /// <summary>
    /// Gets or sets the logger.
    /// </summary>
    [Inject]
    public ILogger<CastleSiegeManagement> Logger { get; set; } = null!;

    /// <summary>
    /// Gets or sets the guild name entered in the owner form.
    /// </summary>
    public string OwnerGuildName { get; set; } = string.Empty;

    [Inject]
    private AdminOperationExecutor Executor { get; set; } = null!;

    /// <summary>
    /// Gets the state which follows the current one in the configured schedule, if known.
    /// </summary>
    private CastleSiegeState? NextState => this._snapshot is { } snapshot ? this._schedule?.GetNextState(snapshot.State) : null;

    /// <summary>
    /// Gets the next configured start of the siege battle, if the schedule contains it.
    /// </summary>
    private DateTime? NextBattleUtc => this._schedule?.GetNextStartUtc(CastleSiegeState.Start, this._utcNow);

    private string Subtitle => string.Format(
        Resources.CastleSiegeSubtitle,
        string.IsNullOrWhiteSpace(this._configuration?.MapName) ? Resources.CastleSiege : this._configuration.MapName);

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        this._servers = this.ManagementService.AvailableGameServers;
        this._selectedGameServerId = this._servers.FirstOrDefault()?.Id;
        await this.RefreshAsync().ConfigureAwait(true);
    }

    private static string? GetErrorMessage(CastleSiegeAdministrationError error)
    {
        return error switch
        {
            CastleSiegeAdministrationError.None => null,
            CastleSiegeAdministrationError.InvalidState => Resources.CastleSiegeErrorInvalidState,
            CastleSiegeAdministrationError.NotInitialized => Resources.CastleSiegeErrorNotInitialized,
            CastleSiegeAdministrationError.GuildNameRequired => Resources.CastleSiegeErrorGuildNameRequired,
            CastleSiegeAdministrationError.GameServerContextRequired => Resources.CastleSiegeErrorGameServerContextRequired,
            CastleSiegeAdministrationError.GuildNotFound => Resources.CastleSiegeErrorGuildNotFound,
            CastleSiegeAdministrationError.OwnerChangeDuringBattle => Resources.CastleSiegeErrorOwnerChangeDuringBattle,
            CastleSiegeAdministrationError.ResetDuringActiveSiege => Resources.CastleSiegeErrorResetDuringActiveSiege,
            CastleSiegeAdministrationError.TaxOutOfRange => Resources.CastleSiegeErrorTaxOutOfRange,
            CastleSiegeAdministrationError.TaxChangeDuringBattle => Resources.CastleSiegeErrorTaxChangeDuringBattle,
            CastleSiegeAdministrationError.TributeClearDuringBattle => Resources.CastleSiegeErrorTributeClearDuringBattle,
            CastleSiegeAdministrationError.RegistrationChangeOutsideRegistration => Resources.CastleSiegeErrorRegistrationChangeOutsideRegistration,
            CastleSiegeAdministrationError.RegistrationMissing => Resources.CastleSiegeErrorRegistrationMissing,
            CastleSiegeAdministrationError.GameServerUnavailable => Resources.CastleSiegeErrorGameServerUnavailable,
            CastleSiegeAdministrationError.AllInOneDeploymentRequired => Resources.CastleSiegeErrorAllInOneDeploymentRequired,
            CastleSiegeAdministrationError.PlugInInactive => Resources.CastleSiegeErrorPlugInInactive,
            _ => Resources.CastleSiegeErrorUnexpected,
        };
    }

    private static string GetPhaseCssClass(CastleSiegeState phase, CastleSiegeState current)
    {
        return CastleSiegeSchedule.GetPhaseProgress(phase, current) switch
        {
            CastleSiegeSchedule.PhaseProgress.Done => "castle-siege-step-done",
            CastleSiegeSchedule.PhaseProgress.Current => "castle-siege-step-current",
            _ => "castle-siege-step-upcoming",
        };
    }

    private static int GetMeterPercent(int marks, int maximumMarks)
    {
        return maximumMarks <= 0 ? 0 : (int)Math.Round(100.0 * Math.Max(0, marks) / maximumMarks);
    }

    private CastleSiegeManagementService.CastleSiegeGuildDetails? GetDetails(Guid? guildId)
    {
        return guildId is { } id ? this._guildDetails.GetValueOrDefault(id) : null;
    }

    /// <summary>
    /// Determines whether a guild defends the castle, i.e. it's the owner or belongs to the alliance of the owner.
    /// </summary>
    private bool IsDefender(Guid guildId)
    {
        if (this._snapshot is not { IsOccupied: true, OwnerGuildId: { } ownerId })
        {
            return false;
        }

        if (guildId == ownerId)
        {
            return true;
        }

        var ownerAlliance = this.GetDetails(ownerId)?.AllianceGuildId;
        return ownerAlliance is not null && this.GetDetails(guildId)?.AllianceGuildId == ownerAlliance;
    }

    private async Task OnServerChangedAsync(ChangeEventArgs eventArgs)
    {
        this._selectedGameServerId = int.TryParse(eventArgs.Value?.ToString(), out var gameServerId)
            ? gameServerId
            : null;
        await this.RefreshAsync().ConfigureAwait(true);
    }

    private async Task RefreshAsync()
    {
        if (this._isWorking)
        {
            return;
        }

        this._isWorking = true;
        await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
        try
        {
            await this.RefreshCoreAsync().ConfigureAwait(true);
        }
        finally
        {
            this._isWorking = false;
            await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
        }
    }

    private async Task RefreshCoreAsync()
    {
        if (this._selectedGameServerId is not { } gameServerId)
        {
            this._snapshot = null;
            this._statusMessage = null;
            this._configuration = null;
            this._schedule = null;
            this._guildDetails = new Dictionary<Guid, CastleSiegeManagementService.CastleSiegeGuildDetails>();
            return;
        }

        try
        {
            var result = await this.ManagementService.GetSnapshotAsync(gameServerId).ConfigureAwait(true);
            this._statusMessage = GetErrorMessage(result.Error);
            this._snapshot = result.Snapshot;
            if (this._statusMessage is null && this._snapshot is { } snapshot)
            {
                this._forcedState = snapshot.State;
                this._chaosTax = snapshot.ChaosTax;
                this._storeTax = snapshot.StoreTax;
                this._huntTax = snapshot.HuntTax;
            }
        }
        catch (Exception exception)
        {
            this.Logger.LogError(exception, "The Castle Siege administration snapshot could not be refreshed.");
            this._snapshot = null;
            this._statusMessage = Resources.CastleSiegeErrorUnexpected;
        }

        await this.RefreshDisplayDataAsync(gameServerId).ConfigureAwait(true);
    }

    /// <summary>
    /// Loads the configured schedule and the guild details. Failures only hide these additional details.
    /// </summary>
    private async Task RefreshDisplayDataAsync(int gameServerId)
    {
        this._utcNow = DateTime.UtcNow;
        try
        {
            this._configuration = this.ManagementService.GetConfiguration(gameServerId);
            this._schedule = this._configuration is { } configuration
                ? new CastleSiegeSchedule(configuration.Schedule, configuration.ServerTimeZone)
                : null;
            var guildIds = new List<Guid>();
            if (this._snapshot is { } snapshot)
            {
                if (snapshot.IsOccupied && snapshot.OwnerGuildId is { } ownerId)
                {
                    guildIds.Add(ownerId);
                }

                guildIds.AddRange(snapshot.Registrations.Select(registration => registration.GuildId));
            }

            this._guildDetails = await this.ManagementService.GetGuildDetailsAsync(gameServerId, guildIds).ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            this.Logger.LogError(exception, "The Castle Siege schedule or guild details could not be loaded.");
            this._configuration = null;
            this._schedule = null;
            this._guildDetails = new Dictionary<Guid, CastleSiegeManagementService.CastleSiegeGuildDetails>();
        }
    }

    private Task ForceStateAsync()
    {
        return this.RunOperationAsync(
            () => this.ManagementService.ForceStateAsync(this._selectedGameServerId!.Value, this._forcedState),
            Resources.CastleSiegeStateScheduled);
    }

    private Task SkipToNextPhaseAsync()
    {
        if (this.NextState is not { } nextState)
        {
            return Task.CompletedTask;
        }

        return this.RunOperationAsync(
            () => this.ManagementService.ForceStateAsync(this._selectedGameServerId!.Value, nextState),
            Resources.CastleSiegeStateScheduled,
            new { serverId = this._selectedGameServerId, state = nextState.ToString() });
    }

    private async Task SetOwnerAsync()
    {
        if (!string.IsNullOrWhiteSpace(this.OwnerGuildName)
            && !await this.ModalService.ShowQuestionAsync(
                    Resources.CastleSiegeConfirmOwnerTitle,
                    string.Format(Resources.CastleSiegeConfirmOwner, this.OwnerGuildName.Trim()))
                .ConfigureAwait(true))
        {
            return;
        }

        await this.RunOperationAsync(
            () => this.ManagementService.SetOwnerAsync(this._selectedGameServerId!.Value, this.OwnerGuildName),
            Resources.CastleSiegeOwnerUpdated).ConfigureAwait(true);
    }

    private async Task ResetCycleAsync()
    {
        if (!await this.ModalService.ShowQuestionAsync(
                Resources.CastleSiegeConfirmResetTitle,
                Resources.CastleSiegeConfirmReset)
            .ConfigureAwait(true))
        {
            return;
        }

        await this.RunOperationAsync(
            () => this.ManagementService.ResetCycleAsync(this._selectedGameServerId!.Value),
            Resources.CastleSiegeCycleReset).ConfigureAwait(true);
    }

    private Task SaveTaxesAsync()
    {
        return this.RunOperationAsync(
            () => this.ManagementService.SetTaxesAsync(this._selectedGameServerId!.Value, this._chaosTax, this._storeTax, this._huntTax),
            Resources.CastleSiegeTaxesUpdated);
    }

    private async Task ClearTributeAsync()
    {
        if (!await this.ModalService.ShowQuestionAsync(
                Resources.CastleSiegeConfirmClearTributeTitle,
                Resources.CastleSiegeConfirmClearTribute)
            .ConfigureAwait(true))
        {
            return;
        }

        await this.RunOperationAsync(
            () => this.ManagementService.ClearTributeAsync(this._selectedGameServerId!.Value),
            Resources.CastleSiegeTributeCleared).ConfigureAwait(true);
    }

    private async Task RemoveRegistrationAsync(Guid guildId, string guildName)
    {
        if (!await this.ModalService.ShowQuestionAsync(
                Resources.CastleSiegeConfirmRemoveRegistrationTitle,
                string.Format(Resources.CastleSiegeConfirmRemoveRegistration, guildName))
            .ConfigureAwait(true))
        {
            return;
        }

        await this.RunOperationAsync(
            () => this.ManagementService.RemoveRegistrationAsync(this._selectedGameServerId!.Value, guildId),
            Resources.CastleSiegeRegistrationRemoved,
            new { serverId = this._selectedGameServerId, guildId, guildName }).ConfigureAwait(true);
    }

    private async Task RunOperationAsync(
        Func<ValueTask<CastleSiegeAdministrationResult>> operation,
        string successMessage,
        object? arguments = null,
        [CallerMemberName] string operationName = "")
    {
        if (this._isWorking)
        {
            return;
        }

        this._isWorking = true;
        await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
        try
        {
            var operationId = operationName switch
            {
                nameof(this.ForceStateAsync) => "castle_siege_set_state",
                nameof(this.SkipToNextPhaseAsync) => "castle_siege_set_state",
                nameof(this.SetOwnerAsync) => "castle_siege_set_owner",
                nameof(this.ResetCycleAsync) => "castle_siege_reset_cycle",
                nameof(this.SaveTaxesAsync) => "castle_siege_set_taxes",
                nameof(this.ClearTributeAsync) => "castle_siege_clear_tribute",
                nameof(this.RemoveRegistrationAsync) => "castle_siege_remove_registration",
                _ => throw new InvalidOperationException("Unknown Castle Siege panel action."),
            };
            var result = await this.Executor.ExecuteAsync(
                AdminRoles.Operator,
                operationId,
                arguments ?? new { serverId = this._selectedGameServerId, guildName = this.OwnerGuildName, state = this._forcedState.ToString(), chaosTax = this._chaosTax, storeTax = this._storeTax, huntTax = this._huntTax },
                _ => operation(),
                default,
                result => result.IsSuccess).ConfigureAwait(true);
            if (result.IsSuccess)
            {
                this.ToastService.ShowSuccess(successMessage);
            }
            else
            {
                this.ToastService.ShowError(GetErrorMessage(result.Error) ?? Resources.CastleSiegeErrorUnexpected);
            }
        }
        catch (AdminOperationException exception)
        {
            this.ToastService.ShowError(exception.Message);
        }
        catch (Exception exception)
        {
            this.Logger.LogError(exception, "A Castle Siege administration operation failed.");
            this.ToastService.ShowError(Resources.CastleSiegeErrorUnexpected);
        }
        finally
        {
            await this.RefreshCoreAsync().ConfigureAwait(true);
            this._isWorking = false;
            await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
        }
    }
}
