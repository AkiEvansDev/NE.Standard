using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Extensions;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Extensions;

/// <summary>
/// Words a preset holds that may change get a <c>Bound&lt;Name&gt;</c> twin: every public preset taking a phrase has one beside it,
/// or stands on the list below with the reason it needs none.
/// </summary>
public sealed class PresetBoundTwinTests
{
    /// <summary>The presets that take words and have no twin, each with the way words the controller holds reach them instead.</summary>
    private static readonly Dictionary<string, string> NeedNoTwin = new(StringComparer.Ordinal)
    {
        ["UIButtons.Primary"] = Button,
        ["UIButtons.Accent"] = Button,
        ["UIButtons.Surface"] = Button,
        ["UIButtons.Outline"] = Button,
        ["UIButtons.Ghost"] = Button,
        ["UIButtons.Danger"] = Button,
        ["UIButtons.Link"] = Button,
        ["UIButtons.Icon"] = Button,
        ["UIText.Display"] = Text,
        ["UIText.Title"] = Text,
        ["UIText.Subtitle"] = Text,
        ["UIText.Body"] = Text,
        ["UIText.Caption"] = Text,
        ["UIText.Label"] = Text,
        ["UIText.Paragraph"] = Text,
        ["UIText.Note"] = Text,
        ["UIMessage.Info"] = Tone,
        ["UIMessage.Success"] = Tone,
        ["UIMessage.Warning"] = Tone,
        ["UIMessage.Danger"] = Tone,
        ["UIDetails.List"] = "declared rows; rows that change are the controller's items, bound with BindItems and built with Row",
        ["UIDetails.Row"] = "an item, not a component: the controller's items carry their own words"
    };

    private const string Button = "returns the button the words are the title of: a name the controller holds is bound on it (BindTitle)";
    private const string Text = "returns the text the words are: words the controller holds are bound on it (BindTitle, BindDescription)";
    private const string Tone = "a tone's shorthand of Create; BoundCreate takes the tone";

    [Fact]
    public void EveryPresetTakingWordsHasABoundTwin()
    {
        List<string> unpaired = [];
        HashSet<string> taking = [with(StringComparer.Ordinal)];

        foreach (Type type in typeof(UIPage).Assembly.GetExportedTypes())
        {
            MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            HashSet<string> names = [.. methods.Select(static method => method.Name)];

            foreach (MethodInfo method in methods)
            {
                if (method.Name.StartsWith("Bound", StringComparison.Ordinal) || !method.GetParameters().Any(static parameter => HoldsWords(parameter.ParameterType)))
                    continue;

                var name = $"{type.Name}.{method.Name}";

                _ = taking.Add(name);

                if (!names.Contains("Bound" + method.Name) && !NeedNoTwin.ContainsKey(name))
                    unpaired.Add(name);
            }
        }

        // A sweep that reached nothing would pass for the wrong reason.
        Assert.Contains("UIPage.Header", taking);
        Assert.True(unpaired.Count == 0, $"These presets take words and have no Bound twin: [{string.Join(", ", unpaired.Distinct())}]. Add one, or list it in {nameof(NeedNoTwin)} with the reason.");
        Assert.Empty(NeedNoTwin.Keys.Except(taking));
    }

    /// <summary>A phrase, or a type built of phrases: a nullable one, an array of them, a tuple holding one.</summary>
    private static bool HoldsWords(Type type)
    {
        if (type == typeof(UIPhrase))
            return true;

        if (type.IsArray)
            return HoldsWords(type.GetElementType()!);

        return type.IsGenericType && type.GetGenericArguments().Any(HoldsWords);
    }

    [Fact]
    public void ABoundFoldNamesItselfByAPathAsContent()
    {
        ExpanderComponent fold = UIPage.BoundFold("GroupName", UIBindingScope.Relative, true, new TextComponent());
        ExpanderHeaderRegion header = Assert.IsType<ExpanderHeaderRegion>(fold.Header);
        UIBinding title = Assert.Single(header.Bindings);

        Assert.Equal(UIExpanderVariant.Quiet, fold.Variant);
        Assert.True(fold.Expanded);
        Assert.Null(header.Title);
        Assert.Equal(UITextAppearance.Caption, header.TitleType);
        Assert.Equal("GroupName", title.Source.ToString());
        Assert.Equal(UIBindingScope.Relative, title.Scope);
        Assert.True(header.IsContent(ITextBaseComponent.TitleProperty));
        Assert.False(UIPage.BoundFold("GroupName", false).Expanded);
        _ = Assert.Throws<ArgumentException>(() => UIPage.BoundFold(" ", true));
    }

