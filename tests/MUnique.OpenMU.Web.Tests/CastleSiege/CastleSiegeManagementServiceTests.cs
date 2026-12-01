// <copyright file="CastleSiegeManagementServiceTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.CastleSiege;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.Tests.Guilds;

/// <summary>
/// Tests for the display data which the <see cref="AdminPanel.Services.CastleSiegeManagementService"/> provides.
/// </summary>
[TestFixture]
public class CastleSiegeManagementServiceTests
{
    /// <summary>
    /// The map name is a localized string; the configuration returns its translation for the current UI culture,
    /// not the raw value with all translations.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task GetConfigurationTranslatesTheMapNameAsync()
    {
        await using var environment = await CastleSiegeTestEnvironment.CreateAsync(new InMemoryPersistenceContextProvider(), "Valley of Loren||de=Tal von Loren").ConfigureAwait(false);
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("en");
            Assert.That(environment.Management.GetConfiguration(CastleSiegeTestEnvironment.ServerId)!.MapName, Is.EqualTo("Valley of Loren"));

            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("de");
            Assert.That(environment.Management.GetConfiguration(CastleSiegeTestEnvironment.ServerId)!.MapName, Is.EqualTo("Tal von Loren"));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    /// <summary>
    /// The configuration exposes the siege map name, the server time zone and the configured schedule.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task GetConfigurationReturnsMapNameAndScheduleAsync()
    {
        await using var environment = await CastleSiegeTestEnvironment.CreateAsync(new InMemoryPersistenceContextProvider(), "Valley of Loren").ConfigureAwait(false);

        var configuration = environment.Management.GetConfiguration(CastleSiegeTestEnvironment.ServerId);

        Assert.That(configuration, Is.Not.Null);
        Assert.That(configuration!.MapName, Is.EqualTo("Valley of Loren"));
        Assert.That(configuration.ServerTimeZone, Is.EqualTo(TimeZoneInfo.Utc));
        Assert.That(
            configuration.Schedule.Select(entry => entry.State),
            Is.EquivalentTo(new[] { CastleSiegeState.RegisterGuild, CastleSiegeState.Start, CastleSiegeState.End }));
        Assert.That(environment.Management.GetConfiguration(99), Is.Null, "An unknown game server has no configuration.");
    }

    /// <summary>
    /// The guild details contain the master, the alliance and the logo of each requested guild.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task GetGuildDetailsReturnsMasterAllianceAndLogoAsync()
    {
        var persistence = new InMemoryPersistenceContextProvider();
        var alphaId = await GuildTestData.CreateGuildAsync(persistence, "Alpha").ConfigureAwait(false);
        var bravoId = await GuildTestData.CreateGuildAsync(persistence, "Bravo", allianceMasterId: alphaId).ConfigureAwait(false);
        var loneId = await GuildTestData.CreateGuildAsync(persistence, "Lone").ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(persistence, alphaId, "AlphaBoss", GuildPosition.GuildMaster).ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(persistence, bravoId, "BravoBoss", GuildPosition.GuildMaster).ConfigureAwait(false);
        await using var environment = await CastleSiegeTestEnvironment.CreateAsync(persistence).ConfigureAwait(false);

        var details = await environment.Management.GetGuildDetailsAsync(CastleSiegeTestEnvironment.ServerId, [alphaId, bravoId, loneId, Guid.NewGuid()]).ConfigureAwait(false);

        Assert.That(details.Keys, Is.EquivalentTo(new[] { alphaId, bravoId, loneId }), "Unknown guilds are omitted.");
        Assert.That(details[alphaId].MasterName, Is.EqualTo("AlphaBoss"));
        Assert.That(details[alphaId].AllianceGuildId, Is.EqualTo(alphaId), "An alliance master belongs to its own alliance.");
        Assert.That(details[alphaId].AllianceName, Is.EqualTo("Alpha"));
        Assert.That(details[bravoId].MasterName, Is.EqualTo("BravoBoss"));
        Assert.That(details[bravoId].AllianceGuildId, Is.EqualTo(alphaId));
        Assert.That(details[bravoId].AllianceName, Is.EqualTo("Alpha"));
        Assert.That(details[loneId].MasterName, Is.Null);
        Assert.That(details[loneId].AllianceGuildId, Is.Null);
        Assert.That(await environment.Management.GetGuildDetailsAsync(99, [alphaId]).ConfigureAwait(false), Is.Empty);
    }
}
