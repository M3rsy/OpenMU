// <copyright file="OnlineSessionTrackerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.OnlineAccounts;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Tests.Dashboard;

/// <summary>
/// Tests for the <see cref="OnlineSessionTracker"/>.
/// </summary>
[TestFixture]
public class OnlineSessionTrackerTests
{
    /// <summary>
    /// A session starts when the account is first seen online, and keeps its start while it stays online.
    /// </summary>
    [Test]
    public void SessionStartsWhenFirstSeen()
    {
        var time = new ManualTimeProvider();
        var start = time.UtcNow;
        using var tracker = CreateTracker(time);

        tracker.Update(["alice"]);
        time.UtcNow = start.AddMinutes(10);
        tracker.Update(["alice", "bob"]);
        time.UtcNow = start.AddMinutes(25);

        Assert.That(tracker.GetSessionStart("ALICE"), Is.EqualTo(start.UtcDateTime));
        Assert.That(tracker.GetSessionDuration("alice"), Is.EqualTo(TimeSpan.FromMinutes(25)));
        Assert.That(tracker.GetSessionDuration("bob"), Is.EqualTo(TimeSpan.FromMinutes(15)));
        Assert.That(tracker.GetAverageSessionDuration(), Is.EqualTo(TimeSpan.FromMinutes(20)));
    }

    /// <summary>
    /// An account which went offline is forgotten, and starts a new session when it comes back.
    /// </summary>
    [Test]
    public void SessionEndsWhenAccountIsGone()
    {
        var time = new ManualTimeProvider();
        var start = time.UtcNow;
        using var tracker = CreateTracker(time);

        tracker.Update(["alice"]);
        time.UtcNow = start.AddMinutes(10);
        tracker.Update([]);

        Assert.That(tracker.GetSessionDuration("alice"), Is.Null);
        Assert.That(tracker.GetAverageSessionDuration(), Is.Null);

        time.UtcNow = start.AddMinutes(20);
        tracker.Update(["alice"]);
        time.UtcNow = start.AddMinutes(21);

        Assert.That(tracker.GetSessionDuration("alice"), Is.EqualTo(TimeSpan.FromMinutes(1)));
    }

    /// <summary>
    /// The background poll reads the accounts from the login server.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task PollReadsTheLoginServerAsync()
    {
        var time = new ManualTimeProvider();
        var loginServer = new Mock<ILoginServer>();
        loginServer.Setup(s => s.GetSnapshotAsync()).Returns(
            new ValueTask<Dictionary<string, byte>>(new Dictionary<string, byte> { ["alice"] = 1 }));
        using var tracker = new OnlineSessionTracker(loginServer.Object, time, NullLogger<OnlineSessionTracker>.Instance);

        await tracker.PollAsync().ConfigureAwait(false);

        Assert.That(tracker.GetSessionStart("alice"), Is.EqualTo(time.UtcNow.UtcDateTime));
    }

    private static OnlineSessionTracker CreateTracker(TimeProvider time)
    {
        return new OnlineSessionTracker(Mock.Of<ILoginServer>(), time, NullLogger<OnlineSessionTracker>.Instance);
    }
}
