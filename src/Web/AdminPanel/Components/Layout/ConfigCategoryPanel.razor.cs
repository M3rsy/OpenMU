// <copyright file="ConfigCategoryPanel.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Layout;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// A panel which lists the configuration categories of the "Game configuration" menu, grouped
/// and filterable, next to the configuration pages. The entry of the current page is highlighted.
/// </summary>
public partial class ConfigCategoryPanel
{
    private IReadOnlyList<ConfigNavMenu.CategoryGroup> _groups = ConfigNavMenu.GetCategoryGroups(null);

    /// <summary>
    /// Gets or sets the configuration type which is currently shown or edited.
    /// Its entry is highlighted, unless another entry links exactly to the current page.
    /// </summary>
    [Parameter]
    public Type? ActiveType { get; set; }

    [Inject]
    private IDataSource<GameConfiguration> DataSource { get; set; } = null!;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    private NavigationHistory NavigationHistory { get; set; } = null!;

    [Inject]
    private ILogger<ConfigCategoryPanel> Logger { get; set; } = null!;

    private IReadOnlyList<ConfigNavMenu.CategoryGroup> Groups => this._groups;

    private string Filter { get; set; } = string.Empty;

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);
        try
        {
            // The configuration pages already loaded the game configuration, so this is usually served from the cache.
            var gameConfiguration = await this.DataSource.GetOwnerAsync().ConfigureAwait(true);
            var gameConfigurationId = gameConfiguration.GetId();
            this._groups = ConfigNavMenu.GetCategoryGroups(gameConfigurationId == Guid.Empty ? null : gameConfigurationId);
        }
        catch (Exception ex)
        {
            // Without the game configuration, the panel just omits the entries which need its id.
            this.Logger.LogWarning(ex, "Couldn't load the game configuration for the configuration categories.");
        }
    }

    private bool IsMatchingFilter(ConfigNavMenu.CategoryEntry entry)
    {
        return string.IsNullOrWhiteSpace(this.Filter)
               || entry.Caption.Contains(this.Filter.Trim(), StringComparison.CurrentCultureIgnoreCase);
    }

    private ConfigNavMenu.CategoryEntry? DetermineActiveEntry()
    {
        var entries = this.Groups.SelectMany(group => group.Entries).ToList();
        var currentPath = this.NavigationManager.ToBaseRelativePath(this.NavigationManager.Uri);
        var queryStart = currentPath.IndexOfAny(['?', '#']);
        if (queryStart >= 0)
        {
            currentPath = currentPath[..queryStart];
        }

        currentPath = currentPath.Trim('/');
        return entries.FirstOrDefault(entry => string.Equals(entry.Href.Trim('/'), currentPath, StringComparison.OrdinalIgnoreCase))
               ?? (this.ActiveType is { } activeType ? entries.FirstOrDefault(entry => entry.ConfigType == activeType) : null);
    }

    private void OnEntryClick()
    {
        this.NavigationHistory.Clear();
    }
}
