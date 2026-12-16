using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Infrastructure;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

public sealed partial class UISubtreeDefaultsTests
{
    private static readonly Assembly[] ComponentAssemblies =
    [
        typeof(TextInputComponent).Assembly
    ];

    [Fact]
    public void SetDefaultsShouldApplyToMatchingDescendantsAndYieldToComponentOwnValues()
    {
        ButtonComponent inheritedButton = new ButtonComponent("inherited").SetTitle("Cancel");
        ButtonComponent overriddenButton = new ButtonComponent("overridden").SetTitle("Save").SetVariant(UIButtonVariant.Ghost).SetSize(UISize.Large);
        ButtonComponent innerButton = new ButtonComponent("inner").SetTitle("Apply");
        TextInputComponent input = new TextInputComponent("name-input").SetPlaceholder("Name");

        StackPanelComponent root = new StackPanelComponent()
            .SetDefaults<ButtonComponent>(b => b.SetVariant(UIButtonVariant.Outline).SetSize(UISize.Small))
            .SetDefaults<TextInputComponent>(t => t.SetShowClearButton(true))
            .AddChild(inheritedButton)
            .AddChild(overriddenButton)
            .AddChild(input)
            .AddChild(new StackPanelComponent()
                .SetDefaults<ButtonComponent>(b => b.SetSize(UISize.Medium))
                .AddChild(innerButton));

        _ = UIViewCompiler.Compile(new RegionView(root));

        Assert.Equal(UIButtonVariant.Outline, inheritedButton.Variant);
        Assert.Equal(UISize.Small, inheritedButton.Size);

        Assert.Equal(UIButtonVariant.Ghost, overriddenButton.Variant);
        Assert.Equal(UISize.Large, overriddenButton.Size);

        Assert.Equal(UIButtonVariant.Outline, innerButton.Variant);
        Assert.Equal(UISize.Medium, innerButton.Size);

        Assert.True(input.ShowClearButton);
    }

    [Fact]
    public void SetDefaultsShouldOverrideTypeRegisteredDefaultsWhileYieldingToExplicitValuesAndFieldImpliedAlignment()
    {
        ButtonComponent defaultButton = new ButtonComponent("default-button").SetTitle("Default");
        ButtonComponent explicitCenterButton = new ButtonComponent("explicit-button").SetTitle("Centered").SetHorizontalAlignment(UIAlignment.Center);
        TextInputComponent defaultInput = new("default-input");
        ThemeSwitcherComponent chipSwitcher = new("chip-switcher");
        ThemeSwitcherComponent fieldSwitcher = new ThemeSwitcherComponent("field-switcher").AsField();

        StackPanelComponent unstyledRoot = new StackPanelComponent()
            .AddChild(new ButtonComponent("plain-button").SetTitle("Plain"))
            .AddChild(new ThemeSwitcherComponent("plain-field-switcher").AsField());

        StackPanelComponent root = new StackPanelComponent()
            .SetDefaults<ButtonComponent>(b => b.SetHorizontalAlignment(UIAlignment.Start))
            .SetDefaults<TextInputComponent>(t => t.SetVerticalAlignment(UIAlignment.Start))
            .SetDefaults<ThemeSwitcherComponent>(s => s.SetHorizontalAlignment(UIAlignment.End))
            .AddChild(defaultButton)
            .AddChild(explicitCenterButton)
            .AddChild(defaultInput)
            .AddChild(chipSwitcher)
            .AddChild(fieldSwitcher);

        CompiledView plainView = UIViewCompiler.Compile(new RegionView(unstyledRoot));
        CompiledView view = UIViewCompiler.Compile(new RegionView(root));

        Assert.Equal((UIResponsive<UIAlignment>)UIAlignment.Center, ResolveCompiledAlignment(plainView, "plain-button", IVisualComponent.HorizontalAlignmentProperty));
        Assert.Equal((UIResponsive<UIAlignment>)UIAlignment.Stretch, ResolveCompiledAlignment(plainView, "plain-field-switcher", IVisualComponent.HorizontalAlignmentProperty));

        Assert.Equal((UIResponsive<UIAlignment>)UIAlignment.Start, defaultButton.HorizontalAlignment);
        Assert.Equal((UIResponsive<UIAlignment>)UIAlignment.Center, explicitCenterButton.HorizontalAlignment);
        Assert.Equal((UIResponsive<UIAlignment>)UIAlignment.Start, defaultInput.VerticalAlignment);
        Assert.Equal((UIResponsive<UIAlignment>)UIAlignment.End, chipSwitcher.HorizontalAlignment);
        Assert.Equal((UIResponsive<UIAlignment>)UIAlignment.End, ResolveCompiledAlignment(view, "field-switcher", IVisualComponent.HorizontalAlignmentProperty));
    }

