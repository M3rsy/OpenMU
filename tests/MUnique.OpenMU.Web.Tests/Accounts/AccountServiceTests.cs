// <copyright file="AccountServiceTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Accounts;

using System.ComponentModel;
using System.Threading;
using Moq;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Mcp;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;
using BasicAccount = MUnique.OpenMU.Persistence.BasicModel.Account;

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

    /// <summary>
    /// A registration date sort order is passed to the query together with the search text and the state filter.
    /// </summary>
    [Test]
    public async Task SortOrderIsPassedToTheQueryAsync()
    {
        var account = new Account { LoginName = "newest" };
        this._context.Setup(c => c.SearchAccountPageAsync(string.Empty, AccountState.Normal, 0, 20, ListSortDirection.Descending, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { account }, 1));
        this._service.StateFilter = AccountState.Normal;
        this._service.RegistrationDateSortOrder = ListSortDirection.Descending;

        var result = await this._service.GetAsync(0, 20).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(new[] { account }));
        this._context.Verify(c => c.GetAccountsOrderedByLoginNameAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Without a filter, a registration date sort order still sorts the whole account list in the query.
    /// </summary>
    [Test]
    public async Task SortOrderWithoutFiltersSortsAllAccountsAsync()
    {
        var account = new Account { LoginName = "oldest" };
        this._context.Setup(c => c.SearchAccountPageAsync(string.Empty, null, 40, 20, ListSortDirection.Ascending, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { account }, 41));
        this._service.RegistrationDateSortOrder = ListSortDirection.Ascending;

        var result = await this._service.GetAsync(40, 20).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(new[] { account }));
    }

    /// <summary>
    /// Changing the sort order notifies the listeners, so that the list is reloaded.
    /// </summary>
    [Test]
    public void ChangingTheSortOrderRaisesDataChanged()
    {
        var raised = 0;
        this._service.DataChanged += (_, _) => raised++;

        this._service.RegistrationDateSortOrder = ListSortDirection.Descending;
        this._service.RegistrationDateSortOrder = ListSortDirection.Descending;

        Assert.That(raised, Is.EqualTo(1));
    }

    /// <summary>
    /// The characters of the loaded accounts are counted with one query, and accounts without characters count zero.
    /// </summary>
    [Test]
    public async Task CharacterCountsAreLoadedForThePageAsync()
    {
        var withCharacters = new BasicAccount { Id = Guid.NewGuid(), LoginName = "alpha" };
        var withoutCharacters = new BasicAccount { Id = Guid.NewGuid(), LoginName = "beta" };
        this._context.Setup(c => c.GetAccountsOrderedByLoginNameAsync(0, 20, It.IsAny<CancellationToken>())).ReturnsAsync(new Account[] { withCharacters, withoutCharacters });
        this._context.Setup(c => c.GetCharacterCountsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, int> { [withCharacters.Id] = 3 });

        await this._service.GetAsync(0, 20).ConfigureAwait(false);

        Assert.That(this._service.GetCharacterCount(withCharacters), Is.EqualTo(3));
        Assert.That(this._service.GetCharacterCount(withoutCharacters), Is.EqualTo(0));
        this._context.Verify(
            c => c.GetCharacterCountsAsync(It.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(withCharacters.Id) && ids.Contains(withoutCharacters.Id)), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// A failing character count doesn't hide the accounts; the count is just unknown.
    /// </summary>
    [Test]
    public async Task FailingCharacterCountKeepsTheListAsync()
    {
        var account = new BasicAccount { Id = Guid.NewGuid(), LoginName = "alpha" };
        this._context.Setup(c => c.GetAccountsOrderedByLoginNameAsync(0, 20, It.IsAny<CancellationToken>())).ReturnsAsync(new Account[] { account });
        this._context.Setup(c => c.GetCharacterCountsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database unavailable"));

        var result = await this._service.GetAsync(0, 20).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(new Account[] { account }));
        Assert.That(this._service.GetCharacterCount(account), Is.Null);
    }
}
