using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;

namespace NE.Standard.UI.Web.Rendering;

/// <summary>
/// The <c>FormId</c>s a view's fields and submit buttons name, for the shell's hidden forms (<see cref="WebForms"/>): static ones read
/// off the compiled state once per view so a cached render carries them, and bound ones merged from a session's render values when painted.
/// </summary>
internal static class WebPageForms
{
    private static readonly ConditionalWeakTable<CompiledView, PageForms> Forms = [];

    private sealed record PageForms(string[] StaticForms, bool HasBoundForms);

    public static IReadOnlyList<string> Of(CompiledView view, IWebRenderValues? values = null)
    {
        ArgumentNullException.ThrowIfNull(view);

        PageForms cached = Forms.GetValue(view, Collect);

        if (values is null || !cached.HasBoundForms)
            return cached.StaticForms;

        return CollectWithBound(view, cached.StaticForms, values);
    }

    private static PageForms Collect(CompiledView view)
    {
        SortedDictionary<string, string>? forms = null;
        var hasBoundForms = false;

        foreach (UIComponentState state in view.State.All)
        {
            AddStatic(state, IInputComponent.FormIdProperty, ref forms, ref hasBoundForms);
            AddStatic(state, ButtonComponent.SubmitFormIdProperty, ref forms, ref hasBoundForms);
        }

        return new PageForms(forms is null ? [] : [.. forms.Values], hasBoundForms);
    }

    private static void AddStatic(UIComponentState state, UIProperty property, ref SortedDictionary<string, string>? forms, ref bool hasBoundForms)
    {
        if (!state.TryGet(property, out CompiledUIPropertyValue? value))
            return;

        if (value.IsBind)
        {
            hasBoundForms = true;
            return;
        }

        if (value.Value is string formId)
            AddForm(formId, ref forms);
    }

    private static string[] CollectWithBound(CompiledView view, string[] staticForms, IWebRenderValues values)
    {
        SortedDictionary<string, string>? forms = null;

        for (var i = 0; i < staticForms.Length; i++)
            AddForm(staticForms[i], ref forms);

        if (values is WebRenderValues renderValues)
        {
            foreach (KeyValuePair<UIPropertyAddress, object?> entry in renderValues.Entries)
            {
                UIProperty property = entry.Key.Property;

                if ((property == IInputComponent.FormIdProperty || property == ButtonComponent.SubmitFormIdProperty) && entry.Value is string bound)
                    AddForm(bound, ref forms);
            }
        }
        else
        {
            foreach (UIComponentState state in view.State.All)
            {
                AddBound(state, IInputComponent.FormIdProperty, values, ref forms);
                AddBound(state, ButtonComponent.SubmitFormIdProperty, values, ref forms);
            }
        }

        return forms is null ? [] : [.. forms.Values];
    }

    private static void AddBound(UIComponentState state, UIProperty property, IWebRenderValues values, ref SortedDictionary<string, string>? forms)
    {
        if (state.TryGet(property, out CompiledUIPropertyValue? compiled) && compiled.IsBind && values.TryGetValue(new UIPropertyAddress(state.ComponentId, property), out var raw) && raw is string formId)
            AddForm(formId, ref forms);
    }

    // Keyed by the form's element id: two FormIds the id spells alike are one form to the browser.
    private static void AddForm(string formId, ref SortedDictionary<string, string>? forms)
    {
        if (string.IsNullOrWhiteSpace(formId))
            return;

        forms ??= [with(StringComparer.Ordinal)];
        _ = forms.TryAdd(WebForms.ElementId(formId), formId);
    }
}