    [Fact]
    public void ABoundStatusBindsItsTitleAndLineAsContent()
    {
        StatusComponent status = UIPage.BoundStatus(null, UIColorStyle.Warning, "RefusedTitle", "RefusedLine", UIBindingScope.Relative, UIButtons.Ghost("Back"));

        Assert.Equal(UIGlyphs.Warning, status.Mark.Icon);
        Assert.Null(status.Words.Title);
        Assert.Equal("RefusedTitle", Source(status.Words, ITextBaseComponent.TitleProperty));
        Assert.Equal("RefusedLine", Source(status.Words, ITextComponent.DescriptionProperty));
        Assert.True(status.Words.IsContent(ITextBaseComponent.TitleProperty));
        Assert.True(status.Words.DescriptionPlain);
        Assert.All(status.Words.Bindings, static binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
        Assert.Equal(3, status.Children.Count);
        _ = Assert.Single(UIPage.BoundStatus("ms-lock", UIColorStyle.Danger, "RefusedTitle", null).Words.Bindings);
    }

    [Fact]
    public void ABoundCardNamesItsHeaderByPathsAsContent()
    {
        TextComponent content = new();
        CardComponent card = UICard.BoundCreate("SessionName", "SessionLine", UIBindingScope.Relative, content, "ms-devices");
        CardHeaderRegion header = Assert.IsType<CardHeaderRegion>(card.Header);

        Assert.Same(content, card.Content);
        Assert.Equal("ms-devices", header.Icon);
        Assert.Equal("SessionName", Source(header, ITextBaseComponent.TitleProperty));
        Assert.Equal("SessionLine", Source(header, ITextComponent.DescriptionProperty));
        Assert.True(header.DescriptionPlain);
        Assert.All(header.Bindings, static binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
    }

    [Fact]
    public void EveryPresetTakingAPathHasATypedOverload()
    {
        List<string> missing = [];
        HashSet<string> checkedMethods = [with(StringComparer.Ordinal)];

        foreach (Type type in typeof(UIPage).Assembly.GetExportedTypes())
        {
            MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

            foreach (MethodInfo method in methods)
            {
                if (method.IsGenericMethodDefinition)
                    continue;

                ParameterInfo[] parameters = method.GetParameters();

                if (!parameters.Any(IsPathParameter))
                    continue;

                var signature = $"{type.Name}.{method.Name}({string.Join(", ", parameters.Select(static parameter => parameter.Name))})";

                _ = checkedMethods.Add($"{type.Name}.{method.Name}");

                if (!methods.Any(candidate => MatchesTypedOverload(method, parameters, candidate)))
                    missing.Add(signature);
            }
        }

        Assert.Contains("UILayout.Panes", checkedMethods);
        Assert.Contains("UIPage.BoundHeader", checkedMethods);
        Assert.True(missing.Count == 0, $"These presets take string paths without a typed Expression<Func<TSource, object?>> overload: [{string.Join("; ", missing)}].");
    }

    [Fact]
    public void EveryPresetTakingAPathOffersAUIBindingScopeOverload()
    {
        List<string> missing = [];

        foreach (Type type in typeof(UIPage).Assembly.GetExportedTypes())
        {
            MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

            foreach (MethodInfo method in methods)
            {
                if (method.IsGenericMethodDefinition)
                    continue;

                ParameterInfo[] parameters = method.GetParameters();
                if (!parameters.Any(IsPathParameter))
                    continue;

                if (!methods.Any(candidate => !candidate.IsGenericMethodDefinition
                    && string.Equals(candidate.Name, method.Name, StringComparison.Ordinal)
                    && candidate.GetParameters().Any(static p => p.ParameterType == typeof(UIBindingScope))))
                {
                    missing.Add($"{type.Name}.{method.Name}");
                }
            }
        }

        Assert.True(missing.Count == 0, $"These path-taking presets offer no UIBindingScope overload: [{string.Join(", ", missing.Distinct(StringComparer.Ordinal))}].");
    }

    [Fact]
    public void ScopedDialogDrawerPanesSurfaceLoadingAndShowImageOverloadsBindInChosenScope()
    {
        UIDialog dialog = UIDialogs.BoundCreate<PresetSamplePanel>("scoped", static x => x.Name, UIBindingScope.Relative, new TextComponent("body"))
            .BindSurfaceLoading<PresetSamplePanel>(static x => x.IsLoading, UIBindingScope.Relative, optional: true);
        ContainerComponent drawer = UIPage.BoundDrawer<PresetSamplePanel>("drawer", UISide.Right, static x => x.Name, UIBindingScope.Relative, new TextComponent());
        ContainerComponent panes = UILayout.Panes<PresetSampleController>(new TextComponent("list"), new TextComponent("detail"), static x => x.Panes, splitter: true, scope: UIBindingScope.Relative);
        ImageComponent image = new("photo");

        Assert.Contains(dialog.Content.Bindings, static b => b.Target == IVisualComponent.SurfaceLoadingProperty && b.Scope == UIBindingScope.Relative && b.Optional);
        Assert.All(panes.Children.OfType<ContainerComponent>(), static cell => Assert.Contains(cell.Bindings, static b => b.Scope == UIBindingScope.Relative));
        Assert.Equal("photo", NE.Standard.UI.Abstractions.Effects.ShowImageEffect.Of(image, "row-1").Target?.Id);
        Assert.Equal(["row-1"], NE.Standard.UI.Abstractions.Effects.ShowImageEffect.Of(image, "row-1").Target?.DynamicParameters);
        Assert.True(NE.Standard.UI.Abstractions.Effects.ShowImageEffect.AmongRows(image).IncludesRows);
        Assert.NotNull(drawer);
    }

    private static bool IsPathParameter(ParameterInfo parameter)
        => parameter.ParameterType == typeof(string) && parameter.Name is not null && parameter.Name.EndsWith("Path", StringComparison.Ordinal);

    private static bool MatchesTypedOverload(MethodInfo stringMethod, ParameterInfo[] stringParameters, MethodInfo candidate)
    {
        if (!candidate.IsGenericMethodDefinition || !string.Equals(candidate.Name, stringMethod.Name, StringComparison.Ordinal) || candidate.ReturnType != stringMethod.ReturnType)
            return false;

        Type[] genericArguments = candidate.GetGenericArguments();

        if (genericArguments.Length != 1)
            return false;

        ParameterInfo[] candidateParameters = candidate.GetParameters();

        if (candidateParameters.Length != stringParameters.Length)
            return false;

        Type expectedExpression = typeof(Expression<>).MakeGenericType(typeof(Func<,>).MakeGenericType(genericArguments[0], typeof(object)));

        for (var i = 0; i < stringParameters.Length; i++)
        {
            Type expectedType = IsPathParameter(stringParameters[i]) ? expectedExpression : stringParameters[i].ParameterType;

            if (candidateParameters[i].ParameterType != expectedType
                || !string.Equals(candidateParameters[i].Name, stringParameters[i].Name, StringComparison.Ordinal)
                || candidateParameters[i].HasDefaultValue != stringParameters[i].HasDefaultValue)
            {
                return false;
            }
        }

        return true;
    }

    [Fact]
    public void TypedExpressionOverloadsResolveNestedPathsAcrossBoundPresets()
    {
        ContainerComponent panes = UILayout.Panes<PresetSampleController>(new TextComponent("list"), new TextComponent("detail"), static x => x.Panes, splitter: true);
        ContainerComponent header = UIPage.BoundHeader<PresetSampleController>(null, static x => x.Panel.Name, static x => x.Panel.Line);
        ContainerComponent paneHeader = UIPage.BoundHeader<PresetSampleController>(UIHeaderSize.Pane, null, static x => x.Panel.Name, static x => x.Panel.Line, UIBindingScope.Relative);
        StackPanelComponent section = UIPage.BoundSection<PresetSampleController>(static x => x.Panel.Name, static x => x.Panel.Line, new TextComponent());
        ContainerComponent heading = UIPage.BoundHeading<PresetSampleController>(static x => x.Panel.Name, null, UIButtons.Ghost("Add"));
        ExpanderComponent fold = UIPage.BoundFold<PresetSampleController>(static x => x.Panel.Name, UIBindingScope.Relative, true, new TextComponent());
        StackPanelComponent labelled = UIPage.BoundLabelled<PresetSampleController>(static x => x.Panel.Name, new SwitchComponent());
        ContainerComponent empty = UIPage.BoundEmpty<PresetSampleController>(null, static x => x.Panel.Name, static x => x.Panel.Line);
        SurfaceComponent outcome = UIPage.BoundOutcome<PresetSampleController>(null, UIColorStyle.Success, static x => x.Panel.Name, static x => x.Panel.Line);
        StatusComponent status = UIPage.BoundStatus<PresetSampleController>(null, UIColorStyle.Danger, static x => x.Panel.Name, static x => x.Panel.Line);
        SurfaceComponent quote = UIText.BoundQuote<PresetSampleController>(static x => x.Panel.Name, static x => x.Panel.Line, accentPath: static x => x.Accent);
        ContainerComponent person = UIText.BoundPerson<PresetSampleController>(static x => x.Panel.Avatar, static x => x.Panel.Name, static x => x.Panel.Line);
        ContainerComponent badges = UIText.BoundWithBadges<PresetSampleController>(static x => x.Panel.Name, static x => x.Badges);
        UIDialog createdDialog = UIDialogs.BoundCreate<PresetSampleController>("edit", static x => x.Panel.Name, new TextComponent());
        TextComponent dialogTitle = UIDialogs.BoundTitle<PresetSampleController>("edit", static x => x.Panel.Name, "ms-edit");
        StackPanelComponent dialogHeading = UIDialogs.BoundHeading<PresetSampleController>("edit", static x => x.Panel.Name, UIButtons.Ghost("Reset"));
        UIDialog formDialog = UIDialogs.BoundForm<PresetSampleController>("rename", static x => x.Panel.Name, static x => x.Panel.Line, new TextInputComponent(), UIButtons.Primary("Save"));
        UIDialog confirmDialog = UIDialogs.BoundConfirm<PresetSampleController>("delete", "Delete?", static x => x.Panel.Line, "Delete", "DeleteItem");
        ContainerComponent amount = UIDetails.Amount<PresetSampleController>("Subtotal", static x => x.Panel.Amount);
        ContainerComponent boundAmount = UIDetails.BoundAmount<PresetSampleController>(static x => x.Panel.Name, static x => x.Panel.Amount);
        ContainerComponent total = UIDetails.Total<PresetSampleController>("Total", static x => x.Panel.Amount);
        ContainerComponent boundTotal = UIDetails.BoundTotal<PresetSampleController>(static x => x.Panel.Name, static x => x.Panel.Amount);
        CardComponent card = UICard.BoundCreate<PresetSampleController>(static x => x.Panel.Name, static x => x.Panel.Line, new TextComponent());
        StackPanelComponent field = UIForm.BoundField<PresetSampleController>(new TextInputComponent(), static x => x.Panel.Line);
        SurfaceComponent message = UIMessage.BoundCreate<PresetSampleController>(UIColorStyle.Info, static x => x.Panel.Name, static x => x.Panel.Line);

        Assert.Equal("Panes.ListVisibility", Source(panes.Children[0], IVisualComponent.VisibilityProperty));
        Assert.NotEmpty(header.Children);
        Assert.NotEmpty(paneHeader.Children);
        Assert.NotEmpty(section.Children);
        Assert.NotEmpty(heading.Children);
        Assert.Equal("Panel.Name", Source(Assert.IsType<ExpanderHeaderRegion>(fold.Header), ITextBaseComponent.TitleProperty));
        Assert.Equal("Panel.Name", Source(labelled.Children[0], ITextBaseComponent.TitleProperty));
        Assert.NotEmpty(empty.Children);
        Assert.NotEmpty(outcome.Id);
        Assert.Equal("Panel.Name", Source(status.Words, ITextBaseComponent.TitleProperty));
        Assert.Equal("Accent", Source(quote, IBorderedComponent.BorderColorProperty));
        Assert.Equal("Panel.Avatar", Source(person.Children[0], ImageComponent.SourceProperty));
        Assert.NotEmpty(badges.Children);
        Assert.Equal("edit", createdDialog.Key);
        Assert.Equal("Panel.Name", Source(dialogTitle, ITextBaseComponent.TitleProperty));
        Assert.Equal("Panel.Name", Source(dialogHeading.Children[0], ITextBaseComponent.TitleProperty));
        Assert.Equal("rename", formDialog.Key);
        Assert.Equal("delete", confirmDialog.Key);
        Assert.Equal("Panel.Amount", Source(amount.Children[1], ITextBaseComponent.TitleProperty));
        Assert.Equal("Panel.Name", Source(boundAmount.Children[0], ITextBaseComponent.TitleProperty));
        Assert.Equal("Panel.Amount", Source(total.Children[1], ITextBaseComponent.TitleProperty));
        Assert.Equal("Panel.Name", Source(boundTotal.Children[0], ITextBaseComponent.TitleProperty));
        Assert.Equal("Panel.Name", Source(Assert.IsType<CardHeaderRegion>(card.Header), ITextBaseComponent.TitleProperty));
        Assert.Equal("Panel.Line", Source(field.Children[1], ITextComponent.DescriptionProperty));
        Assert.NotEmpty(message.Id);
    }

    private static string Source(IVisualComponent component, UIProperty property)
        => Assert.Single(component.Bindings, binding => binding.Target == property).Source.ToString();

    private sealed class PresetSampleController
    {
        public UIPanesState Panes { get; } = new();
        public PresetSamplePanel Panel { get; } = new();
        public UIThemeColor? Accent { get; init; }
        public IReadOnlyList<BadgeItem> Badges { get; } = [];
    }

    private sealed class PresetSamplePanel
    {
        public string Name { get; init; } = string.Empty;
        public string? Line { get; init; }
        public string? Avatar { get; init; }
        public string Amount { get; init; } = string.Empty;
        public bool IsLoading { get; init; }
    }
}
