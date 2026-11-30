// <copyright file="CastleSiegeScheduleTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.CastleSiege;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// Tests for the admin panel's <see cref="CastleSiegeSchedule"/>.
/// </summary>
[TestFixture]
public class CastleSiegeScheduleTests
{
    /// <summary>
    /// Entries are ordered by their time within the week, starting on Sunday.
    /// </summary>
    [Test]
    public void EntriesAreOrderedByTimeOfWeek()
    {
        var schedule = CreateSchedule(TimeZoneInfo.Utc);

        Assert.That(
            schedule.Entries.Select(entry => entry.State),
            Is.EqualTo(new[] { CastleSiegeState.Idle1, CastleSiegeState.RegisterGuild, CastleSiegeState.Start, CastleSiegeState.End }));
        Assert.That(schedule.Entries[2].TimeText, Is.EqualTo("20:00"));
    }

    /// <summary>
    /// The next battle is the next start of <see cref="CastleSiegeState.Start"/> after now, in the same or the next week.
    /// </summary>
    [Test]
    public void NextBattleIsCalculatedFromTheSchedule()
    {
        var schedule = CreateSchedule(TimeZoneInfo.Utc);

        // 2026-11-30 is a Monday.
        var monday = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        Assert.That(schedule.GetNextStartUtc(CastleSiegeState.Start, monday), Is.EqualTo(new DateTime(2026, 12, 5, 20, 0, 0, DateTimeKind.Utc)));

        var afterBattleStart = new DateTime(2026, 12, 5, 20, 0, 0, DateTimeKind.Utc);
        Assert.That(schedule.GetNextStartUtc(CastleSiegeState.Start, afterBattleStart), Is.EqualTo(new DateTime(2026, 12, 12, 20, 0, 0, DateTimeKind.Utc)));

        Assert.That(schedule.GetNextStartUtc(CastleSiegeState.Notify, monday), Is.Null);
    }

    /// <summary>
    /// The configured times are interpreted in the server time zone.
    /// </summary>
    [Test]
    public void NextBattleRespectsTheServerTimeZone()
    {
        var plusTwo = TimeZoneInfo.CreateCustomTimeZone("plus-two", TimeSpan.FromHours(2), "plus-two", "plus-two");
        var schedule = CreateSchedule(plusTwo);

        var monday = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        Assert.That(schedule.GetNextStartUtc(CastleSiegeState.Start, monday), Is.EqualTo(new DateTime(2026, 12, 5, 18, 0, 0, DateTimeKind.Utc)));
    }

    /// <summary>
    /// The next state follows the schedule order and wraps around at the end of the week.
    /// </summary>
    [Test]
    public void NextStateFollowsTheScheduleOrder()
    {
        var schedule = CreateSchedule(TimeZoneInfo.Utc);

        Assert.That(schedule.GetNextState(CastleSiegeState.RegisterGuild), Is.EqualTo(CastleSiegeState.Start));
        Assert.That(schedule.GetNextState(CastleSiegeState.End), Is.EqualTo(CastleSiegeState.Idle1));
        Assert.That(schedule.GetNextState(CastleSiegeState.Notify), Is.Null, "A state which isn't scheduled has no known successor.");
        Assert.That(new CastleSiegeSchedule([], TimeZoneInfo.Utc).GetNextState(CastleSiegeState.Idle1), Is.Null);
    }

    /// <summary>
    /// The phase progress follows the order of the state values.
    /// </summary>
    [Test]
    public void PhaseProgressFollowsTheStateOrder()
    {
        Assert.That(CastleSiegeSchedule.GetPhaseProgress(CastleSiegeState.RegisterGuild, CastleSiegeState.RegisterMark), Is.EqualTo(CastleSiegeSchedule.PhaseProgress.Done));
        Assert.That(CastleSiegeSchedule.GetPhaseProgress(CastleSiegeState.RegisterMark, CastleSiegeState.RegisterMark), Is.EqualTo(CastleSiegeSchedule.PhaseProgress.Current));
        Assert.That(CastleSiegeSchedule.GetPhaseProgress(CastleSiegeState.Start, CastleSiegeState.RegisterMark), Is.EqualTo(CastleSiegeSchedule.PhaseProgress.Upcoming));
    }

    /// <summary>
    /// The countdown is formatted compactly with days, hours and minutes.
    /// </summary>
    [Test]
    public void CountdownIsFormattedCompactly()
    {
        Assert.That(CastleSiegeSchedule.FormatCountdown(new TimeSpan(4, 5, 28, 59)), Is.EqualTo("4d 05h 28m"));
        Assert.That(CastleSiegeSchedule.FormatCountdown(new TimeSpan(0, 3, 7, 0)), Is.EqualTo("03h 07m"));
        Assert.That(CastleSiegeSchedule.FormatCountdown(TimeSpan.FromMinutes(-5)), Is.EqualTo("00h 00m"));
    }

    private static CastleSiegeSchedule CreateSchedule(TimeZoneInfo timeZone)
    {
        return new CastleSiegeSchedule(
            [
                CreateEntry(CastleSiegeState.Start, DayOfWeek.Saturday, 20, 0),
                CreateEntry(CastleSiegeState.RegisterGuild, DayOfWeek.Monday, 0, 0),
                CreateEntry(CastleSiegeState.End, DayOfWeek.Saturday, 22, 0),
                CreateEntry(CastleSiegeState.Idle1, DayOfWeek.Sunday, 0, 0),
            ],
            timeZone);
    }

    private static CastleSiegeStateScheduleEntry CreateEntry(CastleSiegeState state, DayOfWeek day, byte hour, byte minute)
    {
        return new CastleSiegeStateScheduleEntry { State = state, DayOfWeek = day, Hour = hour, Minute = minute };
    }
}
