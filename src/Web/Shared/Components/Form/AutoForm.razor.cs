// <copyright file="AutoForm.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

/// <summary>
/// A generic auto-generated form for a model of type <typeparamref name="T"/>.
/// Renders all public properties via <see cref="AutoFields"/> and optionally shows
/// a search box to filter fields when the model exposes many properties.
/// </summary>
/// <remarks>
/// The form tracks which fields were modified since it was loaded or successfully submitted,
/// shows their count in a badge and marks the modified fields.
/// </remarks>
/// <typeparam name="T">The model type to edit.</typeparam>
public partial class AutoForm<T> : IDisposable
{
    private readonly HashSet<FieldIdentifier> _modifiedFields = [];

    private string? _currentSearchTerm;
    private string? _lastIncomingSearchTerm;
    private EditContext? _editContext;

    /// <summary>
    /// Gets or sets the model of the form.
    /// </summary>
    [Parameter]
    public T Model { get; set; } = default!;

    /// <summary>
    /// Gets or sets a value indicating whether collection properties should be hidden.
    /// </summary>
    [Parameter]
    public bool HideCollections { get; set; }

    /// <summary>
    /// Gets or sets the callback invoked when the form is submitted with valid data.
    /// </summary>
    [Parameter]
    public EventCallback OnValidSubmit { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the form is in a processing state,
    /// e.g. while saving data. When <see langword="true" />, the save button is
    /// disabled and shows a spinner.
    /// </summary>
    [Parameter]
    public bool IsProcessing { get; set; }

    /// <summary>
    /// Gets or sets the callback invoked when the cancel button is clicked.
    /// When <see langword="null"/>, the cancel button is not rendered.
    /// </summary>
    [Parameter]
    public EventCallback? OnCancel { get; set; }

    /// <summary>
    /// Gets or sets the callback invoked when the reload button is clicked. It re-reads the saved
    /// data and overwrites the form, discarding unsaved changes.
    /// When not set, the reload button is not rendered.
    /// </summary>
    [Parameter]
    public EventCallback? OnReload { get; set; }

    /// <summary>
    /// Gets or sets an optional search term used to pre-filter the form fields.
    /// The value is treated as an initial suggestion — the user can still type freely.
    /// </summary>
    [Parameter]
    public string? SearchTerm { get; set; }

    /// <summary>
    /// Gets or sets an optional header, e.g. a title, which is shown above the fields
    /// next to the badge of unsaved changes.
    /// </summary>
    [Parameter]
    public RenderFragment? Header { get; set; }

    /// <summary>
    /// Gets or sets an optional hint which is shown in the save bar, e.g. when the changes take effect.
    /// </summary>
    [Parameter]
    public string? SaveHint { get; set; }

    /// <summary>
    /// Gets or sets an optional function which is called after <see cref="OnValidSubmit"/> and determines
    /// if the data still has unsaved changes, e.g. because saving failed. In this case, the fields stay
    /// marked as modified. When not set, a submit is considered to have saved all changes.
    /// </summary>
    [Parameter]
    public Func<bool>? HasUnsavedChanges { get; set; }

    /// <summary>
    /// Gets the number of distinct fields which were modified since the form was loaded or successfully submitted.
    /// </summary>
    private int ModifiedFieldCount => this._modifiedFields.Count;

    /// <summary>
    /// Gets a value indicating whether the search box should be displayed.
    /// The box appears automatically when the model has many properties,
    /// or when the user has already started typing a search term.
    /// </summary>
    private bool ShowSearch =>
        !string.IsNullOrWhiteSpace(this._currentSearchTerm)
        || (this.Model?.GetType().GetProperties().Length ?? 0) > 15;

    /// <inheritdoc />
    public void Dispose()
    {
        this.DetachEditContext();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (!ReferenceEquals(this._editContext?.Model, this.Model))
        {
            this.DetachEditContext();
            this._editContext = new EditContext(this.Model!);
            this._editContext.OnFieldChanged += this.OnFieldChanged;
        }

        // Only sync the externally-supplied SearchTerm on actual changes to avoid
        // clobbering what the user has already typed in the input box.
        if (string.Equals(this.SearchTerm, this._lastIncomingSearchTerm, StringComparison.Ordinal))
        {
            return;
        }

        this._lastIncomingSearchTerm = this.SearchTerm;
        this._currentSearchTerm = this.SearchTerm;
    }

    private void OnFieldChanged(object? sender, FieldChangedEventArgs e)
    {
        if (this._modifiedFields.Add(e.FieldIdentifier))
        {
            this.StateHasChanged();
        }
    }

    private async Task OnValidSubmitAsync()
    {
        await this.OnValidSubmit.InvokeAsync().ConfigureAwait(true);
        if (this.HasUnsavedChanges?.Invoke() is true || this._editContext is not { } editContext)
        {
            return;
        }

        this._modifiedFields.Clear();
        editContext.MarkAsUnmodified();

        // Lets the fields render their unmodified state.
        editContext.NotifyValidationStateChanged();
    }

    private void DetachEditContext()
    {
        if (this._editContext is { } editContext)
        {
            editContext.OnFieldChanged -= this.OnFieldChanged;
        }

        this._editContext = null;
        this._modifiedFields.Clear();
    }
}
