// <copyright file="AuditTimeline.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Builds the timeline of the audit history page from stored audit entries.
/// </summary>
/// <remarks>
/// Configuration, character and plugin changes store a <c>change</c> object with <c>before</c> and <c>after</c> values
/// in their result; for these, the changed properties are shown. Other actions only store their arguments.
/// </remarks>
public static class AuditTimeline
{
    /// <summary>The maximum length of a shown value; longer values are shortened.</summary>
    internal const int MaximumValueLength = 80;

    private static readonly string[] TwoSegmentEntities = ["castle_siege", "effect_times", "plugin_operations"];
    private static readonly string[] SecurityWords = ["ban", "unban", "password", "role", "roles", "permission", "permissions", "apikey", "key", "keys", "totp", "disconnect", "kick", "lock", "unlock", "revoke"];
    private static readonly string[] DeleteWords = ["delete", "remove", "clear"];
    private static readonly string[] CreateWords = ["create", "add", "grant", "give", "import", "register"];

    /// <summary>The kind of an audited action, which defines its icon.</summary>
    public enum EntryKind
    {
        /// <summary>Something was changed.</summary>
        Update,

        /// <summary>Something was created or added.</summary>
        Create,

        /// <summary>Something was deleted or removed.</summary>
        Delete,

        /// <summary>The access of an account or user was changed, e.g. a ban.</summary>
        Security,
    }

    /// <summary>The period of the shown entries.</summary>
    public enum Period
    {
        /// <summary>The entries of the last 24 hours.</summary>
        Last24Hours,

        /// <summary>The entries of the last 7 days.</summary>
        Last7Days,

        /// <summary>The entries of the last 30 days.</summary>
        Last30Days,

        /// <summary>All entries.</summary>
        All,
    }

    /// <summary>Gets the entity of an operation, which is the leading segment of its name.</summary>
    /// <param name="operation">The operation name, e.g. <c>accounts_set_state</c>.</param>
    /// <returns>The entity, e.g. <c>accounts</c>.</returns>
    public static string GetEntity(string operation)
    {
        foreach (var prefix in TwoSegmentEntities)
        {
            if (operation.StartsWith(prefix + "_", StringComparison.Ordinal))
            {
                return prefix;
            }
        }

        var index = operation.IndexOf('_', StringComparison.Ordinal);
        return index > 0 ? operation[..index] : operation;
    }

    /// <summary>Gets the kind of an operation by the words of its name.</summary>
    /// <param name="operation">The operation name.</param>
    /// <returns>The kind.</returns>
    public static EntryKind GetKind(string operation)
    {
        var words = operation.Split('_', StringSplitOptions.RemoveEmptyEntries);
        if (words.Any(w => SecurityWords.Contains(w, StringComparer.OrdinalIgnoreCase))
            || (GetEntity(operation) == "accounts" && words.Contains("state", StringComparer.OrdinalIgnoreCase)))
        {
            return EntryKind.Security;
        }

        if (words.Any(w => DeleteWords.Contains(w, StringComparer.OrdinalIgnoreCase)))
        {
            return EntryKind.Delete;
        }

        return words.Any(w => CreateWords.Contains(w, StringComparer.OrdinalIgnoreCase)) ? EntryKind.Create : EntryKind.Update;
    }

    /// <summary>Gets the changed values of the <c>change</c> object of a stored result.</summary>
    /// <param name="resultJson">The stored result.</param>
    /// <returns>The changed properties, ordered by name; empty when the result contains no before/after values.</returns>
    public static IReadOnlyList<Change> GetChanges(string? resultJson)
    {
        if (TryParse(resultJson)?["change"] is not JsonObject change
            || !change.TryGetPropertyValue("before", out var before)
            || !change.TryGetPropertyValue("after", out var after))
        {
            return [];
        }

        if (before is JsonObject || after is JsonObject)
        {
            var oldValues = before as JsonObject;
            var newValues = after as JsonObject;
            var names = (oldValues?.Select(p => p.Key) ?? []).Union(newValues?.Select(p => p.Key) ?? []).Order(StringComparer.Ordinal);
            var changes = new List<Change>();
            foreach (var name in names)
            {
                var oldValue = oldValues?[name];
                var newValue = newValues?[name];
                if (!JsonNode.DeepEquals(oldValue, newValue))
                {
                    changes.Add(new Change(name, Format(oldValue), Format(newValue)));
                }
            }

            return changes;
        }

        return JsonNode.DeepEquals(before, after) ? [] : [new Change("value", Format(before), Format(after))];
    }

