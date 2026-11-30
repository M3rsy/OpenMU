// <copyright file="ServerUptimeTracker.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Threading;
using Microsoft.Extensions.Hosting;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Tracks since when the <see cref="IManageableServer"/>s of the <see cref="IServerProvider"/> are started,
/// so that the admin panel can show their uptime.
/// </summary>
/// <remarks>
/// The servers don't provide their start time, so the tracker remembers the moment in which it observes
/// a server becoming <see cref="ServerState.Started"/>. A server which already runs when the tracker starts
/// is counted from the start of the tracker. The times are kept in memory only.
/// </remarks>
public sealed class ServerUptimeTracker : IHostedService, IDisposable
{
    private readonly IServerProvider _serverProvider;

    private readonly TimeProvider _timeProvider;

    private readonly ConcurrentDictionary<(ServerType Type, int Id), DateTimeOffset> _startTimes = new();

    private readonly HashSet<IManageableServer> _observedServers = new();

    private readonly object _syncRoot = new();

    private bool _isAttached;

    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerUptimeTracker"/> class.
    /// </summary>
    /// <param name="serverProvider">The server provider.</param>
    public ServerUptimeTracker(IServerProvider serverProvider)
        : this(serverProvider, TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerUptimeTracker"/> class.
    /// </summary>
    /// <param name="serverProvider">The server provider.</param>
    /// <param name="timeProvider">The time provider.</param>
    internal ServerUptimeTracker(IServerProvider serverProvider, TimeProvider timeProvider)
    {
        this._serverProvider = serverProvider;
        this._timeProvider = timeProvider;
    }

    /// <summary>
    /// Gets the uptime of the server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The uptime of the server; or <c>null</c>, if it isn't started.</returns>
    public TimeSpan? GetUptime(IManageableServer server)
    {
        this.EnsureAttached();
        if (server.ServerState != ServerState.Started)
        {
            return null;
        }

        var startTime = this._startTimes.GetOrAdd((server.Type, server.Id), _ => this._timeProvider.GetUtcNow());
        var uptime = this._timeProvider.GetUtcNow() - startTime;
        return uptime < TimeSpan.Zero ? TimeSpan.Zero : uptime;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        this.EnsureAttached();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public void Dispose()
    {
        lock (this._syncRoot)
        {
            if (this._isDisposed)
            {
                return;
            }

            this._isDisposed = true;
            if (this._isAttached)
            {
                this._serverProvider.PropertyChanged -= this.OnServerProviderPropertyChanged;
            }

            foreach (var server in this._observedServers)
            {
                server.PropertyChanged -= this.OnServerPropertyChanged;
            }

            this._observedServers.Clear();
        }
    }

    private void EnsureAttached()
    {
        lock (this._syncRoot)
        {
            if (this._isAttached || this._isDisposed)
            {
                return;
            }

            this._isAttached = true;
            this._serverProvider.PropertyChanged += this.OnServerProviderPropertyChanged;
            this.ObserveServers();
        }
    }

    private void OnServerProviderPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IServerProvider.Servers))
        {
            lock (this._syncRoot)
            {
                if (!this._isDisposed)
                {
                    this.ObserveServers();
                }
            }
        }
    }

    private void ObserveServers()
    {
        foreach (var server in this._serverProvider.Servers)
        {
            if (this._observedServers.Add(server))
            {
                server.PropertyChanged += this.OnServerPropertyChanged;
                this.UpdateStartTime(server);
            }
        }
    }

    private void OnServerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is IManageableServer server
            && (e.PropertyName is nameof(IManageableServer.ServerState) or null or ""))
        {
            this.UpdateStartTime(server);
        }
    }

    private void UpdateStartTime(IManageableServer server)
    {
        var key = (server.Type, server.Id);
        if (server.ServerState == ServerState.Started)
        {
            this._startTimes.TryAdd(key, this._timeProvider.GetUtcNow());
        }
        else
        {
            this._startTimes.TryRemove(key, out _);
        }
    }
}
