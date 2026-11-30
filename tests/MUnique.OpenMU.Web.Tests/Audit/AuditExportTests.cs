// <copyright file="AuditExportTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Audit;

using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.API;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>Tests the export of the audit history.</summary>
[TestFixture]
public sealed class AuditExportTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>The CSV contains a header and one line per entry.</summary>
    [Test]
    public void CsvContainsHeaderAndEntries()
    {
        var entry = new AdminAuditEntry
        {
            StartedAt = new DateTime(2026, 11, 30, 10, 5, 9, DateTimeKind.Utc),
            CompletedAt = new DateTime(2026, 11, 30, 10, 5, 10, DateTimeKind.Utc),
            PrincipalName = "alice",
            Frontend = "panel",
            Operation = "accounts_set_state",
            ArgumentsJson = "{\"loginName\":\"player1\"}",
            ResultJson = "{}",
            Outcome = "Succeeded",
        };

        var csv = AuditCsvExporter.Format([entry]);

        Assert.That(csv, Is.EqualTo(
            "StartedAt,CompletedAt,Principal,Frontend,Operation,Entity,Outcome,Arguments,Result\r\n"
            + "2026-11-30T10:05:09Z,2026-11-30T10:05:10Z,alice,panel,accounts_set_state,accounts,Succeeded,\"{\"\"loginName\"\":\"\"player1\"\"}\",{}\r\n"));
    }

    /// <summary>Values which a spreadsheet would run as a formula are neutralized.</summary>
    [TestCase("=HYPERLINK(\"x\")")]
    [TestCase("+1")]
    [TestCase("-1")]
    [TestCase("@SUM(A1)")]
    public void CsvNeutralizesFormulas(string principal)
    {
        var csv = AuditCsvExporter.Format([new AdminAuditEntry { StartedAt = Now, PrincipalName = principal }]);
        var line = csv.Split("\r\n")[1];

        Assert.That(line.Split(',')[2].TrimStart('"'), Does.StartWith("'"));
    }

    /// <summary>Only administrators may download the audit export, like the page.</summary>
    [Test]
    public void ExportRequiresAdministrator()
    {
        var attribute = typeof(AuditExportController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single();

        Assert.That(attribute.Policy, Is.EqualTo(AdminPolicies.Administrator));
    }

    /// <summary>The export applies the filters and returns CSV or JSON.</summary>
    [Test]
    public async Task ExportAppliesFiltersAndFormatAsync()
    {
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = DateTime.UtcNow.AddHours(-1), PrincipalName = "alice", Operation = "accounts_set_state" }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = DateTime.UtcNow.AddHours(-2), PrincipalName = "bob", Operation = "config_update" }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = DateTime.UtcNow.AddDays(-40), PrincipalName = "alice", Operation = "config_delete" }).ConfigureAwait(false);
        var controller = new AuditExportController(audit);

        var csv = (FileContentResult)await controller.DownloadAsync(null, "alice", null, AuditTimeline.Period.Last30Days, null, default).ConfigureAwait(false);
        var json = (FileContentResult)await controller.DownloadAsync(null, null, "config", AuditTimeline.Period.All, "json", default).ConfigureAwait(false);

        Assert.That(csv.ContentType, Is.EqualTo("text/csv"));
        var csvText = Encoding.UTF8.GetString(csv.FileContents);
        Assert.That(csvText, Does.Contain("accounts_set_state"));
        Assert.That(csvText, Does.Not.Contain("config_"));
        Assert.That(json.ContentType, Is.EqualTo("application/json"));
        var array = JsonNode.Parse(json.FileContents)!.AsArray();
        Assert.That(array.Select(i => i!["operation"]!.GetValue<string>()), Is.EqualTo(new[] { "config_update", "config_delete" }));
    }
}
