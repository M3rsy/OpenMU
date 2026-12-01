// <copyright file="Accounts.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// The page which lists the player accounts.
/// </summary>
public partial class Accounts : IDisposable
{
    /// <summary>
    /// The states which are offered as filter tabs; <see langword="null"/> stands for all accounts.
    /// </summary>
    private static readonly AccountState?[] StateTabs = [null, AccountState.Normal, AccountState.Banned, AccountState.TemporarilyBanned];

    private IReadOnlyDictionary<string, byte> _onlineAccounts = new Dictionary<string, byte>();

    private int? _accountCount;

    private byte? _maximumCharacters;

    [Inject]
    private AccountService AccountService { get; set; } = null!;

    [Inject]
    private ILoginServer LoginServer { get; set; } = null!;

    [Inject]
    private ILogger<Accounts> Logger { get; set; } = null!;

    [Inject]
    private IServiceProvider ServiceProvider { get; set; } = null!;

    /// <summary>
    /// Gets the url of the CSV export, with the currently selected filters.
    /// </summary>
    private string ExportUrl
    {
        get
        {
            var query = new List<string>();
            if (this.AccountService.SearchFilter.Trim() is { Length: > 0 } search)
            {
                query.Add("search=" + Uri.EscapeDataString(search));
            }

            if (this.AccountService.StateFilter is { } state)
            {
                query.Add("state=" + state);
            }

            if (this.AccountService.RegistrationDateSortOrder is { } sortOrder)
            {
                query.Add("sort=" + AccountCsvExporter.FormatSortOrder(sortOrder));
            }

            return query.Count == 0 ? "admin/accounts/export" : "admin/accounts/export?" + string.Join('&', query);
        }
    }

    /// <summary>
    /// Gets the value of the sort select.
    /// </summary>
    private string SortValue => AccountCsvExporter.FormatSortOrder(this.AccountService.RegistrationDateSortOrder);

    /// <inheritdoc />
    public void Dispose()
    {
        this.AccountService.DataChanged -= this.OnAccountsChanged;
    }

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);
        this.AccountService.DataChanged += this.OnAccountsChanged;
        await this.LoadSummaryAsync().ConfigureAwait(true);
        await this.LoadMaximumCharactersAsync().ConfigureAwait(true);
    }

    private static string GetStateTabCaption(AccountState? state)
    {
        return state?.GetEnumCaption() ?? Resources.All;
    }

    private static string GetInitials(string loginName)
    {
        return loginName.Length <= 2 ? loginName : loginName[..2];
    }

    private static string? GetStateBadgeClass(AccountState state)
    {
        return state switch
        {
            AccountState.Normal => "admin-badge-info",
            AccountState.Banned => "admin-badge-danger",
            _ => "admin-badge-warning",
        };
    }

    private string? GetAvatarClass(Account account)
    {
        if (account.State is AccountState.Banned or AccountState.TemporarilyBanned)
        {
            return "accounts-avatar-banned";
        }

        return this.IsOnline(account) ? "accounts-avatar-online" : null;
    }

    private string GetCharacterCaption(Account account)
    {
        if (this.AccountService.GetCharacterCount(account) is not { } count)
        {
            return "–";
        }

        return this._maximumCharacters is { } maximum ? $"{count} / {maximum}" : count.ToString(CultureInfo.CurrentCulture);
    }

    private void OnSortChanged(ChangeEventArgs args)
    {
        this.AccountService.RegistrationDateSortOrder = AccountCsvExporter.ParseSortOrder(args.Value as string);
    }

    private async Task LoadMaximumCharactersAsync()
    {
        if (this.ServiceProvider.GetService<IDataSource<GameConfiguration>>() is not { } configurationSource)
        {
            return;
        }

        try
        {
            var configuration = await configurationSource.GetOwnerAsync().ConfigureAwait(true);
            this._maximumCharacters = configuration.MaximumCharactersPerAccount;
        }
        catch (Exception ex)
        {
            this.Logger.LogWarning(ex, "Couldn't load the maximum number of characters per account.");
        }
    }

    private bool IsOnline(Account account)
    {
        return this._onlineAccounts.ContainsKey(account.LoginName);
    }

    private async Task LoadSummaryAsync()
    {
        try
        {
            this._accountCount = await this.AccountService.GetRegisteredAccountCountAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            this.Logger.LogWarning(ex, "Couldn't load the number of accounts.");
        }

        try
        {
            this._onlineAccounts = await this.LoginServer.GetSnapshotAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            this.Logger.LogWarning(ex, "Couldn't load the online accounts.");
        }
    }

    private void OnAccountsChanged(object? sender, EventArgs e)
    {
        _ = this.RefreshSummaryAsync();
    }

    private async Task RefreshSummaryAsync()
    {
        try
        {
            await this.InvokeAsync(async () =>
            {
                await this.LoadSummaryAsync().ConfigureAwait(true);
                this.StateHasChanged();
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Couldn't refresh the account summary.");
        }
    }
}
