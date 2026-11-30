// <copyright file="AuditReadOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Reads administrative audit history for administrators.</summary>
/// <param name="executor">The authorization service.</param>
/// <param name="audit">The audit repository.</param>
public sealed class AuditReadOperations(AdminOperationExecutor executor, IAdminAuditRepository audit)
{
    /// <summary>The maximum number of the newest entries which a filtered read scans.</summary>
    public const int MaximumScannedEntries = 5000;

    /// <summary>Reads a bounded page of audit entries, newest first.</summary>
    /// <param name="offset">The number of entries to skip.</param>
    /// <param name="limit">The maximum number of entries.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The audit page.</returns>
    [AdminOperation(AdminRole.Administrator)]
    public async ValueTask<JsonObject> ListAsync(int offset, int limit, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        AdminReadResult.ValidatePage(offset, limit);
        var (items, total) = await audit.ReadAsync(offset, limit, cancellationToken).ConfigureAwait(false);
        return AdminReadResult.Page(items, total, offset, limit);
    }

    /// <summary>Reads the newest audit entries which match the filters, for the timeline of the audit history page.</summary>
    /// <param name="search">The optional text, which matches the principal, operation, arguments, result or outcome.</param>
    /// <param name="principal">The optional principal display name.</param>
    /// <param name="operationPrefix">The optional entity, a leading segment of the operation name (e.g. <c>accounts</c>).</param>
    /// <param name="since">The optional earliest UTC start time.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The matching entries, newest first, and whether older entries were not searched because of <see cref="MaximumScannedEntries"/>.</returns>
    [AdminOperation(AdminRole.Administrator)]
    [NotExposedToAgents("Filtered timeline of the admin panel audit page; agents page through audit_list.")]
    public async ValueTask<(IReadOnlyList<AdminAuditEntry> Items, bool Truncated)> SearchAsync(string? search, string? principal, string? operationPrefix, DateTime? since, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        return await ScanAsync(audit, search, principal, operationPrefix, since, MaximumScannedEntries, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Scans the newest audit entries and keeps the ones which match the filters.</summary>
    /// <remarks>
    /// The repository only reads pages ordered newest first, so this reads page by page, stops at the start time
    /// and never scans more than <paramref name="maximumScanned"/> entries.
    /// It doesn't check the caller; callers must be restricted to administrators.
    /// </remarks>
    /// <param name="audit">The audit repository.</param>
    /// <param name="search">The optional text, which matches the principal, operation, arguments, result or outcome.</param>
    /// <param name="principal">The optional principal display name.</param>
    /// <param name="operationPrefix">The optional leading segment of the operation name.</param>
    /// <param name="since">The optional earliest UTC start time.</param>
    /// <param name="maximumScanned">The maximum number of scanned entries.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The matching entries, newest first, and whether older entries were not scanned.</returns>
    internal static async ValueTask<(IReadOnlyList<AdminAuditEntry> Items, bool Truncated)> ScanAsync(IAdminAuditRepository audit, string? search, string? principal, string? operationPrefix, DateTime? since, int maximumScanned, CancellationToken cancellationToken)
    {
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        principal = string.IsNullOrWhiteSpace(principal) ? null : principal;
        operationPrefix = string.IsNullOrWhiteSpace(operationPrefix) ? null : operationPrefix;
        var result = new List<AdminAuditEntry>();
        var seen = new HashSet<Guid>();
        var scanned = 0;
        while (scanned < maximumScanned)
        {
            var limit = Math.Min(AdminReadResult.MaximumRows, maximumScanned - scanned);
            var (items, total) = await audit.ReadAsync(scanned, limit, cancellationToken).ConfigureAwait(false);
            if (items.Count == 0)
            {
                return (result, false);
            }

            scanned += items.Count;
            foreach (var entry in items)
            {
                if (since is { } start && entry.StartedAt < start)
                {
                    return (result, false);
                }

                // Entries which were added while scanning shift the pages; skip the ones which were already read.
                if ((entry.Id == Guid.Empty || seen.Add(entry.Id)) && Matches(entry, search, principal, operationPrefix))
                {
                    result.Add(entry);
                }
            }

            if (scanned >= total)
            {
                return (result, false);
            }
        }

        return (result, true);
    }

    private static bool Matches(AdminAuditEntry entry, string? search, string? principal, string? operationPrefix)
    {
        if (principal is not null && !string.Equals(entry.PrincipalName, principal, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (operationPrefix is not null
            && !string.Equals(entry.Operation, operationPrefix, StringComparison.OrdinalIgnoreCase)
            && !entry.Operation.StartsWith(operationPrefix + "_", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return search is null
            || entry.PrincipalName.Contains(search, StringComparison.OrdinalIgnoreCase)
            || entry.Operation.Contains(search, StringComparison.OrdinalIgnoreCase)
            || entry.ArgumentsJson.Contains(search, StringComparison.OrdinalIgnoreCase)
            || entry.ResultJson.Contains(search, StringComparison.OrdinalIgnoreCase)
            || entry.Outcome.Contains(search, StringComparison.OrdinalIgnoreCase);
    }
}
