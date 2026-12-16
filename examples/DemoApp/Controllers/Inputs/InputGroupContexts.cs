using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DemoApp.Controllers.Base;

namespace DemoApp.Controllers.Inputs;

/// <summary>
/// The one row every value section ends on: whether the field can be typed into at all.
/// </summary>
/// <remarks>The derived constructor registers it through <see cref="AddReadOnlyOption"/> after its own rows, so it closes the section.</remarks>
internal abstract partial class InputValueGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial bool IsReadOnly { get; set; }

    protected void AddReadOnlyOption()
        => AddOption(nameof(IsReadOnly), ToggleIsReadOnly, () => IsReadOnly);

    public void ToggleIsReadOnly()
        => SetLastChange(nameof(IsReadOnly), IsReadOnly = !IsReadOnly);
}

/// <summary>
/// What every field draws around what is typed into it: the appearance, the size, and the hint shown while it is empty.
/// </summary>
internal abstract partial class FieldChromeGroupContext(string? placeholder) : DemoGroupContext
{
    // A field as well: a primary-constructor parameter may not be both captured and used to initialize a member.
    private readonly string? _placeholder = placeholder;

    [RecursiveMember]
    public partial UIInputAppearance? Appearance { get; set; } = UIInputAppearance.Filled;

    [RecursiveMember]
    public partial UISize? Size { get; set; } = UISize.Medium;

    [RecursiveMember]
    public partial string? Placeholder { get; set; } = placeholder;

    protected void AddAppearanceOption()
        => AddOption(nameof(Appearance), CycleAppearance, () => Appearance);

    protected void AddSizeOption()
        => AddOption(nameof(Size), CycleSize, () => Size);

    protected void AddPlaceholderOption()
        => AddOption(nameof(Placeholder), TogglePlaceholder, () => Placeholder);

    public void CycleAppearance()
        => SetLastChange(nameof(Appearance), Appearance = CycleEnum(Appearance));

    public void CycleSize()
        => SetLastChange(nameof(Size), Size = CycleEnum(Size));

    // Only visible with the field empty, which is what the Value row's empty and unset steps are for.
    public void TogglePlaceholder()
        => SetLastChange(nameof(Placeholder), Placeholder = CycleValue(Placeholder, null, _placeholder));
}

/// <summary>
/// A field that can carry a clear button beside its value.
/// </summary>
internal abstract partial class ClearableFieldGroupContext(string? placeholder) : FieldChromeGroupContext(placeholder)
{
    [RecursiveMember]
    public partial bool ShowClearButton { get; set; }

    protected void AddClearButtonOption()
        => AddOption(nameof(ShowClearButton), ToggleShowClearButton, () => ShowClearButton);

    public void ToggleShowClearButton()
        => SetLastChange(nameof(ShowClearButton), ShowClearButton = !ShowClearButton);
}

/// <summary>
/// A field with a glyph at either end; the glyphs are passed in because an affix says what the field is for.
/// </summary>
internal abstract partial class AffixedFieldGroupContext(string? placeholder, string prefixGlyph, string suffixGlyph) : ClearableFieldGroupContext(placeholder)
{
    [RecursiveMember]
    public partial string? PrefixIcon { get; set; }

    [RecursiveMember]
    public partial string? SuffixIcon { get; set; }

    protected void AddAffixIconOptions()
    {
        AddOption(nameof(PrefixIcon), CyclePrefixIcon, () => PrefixIcon);
        AddOption(nameof(SuffixIcon), CycleSuffixIcon, () => SuffixIcon);
    }

    public void CyclePrefixIcon()
        => SetLastChange(nameof(PrefixIcon), PrefixIcon = CycleIconValue(PrefixIcon, prefixGlyph));

    public void CycleSuffixIcon()
        => SetLastChange(nameof(SuffixIcon), SuffixIcon = CycleIconValue(SuffixIcon, suffixGlyph));
}

/// <summary>
/// Prefix and suffix words and glyphs shared by single-line text and number fields.
/// </summary>
internal sealed partial class TextAffixesGroupContext : DemoGroupContext
{
    private readonly string _samplePrefix;
    private readonly string _sampleSuffix;
    private readonly string _prefixGlyph;
    private readonly string _suffixGlyph;

    [RecursiveMember]
    public partial string? PrefixText { get; set; }

    [RecursiveMember]
    public partial string? SuffixText { get; set; }

    [RecursiveMember]
    public partial string? PrefixIcon { get; set; }

    [RecursiveMember]
    public partial string? SuffixIcon { get; set; }

    public TextAffixesGroupContext(string samplePrefix, string sampleSuffix, string prefixGlyph, string suffixGlyph)
    {
        _samplePrefix = samplePrefix;
        _sampleSuffix = sampleSuffix;
        _prefixGlyph = prefixGlyph;
        _suffixGlyph = suffixGlyph;

        AddOption(nameof(PrefixText), TogglePrefixText, () => PrefixText);
        AddOption(nameof(SuffixText), ToggleSuffixText, () => SuffixText);
        AddOption(nameof(PrefixIcon), CyclePrefixIcon, () => PrefixIcon);
        AddOption(nameof(SuffixIcon), CycleSuffixIcon, () => SuffixIcon);
    }

