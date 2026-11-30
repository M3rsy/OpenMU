// <copyright file="CastleSiegeManagementPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.CastleSiege;

using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Guilds;
using MUnique.OpenMU.Web.Tests.Mcp;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>
/// Tests for the redesigned <see cref="CastleSiegeManagement"/> page.
/// </summary>
[TestFixture]
public class CastleSiegeManagementPageTests
{
    /// <summary>
    /// The page shows the owner, the next battle, the phase stepper, the registrations with roles and marks,
    /// the taxes and the weekly schedule, and keeps the existing administration actions.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ShowsTheSiegeOverviewAndKeepsTheAdministrationAsync()
    {
        var persistence = new InMemoryPersistenceContextProvider();
        var alphaId = await GuildTestData.CreateGuildAsync(persistence, "Alpha").ConfigureAwait(false);
        var bravoId = await GuildTestData.CreateGuildAsync(persistence, "Bravo", allianceMasterId: alphaId).ConfigureAwait(false);
        var charlieId = await GuildTestData.CreateGuildAsync(persistence, "Charlie").ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(persistence, alphaId, "AlphaBoss", GuildPosition.GuildMaster).ConfigureAwait(false);
        await GuildTestData.AddMemberAsync(persistence, charlieId, "CharlieBoss", GuildPosition.GuildMaster).ConfigureAwait(false);
        await using var environment = await CastleSiegeTestEnvironment.CreateAsync(persistence, "Valley of Loren").ConfigureAwait(false);
        environment.SetOwner(alphaId);
        environment.Register(bravoId, "Bravo", 10, 1);
        environment.Register(charlieId, "Charlie", 40, 2);
        using var context = CreateContext(environment, new Mock<IToastService>());

        var page = context.Render<CastleSiegeManagement>();

        page.WaitForAssertion(() =>
        {
            Assert.That(page.Find(".castle-siege-subtitle").TextContent, Is.EqualTo(string.Format(Resources.CastleSiegeSubtitle, "Valley of Loren")));
            Assert.That(page.Find(".castle-siege-owner-name").TextContent.Trim(), Is.EqualTo("Alpha"));
            Assert.That(page.Find(".castle-siege-lord").TextContent, Is.EqualTo(string.Format(Resources.CastleSiegeLord, "AlphaBoss")));
            Assert.That(page.Find(".castle-siege-countdown").TextContent, Does.StartWith(string.Format(Resources.CastleSiegeCountdown, string.Empty)));
        });

        var state = environment.Context.CurrentState;
        var steps = page.FindAll(".castle-siege-step");
        Assert.That(steps, Has.Count.EqualTo(Enum.GetValues<CastleSiegeState>().Length));
        Assert.That(page.Find(".castle-siege-step[aria-current=step]").ClassList, Does.Contain("castle-siege-step-current"));
        Assert.That(steps[0].ClassList, Does.Contain(state == CastleSiegeState.Idle1 ? "castle-siege-step-current" : "castle-siege-step-done"));
        Assert.That(page.Find(".castle-siege-phase-badge").TextContent, Is.EqualTo(state.GetEnumCaption()));

        Assert.That(page.Find(".castle-siege-owner-row .castle-siege-role").TextContent, Is.EqualTo(Resources.CastleSiegeRoleDefender));
        var registrations = page.FindAll("tr.castle-siege-registration");
        Assert.That(registrations, Has.Count.EqualTo(2));
        Assert.That(registrations[0].QuerySelector(".castle-siege-role")!.TextContent, Is.EqualTo(Resources.CastleSiegeRoleDefender), "Bravo is in the alliance of the owner.");
        Assert.That(registrations[0].TextContent, Does.Contain("Alpha"), "The alliance column shows the alliance master.");
        Assert.That(registrations[0].QuerySelector(".admin-meter > span")!.GetAttribute("style"), Is.EqualTo("width: 25%"));
        Assert.That(registrations[1].QuerySelector(".castle-siege-role")!.TextContent, Is.EqualTo(Resources.CastleSiegeRoleAttacker));
        Assert.That(registrations[1].TextContent, Does.Contain(string.Format(Resources.GuildsMaster, "CharlieBoss")));
        Assert.That(registrations[1].QuerySelector(".admin-meter > span")!.GetAttribute("style"), Is.EqualTo("width: 100%"));
        Assert.That(registrations[1].QuerySelector("a")!.GetAttribute("href"), Is.EqualTo($"guild/{charlieId}"));

        Assert.That(page.FindAll(".castle-siege-facts > div"), Has.Count.EqualTo(4));
        var schedule = page.FindAll(".castle-siege-schedule-list > li");
        Assert.That(schedule, Has.Count.EqualTo(3));
        Assert.That(page.Find(".castle-siege-schedule-battle").TextContent, Does.Contain(CastleSiegeState.Start.GetEnumCaption()));

        Assert.That(page.FindAll(".castle-siege-skip"), Has.Count.EqualTo(1));
        Assert.That(page.FindAll("#castle-siege-state + button"), Has.Count.EqualTo(1));
        Assert.That(page.FindAll("#castle-siege-owner"), Has.Count.EqualTo(1));
        Assert.That(page.FindAll("#castle-siege-chaos-tax, #castle-siege-store-tax, #castle-siege-hunt-tax"), Has.Count.EqualTo(3));
        Assert.That(page.FindAll("tr.castle-siege-registration button").Select(b => b.TextContent), Is.All.EqualTo(Resources.Remove));
        Assert.That(page.FindAll("#castle-siege-server"), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// "Skip to next phase" forces the state which follows the current one in the configured schedule.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task SkipToNextPhaseForcesTheNextScheduledStateAsync()
    {
        await using var environment = await CastleSiegeTestEnvironment.CreateAsync(new InMemoryPersistenceContextProvider()).ConfigureAwait(false);
        var toast = new Mock<IToastService>();
        using var context = CreateContext(environment, toast);
        var page = context.Render<CastleSiegeManagement>();
        var initial = environment.Context.CurrentState;
        var expected = initial switch
        {
            CastleSiegeState.RegisterGuild => CastleSiegeState.Start,
            CastleSiegeState.Start => CastleSiegeState.End,
            _ => CastleSiegeState.RegisterGuild,
        };
        Assert.That(page.Find(".castle-siege-skip").GetAttribute("title"), Does.Contain(expected.GetEnumCaption()));

        await page.Find(".castle-siege-skip").ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
        await environment.PlugIn.ExecuteTaskAsync(environment.Game).ConfigureAwait(false);

        toast.Verify(t => t.ShowSuccess(Resources.CastleSiegeStateScheduled, It.IsAny<string?>()), Times.Once);
        Assert.That(environment.Context.CurrentState, Is.EqualTo(expected));
    }

    private static BunitContext CreateContext(CastleSiegeTestEnvironment environment, Mock<IToastService> toast)
    {
        var context = new BunitContext();
        context.Services.AddLogging();
        context.Services.AddSingleton<NavigationHistory>();
        context.Services.AddSingleton(environment.Management);
        context.Services.AddSingleton<IToastService>(toast.Object);
        context.Services.AddSingleton<IModalService>(new TestModalService());
        context.Services.AddSingleton(AdminOperationTestServices.CreateExecutor());
        return context;
    }
}
