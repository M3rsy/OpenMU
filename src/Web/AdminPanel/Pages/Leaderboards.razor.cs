// <copyright file="Leaderboards.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Threading;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.API;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// The page which shows the leaderboards of the mini games, and the characters ranked by their level.
/// </summary>
public sealed partial class Leaderboards : ComponentBase, IDisposable
{
    /// <summary>
    /// The number of places of the podium.
    /// </summary>
    internal const int PodiumSize = 3;

    private MiniGameType? _selectedType;
    private bool _showCharacters;
    private LeaderboardPeriod _period = LeaderboardPeriod.AllTime;
    private CancellationTokenSource? _loadCancellation;

    /// <summary>
    /// The period of the finished games which are counted.
    /// </summary>
    internal enum LeaderboardPeriod
    {
        /// <summary>
        /// All games are counted.
        /// </summary>
        AllTime,

        /// <summary>
        /// The games of the last 30 days are counted.
        /// </summary>
        Last30Days,

        /// <summary>
        /// The games of the last 7 days are counted.
        /// </summary>
        Last7Days,
    }

    /// <summary>
    /// Gets the mini game types which have a leaderboard.
    /// </summary>
    internal IReadOnlyList<MiniGameType> MiniGameTypes { get; private set; } = [];

    /// <summary>
    /// Gets the entries of the shown mini game leaderboard.
    /// </summary>
    internal IReadOnlyList<MiniGameLeaderboardEntry> Entries { get; private set; } = [];

    /// <summary>
    /// Gets the characters of the shown ranking by level.
    /// </summary>
    internal IReadOnlyList<CharacterSummary> CharacterEntries { get; private set; } = [];

    /// <summary>
    /// Gets the guild names of the characters of the podium.
    /// </summary>
    internal IReadOnlyDictionary<string, string> GuildNames { get; private set; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets a value indicating whether a leaderboard is loading.
    /// </summary>
    internal bool IsLoading { get; private set; } = true;

    /// <summary>
    /// Gets a value indicating whether the characters are shown, ranked by their level, instead of a mini game leaderboard.
    /// </summary>
    internal bool ShowsCharacters => this._showCharacters;

    /// <summary>
    /// Gets the number of entries of the shown ranking.
    /// </summary>
    internal int EntryCount => this._showCharacters ? this.CharacterEntries.Count : this.Entries.Count;

    /// <summary>
    /// Gets the URL which downloads the shown ranking as CSV file.
    /// </summary>
    internal string ExportUrl
    {
        get
        {
            const string baseUrl = "admin/leaderboards/export";
            if (this._showCharacters)
            {
                return $"{baseUrl}?category={LeaderboardExportController.CharactersCategory}";
            }

            var query = new List<string>();
            if (this._selectedType is { } type)
            {
                query.Add("type=" + type);
            }

            if (GetDays(this._period) is { } days)
            {
                query.Add("days=" + days);
            }

            return query.Count == 0 ? baseUrl : baseUrl + "?" + string.Join('&', query);
        }
    }

    /// <summary>
    /// Gets the places of the podium of the shown ranking.
    /// </summary>
    internal IReadOnlyList<LeaderboardPodium.PodiumPlace> PodiumPlaces
    {
        get
        {
            if (this._showCharacters)
            {
                return this.CharacterEntries.Take(PodiumSize)
                    .Select((entry, index) => new LeaderboardPodium.PodiumPlace(
                        index + 1,
                        entry.Name,
                        this.GetDetails(entry.Name, entry.CharacterClassName),
                        [
                            (Resources.Level, entry.Level.ToString("N0")),
                            (Resources.MasterLevel, entry.MasterLevel.ToString("N0")),
                            (Resources.LeaderboardResets, entry.Resets.ToString("N0")),
                        ]))
                    .ToList();
            }

            return this.Entries.Take(PodiumSize)
                .Select(entry => new LeaderboardPodium.PodiumPlace(
                    entry.Rank,
                    entry.CharacterName,
                    this.GetDetails(entry.CharacterName, entry.ClassName),
                    [
                        (Resources.LeaderboardTotalScore, entry.TotalScore.ToString("N0")),
                        (Resources.LeaderboardBestScore, entry.BestScore.ToString("N0")),
                        (Resources.LeaderboardGames, entry.GameCount.ToString("N0")),
                    ]))
                .ToList();
        }
    }

    [Inject]
    private MiniGameReadOperations ReadOperations { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    [Inject]
    private ILogger<Leaderboards> Logger { get; set; } = null!;

    /// <inheritdoc />
    public void Dispose()
    {
        this._loadCancellation?.Cancel();
        this._loadCancellation?.Dispose();
        this._loadCancellation = null;
    }

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);
        await this.LoadAsync().ConfigureAwait(true);
        if (!this.IsLoading && this.MiniGameTypes.Count == 0 && !this._showCharacters)
        {
            // Without mini game leaderboards, the ranking by level is the only one to show.
            await this.SelectCharactersAsync().ConfigureAwait(true);
        }
    }

