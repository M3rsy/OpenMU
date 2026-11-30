// <copyright file="AuditReadOperationsSearchTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Audit;

using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>Tests the filtered audit read of the audit history page and its export.</summary>
[TestFixture]
public sealed class AuditReadOperationsSearchTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>The search text matches the principal, the operation, the arguments and the result, case-insensitively.</summary>
    [Test]
    public async Task SearchMatchesTextInAnyFieldAsync()
    {
        var audit = await CreateAuditAsync().ConfigureAwait(false);
        var operations = new AuditReadOperations(AdminOperationTestServices.CreateExecutor(audit: audit), audit);

        var (items, truncated) = await operations.SearchAsync("PLAYER1", null, null, null, default).ConfigureAwait(false);

        Assert.That(items.Select(i => i.Operation), Is.EqualTo(new[] { "accounts_set_state" }));
        Assert.That(truncated, Is.False);
    }

    /// <summary>The principal, the operation prefix and the start time narrow the result, newest first.</summary>
    [Test]
    public async Task FiltersByPrincipalEntityAndPeriodAsync()
    {
        var audit = await CreateAuditAsync().ConfigureAwait(false);
        var operations = new AuditReadOperations(AdminOperationTestServices.CreateExecutor(audit: audit), audit);

        var byPrincipal = await operations.SearchAsync(null, "alice", null, null, default).ConfigureAwait(false);
        var byEntity = await operations.SearchAsync(null, null, "castle_siege", null, default).ConfigureAwait(false);
        var byPeriod = await operations.SearchAsync(null, null, null, Now.AddDays(-1), default).ConfigureAwait(false);

        Assert.That(byPrincipal.Items.Select(i => i.Operation), Is.EqualTo(new[] { "accounts_set_state", "config_update" }));
        Assert.That(byEntity.Items.Select(i => i.Operation), Is.EqualTo(new[] { "castle_siege_set_owner" }));
        Assert.That(byPeriod.Items.Select(i => i.Operation), Is.EqualTo(new[] { "accounts_set_state", "castle_siege_set_owner" }));
    }

    /// <summary>A prefix only matches whole name segments, so "config" does not match "configuration_x".</summary>
    [Test]
    public async Task EntityPrefixMatchesWholeSegmentsAsync()
    {
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = Now, Operation = "configuration_x" }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = Now, Operation = "config" }).ConfigureAwait(false);

        var (items, _) = await AuditReadOperations.ScanAsync(audit, null, null, "config", null, 100, default).ConfigureAwait(false);

        Assert.That(items.Select(i => i.Operation), Is.EqualTo(new[] { "config" }));
    }

    /// <summary>A scan stops at its maximum and reports that older entries were not searched.</summary>
    [Test]
    public async Task ScanReportsTruncationAtTheMaximumAsync()
    {
        var audit = new InMemoryAdminAuditRepository();
        for (var i = 0; i < 150; i++)
        {
            await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = Now.AddMinutes(-i), Operation = $"op_{i:D3}" }).ConfigureAwait(false);
        }

        var (items, truncated) = await AuditReadOperations.ScanAsync(audit, null, null, null, null, 120, default).ConfigureAwait(false);
        var (all, notTruncated) = await AuditReadOperations.ScanAsync(audit, null, null, null, null, 1000, default).ConfigureAwait(false);

        Assert.That(items, Has.Count.EqualTo(120));
        Assert.That(truncated, Is.True);
        Assert.That(all, Has.Count.EqualTo(150));
        Assert.That(notTruncated, Is.False);
    }

    /// <summary>A viewer can't read the filtered audit history.</summary>
    [Test]
    public async Task ViewerCannotSearchAsync()
    {
        var audit = await CreateAuditAsync().ConfigureAwait(false);
        var executor = AdminOperationTestServices.CreateExecutor(audit: audit, actor: () => new AdminActor("viewer-id", "viewer", "panel", [AdminRoles.Viewer]));
        var operations = new AuditReadOperations(executor, audit);

        Assert.That(async () => await operations.SearchAsync(null, null, null, null, default).ConfigureAwait(false), Throws.TypeOf<AdminOperationException>());
    }

    private static async Task<InMemoryAdminAuditRepository> CreateAuditAsync()
    {
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = Now.AddHours(-1), PrincipalName = "alice", Operation = "accounts_set_state", ArgumentsJson = "{\"loginName\":\"player1\"}" }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = Now.AddHours(-2), PrincipalName = "bob", Operation = "castle_siege_set_owner" }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = Now.AddDays(-3), PrincipalName = "alice", Operation = "config_update" }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = Now.AddDays(-10), PrincipalName = "bob", Operation = "server_send_message", ResultJson = "{\"status\":\"sent\"}" }).ConfigureAwait(false);
        return audit;
    }
}
