// <copyright file="OnlineAccountStatisticsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.OnlineAccounts;

using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// Tests for the <see cref="OnlineAccountStatistics"/>.
/// </summary>
[TestFixture]
public class OnlineAccountStatisticsTests
{
    private static readonly TimeZoneInfo PlusTwoHours = TimeZoneInfo.CreateCustomTimeZone("Test+2", TimeSpan.FromHours(2), "Test+2", "Test+2");

    /// <summary>
    /// The start of the local day is the local midnight, expressed in UTC.
    /// </summary>
    [Test]
    public void StartOfLocalDayIsLocalMidnightInUtc()
    {
        var now = new DateTimeOffset(2026, 11, 30, 1, 30, 0, TimeSpan.Zero); // 03:30 local

        var start = OnlineAccountStatistics.GetStartOfLocalDayUtc(now, PlusTwoHours);

        Assert.That(start, Is.EqualTo(new DateTime(2026, 11, 29, 22, 0, 0, DateTimeKind.Utc)));
        Assert.That(start.Kind, Is.EqualTo(DateTimeKind.Utc));
    }

    /// <summary>
    /// The peak only considers samples since the given point in time and the current count,
    /// and the earliest sample wins a tie.
    /// </summary>
    [Test]
    public void PeakConsidersSamplesSinceStartAndTheCurrentCount()
    {
        var since = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
        var samples = new[]
        {
            new OnlinePlayerSample(since.AddHours(-1), 99),
            new OnlinePlayerSample(since.AddHours(1), 12),
            new OnlinePlayerSample(since.AddHours(2), 30),
            new OnlinePlayerSample(since.AddHours(3), 30),
        };

        var peak = OnlineAccountStatistics.GetPeak(samples, new OnlinePlayerSample(since.AddHours(4), 5), since);

        Assert.That(peak, Is.EqualTo(new OnlinePlayerSample(since.AddHours(2), 30)));
    }

    /// <summary>
    /// Without samples of today, the current count is the peak.
    /// </summary>
    [Test]
    public void PeakWithoutSamplesIsTheCurrentCount()
    {
        var since = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
        var current = new OnlinePlayerSample(since.AddMinutes(5), 3);

        Assert.That(OnlineAccountStatistics.GetPeak([], current, since), Is.EqualTo(current));
    }

    /// <summary>
    /// The average of no durations is unknown; otherwise it's the arithmetic mean.
    /// </summary>
    [Test]
    public void AverageOfDurations()
    {
        Assert.That(OnlineAccountStatistics.GetAverage([]), Is.Null);
        Assert.That(
            OnlineAccountStatistics.GetAverage([TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(30)]),
            Is.EqualTo(TimeSpan.FromMinutes(20)));
    }

    /// <summary>
    /// The initials are the first two letters or digits of the login name, upper case.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    /// <param name="expected">The expected initials.</param>
    [TestCase("tester", "TE")]
    [TestCase("x", "X")]
    [TestCase("_a.b9", "AB")]
    [TestCase("", "?")]
    public void InitialsOfLoginName(string loginName, string expected)
    {
        Assert.That(OnlineAccountStatistics.GetInitials(loginName), Is.EqualTo(expected));
    }
}
