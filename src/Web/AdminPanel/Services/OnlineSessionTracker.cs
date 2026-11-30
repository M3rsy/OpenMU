// <copyright file="OnlineSessionTracker.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Threading;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Tracks since when the accounts of the <see cref="ILoginServer"/> are online,
/// so that the admin panel can show the duration of their current session.
/// </summary>
/// <remarks>
/// The login server doesn't provide the login time, so the tracker remembers the moment in which it
/// first observes an account online. It polls the login server every <see cref="PollInterval"/>,
/// and the online accounts page updates it whenever it loads its data. Accounts which are already
/// online when the tracker starts are counted from that moment. The times are kept in memory only.
/// </remarks>
public sealed class OnlineSessionTracker : BackgroundService
{
    /// <summary>
    /// The interval in which the login server is polled.
    /// </summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

    private readonly ILoginServer _loginServer;

    private readonly TimeProvider _timeProvider;

    private readonly ILogger<OnlineSessionTracker> _logger;

    private readonly Dictionary<string, DateTime> _sessionStarts = new(StringComparer.OrdinalIgnoreCase);

    private readonly object _syncRoot = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="OnlineSessionTracker"/> class.
    /// </summary>
    /// <param name="loginServer">The login server.</param>
    /// <param name="logger">The logger.</param>
    public OnlineSessionTracker(ILoginServer loginServer, ILogger<OnlineSessionTracker> logger)
        : this(loginServer, TimeProvider.System, logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="OnlineSessionTracker"/> class.
    /// </summary>
    /// <param name="loginServer">The login server.</param>
    /// <param name="timeProvider">The time provider.</param>
    /// <param name="logger">The logger.</param>
    internal OnlineSessionTracker(ILoginServer loginServer, TimeProvider timeProvider, ILogger<OnlineSessionTracker> logger)
    {
        this._loginServer = loginServer;
        this._timeProvider = timeProvider;
        this._logger = logger;
    }

    /// <summary>
    /// Updates the tracked sessions with the currently online accounts: new accounts start a session,
    /// accounts which are no longer online end it.
    /// </summary>
    /// <param name="onlineLoginNames">The login names of the currently online accounts.</param>
    public void Update(IEnumerable<string> onlineLoginNames)
    {
        var now = this._timeProvider.GetUtcNow().UtcDateTime;
        var online = new HashSet<string>(onlineLoginNames, StringComparer.OrdinalIgnoreCase);
        lock (this._syncRoot)
        {
            foreach (var gone in this._sessionStarts.Keys.Where(name => !online.Contains(name)).ToList())
            {
                this._sessionStarts.Remove(gone);
            }

            foreach (var loginName in online)
            {
                this._sessionStarts.TryAdd(loginName, now);
            }
        }
    }

    /// <summary>
    /// Gets the start (UTC) of the current session of the account.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    /// <returns>The start of the session; or <c>null</c>, if the account isn't tracked as online.</returns>
    public DateTime? GetSessionStart(string loginName)
    {
        lock (this._syncRoot)
        {
            return this._sessionStarts.TryGetValue(loginName, out var start) ? start : null;
        }
    }

    /// <summary>
    /// Gets the duration of the current session of the account.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    /// <returns>The duration of the session; or <c>null</c>, if the account isn't tracked as online.</returns>
    public TimeSpan? GetSessionDuration(string loginName)
    {
        return this.GetSessionStart(loginName) is { } start ? this.GetDuration(start) : null;
    }

    /// <summary>
    /// Gets the average duration of the current sessions.
    /// </summary>
    /// <returns>The average duration; or <c>null</c>, if no account is online.</returns>
    public TimeSpan? GetAverageSessionDuration()
    {
        List<DateTime> starts;
        lock (this._syncRoot)
        {
            starts = this._sessionStarts.Values.ToList();
        }

        return OnlineAccountStatistics.GetAverage(starts.Select(this.GetDuration));
    }

    /// <summary>
    /// Updates the tracked sessions with the accounts of the login server.
    /// </summary>
    /// <returns>The task.</returns>
    internal async Task PollAsync()
    {
        var snapshot = await this._loginServer.GetSnapshotAsync().ConfigureAwait(false);
        this.Update(snapshot?.Keys ?? Enumerable.Empty<string>());
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval, this._timeProvider);
        do
        {
            try
            {
                await this.PollAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // An exception must not end the polling, or even stop the host.
                this._logger.LogError(ex, "Couldn't poll the online accounts of the login server.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private TimeSpan GetDuration(DateTime start)
    {
        var duration = this._timeProvider.GetUtcNow().UtcDateTime - start;
        return duration < TimeSpan.Zero ? TimeSpan.Zero : duration;
    }
}
