// <copyright file="AccountCsvExporterTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Accounts;

using System.ComponentModel;
using System.IO;
using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Moq;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.API;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Services;
using BasicAccount = MUnique.OpenMU.Persistence.BasicModel.Account;

/// <summary>
/// Tests for the <see cref="AccountCsvExporter"/>.
/// </summary>
[TestFixture]
public class AccountCsvExporterTests
{
    /// <summary>
    /// The export contains a header and one line per account with login name, e-mail, state and registration date.
    /// </summary>
    [Test]
    public async Task WritesHeaderAndAccountsAsync()
    {
        var context = new Mock<IPlayerContext>();
        var account = new BasicAccount
        {
            Id = Guid.NewGuid(),
            LoginName = "player1",
            EMail = "player1@example.com",
            State = AccountState.Banned,
            RegistrationDate = new DateTime(2024, 3, 5, 14, 7, 9, DateTimeKind.Utc),
        };
        context.Setup(c => c.SearchAccountPageAsync(string.Empty, null, 0, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new Account[] { account }, 1));
        context.Setup(c => c.GetCharacterCountsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, int> { [account.Id] = 3 });

        var csv = await ExportAsync(context.Object, string.Empty, null).ConfigureAwait(false);

        Assert.That(csv, Is.EqualTo("LoginName,EMail,State,Characters,RegistrationDate\r\nplayer1,player1@example.com,Banned,3,2024-03-05T14:07:09Z\r\n"));
    }

    /// <summary>
    /// The accounts are read page by page until a page is not full.
    /// </summary>
    [Test]
    public async Task ReadsAllPagesWithTheFiltersAsync()
    {
        var context = new Mock<IPlayerContext>();
        context.Setup(c => c.SearchAccountPageAsync("pl", AccountState.Normal, 0, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { new Account { LoginName = "a" }, new Account { LoginName = "b" } }, 3));
        context.Setup(c => c.SearchAccountPageAsync("pl", AccountState.Normal, 2, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { new Account { LoginName = "c" } }, 3));

        var csv = await ExportAsync(context.Object, "pl", AccountState.Normal, batchSize: 2).ConfigureAwait(false);

        var loginNames = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(line => line.Split(',')[0]);
        Assert.That(loginNames, Is.EqualTo(new[] { "a", "b", "c" }));
        context.Verify(c => c.SearchAccountPageAsync(It.IsAny<string>(), It.IsAny<AccountState?>(), 4, It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Values with separators or quotes are quoted, and values which a spreadsheet would run as a formula are neutralized.
    /// </summary>
    [Test]
    public async Task EscapesValuesAsync()
    {
        var context = new Mock<IPlayerContext>();
        var account = new Account { LoginName = "=cmd", EMail = "a,\"b\"@example.com" };
        context.Setup(c => c.SearchAccountPageAsync(string.Empty, null, 0, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { account }, 1));

        var csv = await ExportAsync(context.Object, string.Empty, null).ConfigureAwait(false);

        var line = csv.Split("\r\n")[1];
        Assert.That(line, Does.StartWith("'=cmd,\"a,\"\"b\"\"@example.com\",Normal,0,"));
    }

    /// <summary>
    /// The characters are counted once per batch, for the accounts of that batch.
    /// </summary>
    [Test]
    public async Task CountsCharactersPerBatchAsync()
    {
        var context = new Mock<IPlayerContext>();
        var first = new BasicAccount { Id = Guid.NewGuid(), LoginName = "a" };
        var second = new BasicAccount { Id = Guid.NewGuid(), LoginName = "b" };
        var third = new BasicAccount { Id = Guid.NewGuid(), LoginName = "c" };
        context.Setup(c => c.SearchAccountPageAsync(string.Empty, null, 0, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new Account[] { first, second }, 3));
        context.Setup(c => c.SearchAccountPageAsync(string.Empty, null, 2, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new Account[] { third }, 3));
        context.Setup(c => c.GetCharacterCountsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, int> { [first.Id] = 1, [third.Id] = 5 });

        var csv = await ExportAsync(context.Object, string.Empty, null, batchSize: 2).ConfigureAwait(false);

        var counts = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(line => line.Split(',')[3]);
        Assert.That(counts, Is.EqualTo(new[] { "1", "0", "5" }));
        context.Verify(c => c.GetCharacterCountsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    /// <summary>
    /// A sort order of the accounts page is passed on to the query of the export.
    /// </summary>
    [Test]
    public async Task ExportsInTheSortOrderOfThePageAsync()
    {
        var context = new Mock<IPlayerContext>();
        context.Setup(c => c.SearchAccountPageAsync(string.Empty, null, 0, It.IsAny<int>(), ListSortDirection.Ascending, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { new Account { LoginName = "first" } }, 1));
        await using var writer = new StringWriter();

        await AccountCsvExporter.WriteAsync(context.Object, writer, string.Empty, null, AccountCsvExporter.ParseSortOrder("oldest"), AccountCsvExporter.DefaultBatchSize, default).ConfigureAwait(false);

        Assert.That(writer.ToString().Split("\r\n")[1], Does.StartWith("first,"));
        Assert.That(AccountCsvExporter.ParseSortOrder("newest"), Is.EqualTo(ListSortDirection.Descending));
        Assert.That(AccountCsvExporter.ParseSortOrder("unknown"), Is.Null);
        Assert.That(AccountCsvExporter.ParseSortOrder(null), Is.Null);
    }

    /// <summary>
    /// Only operators may download the export, because it contains e-mail addresses.
    /// </summary>
    [Test]
    public void ExportRequiresOperator()
    {
        var attribute = typeof(AccountExportController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single();

        Assert.That(attribute.Policy, Is.EqualTo(AdminPolicies.Operator));
    }

    private static async Task<string> ExportAsync(IPlayerContext context, string search, AccountState? state, int batchSize = AccountCsvExporter.DefaultBatchSize)
    {
        await using var writer = new StringWriter();
        await AccountCsvExporter.WriteAsync(context, writer, search, state, batchSize, default).ConfigureAwait(false);
        return writer.ToString();
    }
}
