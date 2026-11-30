// <copyright file="AuditCsvExporter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Globalization;
using System.Text;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>
/// Formats audit entries as CSV, for the export of the audit history page.
/// </summary>
public static class AuditCsvExporter
{
    /// <summary>
    /// The header line of the CSV file.
    /// </summary>
    public const string Header = "StartedAt,CompletedAt,Principal,Frontend,Operation,Entity,Outcome,Arguments,Result\r\n";

    /// <summary>
    /// Formats the entries as CSV, with a header line.
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The CSV text.</returns>
    public static string Format(IEnumerable<AdminAuditEntry> entries)
    {
        var builder = new StringBuilder(Header);
        foreach (var entry in entries)
        {
            builder.AppendJoin(
                ',',
                FormatDate(entry.StartedAt),
                entry.CompletedAt is { } completed ? FormatDate(completed) : string.Empty,
                Escape(entry.PrincipalName),
                Escape(entry.Frontend),
                Escape(entry.Operation),
                Escape(AuditTimeline.GetEntity(entry.Operation)),
                Escape(entry.Outcome),
                Escape(entry.ArgumentsJson),
                Escape(entry.ResultJson));
            builder.Append("\r\n");
        }

        return builder.ToString();
    }

    private static string FormatDate(DateTime date)
    {
        var utcDate = date.Kind == DateTimeKind.Local ? date.ToUniversalTime() : DateTime.SpecifyKind(date, DateTimeKind.Utc);
        return utcDate.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
    }

    private static string Escape(string? value)
    {
        value ??= string.Empty;

        // A spreadsheet runs a cell which starts with one of these characters as a formula.
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        if (value.IndexOfAny([',', '"', '\r', '\n']) >= 0)
        {
            value = "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }

        return value;
    }
}
