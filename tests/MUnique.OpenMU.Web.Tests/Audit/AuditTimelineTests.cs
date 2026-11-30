// <copyright file="AuditTimelineTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Audit;

using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>Tests the view model of the audit history timeline.</summary>
[TestFixture]
public sealed class AuditTimelineTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>The entity is the leading segment of the operation, with the known two-segment prefixes kept together.</summary>
    [TestCase("accounts_set_state", "accounts")]
    [TestCase("castle_siege_set_owner", "castle_siege")]
    [TestCase("effect_times_set", "effect_times")]
    [TestCase("plugin_operations_execute", "plugin_operations")]
    [TestCase("operation-00", "operation-00")]
    public void EntityIsTheOperationPrefix(string operation, string expected)
    {
        Assert.That(AuditTimeline.GetEntity(operation), Is.EqualTo(expected));
    }

    /// <summary>The kind of an entry follows its operation verb, with security actions first.</summary>
    [TestCase("config_update", AuditTimeline.EntryKind.Update)]
    [TestCase("config_create", AuditTimeline.EntryKind.Create)]
    [TestCase("players_give_item", AuditTimeline.EntryKind.Create)]
    [TestCase("config_delete", AuditTimeline.EntryKind.Delete)]
    [TestCase("castle_siege_remove_registration", AuditTimeline.EntryKind.Delete)]
    [TestCase("players_ban", AuditTimeline.EntryKind.Security)]
    [TestCase("accounts_set_state", AuditTimeline.EntryKind.Security)]
    [TestCase("accounts_reset_password", AuditTimeline.EntryKind.Security)]
    public void KindFollowsTheOperation(string operation, AuditTimeline.EntryKind expected)
    {
        Assert.That(AuditTimeline.GetKind(operation), Is.EqualTo(expected));
    }

    /// <summary>A stored before/after diff yields only the properties whose value changed.</summary>
    [Test]
    public void ChangesListOnlyChangedProperties()
    {
        var result = "{\"status\":\"applied\",\"change\":{\"kind\":\"update\",\"before\":{\"name\":\"Lorencia\",\"level\":10,\"same\":true},\"after\":{\"name\":\"Devias\",\"level\":12,\"same\":true}}}";

        var changes = AuditTimeline.GetChanges(result);

        Assert.That(changes, Is.EqualTo(new[]
        {
            new AuditTimeline.Change("level", "10", "12"),
            new AuditTimeline.Change("name", "Lorencia", "Devias"),
        }));
    }

    /// <summary>A scalar diff (e.g. a money rate) is shown as one value change; a creation has no old values.</summary>
    [Test]
    public void ChangesSupportScalarsAndCreations()
    {
        var scalar = AuditTimeline.GetChanges("{\"change\":{\"kind\":\"moneyRate\",\"before\":1.5,\"after\":2}}");
        var created = AuditTimeline.GetChanges("{\"change\":{\"kind\":\"create\",\"before\":null,\"after\":{\"name\":\"New\"}}}");

        Assert.That(scalar, Is.EqualTo(new[] { new AuditTimeline.Change("value", "1.5", "2") }));
        Assert.That(created, Is.EqualTo(new[] { new AuditTimeline.Change("name", null, "New") }));
    }

    /// <summary>Entries without a stored diff, or with invalid JSON, have no changes.</summary>
    [TestCase("{}")]
    [TestCase("{\"status\":\"sent\"}")]
    [TestCase("not json")]
    [TestCase("")]
    public void ChangesAreEmptyWithoutDiff(string resultJson)
    {
        Assert.That(AuditTimeline.GetChanges(resultJson), Is.Empty);
    }

    /// <summary>Arguments become key/value pairs; nulls are skipped and nested values are compact JSON.</summary>
    [Test]
    public void ArgumentsAreKeyValuePairs()
    {
        var arguments = AuditTimeline.GetArguments("{\"loginName\":\"player1\",\"reason\":null,\"level\":5,\"vault\":{\"slot\":3}}");

        Assert.That(arguments, Is.EqualTo(new[]
        {
            new KeyValuePair<string, string>("loginName", "player1"),
            new KeyValuePair<string, string>("level", "5"),
            new KeyValuePair<string, string>("vault", "{\"slot\":3}"),
        }));
    }

    /// <summary>Entries are grouped per UTC day, newest day first, keeping their order.</summary>
    [Test]
    public void GroupsEntriesByDay()
    {
        var entries = new[]
        {
            new AdminAuditEntry { StartedAt = Now.AddHours(-1), Operation = "a" },
            new AdminAuditEntry { StartedAt = Now.AddHours(-2), Operation = "b" },
            new AdminAuditEntry { StartedAt = Now.AddDays(-1), Operation = "c" },
            new AdminAuditEntry { StartedAt = Now.AddDays(-5), Operation = "d" },
        };

        var days = AuditTimeline.GroupByDay(entries.Select(AuditTimeline.Describe));

        Assert.That(days.Select(d => d.Date), Is.EqualTo(new[] { Now.Date, Now.Date.AddDays(-1), Now.Date.AddDays(-5) }));
        Assert.That(days[0].Items.Select(i => i.Entry.Operation), Is.EqualTo(new[] { "a", "b" }));
    }

    /// <summary>The day headings are relative for today and yesterday and include the date.</summary>
    [Test]
    public void DayLabelsAreRelative()
    {
        Assert.That(AuditTimeline.GetDayLabel(Now.Date, Now), Is.EqualTo("TODAY · NOV 30"));
        Assert.That(AuditTimeline.GetDayLabel(Now.Date.AddDays(-1), Now), Is.EqualTo("YESTERDAY · NOV 29"));
        Assert.That(AuditTimeline.GetDayLabel(new DateTime(2026, 11, 2), Now), Is.EqualTo("MON · NOV 2, 2026"));
    }

    /// <summary>The counts are grouped, ordered by count descending and then by name.</summary>
    [Test]
    public void CountsAreOrderedDescending()
    {
        var entries = new[]
        {
            new AdminAuditEntry { PrincipalName = "bob" },
            new AdminAuditEntry { PrincipalName = "alice" },
            new AdminAuditEntry { PrincipalName = "bob" },
            new AdminAuditEntry { PrincipalName = "carol" },
        };

        var counts = AuditTimeline.CountBy(entries, e => e.PrincipalName);

        Assert.That(counts, Is.EqualTo(new[]
        {
            new AuditTimeline.Count("bob", 2),
            new AuditTimeline.Count("alice", 1),
            new AuditTimeline.Count("carol", 1),
        }));
    }

    /// <summary>The periods are converted to the start time of the filter.</summary>
    [Test]
    public void PeriodsHaveStartTimes()
    {
        Assert.That(AuditTimeline.GetSince(AuditTimeline.Period.Last24Hours, Now), Is.EqualTo(Now.AddHours(-24)));
        Assert.That(AuditTimeline.GetSince(AuditTimeline.Period.Last7Days, Now), Is.EqualTo(Now.AddDays(-7)));
        Assert.That(AuditTimeline.GetSince(AuditTimeline.Period.Last30Days, Now), Is.EqualTo(Now.AddDays(-30)));
        Assert.That(AuditTimeline.GetSince(AuditTimeline.Period.All, Now), Is.Null);
    }
}
