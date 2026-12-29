using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Updates.Client;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    /// <summary>
    /// Whether a value written to an input, or to a period's end, falls outside its <c>Min</c>/<c>Max</c>, on a day it does not offer,
    /// past a range slider's other end, off a slider's step, past a text's length or a multi-select's count, or is a negative or
    /// fractional number its input does not allow. A cleared value, or text that reads as no value, is left to the ordinary path, which
    /// keeps the one and refuses the other.
    /// </summary>
    /// <remarks>
    /// The text is read as the write itself reads it — by the input's own format and culture — and the read handed on to the write, so
    /// it is read once; the value is then boxed once in the property's own type, which the bounds already hold.
    /// </remarks>
    private bool IsValueRefusedNoLock(UIValueChecks checks, UIClientWriteCheck? siblingWriteCheck, ClientValueUIUpdate update, CompiledUIBindingResolution resolution, ref ClientValueRead? read, ClientChangeSet? changeSet = null, int currentIndex = -1, HashSet<int>? refusedIndices = null)
    {
        UIProperty property = update.Address.Property;

        if (property != IInputComponent.ValueProperty && property != IPeriodInputComponent.EndValueProperty)
            return false;

        var dynamicParameters = update.Address.Component.DynamicParameters;

        if (property == IPeriodInputComponent.EndValueProperty
            && checks.IsRange is { } rangeGate
            && TryReadGateValueNoLock(rangeGate, dynamicParameters, out var rangeMode)
            && rangeMode is not true)
        {
            return true;
        }

        read ??= ReadClientValue(resolution.Binding, update.Value);

        if (read.Value.Normalization == UIFormattedValueNormalization.Rejected
            || !RecursiveValueCoercion.TryCoerce(read.Value.Value, checks.ValueType, out var value)
            || value is null)
        {
            return false;
        }

        return IsSingleValueRefusedNoLock(checks, value, resolution, dynamicParameters)
            || (checks.Ends is { } ends && IsPastOtherEndNoLock(checks, siblingWriteCheck, ends, update.Address.Component, property == IPeriodInputComponent.EndValueProperty, value, changeSet, currentIndex, refusedIndices));
    }

    private bool IsSingleValueRefusedNoLock(UIValueChecks checks, object value, CompiledUIBindingResolution? resolution, object?[] dynamicParameters)
        => IsBeyondNoLock(checks.Min, checks.ValueType, value, dynamicParameters, below: true)
            || IsBeyondNoLock(checks.Max, checks.ValueType, value, dynamicParameters, below: false)
            || (checks.MarkedOnly is { } only
                && checks.MarkedDays is { } days
                && DayOf(value) is DateOnly day
                && IsClosedNoLock(only, dynamicParameters)
                && !IsMarkedNoLock(days, day, dynamicParameters))
            || (checks.Step is { } step && IsOffStepNoLock(step, checks.Min, value, dynamicParameters))
            || (checks.MaxLength is { } maxLength && value is string text && resolution is { } textResolution && IsTooLongNoLock(maxLength, text, textResolution, dynamicParameters))
            || (checks.MaxSelected is { } maxSelected && value is IReadOnlyList<string> keys && resolution is { } keysResolution && IsPastMaxSelectedNoLock(maxSelected, keys, keysResolution, dynamicParameters))
            || (checks.AllowNegative is { } negative && ToNumber(value) < 0 && IsClosedNoLock(negative, dynamicParameters))
            || (checks.AllowDecimals is { } decimals && ToNumber(value) is decimal number && number != decimal.Truncate(number) && IsClosedNoLock(decimals, dynamicParameters))
            || (checks.ShowOpacity is { } opacityGate && value is UIThemeColor translucent && (translucent.Light ?? translucent.Dark)?.Opacity != byte.MaxValue && IsClosedNoLock(opacityGate, dynamicParameters))
            || (checks.ShowPalette is { } paletteGate && value is UIThemeColor paletteColor && (paletteColor.Light ?? paletteColor.Dark) is { Rgb: null } && IsClosedNoLock(paletteGate, dynamicParameters));

    /// <summary>
    /// Whether a value lies past a bound — below <c>Min</c> or above <c>Max</c>; a bound unset, unread or of no kind the value takes
    /// holds nothing. A static bound was brought to the value's type once, with the index; a bound the controller holds is already in it.
    /// </summary>
    private bool IsBeyondNoLock(UIGateValue? bound, Type valueType, object value, object?[] dynamicParameters, bool below)
    {
        if (bound is not { } limit
            || !TryReadGateValueNoLock(limit, dynamicParameters, out var read)
            || !RecursiveValueCoercion.TryCoerce(read, valueType, out var typed)
            || typed is null)
        {
            return false;
        }

        var order = CompareToBound(value, typed);

        return below ? order < 0 : order > 0;
    }

    private bool TryReadGateValueNoLock(UIGateValue value, object?[] dynamicParameters, out object? read)
    {
        if (value.Bound is not { } bound)
        {
            read = value.Static;
            return true;
        }

        if (!TryReadGateNoLock(bound, dynamicParameters, out read))
            return false;

        read ??= value.Static;
        return true;
    }

    /// <summary>
    /// How a value orders against a bound of its own type; a date-time by instant, whatever offset each carries — the page writes its
    /// value with an offset, and reads a bound at it.
    /// </summary>
    private static int CompareToBound(object value, object bound)
        => value is IComparable comparable ? comparable.CompareTo(bound) : 0;

    /// <summary>
    /// The day a written value falls on: a day input's own, a moment's by the clock it carries, as the page marks it.
    /// </summary>
    private static DateOnly? DayOf(object value)
        => value switch
        {
            DateOnly day => day,
            DateTimeOffset moment => DateOnly.FromDateTime(moment.DateTime),
            DateTime moment => DateOnly.FromDateTime(moment),
            _ => null
        };

    /// <summary>
    /// Whether a day is among the marked ones; a set the server cannot read refuses nothing, as a gate it cannot read closes nothing,
    /// and one the controller left unset offers no day.
    /// </summary>
    private bool IsMarkedNoLock(UIGateValue days, DateOnly day, object?[] dynamicParameters)
    {
        if (!TryReadGateValueNoLock(days, dynamicParameters, out var marked))
            return true;

        return marked is IEnumerable<DateOnly> markedDays && MarkedDaysComponentExtensions.IsMarked(markedDays, day);
    }

    /// <summary>
    /// Whether a period's end written lies past the other as the controller holds it — or as the same change set writes it beside this
    /// one — a start above the end, an end below the start, or nearer to it than the least distance; another end unset, or one the server
    /// cannot read, holds nothing, and an unset or unread distance lets the ends meet.
    /// </summary>
    private bool IsPastOtherEndNoLock(UIValueChecks checks, UIClientWriteCheck? siblingWriteCheck, UIPeriodEnds ends, UIComponentAddress component, bool isEnd, object value, ClientChangeSet? changeSet, int currentIndex, HashSet<int>? refusedIndices)
    {
        var dynamicParameters = component.DynamicParameters;

        if (checks.IsRange is { } rangeGate && TryReadGateValueNoLock(rangeGate, dynamicParameters, out var rangeMode) && rangeMode is not true)
            return false;

        if ((isEnd ? ends.Start : ends.End) is not { } other
            || !TryReadOtherEndNoLock(checks, siblingWriteCheck, other, component, isEnd ? IInputComponent.ValueProperty : IPeriodInputComponent.EndValueProperty, changeSet, currentIndex, refusedIndices, out var held)
            || held is null)
        {
            return false;
        }

        // The distance in the type its ends measure it in: a number for a slider, a span of time for a temporal period.
        var least = ends.MinDistance is { } distance
            && TryReadGateValueNoLock(distance, dynamicParameters, out var set)
            && RecursiveValueCoercion.TryCoerce(set, checks.ValueType == typeof(decimal) ? typeof(decimal) : typeof(TimeSpan), out var typed)
                ? typed
                : null;

        return isEnd ? IsNearer(held, value, least) : IsNearer(value, held, least);
    }

    private bool TryReadOtherEndNoLock(UIValueChecks checks, UIClientWriteCheck? siblingWriteCheck, UIComponentGate other, UIComponentAddress component, UIProperty otherProperty, ClientChangeSet? changeSet, int currentIndex, HashSet<int>? refusedIndices, out object? held)
    {
        var dynamicParameters = component.DynamicParameters;

        if (changeSet is not null && other.Binding is CompiledUIBinding otherBinding)
        {
            for (var i = changeSet.Updates.Length - 1; i >= 0; i--)
            {
                if (i == currentIndex || refusedIndices?.Contains(i) == true)
                    continue;

                if (changeSet.Updates[i] is not ClientValueUIUpdate sibling
                    || sibling.Address.Component.Id != component.Id
                    || sibling.Address.Property != otherProperty
                    || sibling.Address.Component.DynamicParameters.Length < dynamicParameters.Length
                    || !TakeDynamicParameters(sibling.Address.Component.DynamicParameters, dynamicParameters.Length).AsSpan().SequenceEqual(dynamicParameters))
                {
                    continue;
                }

                // An earlier inline controller write already landed on _controller (or was recorded in refusedIndices above).
                if (i < currentIndex && View.Sources.GetRequired(otherBinding.SourceId).Kind == CompiledUIBindingSourceKind.Controller)
                    break;

                ClientValueRead siblingRead = ReadClientValue(otherBinding, sibling.Value);
                ClientValueRead? boxedRead = siblingRead;
                CompiledUIBindingResolution? siblingResolution = View.Bindings.TryResolveWrite(new UIPropertyAddress(component.Id, otherProperty, dynamicParameters), out CompiledUIBindingResolution resolved) ? resolved : null;

                if (siblingRead.Normalization != UIFormattedValueNormalization.Rejected && siblingRead.Value is null)
                {
                    if (i > currentIndex
                        && siblingWriteCheck is not null
                        && siblingResolution is { } nullResolution
                        && !UIComponentGateIndex.IsInteractionTarget(View, component.Id, otherProperty)
                        && IsCheckRefusedNoLock(siblingWriteCheck, sibling, nullResolution, ref boxedRead))
                    {
                        break;
                    }

                    held = null;
                    return false;
                }

                if (siblingRead.Normalization != UIFormattedValueNormalization.Rejected
                    && RecursiveValueCoercion.TryCoerce(siblingRead.Value, checks.ValueType, out var companion)
                    && companion is not null
                    && (i < currentIndex
                        || (!IsSingleValueRefusedNoLock(checks, companion, siblingResolution, dynamicParameters)
                            && (siblingWriteCheck is null
                                || siblingResolution is not { } checkResolution
                                || UIComponentGateIndex.IsInteractionTarget(View, component.Id, otherProperty)
                                || !IsCheckRefusedNoLock(siblingWriteCheck, sibling, checkResolution, ref boxedRead)))))
                {
                    held = companion;
                    return true;
                }

                break;
            }
        }

        if (TryReadGateNoLock(other, dynamicParameters, out var read) && RecursiveValueCoercion.TryCoerce(read, checks.ValueType, out held))
            return held is not null;

        held = null;
        return false;
    }

    /// <summary>
    /// Whether a period's end lies nearer its start than the least distance, or before it where none is read: a number by its
    /// difference, a day by whole days, a time by the clock between them, a moment by the time between its instants, as its bounds
    /// are compared; ends of no kind a distance is measured in are never nearer.
    /// </summary>
    private static bool IsNearer(object start, object end, object? least)
        => (start, end) switch
        {
            (decimal from, decimal to) => OrderedRange.IsNearer(from, to, least as decimal? ?? 0m),
            (DateOnly from, DateOnly to) => to < from || (least is TimeSpan span && span > TimeSpan.Zero && TimeSpan.FromDays(to.DayNumber - from.DayNumber) < span),
            (TimeOnly from, TimeOnly to) => to < from || (least is TimeSpan span && span > TimeSpan.Zero && to.ToTimeSpan() - from.ToTimeSpan() < span),
            (DateTimeOffset from, DateTimeOffset to) => to < from || (least is TimeSpan span && span > TimeSpan.Zero && to - from < span),
            (DateTime from, DateTime to) => to < from || (least is TimeSpan span && span > TimeSpan.Zero && to - from < span),
            _ => false
        };

    /// <summary>
    /// Whether a slider's value lies between two steps counted from its <c>Min</c> (0 where unread), in decimal arithmetic, so a step
    /// of 0.1 holds 0.3 exactly; a step the controller leaves null is the browser's 1, as an unset one is, and one unread or not above
    /// zero holds nothing.
    /// </summary>
    private bool IsOffStepNoLock(UIGateValue step, UIGateValue? min, object value, object?[] dynamicParameters)
    {
        if (value is not decimal written || ReadStepNoLock(step, dynamicParameters) is not decimal size || size <= 0)
            return false;

        var origin = min is { } bound && ReadDecimalNoLock(bound, dynamicParameters) is decimal lower ? lower : 0m;

        return OrderedRange.IsOffStep(origin, size, written);
    }

    /// <summary>A slider's step as the page steps by it: a null the controller holds is the browser's 1, as an unset step is.</summary>
    private decimal? ReadStepNoLock(UIGateValue step, object?[] dynamicParameters)
    {
        if (!TryReadGateValueNoLock(step, dynamicParameters, out var read))
            return null;

        if (read is null)
            return UIComponentGateIndex.DefaultSliderStep;

        return RecursiveValueCoercion.TryCoerce(read, typeof(decimal), out var typed) && typed is decimal size ? size : null;
    }

    /// <summary>A check's value as a number, or none where it is unset, unread or no number.</summary>
    private decimal? ReadDecimalNoLock(UIGateValue gateValue, object?[] dynamicParameters)
        => TryReadGateValueNoLock(gateValue, dynamicParameters, out var read) && RecursiveValueCoercion.TryCoerce(read, typeof(decimal), out var typed) && typed is decimal number
            ? number
            : null;

    /// <summary>
    /// Whether a text runs past its field's <c>MaxLength</c>, in UTF-16 units as the browser's <c>maxlength</c> counts them — a line
    /// break, <c>\r\n</c> as a form sends it, counted once; a length unset, unread or not a number holds nothing.
    /// </summary>
    private bool IsTooLongNoLock(UIGateValue maxLength, string text, CompiledUIBindingResolution resolution, object?[] dynamicParameters)
    {
        if (ReadDecimalNoLock(maxLength, dynamicParameters) is not decimal limit || text.Length <= limit)
            return false;

        var length = BrowserLength(text);

        if (length <= limit)
            return false;

        // A value the controller set past the length is shortened a character at a time, as the browser lets the reader do.
        return resolution.Source.Kind != CompiledUIBindingSourceKind.Controller || TryGetControllerValue(resolution.Path) is not string held || length > BrowserLength(held);
    }

    /// <summary>A text's length as the browser's <c>maxlength</c> counts it: each <c>\r\n</c> one character, as its value holds a line break.</summary>
    private static int BrowserLength(string text)
    {
        var length = text.Length;
        var at = text.IndexOf("\r\n", StringComparison.Ordinal);

        while (at >= 0)
        {
            length--;
            at = text.IndexOf("\r\n", at + 2, StringComparison.Ordinal);
        }

        return length;
    }

    /// <summary>
    /// Whether a multi-select's keys run past its <c>MaxSelected</c>, counting each distinct key once as the page holds it; a count
    /// unset, unread or not a number holds nothing.
    /// </summary>
    private bool IsPastMaxSelectedNoLock(UIGateValue maxSelected, IReadOnlyList<string> keys, CompiledUIBindingResolution resolution, object?[] dynamicParameters)
    {
        if (ReadDecimalNoLock(maxSelected, dynamicParameters) is not decimal limit || keys.Count <= limit)
            return false;

        var count = new HashSet<string>(keys, StringComparer.Ordinal).Count;

        if (count <= limit)
            return false;

        // A choice the controller set past the count is cut down a key at a time, as a text past its length is shortened.
        return resolution.Source.Kind != CompiledUIBindingSourceKind.Controller || TryGetControllerValue(resolution.Path) is not IEnumerable held || count > CountDistinct(held);
    }

    private static int CountDistinct(IEnumerable keys)
    {
        HashSet<string> distinct = [with(StringComparer.Ordinal)];

        foreach (var key in keys)
        {
            if (key is string text)
                _ = distinct.Add(text);
        }

        return distinct.Count;
    }

    /// <summary>A written number as a decimal, whatever numeric type its property takes; null for a value that is no number.</summary>
    private static decimal? ToNumber(object value)
        => value is decimal number ? number : RecursiveValueCoercion.TryCoerce(value, typeof(decimal), out var typed) && typed is decimal coerced ? coerced : null;

    /// <summary>
    /// Whether a component's own check refuses the value written to one of its properties, read as the write reads it and brought to
    /// the property's own type; a value of no kind that type takes is refused, and text that reads as no value is left to the
    /// ordinary path, which refuses it.
    /// </summary>
    private bool IsCheckRefusedNoLock(UIClientWriteCheck check, ClientValueUIUpdate update, CompiledUIBindingResolution resolution, ref ClientValueRead? read)
    {
        read ??= ReadClientValue(resolution.Binding, update.Value);

        if (read.Value.Normalization == UIFormattedValueNormalization.Rejected)
            return false;

        var value = read.Value.Value;

        // Brought to the component's type, not the controller's: the check judges what the component offers, whatever holds it.
        if (value is not null && resolution.Binding.TargetValueType is Type valueType && !RecursiveValueCoercion.TryCoerce(value, valueType, out value))
            return true;

        return !check.Accepts(update.Address.Property, value);
    }

    /// <summary>
    /// Whether a write lands in a row template a host picks by the row's item, for a row another of its templates draws — or one named
    /// by something other than its key; a missing row is left to the write to drop as stale or forged.
    /// </summary>
    private bool IsRowVariantWriteRefusedNoLock(UIComponentGateIndex gates, UIComponentId componentId, object?[] dynamicParameters)
    {
        IReadOnlyList<UIComponentId> scopes = View.Graph.GetItemScopes(componentId);

        for (var i = 0; i < scopes.Count; i++)
        {
            if (!gates.TryGetRowVariant(scopes[i], out UIRowVariant? variant) || dynamicParameters.Length < variant!.RowParameterCount)
                continue;

            if (dynamicParameters[variant.RowParameterCount - 1] is not string { Length: > 0 } key)
                return true;

            RowLookup lookup = LookUpRowNoLock(variant.Items, TakeDynamicParameters(dynamicParameters, variant.RowParameterCount), key);

            if (!lookup.Missing && IsOtherTemplatesRow(variant, lookup.Item))
                return true;
        }

        return false;
    }

    /// <summary>Whether any enclosing menu entry (or submenu owner) of <paramref name="componentId"/> is disabled or hidden.</summary>
    private bool IsMenuScopeWriteClosedNoLock(UIComponentGateIndex gates, UIComponentId componentId, object?[] dynamicParameters)
    {
        IReadOnlyList<UIComponentId> scopes = View.Graph.GetItemScopes(componentId);

        for (var i = 0; i < scopes.Count; i++)
        {
            if (!gates.TryGetRowVariant(scopes[i], out UIRowVariant? variant)
                || !variant!.IsMenu
                || dynamicParameters.Length < variant.RowParameterCount
                || dynamicParameters[variant.RowParameterCount - 1] is not string { Length: > 0 } key)
            {
                continue;
            }

            RowLookup lookup = LookUpRowNoLock(variant.Items, TakeDynamicParameters(dynamicParameters, variant.RowParameterCount), key);

            if (!lookup.Missing && IsMenuEntryClosed(variant, lookup.Item))
                return true;
        }

        return false;
    }

    /// <summary>Whether the worn face variant of a row (a tree node's kind or a variant-templated host's item template) closes the row.</summary>
    private bool IsRowFaceVariantsClosedNoLock(UIComponentGateIndex gates, UIRowVariant[]? faceVariants, object? item, object?[] rowParameters)
        => ResolveRowFaceVariantRootId(faceVariants, item) is UIComponentId faceRootId
            && gates.TryGet(faceRootId, out UIComponentGates? faceGates)
            && IsClosedNoLock(faceGates!.Chain, rowParameters);

    private UIComponentId? ResolveRowFaceVariantRootId(UIRowVariant[]? faceVariants, object? item)
    {
        if (faceVariants is not { Length: > 0 } || item is null)
            return null;

        for (var i = 0; i < faceVariants.Length; i++)
        {
            if (!IsOtherTemplatesRow(faceVariants[i], item))
                return faceVariants[i].RootId;
        }

        return null;
    }

    /// <summary>Whether a write chooses among a host's rows: its chosen key or keys, or the value of an input choosing among its options.</summary>
    private static bool IsChoice(UIProperty property, UIRowGates rows)
        => property == ISelectedKeyComponent.SelectedKeyProperty
            || property == ISelectableItemsComponent.SelectedKeysProperty
            || (rows.ChoosesByValue && property == IInputComponent.ValueProperty);

    /// <summary>
    /// Whether a choice writes a selection property <c>SelectionMode</c> closes, clears a single choice offering no clear, or takes a row
    /// that may not be chosen, is disabled, or is not there on a host whose rows the server holds — but a key typed as free text where the
    /// input takes it; only a row newly chosen counts, since one chosen before it closed stays chosen on the client too.
    /// </summary>
    private bool IsChoiceRefusedNoLock(UIComponentGateIndex gates, UIRowGates rows, ClientValueUIUpdate update, CompiledUIBindingResolution resolution, ref ClientValueRead? read)
    {
        UIComponentId componentId = update.Address.Component.Id;
        UIProperty property = update.Address.Property;
        var dynamicParameters = update.Address.Component.DynamicParameters;

        if (rows.SelectionMode is { } selectionMode
            && (property == ISelectedKeyComponent.SelectedKeyProperty || property == ISelectableItemsComponent.SelectedKeysProperty)
            && IsSelectionModeRefusedNoLock(componentId, property, selectionMode, dynamicParameters))
        {
            return true;
        }

        var isSingleChoice = property == ISelectedKeyComponent.SelectedKeyProperty
            || (rows.IsSingleValueInput && property == IInputComponent.ValueProperty);

        if (isSingleChoice && update.Value is not (null or string))
            return true;

        if (update.Value is not (null or string))
        {
            read ??= ReadClientValue(resolution.Binding, update.Value);

            if (read.Value.Normalization == UIFormattedValueNormalization.Rejected)
                return false;
        }

        if (!TryReadChosenKeys(update.Value, out IReadOnlyList<string> keys))
            return true;

        if (keys.Count == 0)
            return isSingleChoice && IsSingleChoiceClearRefusedNoLock(componentId, property, rows.ClearGate, dynamicParameters, resolution);

        if (dynamicParameters.Length != rows.Abilities.RowParameterCount - 1)
            return false;

        UIComponentGates? template = rows.TemplateRootId is UIComponentId rootId && gates.TryGet(rootId, out UIComponentGates? found) ? found : null;
        var current = resolution.Source.Kind == CompiledUIBindingSourceKind.Controller ? TryGetControllerValue(resolution.Path) : null;

        // Many keys look the choice up in a set made once, not each along a long selection; one key, the common write, needs no set.
        HashSet<string>? chosen = keys.Count > 1 ? ToChosenSet(current) : null;

        for (var i = 0; i < keys.Count; i++)
        {
            var key = keys[i];

            if (chosen?.Contains(key) ?? IsChosen(current, key))
                continue;

            var rowParameters = AppendDynamicParameter(dynamicParameters, key);
            RowLookup lookup = rows.Abilities.Items is { } items ? LookUpRowNoLock(items, rowParameters, key) : default;

            if (rows.TakesFreeText && lookup.Missing)
                continue;

            if ((template is not null && IsClosedNoLock(template.Chain, rowParameters))
                || IsRowFaceVariantsClosedNoLock(gates, rows.FaceVariants, lookup.Item, rowParameters)
                || IsRowRefusedNoLock(rows.Abilities, UIComponentGateKind.CanSelect, rowParameters, lookup))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether <c>SelectionMode</c> closes the written selection property (<c>None</c> closes both, <c>One</c> closes <c>SelectedKeys</c>,
    /// <c>Many</c> closes <c>SelectedKey</c>), unless an interaction writes the property.
    /// </summary>
    private bool IsSelectionModeRefusedNoLock(UIComponentId componentId, UIProperty property, UIGateValue selectionMode, object?[] dynamicParameters)
    {
        if (UIComponentGateIndex.IsInteractionTarget(View, componentId, property)
            || !TryReadGateValueNoLock(selectionMode, dynamicParameters, out var read))
        {
            return false;
        }

        UISelectionMode mode = read is null
            ? UISelectionMode.None
            : RecursiveValueCoercion.TryCoerce(read, typeof(UISelectionMode), out var coerced) && coerced is UISelectionMode typed
                ? typed
                : UISelectionMode.None;

        return mode switch
        {
            UISelectionMode.One => property != ISelectedKeyComponent.SelectedKeyProperty,
            UISelectionMode.Many => property != ISelectableItemsComponent.SelectedKeysProperty,
            _ => true
        };
    }

    /// <summary>
    /// The keys a choice names: one key, a list of them as the wire carries it, or none when the choice is cleared; false when the
    /// value is neither a key nor a list of keys.
    /// </summary>
    private static bool TryReadChosenKeys(object? value, out IReadOnlyList<string> keys)
    {
        if (value is null)
        {
            keys = [];
            return true;
        }

        if (value is string key)
        {
            keys = key.Length > 0 ? [key] : [];
            return true;
        }

        if (value is IReadOnlyList<string> stringList)
        {
            for (var i = 0; i < stringList.Count; i++)
            {
                if (string.IsNullOrEmpty(stringList[i]))
                {
                    keys = [];
                    return false;
                }
            }

            keys = stringList;
            return true;
        }

        if (value is IEnumerable items)
        {
            List<string> list = [];

            foreach (var item in items)
            {
                if (item is not string { Length: > 0 } itemKey)
                {
                    keys = [];
                    return false;
                }

                list.Add(itemKey);
            }

            keys = list;
            return true;
        }

        keys = [];
        return false;
    }

    private bool IsSingleChoiceClearRefusedNoLock(UIComponentId componentId, UIProperty property, UIComponentGate? clearGate, object?[] dynamicParameters, CompiledUIBindingResolution resolution)
    {
        var clearClosed = property == ISelectedKeyComponent.SelectedKeyProperty
            || (clearGate is not null && IsClosedNoLock(clearGate, dynamicParameters));

        return clearClosed && IsChoiceClearRefused(componentId, property, resolution);
    }

    /// <summary>The keys chosen now — one key, or a list of them — as a set; empty where nothing is chosen.</summary>
    private static HashSet<string> ToChosenSet(object? current)
    {
        HashSet<string> chosen = [with(StringComparer.Ordinal)];

        if (ToChoiceKey(current) is string key)
        {
            _ = chosen.Add(key);
        }
        else if (current is IEnumerable keys)
        {
            foreach (var chosenKey in keys)
            {
                if (ToChoiceKey(chosenKey) is string text)
                    _ = chosen.Add(text);
            }
        }

        return chosen;
    }

    /// <summary>Whether a key is among those chosen now: one key, or a list of them.</summary>
    private static bool IsChosen(object? current, string key)
    {
        if (ToChoiceKey(current) is string chosen)
            return string.Equals(chosen, key, StringComparison.Ordinal);

        if (current is not IEnumerable chosenKeys)
            return false;

        foreach (var chosenKey in chosenKeys)
        {
            if (ToChoiceKey(chosenKey) is string text && string.Equals(text, key, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>A chosen value as the row key it names: a text, an enum value's name, or a scalar formatted invariantly.</summary>
    private static string? ToChoiceKey(object? value)
        => value switch
        {
            null => null,
            string text => text,
            Enum enumValue => enumValue.ToString(),
            IEnumerable => null,
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };

    /// <summary>The ability a row's own write needs: a rename's title its <c>CanRename</c>, a tree node's new folder its <c>CanDrag</c>.</summary>
    private static UIComponentGateKind? WriteAbility(UIProperty property)
    {
        if (property == IRenamableComponent.RenamedTitleProperty)
            return UIComponentGateKind.CanRename;

        return property == TreeNodeComponent.DropTargetProperty ? UIComponentGateKind.CanDrag : null;
    }

    /// <summary>
    /// Whether a tree node's written <c>DropTarget</c> names a destination the tree does not accept: a non-string, the dragged node
    /// itself, a missing or disabled/hidden node, a non-folder, or an ancestor chain that runs through the dragged node.
    /// </summary>
    private bool IsTreeDropRefusedNoLock(UIComponentGateIndex gates, UIComponentId componentId, UIRowAbilities row, object?[] dynamicParameters, object? value)
    {
        if (value is null or "")
            return false;

        if (value is not string targetKey)
            return true;

        if (dynamicParameters.Length < row.RowParameterCount || dynamicParameters[row.RowParameterCount - 1] is not string draggedKey || string.Equals(targetKey, draggedKey, StringComparison.Ordinal))
            return true;

        if (row.Items is not { } items)
            return false;

        var outerParameters = TakeDynamicParameters(dynamicParameters, row.RowParameterCount - 1);

        if (ReadRowCollectionNoLock(items, outerParameters) is not IEnumerable collection)
            return false;

        var targetParameters = AppendDynamicParameter(outerParameters, targetKey);
        RowLookup targetLookup = LookUpRowNoLock(items, targetParameters, targetKey);

        if (targetLookup.Missing)
            return true;

        UIComponentNode? hostNode = View.Graph.TryGet(componentId, out UIComponentNode? draggedNode)
            && draggedNode.ParentId is UIComponentId hostId
            && View.Graph.TryGet(hostId, out UIComponentNode? owner)
                ? owner
                : null;
        UIRowGates? hostRows = hostNode is not null && gates.TryGetRows(hostNode.ComponentId, out UIRowGates foundRows) ? foundRows : null;
        UIComponentId? targetRootId = ResolveRowFaceVariantRootId(hostRows?.FaceVariants, targetLookup.Item) ?? componentId;
        UIComponentId? hostRowRootId = hostRows?.TemplateRootId;

        if ((targetRootId is UIComponentId rootId && gates.TryGet(rootId, out UIComponentGates? targetGates) && IsClosedNoLock(targetGates!.Chain, targetParameters))
            || (hostRowRootId is UIComponentId rowRootId && rowRootId != targetRootId && gates.TryGet(rowRootId, out UIComponentGates? rowGates) && IsClosedNoLock(rowGates!.Chain, targetParameters))
            || (targetLookup.Item is ITextBaseModel textModel && (UIComponentGateIndex.Closes(UIComponentGateKind.Enabled, textModel.Enabled) || UIComponentGateIndex.Closes(UIComponentGateKind.Visibility, textModel.Visibility))))
        {
            return true;
        }

        var isFolder = ReadTreeFlagNoLock(targetRootId, TreeNodeComponent.IsFolderProperty, targetParameters, (targetLookup.Item as ITreeNodeModel)?.IsFolder);

        if (isFolder == false)
            return true;

        if (isFolder is null
            && ReadTreeFlagNoLock(targetRootId, TreeNodeComponent.HasChildrenProperty, targetParameters, (targetLookup.Item as ITreeNodeModel)?.HasChildren) != true
            && !HasTreeChildNoLock(hostRows?.FaceVariants, componentId, outerParameters, collection, targetKey))
        {
            return true;
        }

        var parentKey = ReadTreeParentIdNoLock(targetRootId, targetParameters, targetLookup.Item);
        HashSet<string>? visited = null;

        while (parentKey is { Length: > 0 })
        {
            if (string.Equals(parentKey, draggedKey, StringComparison.Ordinal))
                return true;

            if (!(visited ??= [with(StringComparer.Ordinal)]).Add(parentKey))
                break;

            var parentParameters = AppendDynamicParameter(outerParameters, parentKey);
            RowLookup parentLookup = LookUpRowNoLock(items, parentParameters, parentKey);

            if (parentLookup.Missing || parentLookup.Item is null)
                break;

            UIComponentId? parentRootId = ResolveRowFaceVariantRootId(hostRows?.FaceVariants, parentLookup.Item) ?? componentId;
            parentKey = ReadTreeParentIdNoLock(parentRootId, parentParameters, parentLookup.Item);
        }

        return false;
    }

    private IEnumerable? ReadRowCollectionNoLock(UIRowItems items, object?[] outerParameters)
    {
        if (items.Declared is { } declared)
            return declared;

        return items.Bound is { } bound && TryResolveGatePath(bound, outerParameters, out RecursivePath path) && TryReadGatePathNoLock(bound, path, out var held)
            ? held as IEnumerable
            : null;
    }

    private bool? ReadTreeFlagNoLock(UIComponentId? rootId, UIProperty property, object?[] rowParameters, bool? fallback)
    {
        if (!TryReadTreeNodeValueNoLock(rootId, property, rowParameters, out var value) || value is null)
            return fallback;

        return RecursiveValueCoercion.TryCoerce(value, typeof(bool), out var coerced) && coerced is bool flag ? flag : fallback;
    }

    private bool HasTreeChildNoLock(UIRowVariant[]? faceVariants, UIComponentId fallbackId, object?[] outerParameters, IEnumerable collection, string folderKey)
    {
        foreach (var candidate in collection)
        {
            if (candidate is not IBindableItem { Id: { Length: > 0 } childKey } || string.Equals(childKey, folderKey, StringComparison.Ordinal))
                continue;

            var childParameters = AppendDynamicParameter(outerParameters, childKey);
            UIComponentId? childRootId = ResolveRowFaceVariantRootId(faceVariants, candidate) ?? fallbackId;

            if (string.Equals(ReadTreeParentIdNoLock(childRootId, childParameters, candidate), folderKey, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private string? ReadTreeParentIdNoLock(UIComponentId? rootId, object?[] rowParameters, object? item)
    {
        if (TryReadTreeNodeValueNoLock(rootId, TreeNodeComponent.ParentIdProperty, rowParameters, out var value) && value is string parentId)
            return parentId;

        return (item as ITreeNodeModel)?.ParentId;
    }

    private bool TryReadTreeNodeValueNoLock(UIComponentId? rootId, UIProperty property, object?[] rowParameters, out object? value)
    {
        value = null;

        if (rootId is not UIComponentId nodeId)
            return false;

        if (View.Bindings.TryGetProperty(new UIPropertyAddress(nodeId, property), out CompiledUIBinding? binding))
        {
            var dynamicCount = CompiledUIBindingParameterResolver.CountDynamic(binding.Parameters);

            if (!View.Sources.TryGet(binding.SourceId, out CompiledUIBindingSource? source)
                || rowParameters.Length < dynamicCount)
            {
                return false;
            }

            CompiledUIBindingResolution resolution = View.Bindings.Resolve(binding, TakeDynamicParameters(rowParameters, dynamicCount));
            var found = source.Kind == CompiledUIBindingSourceKind.Controller
                ? Controller.TryGetRecursiveValue(resolution.Path, out value)
                : source.Kind == CompiledUIBindingSourceKind.ComponentItems
                    && source.ComponentId is UIComponentId hostId
                    && View.State.TryGetValue(hostId, IItemsComponent.ItemsProperty, out CompiledUIPropertyValue? items)
                    && !items.IsBind
                    && items.Value is IEnumerable declared
                    && TryReadDeclaredValue(declared, resolution.Path, out value);

            if (found || binding.Optional)
            {
                value ??= binding.TargetFallbackValue;
                return value is not null || found;
            }

            return false;
        }

        if (View.State.TryGetValue(nodeId, property, out CompiledUIPropertyValue? staticValue) && !staticValue.IsBind)
        {
            value = staticValue.Value;
            return true;
        }

        return false;
    }
}
