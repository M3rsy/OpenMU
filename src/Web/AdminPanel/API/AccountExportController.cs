// <copyright file="AccountExportController.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.API;

using System.IO;
using System.Text;
using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// Controller which downloads the accounts as a CSV file, for the export button of the accounts page.
/// </summary>
/// <remarks>
/// The export contains e-mail addresses, so it requires the operator role, like the json download
/// and the editing of accounts do.
/// </remarks>
[Route("admin/accounts/export")]
[Authorize(Policy = AdminPolicies.Operator)]
public class AccountExportController : Controller
{
    private readonly IPersistenceContextProvider _persistenceContextProvider;
    private readonly IDataSource<GameConfiguration> _configurationSource;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccountExportController"/> class.
    /// </summary>
    /// <param name="persistenceContextProvider">The persistence context provider.</param>
    /// <param name="configurationSource">The source of the game configuration.</param>
    public AccountExportController(IPersistenceContextProvider persistenceContextProvider, IDataSource<GameConfiguration> configurationSource)
    {
        this._persistenceContextProvider = persistenceContextProvider;
        this._configurationSource = configurationSource;
    }

    /// <summary>
    /// Downloads the accounts which match the optional filters as a CSV file.
    /// </summary>
    /// <param name="search">The optional search text, which matches login names, e-mail addresses and character names.</param>
    /// <param name="state">The optional account state.</param>
    /// <param name="sort">The optional sort order: <c>newest</c> or <c>oldest</c> by registration date; by login name otherwise.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The CSV file.</returns>
    [HttpGet]
    public async Task<IActionResult> DownloadAsync([FromQuery] string? search, [FromQuery] AccountState? state, [FromQuery] string? sort, CancellationToken cancellationToken)
    {
        var configuration = await this._configurationSource.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        using var context = this._persistenceContextProvider.CreateNewPlayerContext(configuration);
        var stream = new MemoryStream();
        await using (var writer = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true))
        {
            await AccountCsvExporter.WriteAsync(context, writer, search?.Trim() ?? string.Empty, state, AccountCsvExporter.ParseSortOrder(sort), AccountCsvExporter.DefaultBatchSize, cancellationToken).ConfigureAwait(false);
        }

        stream.Position = 0;
        var fileName = $"accounts_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
        return this.File(stream, "text/csv", fileName);
    }
}
