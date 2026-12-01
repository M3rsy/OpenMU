// <copyright file="ServerStatistics.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using MUnique.OpenMU.Interfaces;

/// <summary>
/// Calculates statistics about the <see cref="IManageableServer"/>s.
/// </summary>
public static class ServerStatistics
{
    /// <summary>
    /// The load in percent above which the load of a server is high.
    /// </summary>
    public const int HighLoadPercentage = 80;

    /// <summary>
    /// Gets the number of players which are online on the game servers.
    /// </summary>
    /// <param name="servers">The servers.</param>
    /// <returns>The number of players which are online on the game servers.</returns>
    public static int GetOnlinePlayerCount(IEnumerable<IManageableServer> servers)
    {
        return servers
            .Where(s => s.Type == ServerType.GameServer && s.ServerState != ServerState.Timeout)
            .Sum(s => s.CurrentConnections);
    }

    /// <summary>
    /// Gets the number of players which can be online on the started game servers.
    /// </summary>
    /// <param name="servers">The servers.</param>
    /// <returns>
    /// The number of players which can be online on the started game servers;
    /// or <c>null</c>, if one of them doesn't limit the number of players.
    /// </returns>
    public static int? GetPlayerCapacity(IEnumerable<IManageableServer> servers)
    {
        long capacity = 0;
        foreach (var server in servers.Where(s => s.Type == ServerType.GameServer && s.ServerState == ServerState.Started))
        {
            if (server.MaximumConnections == int.MaxValue)
            {
                return null;
            }

            capacity += server.MaximumConnections;
        }

        return (int)Math.Min(capacity, int.MaxValue);
    }

    /// <summary>
    /// Gets the number of players which can be online on all game servers, including the stopped ones.
    /// </summary>
    /// <param name="servers">The servers.</param>
    /// <returns>
    /// The number of players which can be online on all game servers;
    /// or <c>null</c>, if one of them doesn't limit the number of players.
    /// </returns>
    public static int? GetTotalPlayerCapacity(IEnumerable<IManageableServer> servers)
    {
        long capacity = 0;
        foreach (var server in servers.Where(s => s.Type == ServerType.GameServer))
        {
            if (server.MaximumConnections == int.MaxValue)
            {
                return null;
            }

            capacity += server.MaximumConnections;
        }

        return (int)Math.Min(capacity, int.MaxValue);
    }

    /// <summary>
    /// Gets the load of the server, which is the percentage of its used connection slots.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The load in percent, between 0 and 100; or <c>null</c>, if the server doesn't limit its connections.</returns>
    public static int? GetLoadPercentage(IManageableServer server)
    {
        if (server.MaximumConnections is <= 0 or int.MaxValue)
        {
            return null;
        }

        var percentage = (int)(100L * server.CurrentConnections / server.MaximumConnections);
        return Math.Clamp(percentage, 0, 100);
    }

    /// <summary>
    /// Determines whether the load of the server is high, i.e. above <see cref="HighLoadPercentage"/>.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns><c>true</c>, if the load of the server is high.</returns>
    public static bool IsHighLoad(IManageableServer server)
    {
        if (server.MaximumConnections is <= 0 or int.MaxValue)
        {
            return false;
        }

        return 100L * server.CurrentConnections > (long)HighLoadPercentage * server.MaximumConnections;
    }

    /// <summary>
    /// Formats the uptime of a server with its two most significant units, e.g. <c>2d 4h</c>.
    /// </summary>
    /// <param name="uptime">The uptime.</param>
    /// <returns>The formatted uptime.</returns>
    public static string FormatUptime(TimeSpan uptime)
    {
        if (uptime.TotalDays >= 1)
        {
            return string.Format(Properties.Resources.ServerUptimeDaysHours, (int)uptime.TotalDays, uptime.Hours);
        }

        if (uptime.TotalHours >= 1)
        {
            return string.Format(Properties.Resources.ServerUptimeHoursMinutes, (int)uptime.TotalHours, uptime.Minutes);
        }

        return string.Format(Properties.Resources.ServerUptimeMinutes, Math.Max(0, uptime.Minutes));
    }
}
