// <copyright file="Guild.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.Shared.Models;
using MUnique.OpenMU.Web.Shared.Services;

using GuildStatistics = MUnique.OpenMU.Web.AdminPanel.Services.Guilds.GuildStatistics;

/// <summary>
/// Page which shows the details of a single guild, including its members.
/// </summary>
public partial class Guild : ComponentBase
{
    private GuildListItem? _guild;

    private IReadOnlyList<GuildMemberViewItem> _members = [];

    private IReadOnlySet<string> _onlineCharacterNames = new HashSet<string>();

    private bool _isCastleOwner;

    private bool _isLoading = true;

    /// <summary>
    /// Gets or sets the persistent identifier of the guild.
    /// </summary>
    [Parameter]
    public Guid GuildId { get; set; }

    /// <summary>
    /// Gets or sets the guild service.
    /// </summary>
    [Inject]
    public IGuildService GuildService { get; set; } = null!;

    /// <summary>
    /// Gets or sets the loading overlay service.
    /// </summary>
    [Inject]
    public LoadingOverlayService LoadingService { get; set; } = null!;

    /// <summary>
    /// Gets or sets the server provider, which provides the runtime state of the guild (online members, castle owner).
    /// </summary>
    [Inject]
    public IServerProvider ServerProvider { get; set; } = null!;

    /// <summary>
    /// Gets or sets the logger.
    /// </summary>
    [Inject]
    public ILogger<Guild> Logger { get; set; } = null!;

    /// <summary>
    /// Gets the name of the guild master, if known.
    /// </summary>
    private string? MasterName => this._members.FirstOrDefault(member => member.Position == GuildPosition.GuildMaster)?.CharacterName;

    /// <summary>
    /// Gets the number of members which are currently online.
    /// </summary>
    private int OnlineCount => this._members.Count(this.IsOnline);

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync().ConfigureAwait(true);
        using var loading = this.LoadingService.ShowLoadingIndicator();
        this._isLoading = true;
        this._guild = null;
        this._members = [];
        this._onlineCharacterNames = new HashSet<string>();
        this._isCastleOwner = false;
        await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);

        this._guild = await this.GuildService.GetGuildAsync(this.GuildId).ConfigureAwait(true);
        if (this._guild is not null)
        {
            this._members = await this.GuildService.GetGuildMembersAsync(this.GuildId).ConfigureAwait(true);
            await this.LoadRuntimeStateAsync().ConfigureAwait(true);
        }

        this._isLoading = false;
        await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
    }

    private static string GetInitials(string name)
    {
        return name.Length <= 2 ? name : name[..2];
    }

    private static string? GetRoleBadgeClass(GuildPosition position)
    {
        return position switch
        {
            GuildPosition.GuildMaster => "admin-badge-warning",
            GuildPosition.AssistantMaster or GuildPosition.BattleMaster => "admin-badge-info",
            _ => null,
        };
    }

    private bool IsOnline(GuildMemberViewItem member)
    {
        return this._onlineCharacterNames.Contains(member.CharacterName);
    }

    private async Task LoadRuntimeStateAsync()
    {
        try
        {
            this._onlineCharacterNames = GuildStatistics.GetOnlineCharacterNames(this.ServerProvider, this._members.Select(member => member.CharacterName));
            var castle = await GuildStatistics.GetCastleOwnerAsync(this.ServerProvider).ConfigureAwait(true);
            this._isCastleOwner = castle.OwnerGuildId == this.GuildId;
        }
        catch (Exception ex)
        {
            // The runtime state is best-effort; the persisted guild data is still shown.
            this.Logger.LogWarning(ex, "Couldn't load the runtime state of guild {GuildId}.", this.GuildId);
        }
    }
}