    private static UIResponsive<UIAlignment>? ResolveCompiledAlignment(CompiledView view, string id, UIProperty property)
        => view.State.TryGetValue(view.Graph.GetRequiredComponentId(id), property, out CompiledUIPropertyValue? compiled) && compiled.Value is UIResponsive<UIAlignment> alignment
            ? alignment
            : null;

    [Fact]
    public void SetDefaultsShouldPreserveChildValidationTargetAndCascadeIntoDialogs()
    {
        UIPropertyReference defaultRef = new("default-target", ITextBaseComponent.TitleProperty);
        UIPropertyReference explicitRef = new("custom-target", ITextBaseComponent.TitleProperty);

        TextInputComponent inheritedTarget = new("inherited-target");
        TextInputComponent explicitTarget = new("explicit-target") { ValidationTarget = explicitRef };
        ButtonComponent dialogButton = new ButtonComponent("dialog-button").SetTitle("Confirm");

        StackPanelComponent root = new StackPanelComponent()
            .SetDefaults<TextInputComponent>(t => t.ValidationTarget = defaultRef)
            .SetDefaults<ButtonComponent>(b => b.SetVariant(UIButtonVariant.Danger).SetSize(UISize.Small))
            .AddChild(new TextComponent("default-target"))
            .AddChild(new TextComponent("custom-target"))
            .AddChild(inheritedTarget)
            .AddChild(explicitTarget)
            .AddDialog(new UIDialog
            {
                Key = "confirm-dialog",
                Content = new StackPanelComponent().AddChild(dialogButton)
            });

        _ = UIViewCompiler.Compile(new RegionView(root));

        Assert.Equal(defaultRef, inheritedTarget.ValidationTarget);
        Assert.Equal(explicitRef, explicitTarget.ValidationTarget);
        Assert.Equal(UIButtonVariant.Danger, dialogButton.Variant);
        Assert.Equal(UISize.Small, dialogButton.Size);
    }