    /// <summary>Gets the top-level arguments of an entry as key/value pairs.</summary>
    /// <param name="argumentsJson">The stored arguments.</param>
    /// <returns>The arguments with a value, in their stored order.</returns>
    public static IReadOnlyList<KeyValuePair<string, string>> GetArguments(string? argumentsJson)
    {
        if (TryParse(argumentsJson) is not JsonObject arguments)
        {
            return [];
        }

        return arguments
            .Where(p => p.Value is not null)
            .Select(p => new KeyValuePair<string, string>(p.Key, Format(p.Value)!))
            .ToList();
    }

    /// <summary>Describes an audit entry for the timeline.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The timeline item.</returns>
    public static Item Describe(AdminAuditEntry entry)
    {
        var changes = GetChanges(entry.ResultJson);
        return new Item(entry, GetEntity(entry.Operation), GetKind(entry.Operation), changes, changes.Count > 0 ? [] : GetArguments(entry.ArgumentsJson));
    }

    /// <summary>Groups items by their UTC day, keeping their order.</summary>
    /// <param name="items">The items, newest first.</param>
    /// <returns>The days, newest first.</returns>
    public static IReadOnlyList<Day> GroupByDay(IEnumerable<Item> items)
        => items.GroupBy(i => i.Entry.StartedAt.Date).Select(g => new Day(g.Key, g.ToList())).ToList();

    /// <summary>Gets the uppercase heading of a day, e.g. <c>TODAY · NOV 30</c>.</summary>
    /// <param name="day">The UTC day.</param>
    /// <param name="nowUtc">The current UTC time.</param>
    /// <returns>The heading.</returns>
    public static string GetDayLabel(DateTime day, DateTime nowUtc)
    {
        var date = day.Date;
        var label = date == nowUtc.Date
            ? $"{Resources.AuditToday} · {date.ToString("MMM d", CultureInfo.InvariantCulture)}"
            : date == nowUtc.Date.AddDays(-1)
                ? $"{Resources.AuditYesterday} · {date.ToString("MMM d", CultureInfo.InvariantCulture)}"
                : date.ToString("ddd · MMM d, yyyy", CultureInfo.InvariantCulture);
        return label.ToUpperInvariant();
    }

    /// <summary>Counts entries by a key, ordered by the count descending and then by the key.</summary>
    /// <param name="entries">The entries.</param>
    /// <param name="keySelector">The key selector.</param>
    /// <returns>The counts.</returns>
    public static IReadOnlyList<Count> CountBy(IEnumerable<AdminAuditEntry> entries, Func<AdminAuditEntry, string> keySelector)
        => entries.GroupBy(keySelector, StringComparer.Ordinal)
            .Select(g => new Count(g.Key, g.Count()))
            .OrderByDescending(c => c.Value)
            .ThenBy(c => c.Name, StringComparer.Ordinal)
            .ToList();

    /// <summary>Gets the earliest start time of a period.</summary>
    /// <param name="period">The period.</param>
    /// <param name="nowUtc">The current UTC time.</param>
    /// <returns>The earliest start time, or <c>null</c> for all entries.</returns>
    public static DateTime? GetSince(Period period, DateTime nowUtc) => period switch
    {
        Period.Last24Hours => nowUtc.AddHours(-24),
        Period.Last7Days => nowUtc.AddDays(-7),
        Period.Last30Days => nowUtc.AddDays(-30),
        _ => null,
    };

    private static JsonNode? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Format(JsonNode? value)
    {
        if (value is null)
        {
            return null;
        }

        var text = value is JsonValue scalar && scalar.TryGetValue<string>(out var s) ? s : value.ToJsonString();
        return text.Length > MaximumValueLength ? string.Concat(text.AsSpan(0, MaximumValueLength - 1), "…") : text;
    }

    /// <summary>A changed property.</summary>
    /// <param name="Property">The property name.</param>
    /// <param name="OldValue">The old value, or <c>null</c> when it was created.</param>
    /// <param name="NewValue">The new value, or <c>null</c> when it was deleted.</param>
    public sealed record Change(string Property, string? OldValue, string? NewValue);

    /// <summary>An entry of the timeline.</summary>
    /// <param name="Entry">The audit entry.</param>
    /// <param name="Entity">The entity of the operation.</param>
    /// <param name="Kind">The kind of the operation.</param>
    /// <param name="Changes">The changed properties, when the entry stores before/after values.</param>
    /// <param name="Arguments">The arguments, when the entry has no changed properties.</param>
    public sealed record Item(AdminAuditEntry Entry, string Entity, EntryKind Kind, IReadOnlyList<Change> Changes, IReadOnlyList<KeyValuePair<string, string>> Arguments);

    /// <summary>The entries of one UTC day.</summary>
    /// <param name="Date">The day.</param>
    /// <param name="Items">The entries, newest first.</param>
    public sealed record Day(DateTime Date, IReadOnlyList<Item> Items);

    /// <summary>A count of entries.</summary>
    /// <param name="Name">The counted key.</param>
    /// <param name="Value">The count.</param>
    public sealed record Count(string Name, int Value);
}
