// <copyright file="LoginPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.AdminAuth;

using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Components.Layout;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Components;

/// <summary>
/// Tests for the <see cref="Login"/> page and its <see cref="LoginLayout"/>.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LoginPageTests
{
    private BunitContext _context = null!;

    private CultureInfo _previousUiCulture = null!;

    /// <summary>
    /// Sets up the test context with the services of the login page and an empty user repository.
    /// </summary>
    [SetUp]
    public void Setup()
    {
        this._previousUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");

        this._context = new BunitContext();
        this._context.JSInterop.Mode = JSRuntimeMode.Loose;
        var services = this._context.Services;
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
        services.AddDataProtection();
        services.AddSingleton<IAdminUserRepository>(new InMemoryAdminUserRepository());
        services.AddSingleton(Options.Create(new AdminPanelAuthOptions()));
        services.AddSingleton<AdminUserSecretProtector>();
        services.AddSingleton<IPasswordHasher<AdminUser>, BCryptPasswordHasher>();
        services.AddSingleton<BootstrapAdminUserProvider>();
        services.AddSingleton<SignInTicketService>();
        services.AddScoped<AdminUserStore>();
        services.AddScoped<IUserStore<AdminUser>>(provider => provider.GetRequiredService<AdminUserStore>());
        services.AddScoped<AdminLoginService>();
        services.AddSingleton<AdminPrincipalValidator>();
        services.AddScoped<AdminAuthenticationStateProvider>();
        services.AddIdentityCore<AdminUser>().AddDefaultTokenProviders();
        services.AddSingleton(Options.Create(new RequestLocalizationOptions
        {
            SupportedUICultures = [CultureInfo.GetCultureInfo("en"), CultureInfo.GetCultureInfo("de")],
        }));
        this._context.ComponentFactories.AddStub<MUnique.OpenMU.Web.Shared.Components.Toast.ToastContainer>();
    }

    /// <summary>
    /// Restores the culture and disposes the test context.
    /// </summary>
    [TearDown]
    public void Teardown()
    {
        this._context.Dispose();
        CultureInfo.CurrentUICulture = this._previousUiCulture;
    }

    /// <summary>
    /// The password is hidden at first and the toggle button shows and hides it again.
    /// </summary>
    [Test]
    public void TogglesThePasswordVisibility()
    {
        var page = this._context.Render<Login>();

        Assert.That(page.Find("#login-password").GetAttribute("type"), Is.EqualTo("password"));
        var toggle = page.Find("button.login-password-toggle");
        Assert.That(toggle.GetAttribute("aria-label"), Is.EqualTo(Resources.ShowPassword));
        Assert.That(toggle.GetAttribute("aria-pressed"), Is.EqualTo("false"));

        toggle.Click();

        Assert.That(page.Find("#login-password").GetAttribute("type"), Is.EqualTo("text"));
        toggle = page.Find("button.login-password-toggle");
        Assert.That(toggle.GetAttribute("aria-label"), Is.EqualTo(Resources.HidePassword));
        Assert.That(toggle.GetAttribute("aria-pressed"), Is.EqualTo("true"));

        toggle.Click();

        Assert.That(page.Find("#login-password").GetAttribute("type"), Is.EqualTo("password"));
    }

    /// <summary>
    /// A wrong login keeps showing the existing error message, and the password is hidden again.
    /// </summary>
    [Test]
    public void ShowsTheErrorForWrongCredentials()
    {
        var page = this._context.Render<Login>();
        page.Find("#login-name").Change("nobody");
        page.Find("#login-password").Change("wrong password");
        page.Find("button.login-password-toggle").Click();

        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.That(page.Find(".alert-danger").TextContent.Trim(), Is.EqualTo(Resources.InvalidCredentials)));
        Assert.That(page.Find("#login-password").GetAttribute("type"), Is.EqualTo("password"));
        Assert.That(page.Find("h2").TextContent.Trim(), Is.EqualTo(Resources.SignIn));
    }

    /// <summary>
    /// The login layout offers the theme and the language selection before signing in.
    /// </summary>
    [Test]
    public void LayoutOffersThemeAndLanguage()
    {
        var layout = this._context.Render<LoginLayout>(parameters => parameters
            .Add(l => l.Body, (RenderFragment)(builder => builder.AddContent(0, "form"))));

        Assert.That(layout.FindComponents<ThemeSelector>(), Has.Count.EqualTo(1));
        Assert.That(layout.FindComponents<CultureSelector>(), Has.Count.EqualTo(1));
        Assert.That(layout.Find(".login-brand").TextContent, Does.Contain(Resources.LoginHeadline));
        Assert.That(layout.Find(".login-main").TextContent, Does.Contain("form"));
    }
}
