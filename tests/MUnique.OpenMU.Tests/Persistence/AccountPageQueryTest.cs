// <copyright file="AccountPageQueryTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests for the sorted account page and the character counts of the <see cref="IPlayerContext"/>.
/// </summary>
[TestFixture]
public class AccountPageQueryTest
{
    private static readonly DateTime BaseDate = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Tests that the sorted account page query of the entity framework implementation can be translated to SQL.
    /// </summary>
    [Test]
    public void EntityFrameworkAccountPageQueryIsTranslatable()
    {
        using var context = new AccountContext();

        var sql = PlayerContext.CreateAccountPageQuery(context, "term", AccountState.Normal, ListSortDirection.Descending).Skip(20).Take(10).ToQueryString();

        Assert.That(sql, Does.Contain("ORDER BY"));
        Assert.That(sql, Does.Contain("\"RegistrationDate\" DESC"));
    }

    /// <summary>
    /// Tests that the character count query of the entity framework implementation is a grouped count in the database.
    /// </summary>
    [Test]
    public void EntityFrameworkCharacterCountQueryIsGroupedCount()
    {
        using var context = new AccountContext();

        var sql = PlayerContext.CreateCharacterCountQuery(context, new[] { Guid.NewGuid(), Guid.NewGuid() }).ToQueryString();

        Assert.That(sql, Does.Contain("GROUP BY"));
        Assert.That(sql, Does.Contain("count(*)").IgnoreCase);
    }

    /// <summary>
    /// Tests that the characters are counted per requested account, and that accounts without characters are reported with zero.
    /// </summary>
    [Test]
    public async Task CharactersAreCountedPerAccountAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        Account twoCharacters;
        Account noCharacters;
        Account notRequested;
        using (var context = contextProvider.CreateNewPlayerContext(new GameConfiguration()))
        {
            twoCharacters = AddAccount(context, "two", AccountState.Normal, BaseDate, "Alpha", "Beta");
            noCharacters = AddAccount(context, "none", AccountState.Normal, BaseDate);
            notRequested = AddAccount(context, "other", AccountState.Normal, BaseDate, "Gamma");
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        using var queryContext = contextProvider.CreateNewPlayerContext(new GameConfiguration());
        var counts = await queryContext.GetCharacterCountsAsync(new[] { twoCharacters.GetId(), noCharacters.GetId() }).ConfigureAwait(false);

        Assert.That(counts[twoCharacters.GetId()], Is.EqualTo(2));
        Assert.That(counts.TryGetValue(noCharacters.GetId(), out var none) ? none : 0, Is.EqualTo(0));
        Assert.That(counts.ContainsKey(notRequested.GetId()), Is.False);
    }

    /// <summary>
    /// Tests that the account page is sorted by registration date (ties by id) or by login name,
    /// combined with the search text, the state filter and the paging.
    /// </summary>
    [Test]
    public async Task AccountPageIsSortedWithFiltersAndPagingAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        using (var context = contextProvider.CreateNewPlayerContext(new GameConfiguration()))
        {
            AddAccount(context, "player_c", AccountState.Normal, BaseDate.AddDays(1));
            AddAccount(context, "player_a", AccountState.Normal, BaseDate.AddDays(3));
            AddAccount(context, "player_b", AccountState.Normal, BaseDate.AddDays(2));
            AddAccount(context, "player_d", AccountState.Normal, BaseDate.AddDays(4));
            AddAccount(context, "player_x", AccountState.Banned, BaseDate.AddDays(5));
            AddAccount(context, "other", AccountState.Normal, BaseDate.AddDays(6));
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        using var queryContext = contextProvider.CreateNewPlayerContext(new GameConfiguration());
        var newest = await queryContext.SearchAccountPageAsync("player", AccountState.Normal, 1, 2, ListSortDirection.Descending).ConfigureAwait(false);
        var oldest = await queryContext.SearchAccountPageAsync("player", AccountState.Normal, 1, 2, ListSortDirection.Ascending).ConfigureAwait(false);
        var byLogin = await queryContext.SearchAccountPageAsync("player", AccountState.Normal, 1, 2, null).ConfigureAwait(false);
        var allNewest = await queryContext.SearchAccountPageAsync(string.Empty, null, 0, 2, ListSortDirection.Descending).ConfigureAwait(false);

        Assert.That(newest.Accounts.Select(a => a.LoginName), Is.EqualTo(new[] { "player_a", "player_b" }));
        Assert.That(newest.Total, Is.EqualTo(4));
        Assert.That(oldest.Accounts.Select(a => a.LoginName), Is.EqualTo(new[] { "player_b", "player_a" }));
        Assert.That(byLogin.Accounts.Select(a => a.LoginName), Is.EqualTo(new[] { "player_b", "player_c" }));
        Assert.That(allNewest.Accounts.Select(a => a.LoginName), Is.EqualTo(new[] { "other", "player_x" }));
        Assert.That(allNewest.Total, Is.EqualTo(6));
    }

    /// <summary>
    /// Tests that accounts with the same registration date keep a stable order by their id, so that paging neither skips nor repeats them.
    /// </summary>
    [Test]
    public async Task SameRegistrationDateIsOrderedByIdAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var ids = new List<Guid>();
        using (var context = contextProvider.CreateNewPlayerContext(new GameConfiguration()))
        {
            for (var i = 0; i < 5; i++)
            {
                ids.Add(AddAccount(context, $"same{i}", AccountState.Normal, BaseDate).GetId());
            }

            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        using var queryContext = contextProvider.CreateNewPlayerContext(new GameConfiguration());
        var first = await queryContext.SearchAccountPageAsync(string.Empty, null, 0, 3, ListSortDirection.Descending).ConfigureAwait(false);
        var second = await queryContext.SearchAccountPageAsync(string.Empty, null, 3, 3, ListSortDirection.Descending).ConfigureAwait(false);

        Assert.That(first.Accounts.Concat(second.Accounts).Select(a => a.GetId()), Is.EqualTo(ids.Order()));
    }

    private static Account AddAccount(IContext context, string loginName, AccountState state, DateTime registrationDate, params string[] characterNames)
    {
        var account = context.CreateNew<Account>();
        account.LoginName = loginName;
        account.EMail = loginName + "@example.com";
        account.State = state;
        account.RegistrationDate = registrationDate;
        foreach (var name in characterNames)
        {
            var character = context.CreateNew<Character>();
            character.Name = name;
            account.Characters.Add(character);
        }

        return account;
    }
}