    [Fact]
    public void EveryComponentConstructorShouldLeaveEverySettableComponentPropertyUnset()
    {
        var checkedTypes = 0;
        List<string> violations = [];

        foreach (Type type in ComponentAssemblies.SelectMany(static assembly => assembly.GetTypes()).OrderBy(static type => type.FullName, StringComparer.Ordinal))
        {
            if (type.IsAbstract || type.IsGenericTypeDefinition || !typeof(IUIComponentDefinition).IsAssignableFrom(type))
                continue;

            for (Type? current = type; current is not null && current != typeof(object); current = current.BaseType)
                RuntimeHelpers.RunClassConstructor(current.TypeHandle);

            IVisualComponent instance = Instantiate(type);
            var typeKey = (string)type.GetProperty(nameof(IUIComponentDefinition.ComponentTypeKey), BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

            foreach (UIPropertyDefinition definition in UIPropertyRegister.GetProperties(typeKey))
            {
                if (definition.Setter is null)
                    continue;

                var value = definition.Getter(instance);
                if (value is not null)
                    violations.Add($"{type.FullName}.{definition.Property.Name} = {value}");
            }

            checkedTypes++;
        }

        Assert.Empty(violations);
        Assert.True(checkedTypes > 40);
    }

    private static IVisualComponent Instantiate(Type type)
    {
        if (type == typeof(StatusComponent))
            return new StatusComponent("ms-info", UIColorStyle.Primary);

        foreach (ConstructorInfo constructor in type.GetConstructors())
        {
            ParameterInfo[] parameters = constructor.GetParameters();

            if (parameters.All(static parameter => parameter.IsOptional))
                return (IVisualComponent)constructor.Invoke([.. parameters.Select(static parameter => parameter.DefaultValue)]);
        }

        throw new InvalidOperationException($"'{type.FullName}' has no optional-parameter constructor.");
    }

    [Fact]
    public void SetDefaultsShouldApplyWithoutTrippingCrossPropertySettersAndKeepVariantTemplates()
    {
        SliderComponent slider = new SliderComponent("slider").SetMin(200).SetMax(300).SetValue(250);
        MultiSelectComponent badges = new MultiSelectComponent("badges").SetVariant(UIMultiSelectVariant.Badges);
        MultiSelectComponent checkboxes = new MultiSelectComponent("checkboxes").SetVariant(UIMultiSelectVariant.Checkboxes);

        StackPanelComponent root = new StackPanelComponent()
            .SetDefaults<SliderComponent>(s => s.SetMin(0).SetMax(100))
            .SetDefaults<MultiSelectComponent>(m => m.SetAllowFreeText(true))
            .AddChild(slider)
            .AddChild(badges)
            .AddChild(checkboxes);

        // Checkboxes overrides AllowFreeText back to false so configuration validation passes while testing ApplyDefaults order.
        _ = checkboxes.SetAllowFreeText(false);

        _ = UIViewCompiler.Compile(new RegionView(root));

        Assert.Equal(200m, slider.Min);
        Assert.Equal(300m, slider.Max);
        Assert.Equal(250m, slider.Value);
        Assert.Equal(UIMultiSelectVariant.Badges, badges.Variant);
        Assert.Equal(UITextBadgePlacement.Inline, badges.Template?.BadgePlacement);
        Assert.Equal(UIMultiSelectVariant.Checkboxes, checkboxes.Variant);
    }

    [Fact]
    public void TypedBindersShouldCompileExpectedPaths()
    {
        TextComponent title = new TextComponent("title").BindTitle<SampleController>(c => c.Heading);
        TextInputComponent field = new TextInputComponent("field").BindValue<SampleController>(c => c.Count);

        StackPanelComponent root = new StackPanelComponent()
            .AddChild(title)
            .AddChild(field);

        CompiledView view = UIViewCompiler.Compile(new RegionView(root), typeof(SampleController));

        Assert.Empty(view.Warnings);
        Assert.Equal(2, view.Bindings.All.Count);
    }

    [Fact]
    public void SetDefaultsShouldPreserveChildAuthoredTemplatesRegionsFieldActionsItemsRulesAndValidations()
    {
        TextComponent parentTemplate = new("parent-template");
        TextComponent childTemplate = new("child-template");
        TextComponent parentEmpty = new("parent-empty");
        TextComponent childEmpty = new("child-empty");
        TextComponent parentGroup = new("parent-group");
        TextComponent childGroup = new("child-group");

        ItemsViewComponent inheritedList = new("inherited-list");
        ItemsViewComponent customizedList = new ItemsViewComponent("custom-list")
            .SetTemplate(childTemplate)
            .SetEmptyTemplate(childEmpty)
            .SetGroupTemplate(childGroup)
            .SetItems([new SampleRow("r1", "alpha"), new SampleRow("r2", "beta")])
            .FilterBy("Title", UIComparisonOperator.Equal, "alpha")
            .SortBy("Title", UIItemsSortDirection.Descending)
            .OnItemClick("OpenChild");

        ExpanderComponent inheritedExpander = new("inherited-expander");
        ExpanderComponent configuredExpander = new ExpanderComponent("configured-expander")
            .ConfigureDefaultHeader(static h => h.SetTitle("Child Header"));

        ButtonComponent defaultTrailing = new ButtonComponent("default-trailing").SetIcon("ms-copy");
        ButtonComponent childLeading = new ButtonComponent("child-leading").SetIcon("ms-search");
        ButtonComponent childTrailing = new ButtonComponent("child-trailing").SetIcon("ms-close");

        TextInputComponent leadingOnlyField = new TextInputComponent("leading-only")
            .AddLeadingAction(childLeading, inField: true);
        TextInputComponent overriddenField = new TextInputComponent("overridden-field")
            .SetTrailingAction(childTrailing)
            .Regex("^[a-z]+$", "Letters only");

        TextComponent tabPage = new("tab-page");
        TabsViewComponent tabs = new TabsViewComponent("tabs")
            .SetPageTemplate(tabPage)
            .SortBy(nameof(ITabItemModel.Title));

        StackPanelComponent root = new StackPanelComponent()
            .SetDefaults<ItemsViewComponent>(v => v
                .SetTemplate(parentTemplate)
                .SetEmptyTemplate(parentEmpty)
                .SetGroupTemplate(parentGroup)
                .BindItems("Rows")
                .FilterBy("Status", UIComparisonOperator.Equal, "open")
                .SortBy("CreatedAt", UIItemsSortDirection.Ascending)
                .OnItemClick("OpenDefault"))
            .SetDefaults<ExpanderComponent>(static e => e.ConfigureDefaultHeader(static h => h.SetTitle("Default Header")))
            .SetDefaults<TextInputComponent>(t => t
                .SetTrailingAction(defaultTrailing)
                .Required("Required")
                .Regex("^[a-z0-9]+$", "Alphanumeric"))
            .SetDefaults<TabsViewComponent>(t => t.SortBy(nameof(ITabItemModel.Id)))
            .AddChild(inheritedList)
            .AddChild(customizedList)
            .AddChild(inheritedExpander)
            .AddChild(configuredExpander)
            .AddChild(leadingOnlyField)
            .AddChild(overriddenField)
            .AddChild(tabs);

        _ = UIViewCompiler.Compile(new RegionView(root));

        Assert.Same(parentTemplate, inheritedList.Template);
        Assert.Same(parentEmpty, inheritedList.EmptyTemplate);
        Assert.Same(parentGroup, inheritedList.GroupTemplate);
        _ = Assert.Single(inheritedList.Bindings, static b => b.Target.Equals(IItemsComponent.ItemsProperty));

        Assert.Same(childTemplate, customizedList.Template);
        Assert.Same(childEmpty, customizedList.EmptyTemplate);
        Assert.Same(childGroup, customizedList.GroupTemplate);
        Assert.DoesNotContain(customizedList.Bindings, static b => b.Target.Equals(IItemsComponent.ItemsProperty));
        Assert.Equal(2, customizedList.Items!.Count);
        Assert.Equal(2, customizedList.ItemsView!.Filters.Length);
        Assert.Equal("Title", customizedList.ItemsView.Sorts[0].ItemProperty);
        Assert.Equal("CreatedAt", customizedList.ItemsView.Sorts[1].ItemProperty);
        Assert.Equal("OpenChild", Assert.Single(childTemplate.Events, static e => e.Name == EventNames.Click).Action.Command);

        Assert.Equal("Default Header", Assert.IsAssignableFrom<ITextBaseComponent>(inheritedExpander.Header).Title?.Key);
        Assert.Equal("Child Header", Assert.IsAssignableFrom<ITextBaseComponent>(configuredExpander.Header).Title?.Key);

        Assert.Same(childLeading, leadingOnlyField.LeadingInFieldAction);
        Assert.Same(defaultTrailing, leadingOnlyField.TrailingAction);
        Assert.Equal(2, leadingOnlyField.Validations.Count);

        Assert.Same(childTrailing, overriddenField.TrailingAction);
        Assert.Equal(2, overriddenField.Validations.Count);
        Assert.Equal("^[a-z]+$", Assert.Single(overriddenField.Validations, static r => r.Operator == UIComparisonOperator.Regex).Value);

        Assert.Same(tabPage, tabs.Template!.Page);
        Assert.Equal([nameof(ITabItemModel.Title), nameof(ITabItemModel.Id), nameof(ITabItemModel.Pinned), nameof(ITabItemModel.Order)], [.. tabs.ItemsView!.Sorts.Select(static s => s.ItemProperty)]);
    }

    [Fact]
    public void TabItemOrderAndPinnedShouldDefaultToRelativeBindingScope()
    {
        TabItemComponent tab = new TabItemComponent()
            .BindOrder("SortOrder")
            .BindPinned("IsPinned");

        Assert.All(tab.Bindings, static binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
    }

    [Fact]
    public void SetDefaultsSetterShouldClearAncestorBindingAndMultiRuleCascadeShouldMergeInOrder()
    {
        ButtonComponent layeredButton = new("layered");
        ButtonComponent childExplicitButton = new ButtonComponent("child-explicit").SetTitle("Child");
        ItemsViewComponent emptyExplicitList = new ItemsViewComponent("empty-list")
            .SetTemplate(new TextComponent())
            .SetItems([]);

        StackPanelComponent root = new StackPanelComponent()
            .SetDefaults<ButtonComponent>(b => b.BindTitle(nameof(SampleController.Heading)).SetSize(UISize.Small))
            .SetDefaults<ItemsViewComponent>(v => v.BindItems("Rows"))
            .AddChild(new StackPanelComponent()
                .SetDefaults<ButtonComponent>(b => b.SetTitle("Middle").SetVariant(UIButtonVariant.Outline))
                .AddChild(layeredButton)
                .AddChild(childExplicitButton))
            .AddChild(emptyExplicitList);

        _ = UIViewCompiler.Compile(new RegionView(root), typeof(SampleController));

        Assert.Equal("Middle", layeredButton.Title?.Key);
        Assert.DoesNotContain(layeredButton.Bindings, static b => b.Target.Equals(ITextBaseComponent.TitleProperty));
        Assert.Equal(UISize.Small, layeredButton.Size);
        Assert.Equal(UIButtonVariant.Outline, layeredButton.Variant);

        Assert.Equal("Child", childExplicitButton.Title?.Key);
        Assert.DoesNotContain(childExplicitButton.Bindings, static b => b.Target.Equals(ITextBaseComponent.TitleProperty));

        Assert.NotNull(emptyExplicitList.Items);
        Assert.Empty(emptyExplicitList.Items);
        Assert.DoesNotContain(emptyExplicitList.Bindings, static b => b.Target.Equals(IItemsComponent.ItemsProperty));
    }

    [Fact]
    public void SetDefaultsShouldCollectOwnedDialogsAndRemainIdempotentOnRecompile()
    {
        CardComponent trigger = new CardComponent("trigger").OnClick("Noop");

        StackPanelComponent root = new StackPanelComponent()
            .SetDefaults<CardComponent>(c => c
                .InteractBeforeClick(new OpenDialogEffect("default-owned-dialog"))
                .AddDialog(new UIDialog
                {
                    Key = "default-owned-dialog",
                    Content = new TextComponent("dialog-body").SetTitle("Ready")
                }))
            .AddChild(trigger);

        RegionView view = new(root);

        CompiledView first = UIViewCompiler.Compile(view);
        CompiledView second = UIViewCompiler.Compile(view);

        Assert.Contains(first.Dialogs, static d => d.Key == "default-owned-dialog");
        Assert.Equal(first.Dialogs.Length, second.Dialogs.Length);
        Assert.Equal(first.Interactions.All.Count, second.Interactions.All.Count);
        _ = Assert.Single(trigger.Interactions);
    }

    private sealed record SampleRow(string Id, string Title) : IBindableItem;

    private sealed partial class SampleController : UIControllerBase
    {
        [RecursiveMember]
        public partial string? Heading { get; set; }

        [RecursiveMember]
        public partial int Count { get; set; }
    }

    private sealed class RegionView(IVisualComponent root) : UIViewBase
    {
        protected override IVisualComponent CreateContent()
            => root;
    }
}
