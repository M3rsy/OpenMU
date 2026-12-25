// <copyright file="DatabaseConnectionStringHelper.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework;

using System.Text.RegularExpressions;

/// <summary>
/// Shared helper to apply the <c>DB_HOST</c>, <c>DB_ADMIN_USER</c> and <c>DB_ADMIN_PW</c>
/// environment variables, and the role password variables <c>DB_CONFIG_PW</c>, <c>DB_ACCOUNT_PW</c>,
/// <c>DB_FRIEND_PW</c> and <c>DB_GUILD_PW</c>, to a connection string.
/// When the variables are not set (or empty), the connection string is left unchanged,
/// so the default passwords keep working and existing databases are unaffected.
/// </summary>
public static partial class DatabaseConnectionStringHelper
{
    /// <summary>
    /// Gets the environment variable name for the database host.
    /// </summary>
    public static string DbHostVariableName { get; } = "DB_HOST";

    /// <summary>
    /// Gets the environment variable name for the admin user.
    /// </summary>
    public static string DbAdminUserVariableName { get; } = "DB_ADMIN_USER";

    /// <summary>
    /// Gets the environment variable name for the admin password.
    /// </summary>
    public static string DbAdminPasswordVariableName { get; } = "DB_ADMIN_PW";

    /// <summary>
    /// Gets the environment variable names for the passwords of the database roles, by the default user and password of each role.
    /// The trade context uses the <c>account</c> role, too.
    /// </summary>
    public static IReadOnlyDictionary<string, string> RolePasswordVariableNames { get; } = new Dictionary<string, string>
    {
        { "config", "DB_CONFIG_PW" },
        { "account", "DB_ACCOUNT_PW" },
        { "friend", "DB_FRIEND_PW" },
        { "guild", "DB_GUILD_PW" },
    };

    /// <summary>
    /// Applies the environment variables to the connection string of the specified setting, in place.
    /// </summary>
    /// <param name="setting">The setting to adjust.</param>
    public static void ApplyEnvironmentVariables(ConnectionSetting setting)
    {
        if (setting.ConnectionString is null)
        {
            return;
        }

        setting.ConnectionString = ApplyEnvironmentVariables(setting.ConnectionString);
    }

    /// <summary>
    /// Applies the environment variables to the specified connection string.
    /// </summary>
    /// <param name="connectionString">The connection string.</param>
    /// <returns>The adjusted connection string.</returns>
    public static string ApplyEnvironmentVariables(string connectionString)
    {
        if (Environment.GetEnvironmentVariable(DbHostVariableName) is { } dbHost
            && !string.IsNullOrEmpty(dbHost))
        {
            connectionString = ServerRegex().Replace(connectionString, $"Server={dbHost};");
        }

        if (connectionString.Contains("User Id=postgres;", StringComparison.Ordinal))
        {
            if (Environment.GetEnvironmentVariable(DbAdminUserVariableName) is { } dbAdminUser
                && !string.IsNullOrEmpty(dbAdminUser))
            {
                connectionString = connectionString.Replace("User Id=postgres;", $"User Id={dbAdminUser};", StringComparison.Ordinal);
            }

            if (Environment.GetEnvironmentVariable(DbAdminPasswordVariableName) is { } dbAdminPassword
                && !string.IsNullOrEmpty(dbAdminPassword))
            {
                connectionString = connectionString.Replace("Password=admin;", $"Password={dbAdminPassword};", StringComparison.Ordinal);
            }
        }

        foreach (var (role, variableName) in RolePasswordVariableNames)
        {
            if (connectionString.Contains($"User Id={role};", StringComparison.Ordinal)
                && Environment.GetEnvironmentVariable(variableName) is { } rolePassword
                && !string.IsNullOrEmpty(rolePassword))
            {
                connectionString = connectionString.Replace($"Password={role};", $"Password={rolePassword};", StringComparison.Ordinal);
            }
        }

        return connectionString;
    }

    [GeneratedRegex("Server=[^;]+;")]
    private static partial Regex ServerRegex();
}
