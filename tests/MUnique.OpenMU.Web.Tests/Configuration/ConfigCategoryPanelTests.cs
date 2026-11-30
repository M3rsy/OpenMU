// <copyright file="ConfigCategoryPanelTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Configuration;

using System.Threading;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Components.Layout;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.AdminAuth;

/// <summary>
/// Tests the <see cref="ConfigCategoryPanel"/>, which lists the configuration categories next to the configuration pages.
/// </summary>
[TestFixture]
public sealed class ConfigCategoryPanelTests
{
    /// <summary>
    /// The panel shows the same groups and entries as the "Game configuration" menu, including
    /// the link to the general settings of the loaded game configuration.
    /// </summary>
    [Test]
    public void ShowsTheGroupsOfTheConfigurationMenu()
    {
        var configuration = new Persistence.BasicModel.GameConfiguration { Id = Guid.NewGuid() };
        using var context = CreateContext(configuration);

        var panel = context.Render<ConfigCategoryPanel>();
        panel.WaitForState(() => panel.FindAll("a.config-category-link").Count > 0);

        var expectedGroups = ConfigNavMenu.GetCategoryGroups(configuration.Id);
        var headings = panel.FindAll(".config-category-heading").Select(h => h.TextContent.Trim()).ToList();
        Assert.That(headings, Is.EqualTo(expectedGroups.Select(g => g.Caption).ToList()));
        Assert.That(headings, Does.Contain(Resources.ConfigCategoryGroupGame).And.Contain(Resources.ConfigCategoryGroupServer));

        var links = panel.FindAll("a.config-category-link").Select(a => a.GetAttribute("href")).ToList();
        Assert.That(links, Is.EqualTo(expectedGroups.SelectMany(g => g.Entries).Select(e => e.Href).ToList()));
        Assert.That(links, Does.Contain($"edit-config/{typeof(GameConfiguration).FullName}/{configuration.Id}/hide-collections"));
        Assert.That(links, Does.Contain($"edit-config-grid/{typeof(MonsterDefinition).FullName}/"));
    }

    /// <summary>
    /// The entry of the edited type is highlighted, all others are not.
    /// </summary>
    [Test]
    public void HighlightsTheEntryOfTheActiveType()
    {
        using var context = CreateContext(new Persistence.BasicModel.GameConfiguration { Id = Guid.NewGuid() });

        var panel = context.Render<ConfigCategoryPanel>(p => p.Add(c => c.ActiveType, typeof(MonsterDefinition)));
        panel.WaitForState(() => panel.FindAll("a.config-category-link").Count > 0);

        var active = panel.FindAll("a.config-category-link.active");
        Assert.That(active, Has.Count.EqualTo(1));
        Assert.That(active[0].TextContent.Trim(), Is.EqualTo(Resources.Monsters));
        Assert.That(active[0].GetAttribute("aria-current"), Is.EqualTo("page"));
    }

    /// <summary>
    /// The filter hides the entries which don't match, and groups without a match.
    /// </summary>
    [Test]
    public void FilterHidesEntriesWhichDontMatch()
    {
        using var context = CreateContext(new Persistence.BasicModel.GameConfiguration { Id = Guid.NewGuid() });

        var panel = context.Render<ConfigCategoryPanel>();
        panel.WaitForState(() => panel.FindAll("a.config-category-link").Count > 0);
        panel.Find("input[type=search]").Input(Resources.Monsters.ToUpperInvariant());

        panel.WaitForAssertion(() =>
        {
            var captions = panel.FindAll("a.config-category-link").Select(a => a.TextContent.Trim()).ToList();
            Assert.That(captions, Is.EqualTo(new[] { Resources.Monsters }));
            Assert.That(panel.FindAll(".config-category-heading").Select(h => h.TextContent.Trim()), Is.EqualTo(new[] { Resources.ConfigCategoryGroupGame }));
        });

        panel.Find("input[type=search]").Input("does not exist at all");
        panel.WaitForAssertion(() =>
        {
            Assert.That(panel.FindAll("a.config-category-link"), Is.Empty);
            Assert.That(panel.Find(".config-category-empty").TextContent.Trim(), Is.EqualTo(Resources.ConfigCategoryNoMatch));
        });
    }

    private static BunitContext CreateContext(GameConfiguration configuration)
    {
        var context = new BunitContext();
        context.AddAdministratorAuthorization();
        var persistenceContext = new Mock<IContext>();
        persistenceContext.Setup(c => c.GetAsync<GameConfiguration>(It.IsAny<CancellationToken>())).ReturnsAsync([configuration]);
        var provider = new Mock<IPersistenceContextProvider>();
        provider.Setup(p => p.CreateNewContext()).Returns(persistenceContext.Object);
        var source = new GameConfigurationDataSource(NullLogger<GameConfigurationDataSource>.Instance, provider.Object);
        context.Services.AddSingleton<IDataSource<GameConfiguration>>(source);
        context.Services.AddSingleton<NavigationHistory>();
        return context;
    }
}
