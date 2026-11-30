// <copyright file="AuditExportController.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.API;

using System.Text;
using System.Text.Json;
using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// Controller which downloads the filtered audit history as a CSV or JSON file, for the export button of the audit history page.
/// </summary>
/// <remarks>
/// The audit history is security relevant, so the export requires the administrator role, like the page.
/// </remarks>
[Route("admin/audit/export")]
[Authorize(Policy = AdminPolicies.Administrator)]
public class AuditExportController : Controller
{
    /// <summary>
    /// The value of the format parameter for a JSON file; any other value downloads a CSV file.
    /// </summary>
    public const string JsonFormat = "json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly IAdminAuditRepository _audit;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuditExportController"/> class.
    /// </summary>
    /// <param name="audit">The audit repository.</param>
    public AuditExportController(IAdminAuditRepository audit)
    {
        this._audit = audit;
    }

    /// <summary>
    /// Downloads the audit entries which match the optional filters.
    /// </summary>
    /// <param name="search">The optional search text.</param>
    /// <param name="user">The optional principal name.</param>
    /// <param name="entity">The optional entity, the leading segment of the operation name.</param>
    /// <param name="period">The optional period; all entries when empty.</param>
    /// <param name="format">The format, <see cref="JsonFormat"/> or CSV.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The file.</returns>
    [HttpGet]
    public async Task<IActionResult> DownloadAsync([FromQuery] string? search, [FromQuery] string? user, [FromQuery] string? entity, [FromQuery] AuditTimeline.Period? period, [FromQuery] string? format, CancellationToken cancellationToken)
    {
        var since = AuditTimeline.GetSince(period ?? AuditTimeline.Period.All, DateTime.UtcNow);
        var (entries, _) = await AuditReadOperations.ScanAsync(this._audit, search, user, entity, since, AuditReadOperations.MaximumScannedEntries, cancellationToken).ConfigureAwait(false);
        var fileName = $"audit_{DateTime.UtcNow:yyyyMMdd_HHmmss}";
        if (string.Equals(format, JsonFormat, StringComparison.OrdinalIgnoreCase))
        {
            var projection = entries.Select(e => new
            {
                e.Id,
                e.StartedAt,
                e.CompletedAt,
                principal = e.PrincipalName,
                e.Frontend,
                e.Operation,
                entity = AuditTimeline.GetEntity(e.Operation),
                e.Outcome,
                arguments = e.ArgumentsJson,
                result = e.ResultJson,
            });
            return this.File(JsonSerializer.SerializeToUtf8Bytes(projection, JsonOptions), "application/json", fileName + ".json");
        }

        var content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(AuditCsvExporter.Format(entries))).ToArray();
        return this.File(content, "text/csv", fileName + ".csv");
    }
}