    public void TogglePrefixText()
        => SetLastChange(nameof(PrefixText), PrefixText = CycleValue(PrefixText, null, _samplePrefix));

    public void ToggleSuffixText()
        => SetLastChange(nameof(SuffixText), SuffixText = CycleValue(SuffixText, null, _sampleSuffix));

    public void CyclePrefixIcon()
        => SetLastChange(nameof(PrefixIcon), PrefixIcon = CycleIconValue(PrefixIcon, _prefixGlyph));

    public void CycleSuffixIcon()
        => SetLastChange(nameof(SuffixIcon), SuffixIcon = CycleIconValue(SuffixIcon, _suffixGlyph));
}

/// <summary>
/// A field that opens a list: the clear button and the chevron beside the affixes.
/// </summary>
internal abstract partial class OptionsFieldGroupContext(string? placeholder, string prefixGlyph, string suffixGlyph) : AffixedFieldGroupContext(placeholder, prefixGlyph, suffixGlyph)
{
    [RecursiveMember]
    public partial bool ShowChevron { get; set; } = true;

    protected void AddAdornmentOptions()
    {
        AddClearButtonOption();
        AddOption(nameof(ShowChevron), ToggleShowChevron, () => ShowChevron);
    }

    public void ToggleShowChevron()
        => SetLastChange(nameof(ShowChevron), ShowChevron = !ShowChevron);
}

/// <summary>
/// The value halves of the input pages' group contexts, shared by the type the family's value has.
/// </summary>
internal partial class TextValueGroupContext : InputValueGroupContext
{
    private readonly string _sample;
    private readonly string _alternate;

    [RecursiveMember]
    public partial string? Value { get; set; }

    [RecursiveMember]
    public partial int? MaxLength { get; set; }

    [RecursiveMember]
    public partial bool TrimInput { get; set; }

    // The two sample strings are the page's, because what reads well differs by field.
    public TextValueGroupContext(string sample = "Billing worker", string alternate = "Panel")
    {
        _sample = sample;
        _alternate = alternate;
        Value = sample;

        AddOption(nameof(Value), CycleValue, () => Value);
        AddOption(nameof(MaxLength), CycleMaxLength, () => MaxLength);
        AddOption(nameof(TrimInput), ToggleTrimInput, () => TrimInput);
    }

    // Empty and unset are different values a field may draw differently, so both are steps.
    public void CycleValue()
        => SetLastChange(nameof(Value), Value = CycleValue(Value, _sample, _alternate, "", null));

    // Down to 8 first, so the effect lands on the value already in the field.
    public void CycleMaxLength()
        => SetLastChange(nameof(MaxLength), MaxLength = CycleValue(MaxLength, 8, 24, null));

    public void ToggleTrimInput()
        => SetLastChange(nameof(TrimInput), TrimInput = !TrimInput);
}

/// <summary>
/// The text value as a single-line field holds it: the shared rows, closed by the read-only switch.
/// </summary>
internal sealed partial class TextInputValueGroupContext : TextValueGroupContext
{
    public TextInputValueGroupContext()
    {
        AddReadOnlyOption();
    }
}

/// <summary>
/// The text value as a text area holds it: the shared rows, closed by the read-only switch.
/// </summary>
internal sealed partial class TextAreaValueGroupContext : TextValueGroupContext
{
    public TextAreaValueGroupContext(string sample, string alternate) : base(sample, alternate)
    {
        AddReadOnlyOption();
    }
}

/// <summary>
/// A boolean and whether it can be moved — the whole value surface of a checkbox and of a switch.
/// </summary>
/// <remarks>The value steps through <see langword="null"/> too, which is what a control with no answer yet shows.</remarks>
internal sealed partial class ToggleValueGroupContext : InputValueGroupContext
{
    [RecursiveMember]
    public partial bool? Value { get; set; } = true;

    [RecursiveMember]
    public partial UISize? Size { get; set; } = UISize.Medium;

    public ToggleValueGroupContext()
    {
        AddOption(nameof(Value), CycleValue, () => Value);
        AddOption(nameof(Size), CycleSize, () => Size);
        AddReadOnlyOption();
    }

    public void CycleValue()
        => SetLastChange(nameof(Value), Value = CycleValue(Value, true, false, null));

    public void CycleSize()
        => SetLastChange(nameof(Size), Size = CycleEnum(Size));
}

/// <summary>
/// The value a list of options holds — an option's key, not its text.
/// </summary>
/// <remarks>A key naming an option no longer in the list is reachable on purpose: the control falls back to showing nothing.</remarks>
internal sealed partial class OptionValueGroupContext : InputValueGroupContext
{
    [RecursiveMember]
    public partial string? Value { get; set; } = "eu-west";

    public OptionValueGroupContext()
    {
        AddOption(nameof(Value), CycleValue, () => Value);
        AddReadOnlyOption();
    }

    public void CycleValue()
        => SetLastChange(nameof(Value), Value = CycleValue(Value, "eu-west", "us-east", "ap-south", null));
}