    private static int? GetDays(LeaderboardPeriod period)
    {
        return period switch
        {
            LeaderboardPeriod.Last7Days => 7,
            LeaderboardPeriod.Last30Days => 30,
            _ => null,
        };
    }

    private static string GetMiniGameCaption(MiniGameType miniGameType)
    {
        return Resources.ResourceManager.GetString($"LeaderboardMiniGame_{miniGameType}", Resources.Culture) ?? CaptionHelper.SeparateWords(miniGameType.ToString());
    }

    private string GetDetails(string characterName, string className)
    {
        return this.GuildNames.TryGetValue(characterName, out var guildName) && !string.IsNullOrEmpty(className)
            ? $"{className} · {guildName}"
            : guildName ?? className;
    }

    private async Task SelectTypeAsync(MiniGameType miniGameType)
    {
        if (this._selectedType != miniGameType || this._showCharacters)
        {
            this._selectedType = miniGameType;
            this._showCharacters = false;
            await this.LoadAsync().ConfigureAwait(true);
        }
    }

    private async Task SelectCharactersAsync()
    {
        if (!this._showCharacters)
        {
            this._showCharacters = true;
            await this.LoadAsync().ConfigureAwait(true);
        }
    }

    private async Task OnPeriodChangedAsync(ChangeEventArgs args)
    {
        if (Enum.TryParse<LeaderboardPeriod>(args.Value?.ToString(), out var period) && period != this._period)
        {
            this._period = period;
            await this.LoadAsync().ConfigureAwait(true);
        }
    }

    private async Task LoadAsync()
    {
        // A newer selection cancels the load of the previous one, so that a slow
        // previous load can't overwrite the leaderboard of the current selection.
        if (this._loadCancellation is { } previousCancellation)
        {
            await previousCancellation.CancelAsync().ConfigureAwait(true);
            previousCancellation.Dispose();
        }

        var cancellation = new CancellationTokenSource();
        this._loadCancellation = cancellation;
        var miniGameType = this._selectedType;
        var period = this._period;
        var showCharacters = this._showCharacters;

        this.IsLoading = true;
        this.Entries = [];
        this.CharacterEntries = [];
        this.GuildNames = new Dictionary<string, string>();
        try
        {
            IReadOnlyList<string> podiumNames;
            if (showCharacters)
            {
                var ranking = await this.ReadOperations.CharacterRankingAsync(cancellation.Token).ConfigureAwait(true);
                if (cancellation.IsCancellationRequested)
                {
                    return;
                }

                this.CharacterEntries = ranking;
                podiumNames = ranking.Take(PodiumSize).Select(entry => entry.Name).ToList();
            }
            else
            {
                var leaderboard = await this.ReadOperations.LeaderboardAsync(miniGameType, GetDays(period), cancellation.Token).ConfigureAwait(true);
                if (cancellation.IsCancellationRequested)
                {
                    return;
                }

                this.MiniGameTypes = leaderboard.AvailableTypes;
                this._selectedType = leaderboard.MiniGameType;
                this.Entries = leaderboard.Entries;
                podiumNames = leaderboard.Entries.Take(PodiumSize).Select(entry => entry.CharacterName).ToList();
            }

            await this.LoadGuildNamesAsync(podiumNames, cancellation).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // A newer selection is loading.
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Error loading the leaderboard of {MiniGameType}.", showCharacters ? "characters" : miniGameType);
            this.ToastService.ShowError(string.Format(Resources.UnexpectedErrorOccurred, ex.Message));
        }
        finally
        {
            if (!cancellation.IsCancellationRequested)
            {
                this.IsLoading = false;
            }
        }
    }

    private async Task LoadGuildNamesAsync(IReadOnlyList<string> characterNames, CancellationTokenSource cancellation)
    {
        if (characterNames.Count == 0)
        {
            return;
        }

        try
        {
            var guildNames = await this.ReadOperations.GuildNamesAsync(characterNames, cancellation.Token).ConfigureAwait(true);
            if (!cancellation.IsCancellationRequested)
            {
                this.GuildNames = guildNames;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The guilds are an addition to the podium; the ranking is shown without them.
            this.Logger.LogWarning(ex, "Error loading the guilds of the leaderboard podium.");
        }
    }
}
