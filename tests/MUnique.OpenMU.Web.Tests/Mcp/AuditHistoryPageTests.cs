// <copyright file="AuditHistoryPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Pages;

/// <summary>Verifies audit history rendering and server-side role checks behind the page.</summary>
[TestFixture]
public sealed class AuditHistoryPageTests
{
    /// <summary>Untrusted audit arguments are displayed as encoded text.</summary>
    [Test]
    public async Task EncodesAuditArgumentsAsync()
    {
        using var context = new BunitContext();
        context.Services.AddLocalization();
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            StartedAt = DateTime.UtcNow,
            PrincipalName = "agent",
            Operation = "server_send_message",
            ArgumentsJson = "<script>not executable</script>"
        }).ConfigureAwait(false);
        context.Services.AddSingleton(new AuditReadOperations(AdminOperationTestServices.CreateExecutor(audit: audit), audit));
        var page = context.Render<AuditHistory>();
        page.WaitForAssertion(() => Assert.That(page.Markup, Does.Contain("server_send_message")));
        Assert.That(page.FindAll("script"), Is.Empty);
        Assert.That(page.Markup, Does.Contain("&lt;script&gt;"));
    }

    /// <summary>The shared pager requests the selected page from the audit operation.</summary>
    [Test]
    public async Task PagerLoadsSelectedPageAsync()
    {
        using var context = new BunitContext();
        context.Services.AddLocalization();
        var audit = new InMemoryAdminAuditRepository();
        for (var i = 0; i < 51; i++)
        {
            await audit.AddAsync(new AdminAuditEntry
            {
                Id = Guid.NewGuid(),
                StartedAt = DateTime.UtcNow.AddMinutes(-i),
                Operation = $"operation-{i:D2}",
            }).ConfigureAwait(false);
        }

        context.Services.AddSingleton(new AuditReadOperations(AdminOperationTestServices.CreateExecutor(audit: audit), audit));
        var page = context.Render<AuditHistory>();
        page.WaitForAssertion(() => Assert.That(page.Markup, Does.Contain("operation-00")));

        page.FindAll("button").First(button => button.TextContent == "2").Click();

        // The filter options and the statistics name every entity, so only the timeline entries are checked.
        string TimelineText() => string.Join(' ', page.FindAll(".audit-entry").Select(e => e.TextContent));
        page.WaitForAssertion(() => Assert.That(TimelineText(), Does.Contain("operation-50")));
        Assert.That(TimelineText(), Does.Not.Contain("operation-00"));
    }

    /// <summary>The timeline groups entries by day, shows the stored diff, the raw details and the side statistics.</summary>
    [Test]
    public async Task RendersTimelineWithDiffAndStatisticsAsync()
    {
        using var context = new BunitContext();
        context.Services.AddLocalization();
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            StartedAt = DateTime.UtcNow.AddMinutes(-5),
            PrincipalName = "alice",
            Frontend = "panel",
            Operation = "config_update",
            ArgumentsJson = "{\"type\":\"GameMapDefinition\"}",
            ResultJson = "{\"status\":\"applied\",\"change\":{\"kind\":\"update\",\"before\":{\"name\":\"Lorencia\"},\"after\":{\"name\":\"Devias\"}}}",
            Outcome = "Succeeded",
        }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            StartedAt = DateTime.UtcNow.AddMinutes(-10),
            PrincipalName = "bob",
            Frontend = "mcp",
            Operation = "players_ban",
            ArgumentsJson = "{\"characterName\":\"Hero\"}",
            Outcome = "Succeeded",
        }).ConfigureAwait(false);
        context.Services.AddSingleton(new AuditReadOperations(AdminOperationTestServices.CreateExecutor(audit: audit), audit));

        var page = context.Render<AuditHistory>();

        page.WaitForAssertion(() => Assert.That(page.FindAll(".audit-entry"), Has.Count.EqualTo(2)));
        Assert.That(page.Find(".audit-day-heading").TextContent, Does.StartWith("TODAY"));
        Assert.That(page.Find(".audit-chip-old").TextContent, Is.EqualTo("Lorencia"));
        Assert.That(page.Find(".audit-chip-new").TextContent, Is.EqualTo("Devias"));
        Assert.That(page.FindAll(".audit-icon-security"), Has.Count.EqualTo(1));
        Assert.That(page.FindAll(".audit-icon-update"), Has.Count.EqualTo(1));
        Assert.That(page.Find(".audit-argument").TextContent, Does.Contain("characterName").And.Contain("Hero"));
        Assert.That(page.FindAll("details pre"), Is.Not.Empty);
        Assert.That(page.FindAll(".audit-user-count").Select(e => e.TextContent.Trim()), Is.EquivalentTo(new[] { "1", "1" }));
        Assert.That(page.FindAll(".audit-entity-count").Select(e => e.TextContent.Trim()), Is.EquivalentTo(new[] { "1", "1" }));
        Assert.That(page.Find("a.audit-export").GetAttribute("href"), Does.StartWith("admin/audit/export?format=csv"));
    }

    /// <summary>The user filter narrows the timeline.</summary>
    [Test]
    public async Task UserFilterNarrowsTimelineAsync()
    {
        using var context = new BunitContext();
        context.Services.AddLocalization();
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = DateTime.UtcNow.AddMinutes(-1), PrincipalName = "alice", Operation = "config_update" }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = DateTime.UtcNow.AddMinutes(-2), PrincipalName = "bob", Operation = "players_ban" }).ConfigureAwait(false);
        context.Services.AddSingleton(new AuditReadOperations(AdminOperationTestServices.CreateExecutor(audit: audit), audit));
        var page = context.Render<AuditHistory>();
        page.WaitForAssertion(() => Assert.That(page.FindAll(".audit-entry"), Has.Count.EqualTo(2)));

        page.Find("select.audit-user-filter").Change("bob");

        page.WaitForAssertion(() => Assert.That(page.FindAll(".audit-entry"), Has.Count.EqualTo(1)));
        Assert.That(page.Find(".audit-entry").TextContent, Does.Contain("players_ban"));
        Assert.That(page.Find("a.audit-export").GetAttribute("href"), Does.Contain("user=bob"));
    }

    /// <summary>A caller without Administrator cannot obtain audit data even if the component is directly rendered.</summary>
    [Test]
    public async Task ViewerCannotReadAuditHistoryAsync()
    {
        using var context = new BunitContext();
        context.Services.AddLocalization();
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), ArgumentsJson = "private-audit-data" }).ConfigureAwait(false);
        var executor = AdminOperationTestServices.CreateExecutor(audit: audit, actor: () => new AdminActor("viewer-id", "viewer", "panel", [AdminRoles.Viewer]));
        context.Services.AddSingleton(new AuditReadOperations(executor, audit));
        var page = context.Render<AuditHistory>();
        page.WaitForAssertion(() => Assert.That(page.FindAll(".alert-warning"), Has.Count.EqualTo(1)));
        Assert.That(page.Markup, Does.Not.Contain("private-audit-data"));
    }
}
