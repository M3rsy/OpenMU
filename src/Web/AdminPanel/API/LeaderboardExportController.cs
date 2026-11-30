// <copyright file="LeaderboardExportController.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.API;

using System.Text;
using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// Controller which downloads the currently shown ranking of the leaderboards page as a CSV file.
/// </summary>
/// <remarks>
/// The leaderboards are readable for viewers, so the export requires the viewer role, too.
/// </remarks>
[Route("admin/leaderboards/export")]
[Authorize(Policy = AdminPolicies.Viewer)]
public class LeaderboardExportController : Controller
{
    /// <summary>
    /// The value of the category parameter for the ranking of the characters by their level.
    /// </summary>
    public const string CharactersCategory = "characters";

    private readonly MiniGameReadOperations _readOperations;

    /// <summary>
    /// Initializes a new instance of the <see cref="LeaderboardExportController"/> class.
    /// </summary>
    /// <param name="readOperations">The read operations of the leaderboards.</param>
    public LeaderboardExportController(MiniGameReadOperations readOperations)
    {
        this._readOperations = readOperations;
    }

    /// <summary>
    /// Downloads a ranking as a CSV file.
    /// </summary>
    /// <param name="category">The category; <see cref="CharactersCategory"/> for the characters by level, otherwise a mini game leaderboard.</param>
    /// <param name="type">The type of the mini game; empty for the first one which has a leaderboard.</param>
    /// <param name="days">The number of past days of which finished games are counted; empty for all time.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The CSV file.</returns>
    [HttpGet]
    public async Task<IActionResult> DownloadAsync([FromQuery] string? category, [FromQuery] MiniGameType? type, [FromQuery] int? days, CancellationToken cancellationToken)
    {
        string csv;
        string name;
        if (string.Equals(category, CharactersCategory, StringComparison.OrdinalIgnoreCase))
        {
            csv = LeaderboardCsvExporter.Format(await this._readOperations.CharacterRankingAsync(cancellationToken).ConfigureAwait(false));
            name = CharactersCategory;
        }
        else
        {
            MiniGameLeaderboard leaderboard;
            try
            {
                leaderboard = await this._readOperations.LeaderboardAsync(type, days, cancellationToken).ConfigureAwait(false);
            }
            catch (ArgumentException ex)
            {
                return this.BadRequest(ex.Message);
            }

            csv = LeaderboardCsvExporter.Format(leaderboard.Entries);
            name = leaderboard.MiniGameType?.ToString() ?? "minigame";
        }

        var content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
        return this.File(content, "text/csv", $"leaderboard_{name}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
    }
}
