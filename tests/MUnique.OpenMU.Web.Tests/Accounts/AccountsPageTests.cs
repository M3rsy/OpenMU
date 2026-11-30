// <copyright file="AccountsPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Accounts;

using System.Threading;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Mcp;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>
/// Tests for the <see cref="Accounts"/> page.
/// </summary>
[TestFixture]
public class AccountsPageTests
{
    private Mock<IPlayerContext> _playerContext = null!;

    /// <summary>
    /// The header shows the number of registered accounts, and the rows show the online and state badges.
    /// </summary>
    [Test]
    public void ShowsCountAndBadges()
    {
        using var context = this.CreateContext(AdminPolicies.Operator, AdminPolicies.CashShop);

        var page = context.Render<Accounts>();

        page.WaitForAssertion(() =>
        {
            Assert.That(page.Find(".accounts-count").TextContent, Is.EqualTo(string.Format(Resources.AccountsRegisteredCount, 1234.ToString("N0"))));
            var rows = page.FindAll("tbody tr");
            Assert.That(rows, Has.Count.EqualTo(2));
            Assert.That(rows[0].QuerySelector(".admin-avatar")!.ClassList, Does.Contain("accounts-avatar-online"));
            Assert.That(rows[0].QuerySelector(".admin-badge-ok")!.TextContent, Is.EqualTo(Resources.AccountsOnline));
            Assert.That(rows[0].TextContent, Does.Contain("online@example.com"));
            Assert.That(rows[1].QuerySelector(".admin-avatar")!.ClassList, Does.Contain("accounts-avatar-banned"));
            Assert.That(rows[1].QuerySelector(".admin-badge-danger"), Is.Not.Null);
            Assert.That(rows[1].QuerySelector(".admin-badge-ok"), Is.Null);
        });
    }

    /// <summary>
    /// The existing actions are still offered to users with the corresponding roles, together with the export and create buttons.
    /// </summary>
    [Test]
    public void KeepsActions()
    {
        using var context = this.CreateContext(AdminPolicies.Operator, AdminPolicies.CashShop);

        var page = context.Render<Accounts>();

        page.WaitForAssertion(() =>
        {
            var row = page.FindAll("tbody tr")[0];
            var links = row.QuerySelectorAll("a").Select(a => a.GetAttribute("href")).ToList();
            Assert.That(links, Has.Some.StartsWith("edit-account/"));
            Assert.That(links, Has.Some.EqualTo("accounts/onlineguy/links"));
            Assert.That(links, Has.Some.EqualTo("accounts/onlineguy/cash-shop"));
            Assert.That(page.Find("a.accounts-export").GetAttribute("href"), Is.EqualTo("admin/accounts/export"));
            Assert.That(page.Find("button.accounts-create").TextContent, Does.Contain(Resources.Create));
        });
    }

    /// <summary>
    /// The export is only offered to operators.
    /// </summary>
    [Test]
    public void HidesExportForViewers()
    {
        using var context = this.CreateContext();

        var page = context.Render<Accounts>();

        page.WaitForAssertion(() => Assert.That(page.FindAll("tbody tr"), Has.Count.EqualTo(2)));
        Assert.That(page.FindAll("a.accounts-export"), Is.Empty);
    }

    /// <summary>
    /// A state tab filters the list and is passed on to the export.
    /// </summary>
    [Test]
    public void StateTabFiltersTheList()
    {
        using var context = this.CreateContext(AdminPolicies.Operator);
        var banned = new Account { LoginName = "bannedguy", State = AccountState.Banned };
        this._playerContext.Setup(c => c.SearchAccountPageAsync(string.Empty, AccountState.Banned, 0, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { banned }, 1));

        var page = context.Render<Accounts>();
        var bannedTab = page.FindAll(".admin-tabs button").Single(b => b.TextContent.Trim() == AccountState.Banned.GetEnumCaption());
        bannedTab.Click();

        page.WaitForAssertion(() =>
        {
            Assert.That(page.FindAll("tbody tr"), Has.Count.EqualTo(1));
            Assert.That(page.Find(".admin-tabs .active").GetAttribute("aria-selected"), Is.EqualTo("true"));
            Assert.That(page.Find("a.accounts-export").GetAttribute("href"), Is.EqualTo("admin/accounts/export?state=Banned"));
        });
    }

    private BunitContext CreateContext(params string[] policies)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("user");
        authorization.SetPolicies(policies);

        var online = new Account { LoginName = "onlineguy", EMail = "online@example.com", State = AccountState.Normal };
        var banned = new Account { LoginName = "bannedguy", EMail = "banned@example.com", State = AccountState.Banned };
        this._playerContext = new Mock<IPlayerContext>();
        this._playerContext.Setup(c => c.GetAccountsOrderedByLoginNameAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { online, banned });
        this._playerContext.Setup(c => c.GetAccountStatisticsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AccountStatistics(1234, 5, 2, 2000));
        var source = new Mock<IDataSource<Account>>();
        source.Setup(s => s.GetContextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(this._playerContext.Object);
        var loginServer = new Mock<ILoginServer>();
        loginServer.Setup(s => s.GetSnapshotAsync()).ReturnsAsync(new Dictionary<string, byte> { ["onlineguy"] = 1 });

        var service = new AccountService(source.Object, new TestModalService(true), AdminOperationTestServices.CreateExecutor(), Mock.Of<IToastService>());
        context.Services.AddSingleton(service);
        context.Services.AddSingleton<IDataService<Account>>(service);
        context.Services.AddSingleton<IModalService>(new TestModalService(true));
        context.Services.AddSingleton(loginServer.Object);
        context.Services.AddSingleton<NavigationHistory>();
        context.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        return context;
    }
}
