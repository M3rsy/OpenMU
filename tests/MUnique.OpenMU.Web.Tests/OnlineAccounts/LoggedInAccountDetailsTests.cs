// <copyright file="LoggedInAccountDetailsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.OnlineAccounts;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>
/// Tests for the character details of the <see cref="LoggedInAccountService"/>.
/// </summary>
[TestFixture]
public class LoggedInAccountDetailsTests
{
    /// <summary>
    /// Without in-process game servers no details are available (distributed deployment).
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task NoDetailsWithoutInProcessServersAsync()
    {
        var provider = new Mock<IServerProvider>();
        provider.SetupGet(p => p.Servers).Returns(new List<IManageableServer>());
        var service = new LoggedInAccountService(Mock.Of<ILoginServer>(), provider.Object, new MemoryCache(new MemoryCacheOptions()), AdminOperationTestServices.CreateExecutor());

        Assert.That(await service.GetCharacterDetailsAsync().ConfigureAwait(false), Is.Empty);
    }

    /// <summary>
    /// The details of an in-process player contain the IP address of its connection;
    /// the character data stays empty while no character is selected.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task DetailsOfInProcessPlayerContainIpAddressAsync()
    {
        var gameContext = new Mock<IGameServerContext>();
        gameContext.SetupGet(c => c.LoggerFactory).Returns(NullLoggerFactory.Instance);
        gameContext.SetupGet(c => c.Configuration).Returns(new GameConfiguration());
        gameContext.SetupGet(c => c.PersistenceContextProvider).Returns(new InMemoryPersistenceContextProvider());
        gameContext.SetupGet(c => c.PlugInManager).Returns(new PlugInManager(null, NullLoggerFactory.Instance, null, null));
        await using var player = new TestPlayer(gameContext.Object, "10.0.0.7")
        {
            Account = new Account { LoginName = "tester" },
        };
        gameContext.Setup(c => c.GetPlayersAsync()).ReturnsAsync(new List<Player> { player });
        var server = new Mock<IManageableServer>();
        server.SetupGet(s => s.Id).Returns(4);
        server.SetupGet(s => s.Type).Returns(ServerType.GameServer);
        server.As<IGameServerContextProvider>().SetupGet(s => s.Context).Returns(gameContext.Object);
        var provider = new Mock<IServerProvider>();
        provider.SetupGet(p => p.Servers).Returns(new List<IManageableServer> { server.Object });
        var service = new LoggedInAccountService(Mock.Of<ILoginServer>(), provider.Object, new MemoryCache(new MemoryCacheOptions()), AdminOperationTestServices.CreateExecutor());

        var details = await service.GetCharacterDetailsAsync().ConfigureAwait(false);

        Assert.That(details.Keys, Is.EquivalentTo(new[] { "tester" }));
        var entry = details["TESTER"];
        Assert.That(entry.IpAddress, Is.EqualTo("10.0.0.7"));
        Assert.That(entry.ClassName, Is.Null);
        Assert.That(entry.MapName, Is.Null);
    }

    private sealed class TestPlayer : Player, IHasIpAddress
    {
        public TestPlayer(IGameContext gameContext, string ipAddress)
            : base(gameContext)
        {
            this.IpAddress = ipAddress;
        }

        public string? IpAddress { get; }
    }
}
