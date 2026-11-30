// <copyright file="AuditHistory.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Globalization;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// The page which shows the administrative audit history as a filterable timeline.
/// </summary>
public sealed partial class AuditHistory : ComponentBase
{
    /// <summary>
    /// The number of entries per page.
    /// </summary>
    internal const int PageSize = 50;

    /// <summary>
    /// The maximum number of changed properties or arguments shown per entry.
    /// </summary>
    internal const int MaximumShownChanges = 6;

    private IReadOnlyList<AdminAuditEntry> _entries = [];
    private IReadOnlyList<AdminAuditEntry> _recentEntries = [];
    private int _offset;

    /// <summary>
    /// Gets or sets the audit read operations.
    /// </summary>
    [Inject]
    public AuditReadOperations Audit { get; set; } = null!;

    /// <summary>
    /// Gets the shown days of the current page.
    /// </summary>
    internal IReadOnlyList<AuditTimeline.Day> Days { get; private set; } = [];

    /// <summary>
    /// Gets the change counts of the last 7 days per user.
    /// </summary>
    internal IReadOnlyList<AuditTimeline.Count> UserCounts { get; private set; } = [];

    /// <summary>
    /// Gets the change counts of the last 7 days per entity.
    /// </summary>
    internal IReadOnlyList<AuditTimeline.Count> EntityCounts { get; private set; } = [];

    /// <summary>
    /// Gets the users which can be selected in the filter.
    /// </summary>
    internal IReadOnlyList<string> UserOptions { get; private set; } = [];

    /// <summary>
    /// Gets the entities which can be selected in the filter.
    /// </summary>
    internal IReadOnlyList<string> EntityOptions { get; private set; } = [];

    /// <summary>
    /// Gets or sets the search text.
    /// </summary>
    internal string Search { get; set; } = string.Empty;

