// <copyright file="DatabaseRolePasswordTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using MUnique.OpenMU.Persistence.EntityFramework;

/// <summary>
/// Tests for the environment variables which configure the passwords of the database roles.
/// </summary>
[TestFixture]
[NonParallelizable]
public class DatabaseRolePasswordTest
{
    private static readonly string[] VariableNames =
    [
        "DB_HOST",
        "DB_ADMIN_USER",
        "DB_ADMIN_PW",
        "DB_CONFIG_PW",
        "DB_ACCOUNT_PW",
        "DB_FRIEND_PW",
        "DB_GUILD_PW",
    ];

    private readonly Dictionary<string, string?> _previousValues = new();

    /// <summary>
    /// Clears the variables, remembering their previous values.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        foreach (var name in VariableNames)
        {
            this._previousValues[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    /// <summary>
    /// Restores the previous values of the variables.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        foreach (var (name, value) in this._previousValues)
        {
            Environment.SetEnvironmentVariable(name, value);
        }
    }

    /// <summary>
    /// Tests that each role variable replaces the default password of its role in the settings of <c>ConnectionSettings.xml</c>.
    /// </summary>
    /// <param name="variableName">The name of the variable.</param>
    /// <param name="contextType">The type of the context.</param>
    /// <param name="user">The user of the role.</param>
    [TestCase("DB_CONFIG_PW", typeof(ConfigurationContext), "config")]
    [TestCase("DB_ACCOUNT_PW", typeof(AccountContext), "account")]
    [TestCase("DB_ACCOUNT_PW", typeof(TradeContext), "account")]
    [TestCase("DB_FRIEND_PW", typeof(FriendContext), "friend")]
    [TestCase("DB_GUILD_PW", typeof(GuildContext), "guild")]
    public void RoleVariableReplacesDefaultPassword(string variableName, Type contextType, string user)
    {
        Environment.SetEnvironmentVariable(variableName, "S3cret!");

        var connectionString = new ConfigFileDatabaseConnectionStringProvider().GetConnectionSetting(contextType).ConnectionString;

        Assert.That(connectionString, Is.EqualTo($"Server=localhost;Port=5432;User Id={user};Password=S3cret!;Database=openmu;Command Timeout=120;"));
    }

    /// <summary>
    /// Tests that unset or empty role variables keep the passwords of <c>ConnectionSettings.xml</c>.
    /// </summary>
    /// <param name="value">The value of all role variables.</param>
    [TestCase(null)]
    [TestCase("")]
    public void UnsetOrEmptyVariablesKeepConnectionString(string? value)
    {
        foreach (var name in VariableNames)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        foreach (var user in new[] { "config", "account", "friend", "guild" })
        {
            var connectionString = $"Server=localhost;Port=5432;User Id={user};Password={user};Database=openmu;Command Timeout=120;";
            Assert.That(DatabaseConnectionStringHelper.ApplyEnvironmentVariables(connectionString), Is.EqualTo(connectionString));
        }
    }

    /// <summary>
    /// Tests that a role variable only changes the connection string of its own role.
    /// </summary>
    [Test]
    public void RoleVariableDoesNotChangeOtherRoles()
    {
        Environment.SetEnvironmentVariable("DB_CONFIG_PW", "S3cret!");

        foreach (var user in new[] { "postgres", "account", "friend", "guild" })
        {
            var connectionString = $"Server=localhost;Port=5432;User Id={user};Password=config;Database=openmu;Command Timeout=120;";
            Assert.That(DatabaseConnectionStringHelper.ApplyEnvironmentVariables(connectionString), Is.EqualTo(connectionString));
        }
    }

    /// <summary>
    /// Tests that a role variable keeps a password which was changed in <c>ConnectionSettings.xml</c>, like <c>DB_ADMIN_PW</c> does.
    /// </summary>
    [Test]
    public void RoleVariableKeepsCustomPassword()
    {
        Environment.SetEnvironmentVariable("DB_GUILD_PW", "S3cret!");
        const string connectionString = "Server=localhost;Port=5432;User Id=guild;Password=custom;Database=openmu;Command Timeout=120;";

        Assert.That(DatabaseConnectionStringHelper.ApplyEnvironmentVariables(connectionString), Is.EqualTo(connectionString));
    }

    /// <summary>
    /// Tests that the existing admin and host variables still work, and that the admin password does not reach the roles.
    /// </summary>
    [Test]
    public void AdminAndHostVariablesStillApply()
    {
        Environment.SetEnvironmentVariable("DB_HOST", "database");
        Environment.SetEnvironmentVariable("DB_ADMIN_USER", "root");
        Environment.SetEnvironmentVariable("DB_ADMIN_PW", "AdminPw");

        Assert.That(
            DatabaseConnectionStringHelper.ApplyEnvironmentVariables("Server=localhost;Port=5432;User Id=postgres;Password=admin;Database=openmu;Command Timeout=120;"),
            Is.EqualTo("Server=database;Port=5432;User Id=root;Password=AdminPw;Database=openmu;Command Timeout=120;"));
        Assert.That(
            DatabaseConnectionStringHelper.ApplyEnvironmentVariables("Server=localhost;Port=5432;User Id=config;Password=config;Database=openmu;Command Timeout=120;"),
            Is.EqualTo("Server=database;Port=5432;User Id=config;Password=config;Database=openmu;Command Timeout=120;"));
    }

    /// <summary>
    /// Tests that the configured role password is used to create the role, encoded so that
    /// no character of it (quotes, backslashes or dollar quotes) can end the generated <c>DO</c> block.
    /// </summary>
    /// <param name="password">The configured password.</param>
    [TestCase("it's")]
    [TestCase("p$do$w")]
    [TestCase("a'b\\c$$d")]
    public void CreateRoleUsesEncodedConfiguredPassword(string password)
    {
        Environment.SetEnvironmentVariable("DB_CONFIG_PW", password);
        using var temporaryProvider = ConnectionConfigurator.UseTemporarily(new ConfigFileDatabaseConnectionStringProvider());

        var options = new DbContextOptionsBuilder()
            .UseNpgsql("Server=localhost;User Id=postgres;Password=admin;Database=openmu;")
            .ReplaceService<IMigrationsSqlGenerator, MyNpgsqlMigrationsSqlGenerator>()
            .Options;
        using var context = new DbContext(options);
        var generator = context.GetService<IMigrationsSqlGenerator>();

        var sql = string.Join(Environment.NewLine, generator.Generate([new EnsureSchemaOperation { Name = "config" }]).Select(command => command.CommandText));

        var encodedPassword = Convert.ToBase64String(Encoding.UTF8.GetBytes(password));
        Assert.That(sql, Does.Contain($"EXECUTE 'CREATE ROLE config WITH LOGIN PASSWORD ' || quote_literal(convert_from(decode('{encodedPassword}', 'base64'), 'UTF8'));"));
        Assert.That(sql, Does.Not.Contain(password));
    }
}