/// <summary>
/// The value a list of options holds when several can be chosen — their keys in the order chosen — and how many it takes at most.
/// </summary>
internal sealed partial class OptionKeysValueGroupContext : InputValueGroupContext
{
    private static readonly string[][] RegionSteps = [["eu-west", "ap-south"], ["us-east"], []];

    private readonly string[][] _valueSteps;

    [RecursiveMember]
    public partial IReadOnlyList<string>? Value { get; set; }

    [RecursiveMember]
    public partial int? MaxSelected { get; set; }

    public OptionKeysValueGroupContext()
        : this(RegionSteps)
    {
    }

    /// <summary>A value stepping through <paramref name="valueSteps"/>, the first chosen at the start, then none.</summary>
    private OptionKeysValueGroupContext(string[][] valueSteps)
    {
        _valueSteps = valueSteps;
        Value = valueSteps[0];

        AddOption(nameof(Value), CycleValue, () => Value is null ? null : string.Join(", ", Value));
        AddOption(nameof(MaxSelected), CycleMaxSelected, () => MaxSelected);
        AddReadOnlyOption();
    }

    public void CycleValue()
    {
        var next = NextValue(Value);

        if (next is not null && MaxSelected is int cap && next.Length > cap)
            next = next[..cap];

        SetLastChange(nameof(Value), Value = next);
    }

    // By what a step holds, not by reference: a list the field writes back is a new one.
    private string[]? NextValue(IReadOnlyList<string>? current)
    {
        if (current is null)
            return _valueSteps[0];

        var index = Array.FindIndex(_valueSteps, step => step.SequenceEqual(current));

        return index < 0 ? _valueSteps[0] : index + 1 < _valueSteps.Length ? _valueSteps[index + 1] : null;
    }

    public void CycleMaxSelected()
    {
        SetLastChange(nameof(MaxSelected), MaxSelected = CycleValue(MaxSelected, null, 2, 1));

        if (MaxSelected is int cap && Value is { Count: > 0 } current && current.Count > cap)
            Value = [.. current.Take(cap)];
    }
}

/// <summary>
/// The list behind a dropdown or a radio group: each row prints the collection's state and pressing it moves the collection.
/// </summary>
internal partial class OptionListGroupContext : DemoGroupContext
{
    private readonly (string? Id, string? Group)[] _initialGroups;
    private int _added;

    [RecursiveMember(false)]
    public RecursiveCollection<OptionItem> Options { get; }

    public OptionListGroupContext()
        : this(
        [
            CreateOption("eu-west", "Amsterdam", "Europe", "Europe West · the first, opened 2019"),
            CreateOption("us-east", "Ashburn", "Americas", "US East · opened 2021"),
            CreateOption("ap-south", "Singapore", "Asia Pacific", "Asia South · the newest, opened 2024"),
        ])
    {
    }

    protected OptionListGroupContext(IReadOnlyList<OptionItem> initialOptions)
    {
        ArgumentNullException.ThrowIfNull(initialOptions);

        _initialGroups = new (string? Id, string? Group)[initialOptions.Count];

        for (var i = 0; i < initialOptions.Count; i++)
            _initialGroups[i] = (initialOptions[i].Id, initialOptions[i].Group);

        Options = [.. initialOptions];

        AddOption("Add", AddRegion, () => Options.Count);
        AddOption("Remove", RemoveRegion, () => Options.Count);
        AddOption("Grouped", ToggleGrouped, () => Options.Count > 0 && Options[0].Group is not null);
        AddOption("Disable last", ToggleDisabledLast, () => Options.Count > 0 && Options[^1].Enabled == false);
    }

    public void AddRegion()
    {
        var id = string.Create(CultureInfo.InvariantCulture, $"region-{++_added}");

        Options.Add(CreateOption(id, string.Create(CultureInfo.InvariantCulture, $"Region {_added}"), "Added", "Added while the page was open"));
    }

    /// <summary>
    /// Removing the selected option is not guarded against: the control falls back to showing no value.
    /// </summary>
    public void RemoveRegion()
    {
        if (Options.Count > 0)
            _ = Options.Remove(Options[^1]);
    }

    /// <summary>
    /// Writes the group onto every option or clears it from all of them; the group is the option's property.
    /// </summary>
    public void ToggleGrouped()
    {
        var grouped = Options.Count > 0 && Options[0].Group is not null;

        for (var i = 0; i < Options.Count; i++)
            Options[i].Group = grouped ? null : GroupOf(Options[i].Id);
    }

    private string GroupOf(string? id)
    {
        for (var i = 0; i < _initialGroups.Length; i++)
        {
            if (_initialGroups[i].Id == id && _initialGroups[i].Group is not null)
                return _initialGroups[i].Group!;
        }

        return "Added";
    }

    public void ToggleDisabledLast()
    {
        if (Options.Count == 0)
            return;

        OptionItem last = Options[^1];

        last.Enabled = last.Enabled == false;
    }

    // One item model: a radio group draws the description under each option, a dropdown inside its list.
    protected static OptionItem CreateOption(string id, string title, string group, string description)
        => new() { Id = id, Title = title, Group = group, Description = description };
}
