// <copyright file="AccountCsvExporterTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Accounts;

using System.IO;
using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Moq;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.API;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Services;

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
        var account = new Account
        {
            LoginName = "player1",
            EMail = "player1@example.com",
            State = AccountState.Banned,
            RegistrationDate = new DateTime(2024, 3, 5, 14, 7, 9, DateTimeKind.Utc),
        };
        context.Setup(c => c.SearchAccountPageAsync(string.Empty, null, 0, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { account }, 1));

        var csv = await ExportAsync(context.Object, string.Empty, null).ConfigureAwait(false);

        Assert.That(csv, Is.EqualTo("LoginName,EMail,State,RegistrationDate\r\nplayer1,player1@example.com,Banned,2024-03-05T14:07:09Z\r\n"));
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
        Assert.That(line, Does.StartWith("'=cmd,\"a,\"\"b\"\"@example.com\",Normal,"));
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
