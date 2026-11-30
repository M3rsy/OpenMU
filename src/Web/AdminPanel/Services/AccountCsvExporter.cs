// <copyright file="AccountCsvExporter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Threading;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Writes the accounts as comma separated values, e.g. to open them in a spreadsheet.
/// </summary>
/// <remarks>
/// Only the login name, e-mail address, state, number of characters and registration date are exported; secrets like
/// the password hash or the security code never are. The accounts are read page by page, without
/// their dependent data, so that the export doesn't load the whole account aggregates. The characters
/// are counted by the database, with one query per page.
/// </remarks>
public static class AccountCsvExporter
{
    /// <summary>
    /// The default number of accounts which are read from the database at once.
    /// </summary>
    public const int DefaultBatchSize = 500;

    /// <summary>
    /// The <c>sort</c> query value which sorts the accounts by their login name.
    /// </summary>
    public const string LoginNameSortValue = "login";

    /// <summary>
    /// The <c>sort</c> query value which sorts the newest accounts first.
    /// </summary>
    public const string NewestFirstSortValue = "newest";

    /// <summary>
    /// The <c>sort</c> query value which sorts the oldest accounts first.
    /// </summary>
    public const string OldestFirstSortValue = "oldest";

    private const string Header = "LoginName,EMail,State,Characters,RegistrationDate";

    /// <summary>
    /// Writes the accounts which match the filters.
    /// </summary>
    /// <param name="context">The player context.</param>
    /// <param name="writer">The writer.</param>
    /// <param name="search">The search text, which matches login names, e-mail addresses and character names. Empty for all accounts.</param>
    /// <param name="state">The optional account state.</param>
    /// <param name="batchSize">The number of accounts which are read at once.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static Task WriteAsync(IPlayerContext context, TextWriter writer, string search, AccountState? state, int batchSize, CancellationToken cancellationToken)
    {
        return WriteAsync(context, writer, search, state, null, batchSize, cancellationToken);
    }

    /// <summary>
    /// Writes the accounts which match the filters, in the specified order.
    /// </summary>
    /// <param name="context">The player context.</param>
    /// <param name="writer">The writer.</param>
    /// <param name="search">The search text, which matches login names, e-mail addresses and character names. Empty for all accounts.</param>
    /// <param name="state">The optional account state.</param>
    /// <param name="registrationDateOrder">The order of the registration date; <see langword="null"/> orders by the login name.</param>
    /// <param name="batchSize">The number of accounts which are read at once.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static async Task WriteAsync(IPlayerContext context, TextWriter writer, string search, AccountState? state, ListSortDirection? registrationDateOrder, int batchSize, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        await writer.WriteAsync(Header + "\r\n").ConfigureAwait(false);
        var offset = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (accounts, _) = registrationDateOrder is null
                ? await context.SearchAccountPageAsync(search, state, offset, batchSize, cancellationToken).ConfigureAwait(false)
                : await context.SearchAccountPageAsync(search, state, offset, batchSize, registrationDateOrder, cancellationToken).ConfigureAwait(false);
            var characterCounts = accounts.Count == 0
                ? null
                : await context.GetCharacterCountsAsync(accounts.Select(a => a.GetId()).ToList(), cancellationToken).ConfigureAwait(false);
            foreach (var account in accounts)
            {
                var characterCount = characterCounts?.GetValueOrDefault(account.GetId()) ?? 0;
                await writer.WriteAsync(FormatLine(account, characterCount)).ConfigureAwait(false);
            }

            if (accounts.Count < batchSize)
            {
                break;
            }

            offset += batchSize;
        }
    }

    /// <summary>
    /// Gets the sort order of a <c>sort</c> query value of the accounts page and export:
    /// <c>newest</c> or <c>oldest</c> sort by the registration date, everything else by the login name.
    /// </summary>
    /// <param name="sort">The query value.</param>
    /// <returns>The order of the registration date; <see langword="null"/> for the login name.</returns>
    public static ListSortDirection? ParseSortOrder(string? sort)
    {
        return sort?.Trim().ToLowerInvariant() switch
        {
            NewestFirstSortValue => ListSortDirection.Descending,
            OldestFirstSortValue => ListSortDirection.Ascending,
            _ => null,
        };
    }

    /// <summary>
    /// Gets the <c>sort</c> query value of a sort order, see <see cref="ParseSortOrder"/>.
    /// </summary>
    /// <param name="registrationDateOrder">The order of the registration date; <see langword="null"/> for the login name.</param>
    /// <returns>The query value.</returns>
    public static string FormatSortOrder(ListSortDirection? registrationDateOrder)
    {
        return registrationDateOrder switch
        {
            ListSortDirection.Descending => NewestFirstSortValue,
            ListSortDirection.Ascending => OldestFirstSortValue,
            _ => LoginNameSortValue,
        };
    }

    private static string FormatLine(Account account, int characterCount)
    {
        var date = account.RegistrationDate;
        var utcDate = date.Kind == DateTimeKind.Local ? date.ToUniversalTime() : DateTime.SpecifyKind(date, DateTimeKind.Utc);
        var registrationDate = utcDate.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        return string.Join(',', Escape(account.LoginName), Escape(account.EMail), account.State.ToString(), characterCount.ToString(CultureInfo.InvariantCulture), registrationDate) + "\r\n";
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
