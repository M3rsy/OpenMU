// <copyright file="ServersPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Servers;

using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.AdminAuth;
using MUnique.OpenMU.Web.Tests.Dashboard;
using MUnique.OpenMU.Web.Tests.Mcp;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>
/// Tests for the <see cref="Servers"/> page.
/// </summary>
[TestFixture]
public sealed class ServersPageTests
{
    private BunitContext _context = null!;

    private Mock<IManageableServer> _runningGameServer = null!;

    private ManualTimeProvider _timeProvider = null!;

    private CultureInfo _previousCulture = null!;

    private CultureInfo _previousUiCulture = null!;

    /// <summary>
    /// Sets up the page with two game servers, a connect server and a chat server.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._previousCulture = CultureInfo.CurrentCulture;
        this._previousUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var persistence = new InMemoryPersistenceContextProvider();
        Guid connectServerId;
        using (var context = persistence.CreateNewConfigurationContext())
        {
            var client = context.CreateNew<GameClientDefinition>();
            client.Description = "Season 6 Episode 3";

            var gameServer = context.CreateNew<GameServerDefinition>();
            gameServer.ServerID = 0;
            gameServer.Description = "Main";
            var gameEndpoint = context.CreateNew<GameServerEndpoint>();
            gameEndpoint.NetworkPort = 55901;
            gameEndpoint.Client = client;
            gameServer.Endpoints.Add(gameEndpoint);

            var connectServer = context.CreateNew<ConnectServerDefinition>();
            if (connectServer.Id == Guid.Empty)
            {
                connectServer.Id = Guid.NewGuid();
            }

            connectServer.ClientListenerPort = 44405;
            connectServer.Client = client;
            connectServerId = connectServer.Id;

            var chatServer = context.CreateNew<ChatServerDefinition>();
            var chatEndpoint = context.CreateNew<ChatServerEndpoint>();
            chatEndpoint.NetworkPort = 55980;
            chatServer.Endpoints.Add(chatEndpoint);
        }

        var runningGameServer = TestServers.CreateMock(ServerType.GameServer, ServerState.Started, 450, 500, id: 0);
        runningGameServer.Setup(s => s.Description).Returns("Main");
        this._runningGameServer = runningGameServer;
        var stoppedGameServer = TestServers.CreateMock(ServerType.GameServer, ServerState.Stopped, 0, 500, id: 1);
        stoppedGameServer.Setup(s => s.Description).Returns("Event");
        var connectServerMock = TestServers.CreateMock(ServerType.ConnectServer, ServerState.Started, 30, 10000, id: 0);
        connectServerMock.Setup(s => s.ConfigurationId).Returns(connectServerId);
        var chatServerMock = TestServers.CreateMock(ServerType.ChatServer, ServerState.Started, 3, int.MaxValue, id: SpecialServerIds.ChatServer);
        var servers = new List<IManageableServer> { runningGameServer.Object, stoppedGameServer.Object, connectServerMock.Object, chatServerMock.Object };
        var provider = new Mock<IServerProvider>();
        provider.SetupGet(p => p.Servers).Returns(servers);

        this._timeProvider = new ManualTimeProvider();
        var tracker = new ServerUptimeTracker(provider.Object, this._timeProvider);
        tracker.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
        this._timeProvider.UtcNow += TimeSpan.FromMinutes(90);

