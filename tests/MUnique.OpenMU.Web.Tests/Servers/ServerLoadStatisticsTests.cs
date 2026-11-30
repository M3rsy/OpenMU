// <copyright file="ServerLoadStatisticsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Servers;

using System.Globalization;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Tests.Dashboard;

/// <summary>
/// Tests for the statistics of the <see cref="ServerStatistics"/> which are shown on the servers page.
/// </summary>
[TestFixture]
public class ServerLoadStatisticsTests
{
    /// <summary>
    /// The load is the percentage of the used player slots.
    /// </summary>
    /// <param name="current">The current connections.</param>
    /// <param name="maximum">The maximum connections.</param>
    /// <param name="expected">The expected percentage.</param>
    [TestCase(12, 500, 2)]
    [TestCase(450, 500, 90)]
    [TestCase(600, 500, 100)]
    [TestCase(0, 500, 0)]
    public void LoadPercentageIsCalculated(int current, int maximum, int expected)
    {
        var server = TestServers.Create(ServerType.GameServer, ServerState.Started, current, maximum);

        Assert.That(ServerStatistics.GetLoadPercentage(server), Is.EqualTo(expected));
    }

    /// <summary>
    /// A server without a player limit has no load.
    /// </summary>
    /// <param name="maximum">The maximum connections.</param>
    [TestCase(int.MaxValue)]
    [TestCase(0)]
    public void UnlimitedServerHasNoLoad(int maximum)
    {
        var server = TestServers.Create(ServerType.GameServer, ServerState.Started, 10, maximum);

        Assert.That(ServerStatistics.GetLoadPercentage(server), Is.Null);
        Assert.That(ServerStatistics.IsHighLoad(server), Is.False);
    }

    /// <summary>
    /// A load above 80 percent is high.
    /// </summary>
    /// <param name="current">The current connections.</param>
    /// <param name="expected">The expected result.</param>
    [TestCase(400, false)]
    [TestCase(401, true)]
    public void LoadAboveEightyPercentIsHigh(int current, bool expected)
    {
        var server = TestServers.Create(ServerType.GameServer, ServerState.Started, current, 500);

        Assert.That(ServerStatistics.IsHighLoad(server), Is.EqualTo(expected));
    }

    /// <summary>
    /// The total capacity includes all game servers, also the stopped ones, but no other server types.
    /// </summary>
    [Test]
    public void TotalCapacityIncludesAllGameServers()
    {
        var servers = new[]
        {
            TestServers.Create(ServerType.GameServer, ServerState.Started, 10, 500),
            TestServers.Create(ServerType.GameServer, ServerState.Stopped, 0, 300),
            TestServers.Create(ServerType.ConnectServer, ServerState.Started, 3, 100),
        };

        Assert.That(ServerStatistics.GetTotalPlayerCapacity(servers), Is.EqualTo(800));
    }

    /// <summary>
    /// The total capacity is unknown when one game server doesn't limit the number of players.
    /// </summary>
    [Test]
    public void TotalCapacityIsUnknownForUnlimitedServers()
    {
        var servers = new[]
        {
            TestServers.Create(ServerType.GameServer, ServerState.Started, 10, 500),
            TestServers.Create(ServerType.GameServer, ServerState.Stopped, 0, int.MaxValue),
        };

        Assert.That(ServerStatistics.GetTotalPlayerCapacity(servers), Is.Null);
    }

    /// <summary>
    /// The uptime is formatted with its two most significant units.
    /// </summary>
    /// <param name="days">The days.</param>
    /// <param name="hours">The hours.</param>
    /// <param name="minutes">The minutes.</param>
    /// <param name="seconds">The seconds.</param>
    /// <param name="expected">The expected text.</param>
    [TestCase(0, 0, 0, 30, "0m")]
    [TestCase(0, 0, 42, 0, "42m")]
    [TestCase(0, 5, 3, 0, "5h 3m")]
    [TestCase(2, 4, 59, 0, "2d 4h")]
    public void UptimeIsFormatted(int days, int hours, int minutes, int seconds, string expected)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        try
        {
            Assert.That(ServerStatistics.FormatUptime(new TimeSpan(days, hours, minutes, seconds)), Is.EqualTo(expected));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }
}
