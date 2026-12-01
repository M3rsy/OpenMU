// <copyright file="LoggedInPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.OnlineAccounts;

using System.Globalization;
using Bunit;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Components;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.AdminAuth;
using MUnique.OpenMU.Web.Tests.Dashboard;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>
/// Tests for the redesigned <see cref="LoggedIn"/> page.
/// </summary>
[TestFixture]
public sealed class LoggedInPageTests
{
    private const string AccountName = "Test Account";

    private CultureInfo _previousCulture = null!;

    private CultureInfo _previousUiCulture = null!;

    /// <summary>
    /// Sets an invariant culture, so that the formatted values are predictable.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._previousCulture = CultureInfo.CurrentCulture;
        this._previousUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
    }

    /// <summary>
    /// Restores the culture.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        CultureInfo.CurrentCulture = this._previousCulture;
        CultureInfo.CurrentUICulture = this._previousUiCulture;
    }

    /// <summary>
    /// The statistic strip shows the online count, the peak of today, the average session and the offlevel and bot summary.
    /// </summary>
    [Test]
    public void StatisticsShowRealData()
    {
        using var context = CreateContext(withGameServers: false);

        var page = context.Render<LoggedIn>();

        Assert.That(page.Find(".admin-page-header p").TextContent, Is.EqualTo("Players currently connected to game servers"));
        var values = page.FindAll(".admin-stats .statistic-value").Select(v => v.TextContent.Trim()).ToList();
        Assert.That(values, Is.EqualTo(new[] { "1", "7", "1h 30m", "—" }));
        Assert.That(page.Find(".admin-stats").TextContent, Does.Contain("across 1 game servers"));
        Assert.That(page.Find(".admin-stats").TextContent, Does.Contain("Offlevel and bots are not active"));
    }

    /// <summary>
    /// The players table is shown in the "Connected players" card with the server, the session and the existing actions.
    /// </summary>
    [Test]
    public void PlayersTableShowsSessionServerAndActions()
    {
        using var context = CreateContext(withGameServers: false);

        var page = context.Render<LoggedIn>();

        Assert.That(page.Find("#tab-players").TextContent.Trim(), Is.EqualTo("Players (1)"));
        Assert.That(page.Find("#panel-players .card-header").TextContent.Trim(), Is.EqualTo("Connected players"));
        var row = page.Find("#panel-players tbody tr");
        Assert.That(row.QuerySelector(".online-accounts-avatar")?.TextContent, Is.EqualTo("TE"));
        Assert.That(row.TextContent, Does.Contain("online since"));
        Assert.That(row.TextContent, Does.Contain("GameServer 7"));
        Assert.That(row.TextContent, Does.Contain("1h 30m"));
        Assert.That(row.QuerySelector("button.btn-warning")?.TextContent, Does.Contain("Disconnect"));

        // Without the IP addresses of in-process players, the column isn't shown.
        Assert.That(page.Find("#panel-players thead").TextContent, Does.Not.Contain("IP address"));
    }

    /// <summary>
    /// The broadcast button opens the existing global message form in a modal dialog.
    /// </summary>
    [Test]
    public void BroadcastOpensGlobalMessageForm()
    {
        var modal = new Mock<IModalService>();
        using var context = CreateContext(withGameServers: true, modal.Object);

        var page = context.Render<LoggedIn>();
        page.Find("button.online-accounts-broadcast").Click();

        modal.Verify(m => m.Show<GlobalMessageForm>("Global Message", It.IsAny<ModalParameters?>(), It.IsAny<ModalOptions?>()), Times.Once);
    }

    /// <summary>
    /// Without in-process game servers (distributed deployment), no message can be broadcast from here.
    /// </summary>
    [Test]
    public void NoBroadcastWithoutGameServers()
    {
        using var context = CreateContext(withGameServers: false, Mock.Of<IModalService>());

        var page = context.Render<LoggedIn>();

        Assert.That(page.FindAll("button.online-accounts-broadcast"), Is.Empty);
    }

    private static BunitContext CreateContext(bool withGameServers, IModalService? modalService = null)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.AddAdministratorAuthorization();

        var time = new ManualTimeProvider();
        var now = time.UtcNow;
        var gameServer = TestServers.CreateMock(ServerType.GameServer, ServerState.Started, 7, id: 3).Object;
        var serverProvider = TestServers.CreateProvider(gameServer);

        // The peak of today is recorded by the dashboard history.
        var history = new OnlinePlayerHistory(serverProvider, time, NullLogger<OnlinePlayerHistory>.Instance);
        history.TakeSample();

        // The account has been seen online 90 minutes ago.
        var tracker = new OnlineSessionTracker(Mock.Of<ILoginServer>(), time, NullLogger<OnlineSessionTracker>.Instance);
        time.UtcNow = now.AddMinutes(-90);
        tracker.Update([AccountName]);
        time.UtcNow = now;

        context.Services.AddSingleton<TimeProvider>(time);
        context.Services.AddSingleton(serverProvider);
        context.Services.AddSingleton(history);
        context.Services.AddSingleton(tracker);
        context.Services.AddSingleton<NavigationHistory>();
        context.Services.AddSingleton(Mock.Of<IToastService>());
        if (modalService is not null)
        {
            context.Services.AddSingleton(modalService);
        }

        if (withGameServers)
        {
            context.Services.AddSingleton<IDictionary<int, IGameServer>>(new Dictionary<int, IGameServer>());
        }

        context.Services.AddSingleton(new LoggedInAccountService(Mock.Of<ILoginServer>(), serverProvider, new MemoryCache(new MemoryCacheOptions()), AdminOperationTestServices.CreateExecutor()));
        context.Services.AddSingleton(new OfflineAccountService(serverProvider));
        context.Services.AddSingleton(new BotAccountService(serverProvider, new MemoryCache(new MemoryCacheOptions())));
        context.Services.AddSingleton<IDataService<LoggedInAccount>>(new ListDataService<LoggedInAccount>([new LoggedInAccount(AccountName, 3)]));
        context.Services.AddSingleton<IDataService<OfflineAccount>>(new ListDataService<OfflineAccount>([]));
        context.Services.AddSingleton<IDataService<BotAccount>>(new ListDataService<BotAccount>([]));
        return context;
    }

    private sealed class ListDataService<T> : IDataService<T>
        where T : class
    {
        private readonly List<T> _items;

        public ListDataService(List<T> items)
        {
            this._items = items;
        }

        public Task<List<T>> GetAsync(int offset, int count)
        {
            return Task.FromResult(this._items.Skip(offset).Take(count).ToList());
        }
    }
}
