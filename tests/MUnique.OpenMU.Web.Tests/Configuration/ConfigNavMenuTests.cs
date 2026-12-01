// <copyright file="ConfigNavMenuTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Configuration;

using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Web.AdminPanel.Components.Layout;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.AdminAuth;

/// <summary>
/// Tests the "Game configuration" menu of the sidebar.
/// </summary>
[TestFixture]
public sealed class ConfigNavMenuTests
{
    /// <summary>
    /// The menu links to the same categories as the category panel of the configuration pages,
    /// in the same order, with a divider between the groups.
    /// </summary>
    [Test]
    public void LinksToTheSharedCategories()
    {
        var configurationId = Guid.NewGuid();
        using var context = new BunitContext();
        context.AddAdministratorAuthorization();
        context.Services.AddSingleton<NavigationHistory>();

        var menu = context.Render<ConfigNavMenu>(p => p.Add(m => m.GameConfigurationId, configurationId));

        var groups = ConfigNavMenu.GetCategoryGroups(configurationId);
        var links = menu.FindAll("a.dropdown-item").Select(a => a.GetAttribute("href")).ToList();
        Assert.That(links, Is.EqualTo(groups.SelectMany(g => g.Entries).Select(e => e.Href).ToList()));
        Assert.That(links, Does.Contain("cash-shop-catalog"));
        Assert.That(links, Does.Contain($"edit-config/{typeof(GameConfiguration).FullName}/{configurationId}/hide-collections"));
        Assert.That(menu.FindAll("hr.dropdown-divider"), Has.Count.EqualTo(groups.Count - 1));
    }
}
