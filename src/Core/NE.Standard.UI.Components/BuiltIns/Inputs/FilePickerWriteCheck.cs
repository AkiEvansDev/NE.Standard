using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;

namespace NE.Standard.UI.Components.BuiltIns.Inputs;

/// <summary>
/// Refuses client writes to a file or picture picker's display-only <c>Value</c> and to the selection handle property its variant does not
/// write, while holding a shelf's <c>SelectionIds</c> to non-empty upload handles.
/// </summary>
internal sealed class FilePickerWriteCheck : UIClientWriteCheck
{
    public static FilePickerWriteCheck Single { get; } = new(isShelf: false);

    public static FilePickerWriteCheck Shelf { get; } = new(isShelf: true);

    private readonly bool _isShelf;

    private FilePickerWriteCheck(bool isShelf)
    {
        _isShelf = isShelf;
    }

    /// <inheritdoc/>
    public override bool Accepts(UIProperty property, object? value)
    {
        if (property == IInputComponent.ValueProperty)
            return false;

        if (property == IFilePickerInputComponent.SelectionIdProperty)
            return !_isShelf && (value is null || (value is string id && (id.Length == 0 || !string.IsNullOrWhiteSpace(id))));

        if (property == IFilePickerInputComponent.SelectionIdsProperty)
            return _isShelf && AcceptsSelectionIds(value);

        return true;
    }

    private static bool AcceptsSelectionIds(object? value)
    {
        if (value is null)
            return true;

        if (value is not IReadOnlyList<string> ids)
            return false;

        for (var i = 0; i < ids.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(ids[i]))
                return false;
        }

        return true;
    }
}
