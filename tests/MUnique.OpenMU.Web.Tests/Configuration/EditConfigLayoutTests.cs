// <copyright file="EditConfigLayoutTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Configuration;

using System.Threading;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.AdminAuth;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>
/// Tests the layout of the generic configuration editor: header, category panel, form header and save bar.
/// </summary>
[TestFixture]
public sealed class EditConfigLayoutTests
{
    /// <summary>
    /// The editor shows the page header, the category panel next to the form, the breadcrumb of the
    /// edited type in the form header and the save hint, while keeping the existing download link and actions.
    /// </summary>
    [Test]
    public void EditorShowsTheConfigurationLayout()
    {
        using var context = new BunitContext();
        context.AddAdministratorAuthorization();
        var persistenceContext = new Mock<IContext>();
        persistenceContext.Setup(c => c.GetAsync<GameConfiguration>(It.IsAny<CancellationToken>())).ReturnsAsync([new Persistence.BasicModel.GameConfiguration { Id = Guid.NewGuid() }]);
        var provider = new Mock<IPersistenceContextProvider>();
        provider.Setup(p => p.CreateNewContext()).Returns(persistenceContext.Object);
        using IDataSource<GameConfiguration> source = new GameConfigurationDataSource(NullLogger<GameConfigurationDataSource>.Instance, provider.Object);
        context.Services.AddSingleton(source);
        context.Services.AddSingleton(provider.Object);
        context.Services.AddSingleton(Mock.Of<IToastService>());
        context.Services.AddSingleton<IModalService>(new TestModalService(true));
        context.Services.AddSingleton<LoadingOverlayService>();
        context.Services.AddSingleton<NavigationHistory>();
        context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();

        var editor = context.Render<EditConfig>(p => p.Add(e => e.TypeString, typeof(GameConfiguration).FullName!));
        editor.WaitForState(() => editor.FindAll("form").Count == 1 && editor.FindAll("a.config-category-link").Count > 0);

        var typeCaption = typeof(GameConfiguration).GetTypeCaption();
        Assert.That(editor.Find(".admin-page-header h1").TextContent.Trim(), Is.EqualTo(typeCaption));
        Assert.That(editor.Find(".admin-page-header p").TextContent.Trim(), Is.EqualTo(Resources.ConfigurationSubtitle));
        Assert.That(editor.FindAll(".edit-shell-layout .config-category-panel"), Has.Count.EqualTo(1));

        var breadcrumb = editor.Find(".auto-form-header .config-form-breadcrumb");
        Assert.That(breadcrumb.TextContent, Does.Contain(Resources.ConfigCategoryGroupGame));
        Assert.That(editor.Find(".config-form-breadcrumb-current").TextContent.Trim(), Is.EqualTo(typeCaption));
        Assert.That(editor.FindAll(".auto-form-header h2"), Has.Count.EqualTo(1));

        Assert.That(editor.Find(".auto-form-savehint").TextContent.Trim(), Is.EqualTo(Resources.ConfigurationSaveHint));
        Assert.That(editor.FindAll(".auto-form-savebar button[type=submit]"), Has.Count.EqualTo(1));
        Assert.That(editor.FindAll(".auto-form-savebar button.btn-secondary"), Has.Count.EqualTo(1));
        Assert.That(editor.FindAll(".admin-page-actions a[download]"), Has.Count.EqualTo(1));
    }
}
