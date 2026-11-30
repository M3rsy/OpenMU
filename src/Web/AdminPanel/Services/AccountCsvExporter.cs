// <copyright file="AccountCsvExporter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Globalization;
using System.IO;
using System.Threading;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Writes the accounts as comma separated values, e.g. to open them in a spreadsheet.
/// </summary>
/// <remarks>
/// Only the login name, e-mail address, state and registration date are exported; secrets like
/// the password hash or the security code never are. The accounts are read page by page, without
/// their dependent data, so that the export doesn't load the whole account aggregates.
/// </remarks>
public static class AccountCsvExporter
{
    /// <summary>
    /// The default number of accounts which are read from the database at once.
    /// </summary>
    public const int DefaultBatchSize = 500;

    private const string Header = "LoginName,EMail,State,RegistrationDate";

    /// <summary>
    /// Writes the accounts which match the filters.
    /// </summary>
    /// <param name="context">The player context.</param>
    /// <param name="writer">The writer.</param>
    /// <param name="search">The search text, which matches login names, e-mail addresses and character names. Empty for all accounts.</param>
    /// <param name="state">The optional account state.</param>
    /// <param name="batchSize">The number of accounts which are read at once.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static async Task WriteAsync(IPlayerContext context, TextWriter writer, string search, AccountState? state, int batchSize, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        await writer.WriteAsync(Header + "\r\n").ConfigureAwait(false);
        var offset = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (accounts, _) = await context.SearchAccountPageAsync(search, state, offset, batchSize, cancellationToken).ConfigureAwait(false);
            foreach (var account in accounts)
            {
                await writer.WriteAsync(FormatLine(account)).ConfigureAwait(false);
            }

            if (accounts.Count < batchSize)
            {
                break;
            }

            offset += batchSize;
        }
    }

    private static string FormatLine(Account account)
    {
        var date = account.RegistrationDate;
        var utcDate = date.Kind == DateTimeKind.Local ? date.ToUniversalTime() : DateTime.SpecifyKind(date, DateTimeKind.Utc);
        var registrationDate = utcDate.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        return string.Join(',', Escape(account.LoginName), Escape(account.EMail), account.State.ToString(), registrationDate) + "\r\n";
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
