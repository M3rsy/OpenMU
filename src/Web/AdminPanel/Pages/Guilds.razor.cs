// <copyright file="Guilds.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Models;
using MUnique.OpenMU.Web.Shared.Services;

using GuildStatistics = MUnique.OpenMU.Web.AdminPanel.Services.Guilds.GuildStatistics;

/// <summary>
/// The page which lists the guilds, together with statistics about them.
/// </summary>
public partial class Guilds
{
    private GuildStatistics? _statistics;

    [Inject]
    private IGuildService GuildService { get; set; } = null!;

    [Inject]
    private IPersistenceContextProvider PersistenceContextProvider { get; set; } = null!;

    [Inject]
    private IServerProvider ServerProvider { get; set; } = null!;

    [Inject]
    private ILogger<Guilds> Logger { get; set; } = null!;

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);
        try
        {
            this._statistics = await GuildStatistics.LoadAsync(this.PersistenceContextProvider, this.ServerProvider).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            this.Logger.LogWarning(ex, "Couldn't load the guild statistics.");
        }
    }

    private bool IsCastleOwner(GuildListItem guild)
    {
        return this._statistics?.CastleOwnerGuildId == guild.Id;
    }

    private string GetMasterAndMemberCount(GuildListItem guild)
    {
        return this._statistics?.GuildMasterNames.TryGetValue(guild.Id, out var masterName) is true
            ? string.Format(Resources.GuildsMasterAndMemberCount, masterName, guild.MemberCount)
            : string.Format(Resources.GuildsMemberCount, guild.MemberCount);
    }
}
