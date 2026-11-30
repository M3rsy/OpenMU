// <copyright file="OnlineAccountStatistics.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// Computes the statistics which are shown on the online accounts page.
/// </summary>
public static class OnlineAccountStatistics
{
    /// <summary>
    /// Gets the start of the local day of <paramref name="now"/> in the time zone, as UTC time.
    /// </summary>
    /// <param name="now">The current point in time.</param>
    /// <param name="timeZone">The local time zone.</param>
    /// <returns>The local midnight of the current day, as UTC time.</returns>
    public static DateTime GetStartOfLocalDayUtc(DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var localDate = TimeZoneInfo.ConvertTime(now, timeZone).Date;
        var midnight = new DateTimeOffset(localDate, timeZone.GetUtcOffset(localDate));
        return midnight.UtcDateTime;
    }

    /// <summary>
    /// Gets the sample with the highest number of players since the given point in time,
    /// including the current number of players. The earliest sample wins a tie.
    /// </summary>
    /// <param name="samples">The samples of the history.</param>
    /// <param name="current">The current number of players.</param>
    /// <param name="sinceUtc">The point in time (UTC) since when samples are considered.</param>
    /// <returns>The sample with the highest number of players.</returns>
    public static OnlinePlayerSample GetPeak(IEnumerable<OnlinePlayerSample> samples, OnlinePlayerSample current, DateTime sinceUtc)
    {
        var peak = current;
        foreach (var sample in samples.Where(s => s.Timestamp >= sinceUtc).OrderBy(s => s.Timestamp))
        {
            if (sample.PlayerCount > peak.PlayerCount
                || (sample.PlayerCount == peak.PlayerCount && sample.Timestamp < peak.Timestamp))
            {
                peak = sample;
            }
        }

        return peak;
    }

    /// <summary>
    /// Gets the average of the durations.
    /// </summary>
    /// <param name="durations">The durations.</param>
    /// <returns>The average; or <c>null</c>, if there are no durations.</returns>
    public static TimeSpan? GetAverage(IEnumerable<TimeSpan> durations)
    {
        long sum = 0;
        var count = 0;
        foreach (var duration in durations)
        {
            sum += duration.Ticks;
            count++;
        }

        return count == 0 ? null : TimeSpan.FromTicks(sum / count);
    }

    /// <summary>
    /// Gets the initials of a login name, which are shown in the avatar of the account.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    /// <returns>Up to two upper case letters or digits; or <c>?</c>, if there are none.</returns>
    public static string GetInitials(string loginName)
    {
        var initials = new string(loginName.Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant();
        return initials.Length == 0 ? "?" : initials;
    }
}
