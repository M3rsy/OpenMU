// <copyright file="CastleSiegeSchedule.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Globalization;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Pure calculations of the configured weekly Castle Siege schedule for display in the admin panel.
/// </summary>
/// <remarks>
/// The configured day, hour and minute of each state are wall-clock times in the server time zone,
/// in the same way as the game logic interprets them. All inputs and results of the calculations are UTC.
/// </remarks>
public sealed class CastleSiegeSchedule
{
    private readonly TimeZoneInfo _serverTimeZone;

    /// <summary>
    /// Initializes a new instance of the <see cref="CastleSiegeSchedule"/> class.
    /// </summary>
    /// <param name="entries">The configured schedule entries.</param>
    /// <param name="serverTimeZone">The server time zone in which the configured times are interpreted.</param>
    public CastleSiegeSchedule(IEnumerable<CastleSiegeStateScheduleEntry> entries, TimeZoneInfo serverTimeZone)
    {
        this._serverTimeZone = serverTimeZone;
        this.Entries = entries
            .Where(entry => entry.Hour <= 23 && entry.Minute <= 59)
            .Select(entry => new Entry(entry.State, entry.DayOfWeek, entry.Hour, entry.Minute))
            .OrderBy(entry => entry.StartOfWeek)
            .ThenBy(entry => entry.State)
            .ToList();
    }

    /// <summary>
    /// The progress of a phase relative to the current phase.
    /// </summary>
    public enum PhaseProgress
    {
        /// <summary>
        /// The phase already passed in the current cycle.
        /// </summary>
        Done,

        /// <summary>
        /// The phase is the current one.
        /// </summary>
        Current,

        /// <summary>
        /// The phase is still to come in the current cycle.
        /// </summary>
        Upcoming,
    }

    /// <summary>
    /// Gets the valid schedule entries, ordered by their time within the week (starting on Sunday).
    /// </summary>
    public IReadOnlyList<Entry> Entries { get; }

    /// <summary>
    /// Gets the progress of a phase in the siege cycle, based on the order of the <see cref="CastleSiegeState"/> values.
    /// </summary>
    /// <param name="phase">The phase.</param>
    /// <param name="current">The current state.</param>
    /// <returns>The progress of <paramref name="phase"/>.</returns>
    public static PhaseProgress GetPhaseProgress(CastleSiegeState phase, CastleSiegeState current)
    {
        if (phase < current)
        {
            return PhaseProgress.Done;
        }

        return phase == current ? PhaseProgress.Current : PhaseProgress.Upcoming;
    }

    /// <summary>
    /// Formats a remaining duration as a compact countdown, e.g. <c>4d 05h 28m</c>.
    /// </summary>
    /// <param name="remaining">The remaining duration. Negative durations are treated as zero.</param>
    /// <returns>The formatted countdown.</returns>
    public static string FormatCountdown(TimeSpan remaining)
    {
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        var totalMinutes = (long)remaining.TotalMinutes;
        var days = totalMinutes / (24 * 60);
        var hours = (totalMinutes / 60) % 24;
        var minutes = totalMinutes % 60;
        return days > 0
            ? string.Format(CultureInfo.InvariantCulture, "{0}d {1:00}h {2:00}m", days, hours, minutes)
            : string.Format(CultureInfo.InvariantCulture, "{0:00}h {1:00}m", hours, minutes);
    }

    /// <summary>
    /// Gets the next UTC start of a state which is strictly after <paramref name="utcNow"/>.
    /// </summary>
    /// <param name="state">The state, e.g. <see cref="CastleSiegeState.Start"/> for the next battle.</param>
    /// <param name="utcNow">The current UTC time.</param>
    /// <returns>The next start; or <see langword="null"/>, if the schedule doesn't contain the state.</returns>
    public DateTime? GetNextStartUtc(CastleSiegeState state, DateTime utcNow)
    {
        if (this.Entries.FirstOrDefault(entry => entry.State == state) is not { } entry)
        {
            return null;
        }

        utcNow = utcNow.Kind == DateTimeKind.Utc ? utcNow : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow, this._serverTimeZone);
        var weekStart = DateTime.SpecifyKind(localNow.Date.AddDays(-(int)localNow.DayOfWeek), DateTimeKind.Unspecified);
        var startUtc = this.ToUtc(weekStart + entry.StartOfWeek);
        return startUtc > utcNow ? startUtc : this.ToUtc(weekStart.AddDays(7) + entry.StartOfWeek);
    }

    /// <summary>
    /// Gets the state which follows <paramref name="current"/> in the configured weekly schedule.
    /// </summary>
    /// <param name="current">The current state.</param>
    /// <returns>The next state; or <see langword="null"/>, if the current state isn't scheduled or the schedule has less than two states.</returns>
    public CastleSiegeState? GetNextState(CastleSiegeState current)
    {
        if (this.Entries.Count < 2)
        {
            return null;
        }

        for (var i = 0; i < this.Entries.Count; i++)
        {
            if (this.Entries[i].State == current)
            {
                return this.Entries[(i + 1) % this.Entries.Count].State;
            }
        }

        return null;
    }

    /// <summary>
    /// Converts a wall-clock time of the server time zone to UTC. Times inside a daylight saving gap are moved
    /// forward like in the game logic; ambiguous times resolve to the standard time.
    /// </summary>
    private DateTime ToUtc(DateTime local)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (this._serverTimeZone.IsInvalidTime(local))
        {
            return DateTime.SpecifyKind(local - this._serverTimeZone.BaseUtcOffset, DateTimeKind.Utc);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, this._serverTimeZone);
    }

    /// <summary>
    /// A configured schedule entry.
    /// </summary>
    /// <param name="State">The state which starts at the configured time.</param>
    /// <param name="DayOfWeek">The day of the week.</param>
    /// <param name="Hour">The hour (0-23).</param>
    /// <param name="Minute">The minute (0-59).</param>
    public sealed record Entry(CastleSiegeState State, DayOfWeek DayOfWeek, byte Hour, byte Minute)
    {
        /// <summary>
        /// Gets the offset of the entry from the start of the week (Sunday, 00:00).
        /// </summary>
        public TimeSpan StartOfWeek => TimeSpan.FromDays((int)this.DayOfWeek) + TimeSpan.FromHours(this.Hour) + TimeSpan.FromMinutes(this.Minute);

        /// <summary>
        /// Gets the configured time as <c>HH:mm</c>.
        /// </summary>
        public string TimeText => string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", this.Hour, this.Minute);
    }
}
