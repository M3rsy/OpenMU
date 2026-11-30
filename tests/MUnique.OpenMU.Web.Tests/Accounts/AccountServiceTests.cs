// <copyright file="AccountServiceTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Accounts;

using System.Threading;
using Moq;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Mcp;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>
/// Tests for the state filter, search and statistics of the <see cref="AccountService"/>.
/// </summary>
[TestFixture]
public class AccountServiceTests
{
    private Mock<IPlayerContext> _context = null!;

    private AccountService _service = null!;

    /// <summary>
    /// Sets up the service with a mocked player context.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._context = new Mock<IPlayerContext>();
        var source = new Mock<IDataSource<Account>>();
        source.Setup(s => s.GetContextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(this._context.Object);
        this._service = new AccountService(source.Object, new TestModalService(true), AdminOperationTestServices.CreateExecutor(), Mock.Of<IToastService>());
    }

    /// <summary>
    /// Disposes the service.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        this._service.Dispose();
    }

    /// <summary>
    /// Without a search text and state filter, the accounts are still read ordered by login name.
    /// </summary>
    [Test]
    public async Task UnfilteredListIsOrderedByLoginNameAsync()
    {
        var account = new Account { LoginName = "alpha" };
        this._context.Setup(c => c.GetAccountsOrderedByLoginNameAsync(20, 10, It.IsAny<CancellationToken>())).ReturnsAsync(new[] { account });

        var result = await this._service.GetAsync(20, 10).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(new[] { account }));
        this._context.Verify(c => c.SearchAccountPageAsync(It.IsAny<string>(), It.IsAny<AccountState?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// The state filter narrows the list down to the accounts of that state.
    /// </summary>
    [Test]
    public async Task StateFilterNarrowsTheListAsync()
    {
        var banned = new Account { LoginName = "banned", State = AccountState.Banned };
        this._context.Setup(c => c.SearchAccountPageAsync(string.Empty, AccountState.Banned, 0, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { banned }, 1));
        var changed = 0;
        this._service.DataChanged += (_, _) => changed++;

        this._service.StateFilter = AccountState.Banned;
        var result = await this._service.GetAsync(0, 20).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(new[] { banned }));
        Assert.That(changed, Is.EqualTo(1));
    }

    /// <summary>
    /// The search text also matches e-mail addresses and is combined with the state filter.
    /// </summary>
    [Test]
    public async Task SearchTextIsCombinedWithTheStateFilterAsync()
    {
        var account = new Account { LoginName = "someone", EMail = "player@example.com" };
        this._context.Setup(c => c.SearchAccountPageAsync("example.com", AccountState.Normal, 0, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { account }, 1));

        this._service.StateFilter = AccountState.Normal;
        this._service.SearchFilter = " example.com ";
        var result = await this._service.GetAsync(0, 20).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(new[] { account }));
    }

    /// <summary>
    /// When the filter leaves less matches than the current page offset, the first page is shown.
    /// </summary>
    [Test]
    public async Task FilteredListFallsBackToTheFirstPageAsync()
    {
        var account = new Account { LoginName = "temp", State = AccountState.TemporarilyBanned };
        this._context.Setup(c => c.SearchAccountPageAsync(string.Empty, AccountState.TemporarilyBanned, 40, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Array.Empty<Account>(), 1));
        this._context.Setup(c => c.SearchAccountPageAsync(string.Empty, AccountState.TemporarilyBanned, 0, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { account }, 1));

        this._service.StateFilter = AccountState.TemporarilyBanned;
        var result = await this._service.GetAsync(40, 20).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(new[] { account }));
    }

    /// <summary>
    /// The number of registered player accounts comes from the account statistics.
    /// </summary>
    [Test]
    public async Task RegisteredAccountCountComesFromStatisticsAsync()
    {
        this._context.Setup(c => c.GetAccountStatisticsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AccountStatistics(42, 1, 2, 3));

        var count = await this._service.GetRegisteredAccountCountAsync().ConfigureAwait(false);

        Assert.That(count, Is.EqualTo(42));
    }
}