    /// <summary>
    /// Gets the selected user; empty for all users.
    /// </summary>
    internal string SelectedUser { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the selected entity; empty for all entities.
    /// </summary>
    internal string SelectedEntity { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the selected period.
    /// </summary>
    internal AuditTimeline.Period SelectedPeriod { get; private set; } = AuditTimeline.Period.All;

    /// <summary>
    /// Gets a value indicating whether the audit history couldn't be loaded.
    /// </summary>
    internal bool IsUnavailable { get; private set; }

    /// <summary>
    /// Gets a value indicating whether older entries were not searched.
    /// </summary>
    internal bool IsTruncated { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the entries are being loaded.
    /// </summary>
    internal bool IsLoading { get; private set; } = true;

    /// <summary>
    /// Gets the current UTC time of the last load.
    /// </summary>
    internal DateTime NowUtc { get; private set; } = DateTime.UtcNow;

    private int CurrentPage => (this._offset / PageSize) + 1;

    private int TotalPages => Math.Max(1, (this._entries.Count + PageSize - 1) / PageSize);

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // Audit authorization needs the running circuit, which is absent during prerendering.
            await this.LoadAsync(true).ConfigureAwait(true);
        }
    }

    private static string GetIcon(AuditTimeline.EntryKind kind) => kind switch
    {
        AuditTimeline.EntryKind.Create => "oi-plus",
        AuditTimeline.EntryKind.Delete => "oi-trash",
        AuditTimeline.EntryKind.Security => "oi-shield",
        _ => "oi-pencil",
    };

    private static string GetIconClass(AuditTimeline.EntryKind kind) => "audit-icon-" + kind.ToString().ToLowerInvariant();

    private static string GetVerb(AuditTimeline.EntryKind kind) => kind switch
    {
        AuditTimeline.EntryKind.Create => Resources.AuditVerbCreated,
        AuditTimeline.EntryKind.Delete => Resources.AuditVerbDeleted,
        AuditTimeline.EntryKind.Security => Resources.AuditVerbSecurity,
        _ => Resources.AuditVerbUpdated,
    };

    private static string GetOutcomeClass(string outcome) => outcome switch
    {
        "Succeeded" => "admin-badge-ok",
        "Failed" => "admin-badge-danger",
        "Refused" => "admin-badge-warning",
        _ => "admin-badge-info",
    };

    private static string GetEntityCaption(string entity) => entity.Replace('_', ' ');

    private static string GetInitials(string name)
        => string.IsNullOrWhiteSpace(name) ? "?" : name.Trim()[..Math.Min(2, name.Trim().Length)].ToUpperInvariant();

    private static string GetMeterWidth(int value, IReadOnlyList<AuditTimeline.Count> counts)
    {
        var maximum = counts.Count == 0 ? 1 : Math.Max(1, counts.Max(c => c.Value));
        return (value * 100.0 / maximum).ToString("0.#", CultureInfo.InvariantCulture) + "%";
    }

    private string GetExportUrl(string format)
    {
        var query = new List<string> { "format=" + format };
        if (!string.IsNullOrWhiteSpace(this.Search))
        {
            query.Add("search=" + Uri.EscapeDataString(this.Search.Trim()));
        }

        if (this.SelectedUser.Length > 0)
        {
            query.Add("user=" + Uri.EscapeDataString(this.SelectedUser));
        }

        if (this.SelectedEntity.Length > 0)
        {
            query.Add("entity=" + Uri.EscapeDataString(this.SelectedEntity));
        }

        query.Add("period=" + this.SelectedPeriod);
        return "admin/audit/export?" + string.Join('&', query);
    }

    private Task ApplyFiltersAsync() => this.LoadAsync(false);

    private Task OnUserChangedAsync(ChangeEventArgs args)
    {
        this.SelectedUser = args.Value as string ?? string.Empty;
        return this.LoadAsync(false);
    }

    private Task OnEntityChangedAsync(ChangeEventArgs args)
    {
        this.SelectedEntity = args.Value as string ?? string.Empty;
        return this.LoadAsync(false);
    }

    private Task OnPeriodChangedAsync(ChangeEventArgs args)
    {
        if (Enum.TryParse<AuditTimeline.Period>(args.Value as string, out var period))
        {
            this.SelectedPeriod = period;
        }

        return this.LoadAsync(false);
    }

    private async Task LoadAsync(bool includeStatistics)
    {
        this.IsLoading = true;
        await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
        try
        {
            this.NowUtc = DateTime.UtcNow;
            var since = AuditTimeline.GetSince(this.SelectedPeriod, this.NowUtc);
            (this._entries, this.IsTruncated) = await this.Audit.SearchAsync(this.Search, this.SelectedUser, this.SelectedEntity, since, default).ConfigureAwait(true);
            if (includeStatistics)
            {
                (this._recentEntries, _) = await this.Audit.SearchAsync(null, null, null, this.NowUtc.AddDays(-7), default).ConfigureAwait(true);
                this.UserCounts = AuditTimeline.CountBy(this._recentEntries, e => e.PrincipalName);
                this.EntityCounts = AuditTimeline.CountBy(this._recentEntries, e => AuditTimeline.GetEntity(e.Operation));
            }

            this.UserOptions = this.GetOptions(e => e.PrincipalName, this.SelectedUser);
            this.EntityOptions = this.GetOptions(e => AuditTimeline.GetEntity(e.Operation), this.SelectedEntity);
            this._offset = 0;
            this.UpdatePage();
            this.IsUnavailable = false;
        }
        catch
        {
            this.IsUnavailable = true;
        }
        finally
        {
            this.IsLoading = false;
            await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
        }
    }

    private IReadOnlyList<string> GetOptions(Func<AdminAuditEntry, string> selector, string selected)
        => this._recentEntries.Concat(this._entries)
            .Select(selector)
            .Append(selected)
            .Where(v => !string.IsNullOrEmpty(v))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private void UpdatePage()
        => this.Days = AuditTimeline.GroupByDay(this._entries.Skip(this._offset).Take(PageSize).Select(AuditTimeline.Describe));

    private Task GoToPageAsync(int page)
    {
        if (this.IsLoading)
        {
            return Task.CompletedTask;
        }

        this._offset = Math.Clamp(page - 1, 0, this.TotalPages - 1) * PageSize;
        this.UpdatePage();
        return Task.CompletedTask;
    }
}
