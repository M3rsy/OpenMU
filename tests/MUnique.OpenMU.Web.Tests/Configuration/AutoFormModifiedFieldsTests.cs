// <copyright file="AutoFormModifiedFieldsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Configuration;

using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Properties;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Tests the tracking of modified fields of the <see cref="AutoForm{T}"/>, and its header and save bar.
/// </summary>
[TestFixture]
public sealed class AutoFormModifiedFieldsTests
{
    /// <summary>
    /// The form starts without the badge, counts each modified field once and marks its label.
    /// </summary>
    [Test]
    public void CountsDistinctModifiedFields()
    {
        using var context = CreateContext();
        var model = new TestModel();
        var form = context.Render<AutoForm<TestModel>>(p => p.Add(f => f.Model, model));

        Assert.That(form.FindAll(".auto-form-unsaved"), Is.Empty);
        Assert.That(form.FindAll(".field-modified-dot"), Is.Empty);

        form.Find("#Name").Change("first");
        Assert.That(form.Find(".auto-form-unsaved").TextContent.Trim(), Is.EqualTo(Resources.UnsavedChangesOne));
        Assert.That(form.Find(".auto-form-unsaved").ClassList, Does.Contain("admin-badge-warning"));

        form.Find("#Name").Change("second");
        Assert.That(form.Find(".auto-form-unsaved").TextContent.Trim(), Is.EqualTo(Resources.UnsavedChangesOne));

        form.Find("#IsActive").Change(true);
        Assert.That(form.Find(".auto-form-unsaved").TextContent.Trim(), Is.EqualTo(string.Format(Resources.UnsavedChangesCount, 2)));
        Assert.That(form.FindAll(".field-modified-dot"), Has.Count.EqualTo(2));
        Assert.That(form.Find("#Name").ClassList, Does.Contain("modified"));
        Assert.That(model.Name, Is.EqualTo("second"));
        Assert.That(model.IsActive, Is.True);
    }

    /// <summary>
    /// After a successful submit, the markers are reset. The submit callback is still invoked.
    /// </summary>
    [Test]
    public void SubmitResetsTheModifiedFields()
    {
        using var context = CreateContext();
        var submits = 0;
        var form = context.Render<AutoForm<TestModel>>(p => p
            .Add(f => f.Model, new TestModel())
            .Add(f => f.OnValidSubmit, () => submits++));

        form.Find("#Name").Change("changed");
        form.Find("form").Submit();

        Assert.That(submits, Is.EqualTo(1));
        Assert.That(form.FindAll(".auto-form-unsaved"), Is.Empty);
        Assert.That(form.FindAll(".field-modified-dot"), Is.Empty);
        Assert.That(form.Find("#Name").ClassList, Does.Not.Contain("modified"));
    }

    /// <summary>
    /// When the data still has unsaved changes after the submit (e.g. because saving failed), the markers are kept.
    /// </summary>
    [Test]
    public void SubmitKeepsTheModifiedFieldsWhenChangesAreStillUnsaved()
    {
        using var context = CreateContext();
        var form = context.Render<AutoForm<TestModel>>(p => p
            .Add(f => f.Model, new TestModel())
            .Add(f => f.HasUnsavedChanges, () => true));

        form.Find("#Name").Change("changed");
        form.Find("form").Submit();

        Assert.That(form.Find(".auto-form-unsaved").TextContent.Trim(), Is.EqualTo(Resources.UnsavedChangesOne));
    }

    /// <summary>
    /// The optional header and save hint are rendered; the existing actions keep working.
    /// </summary>
    [Test]
    public void RendersHeaderSaveHintAndActions()
    {
        using var context = CreateContext();
        var reloads = 0;
        RenderFragment header = builder => builder.AddMarkupContent(0, "<h2 class=\"test-header\">Title</h2>");
        var form = context.Render<AutoForm<TestModel>>(p => p
            .Add(f => f.Model, new TestModel())
            .Add(f => f.Header, header)
            .Add(f => f.SaveHint, "Applies after save.")
            .Add(f => f.OnReload, EventCallback.Factory.Create(this, () => reloads++)));

        Assert.That(form.Find(".auto-form-header .test-header").TextContent, Is.EqualTo("Title"));
        Assert.That(form.Find(".auto-form-savebar .auto-form-savehint").TextContent.Trim(), Is.EqualTo("Applies after save."));
        Assert.That(form.Find(".auto-form-savebar button[type=submit]").TextContent.Trim(), Is.EqualTo(Resources.Save));
        form.Find(".auto-form-savebar button.btn-secondary").Click();
        Assert.That(reloads, Is.EqualTo(1));
    }

    /// <summary>
    /// A boolean field is rendered as a switch.
    /// </summary>
    [Test]
    public void BooleanFieldIsASwitch()
    {
        using var context = CreateContext();
        var form = context.Render<AutoForm<TestModel>>(p => p.Add(f => f.Model, new TestModel()));

        var checkbox = form.Find("#IsActive");
        Assert.That(checkbox.GetAttribute("role"), Is.EqualTo("switch"));
        Assert.That(checkbox.ParentElement!.ClassList, Does.Contain("form-switch"));
    }

    private static BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();
        return context;
    }

    /// <summary>
    /// A simple model for the form.
    /// </summary>
    public sealed class TestModel
    {
        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether this instance is active.
        /// </summary>
        public bool IsActive { get; set; }
    }
}