        this._context = new BunitContext();
        this._context.JSInterop.Mode = JSRuntimeMode.Loose;
        this._context.AddAdministratorAuthorization();
        this._context.Services.AddSingleton(provider.Object);
        this._context.Services.AddSingleton(tracker);
        this._context.Services.AddSingleton<IDictionary<int, IGameServer>>(new Dictionary<int, IGameServer>());
        this._context.Services.AddSingleton(Mock.Of<IToastService>());
        this._context.Services.AddSingleton(Mock.Of<IGameServerInstanceManager>());
        this._context.Services.AddSingleton(Mock.Of<IConnectServerInstanceManager>());
        this._context.Services.AddSingleton<IPersistenceContextProvider>(persistence);
        this._context.Services.AddSingleton(Mock.Of<IDataSource<GameConfiguration>>());
        this._context.Services.AddSingleton<IModalService>(new TestModalService(true));
        this._context.Services.AddSingleton(new ServerWriteOperations(provider.Object, AdminOperationTestServices.CreateExecutor(), new AdminWriteSettings()));
        this._context.Services.AddSingleton<NavigationHistory>();
        this._context.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
    }

    /// <summary>
    /// Restores the culture and releases the renderer.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        this._context.Dispose();
        CultureInfo.CurrentCulture = this._previousCulture;
        CultureInfo.CurrentUICulture = this._previousUiCulture;
    }

    /// <summary>
    /// The statistic strip shows the running game servers, the players, the connect servers and the chat server.
    /// </summary>
    [Test]
    public void ShowsStatistics()
    {
        var page = this._context.Render<Servers>();

        var values = page.FindAll(".statistic-value").Select(v => Normalize(v.TextContent)).ToList();
        Assert.That(values, Has.Count.EqualTo(4));
        Assert.That(values[0], Is.EqualTo("1 / 2"));
        Assert.That(values[1], Is.EqualTo("450"));
        Assert.That(values[2], Is.EqualTo("1"));
        Assert.That(values[3], Is.EqualTo(ServerState.Started.GetEnumCaption()));
        Assert.That(page.Markup, Does.Contain(string.Format(Resources.ServersStoppedCount, 1)));
        Assert.That(page.Markup, Does.Contain(string.Format(Resources.ServersTotalCapacity, 1000.ToString("N0"))));
        Assert.That(page.Markup, Does.Contain(string.Format(Resources.ServersConnectedClients, 3)));
    }

    /// <summary>
    /// The game server rows show the endpoint, the load, the uptime and the state.
    /// </summary>
    [Test]
    public void ShowsGameServerDetails()
    {
        var page = this._context.Render<Servers>();

        page.WaitForAssertion(() =>
        {
            var row = page.Find("#game-servers tbody tr");
            var text = Normalize(row.TextContent);
            Assert.That(text, Does.Contain("Main"));
            Assert.That(text, Does.Contain("0.0.0.0:55901"));
            Assert.That(text, Does.Contain("450 / 500"));
            Assert.That(text, Does.Contain("1h 30m"));
            Assert.That(row.QuerySelector(".admin-meter.server-load-high"), Is.Not.Null);
            Assert.That(row.QuerySelector(".admin-badge.admin-badge-ok"), Is.Not.Null);
        });

        var stoppedRow = page.FindAll("#game-servers tbody tr")[1];
        Assert.That(stoppedRow.QuerySelector(".admin-badge:not(.admin-badge-ok):not(.admin-badge-warning)"), Is.Not.Null);
        Assert.That(page.Find("#game-servers .card-header").TextContent, Does.Contain(string.Format(Resources.ServersRunningCount, 1)));
    }

    /// <summary>
    /// The connect and chat server cards show the client and the ports.
    /// </summary>
    [Test]
    public void ShowsConnectAndChatServers()
    {
        var page = this._context.Render<Servers>();

        page.WaitForAssertion(() =>
        {
            var connectText = Normalize(page.Find("#connect-servers tbody").TextContent);
            Assert.That(connectText, Does.Contain("Season 6 Episode 3"));
            Assert.That(connectText, Does.Contain("44405"));
            var chatText = Normalize(page.Find("#chat-servers tbody").TextContent);
            Assert.That(chatText, Does.Contain("55980"));
        });
    }

    /// <summary>
    /// The existing actions of the page are still available.
    /// </summary>
    [Test]
    public void KeepsExistingActions()
    {
        var page = this._context.Render<Servers>();

        Assert.That(page.Find("a[href='create-game-server']"), Is.Not.Null);
        Assert.That(page.Find("a[href='create-connect-server']"), Is.Not.Null);
        Assert.That(page.Markup, Does.Contain(Resources.ReloadConfigurationAndRestartAllGameServers));
        Assert.That(page.Markup, Does.Contain(Resources.GlobalMessage));
        Assert.That(page.FindAll($"button[title='{Resources.Start}']"), Has.Count.EqualTo(4));
        Assert.That(page.FindAll($"button[title='{Resources.Stop}']"), Has.Count.EqualTo(4));
        Assert.That(page.FindAll($"button.btn-success[title='{Resources.Start}']"), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// A started game server can be restarted on its own: after the confirmation it's stopped and started again,
    /// while the other servers keep running.
    /// </summary>
    [Test]
    public void RestartsASingleGameServer()
    {
        var state = ServerState.Started;
        var calls = new List<string>();
        this._runningGameServer.Setup(s => s.ServerState).Returns(() => state);
        this._runningGameServer.Setup(s => s.ShutdownAsync()).Callback(() =>
        {
            calls.Add("shutdown");
            state = ServerState.Stopped;
        }).Returns(ValueTask.CompletedTask);
        this._runningGameServer.Setup(s => s.StartAsync()).Callback(() =>
        {
            calls.Add("start");
            state = ServerState.Started;
        }).Returns(ValueTask.CompletedTask);

        var page = this._context.Render<Servers>();
        var restartButtons = page.FindAll($"button[title='{Resources.RestartServer}']");

        Assert.That(restartButtons, Has.Count.EqualTo(2), "Only the started game server and the started connect server can be restarted.");
        page.Find($"tr[id='0'] button[title='{Resources.RestartServer}']").Click();

        page.WaitForAssertion(() => Assert.That(calls, Is.EqualTo(new[] { "shutdown", "start" })));
        Assert.That(state, Is.EqualTo(ServerState.Started));
    }

    private static string Normalize(string text) => Regex.Replace(text, @"\s+", " ").Trim();
}
