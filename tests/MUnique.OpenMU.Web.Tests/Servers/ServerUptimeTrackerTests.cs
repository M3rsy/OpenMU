// <copyright file="ServerUptimeTrackerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Servers;

using System.ComponentModel;
using System.Threading;
using Moq;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Tests.Dashboard;

/// <summary>
/// Tests for the <see cref="ServerUptimeTracker"/>.
/// </summary>
[TestFixture]
public class ServerUptimeTrackerTests
{
    /// <summary>
    /// The uptime of a server which is started while the tracker runs is counted from the moment it was started.
    /// </summary>
    [Test]
    public async Task UptimeIsCountedFromTheStartAsync()
    {
        var timeProvider = new ManualTimeProvider();
        var server = TestServers.CreateMock(ServerType.GameServer, ServerState.Stopped, 0);
        using var tracker = new ServerUptimeTracker(CreateProvider(server.Object).Object, timeProvider);
        await tracker.StartAsync(CancellationToken.None).ConfigureAwait(false);

        timeProvider.UtcNow += TimeSpan.FromMinutes(10);
        ChangeState(server, ServerState.Started);
        timeProvider.UtcNow += TimeSpan.FromMinutes(5);

        Assert.That(tracker.GetUptime(server.Object), Is.EqualTo(TimeSpan.FromMinutes(5)));
    }

    /// <summary>
    /// A server which is not started has no uptime, and a restart counts from the new start.
    /// </summary>
    [Test]
    public async Task StoppedServerHasNoUptimeAsync()
    {
        var timeProvider = new ManualTimeProvider();
        var server = TestServers.CreateMock(ServerType.GameServer, ServerState.Started, 0);
        using var tracker = new ServerUptimeTracker(CreateProvider(server.Object).Object, timeProvider);
        await tracker.StartAsync(CancellationToken.None).ConfigureAwait(false);

        timeProvider.UtcNow += TimeSpan.FromMinutes(10);
        ChangeState(server, ServerState.Stopped);
        Assert.That(tracker.GetUptime(server.Object), Is.Null);

        ChangeState(server, ServerState.Started);
        timeProvider.UtcNow += TimeSpan.FromMinutes(2);
        Assert.That(tracker.GetUptime(server.Object), Is.EqualTo(TimeSpan.FromMinutes(2)));
    }

    /// <summary>
    /// A server which already runs when the tracker starts is counted from the start of the tracker.
    /// </summary>
    [Test]
    public void RunningServerIsCountedFromTheStartOfTheTracker()
    {
        var timeProvider = new ManualTimeProvider();
        var server = TestServers.CreateMock(ServerType.ConnectServer, ServerState.Started, 0);
        using var tracker = new ServerUptimeTracker(CreateProvider(server.Object).Object, timeProvider);

        Assert.That(tracker.GetUptime(server.Object), Is.EqualTo(TimeSpan.Zero));
        timeProvider.UtcNow += TimeSpan.FromHours(3);
        Assert.That(tracker.GetUptime(server.Object), Is.EqualTo(TimeSpan.FromHours(3)));
    }

    /// <summary>
    /// Servers which are added to the server provider later are tracked, too.
    /// </summary>
    [Test]
    public async Task AddedServersAreTrackedAsync()
    {
        var timeProvider = new ManualTimeProvider();
        var servers = new List<IManageableServer>();
        var provider = new Mock<IServerProvider>();
        provider.SetupGet(p => p.Servers).Returns(() => servers.ToList());
        using var tracker = new ServerUptimeTracker(provider.Object, timeProvider);
        await tracker.StartAsync(CancellationToken.None).ConfigureAwait(false);

        var server = TestServers.CreateMock(ServerType.GameServer, ServerState.Stopped, 0, id: 1);
        servers.Add(server.Object);
        provider.Raise(p => p.PropertyChanged += null, new PropertyChangedEventArgs(nameof(IServerProvider.Servers)));
        ChangeState(server, ServerState.Started);
        timeProvider.UtcNow += TimeSpan.FromMinutes(1);

        Assert.That(tracker.GetUptime(server.Object), Is.EqualTo(TimeSpan.FromMinutes(1)));
    }

    private static Mock<IServerProvider> CreateProvider(params IManageableServer[] servers)
    {
        var provider = new Mock<IServerProvider>();
        provider.SetupGet(p => p.Servers).Returns(servers.ToList());
        return provider;
    }

    private static void ChangeState(Mock<IManageableServer> server, ServerState state)
    {
        server.Setup(s => s.ServerState).Returns(state);
        server.Raise(s => s.PropertyChanged += null, new PropertyChangedEventArgs(nameof(IManageableServer.ServerState)));
    }
}
