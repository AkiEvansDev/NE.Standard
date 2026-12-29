using System;
using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// Regression suite for Phase 3 component audit fixes: two-phase order-independent &amp; binding-aware setter validation,
/// <c>SetDefaults</c> state preservation across validation slots and composite components, <c>Editable</c> default scopes on
/// templates/tab captions, object-initializer configuration checks, and contract-based compiler checks.
/// </summary>
public sealed class PhaseThreeComponentsRegressionTests
{
    [Fact]
    public void ProgressTextAreaAndBoundedInputsSupportAnySetterOrderAndBoundBounds()
    {
        ProgressComponent progressSetOrder = new ProgressComponent("p-order").SetValue(500).SetMax(1000);
        ProgressComponent progressBoundMax = new ProgressComponent("p-bound").BindMax(nameof(PhaseThreeController.MaxProgress)).SetValue(500);
        TextAreaComponent areaSetOrder = new TextAreaComponent("a-order").SetAutoGrow(2).SetRows(1);
        TextAreaComponent areaBoundRows = new TextAreaComponent("a-bound").BindRows(nameof(PhaseThreeController.AreaRows)).SetAutoGrow(2);
        NumberInputComponent numberBoundMax = new NumberInputComponent("n-bound").BindMax(nameof(PhaseThreeController.MaxNumber)).SetValue(500);
        MultiSelectComponent multiBoundMax = new MultiSelectComponent("m-bound").BindMaxSelected(nameof(PhaseThreeController.MaxSelected)).SetValue(["a", "b", "c"]);

        CompiledView compiled = Compile(new StackPanelComponent()
            .AddChild(progressSetOrder)
            .AddChild(progressBoundMax)
            .AddChild(areaSetOrder)
            .AddChild(areaBoundRows)
            .AddChild(numberBoundMax)
            .AddChild(multiBoundMax)
        );

        Assert.NotNull(compiled);
        Assert.Equal(500m, progressSetOrder.Value);
        Assert.Equal(2, areaSetOrder.MaxRows);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().BindMin("M").SetMax(100).SetMin(200));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().BindStep("S").SetStep(0));
    }

    [Fact]
    public void SetDefaultsPreservesMaxLengthAlongsideChildMinLengthAndRegex()
    {
        TextInputComponent input = new TextInputComponent("handle")
            .MinLength(3)
            .Regex("^[a-z0-9_]+$", "Lowercase handle only.");

        _ = Compile(new ContainerComponent()
            .SetDefaults<TextInputComponent>(static field => field.MaxLength(32))
            .AddChild(input)
        );

        Assert.Equal(3, input.Validations.Count);
        Assert.Contains(input.Validations, static rule => rule.Kind == UIValidationRuleKind.MaxLength);
        Assert.Contains(input.Validations, static rule => rule.Kind == UIValidationRuleKind.MinLength);
        Assert.Contains(input.Validations, static rule => rule.Kind == UIValidationRuleKind.Regex);

        TextInputComponent overriddenMax = new TextInputComponent("short").MaxLength(16);
        _ = Compile(new ContainerComponent()
            .SetDefaults<TextInputComponent>(static field => field.MaxLength(32))
            .AddChild(overriddenMax)
        );

        UIValidationRule single = Assert.Single(overriddenMax.Validations);
        Assert.Equal(UIValidationRuleKind.MaxLength, single.Kind);
        Assert.Equal(@"^[\s\S]{0,16}$", single.Value);
    }

    [Fact]
    public void SetDefaultsPreservesMultiSelectBadgesSplitButtonTableContainerPaneContainerAndTabsState()
    {
        MultiSelectComponent badges = new MultiSelectComponent("badges").SetVariant(UIMultiSelectVariant.Badges);
        _ = Compile(new ContainerComponent()
            .SetDefaults<MultiSelectComponent>(static ms => ms.ConfigureDefaultTemplate(static t => t.SetTitleColor(UIThemeColor.Muted)))
            .AddChild(badges)
        );

        DefaultTextTemplate badgesTemplate = Assert.IsType<DefaultTextTemplate>(badges.Template);
        Assert.Equal(UIMultiSelectVariant.Badges, badges.Variant);
        Assert.Equal(UITextBadgePlacement.Inline, badgesTemplate.BadgePlacement);
        Assert.Equal(UIBadgeVariant.Surface, badgesTemplate.BadgeVariant);
        Assert.Equal(UIThemeColor.Muted, badgesTemplate.TitleColor);

        SplitButtonComponent split = new SplitButtonComponent("split")
            .SetTitle("Run")
            .AddItem(new MenuItem { Id = "child", Title = "Child" });
        _ = Compile(new ContainerComponent()
            .SetDefaults<SplitButtonComponent>(static sb => sb.AddItem(new MenuItem { Id = "default", Title = "Default" }))
            .AddChild(split)
        );

        MenuItem splitItem = Assert.IsType<MenuItem>(Assert.Single(split.Menu.Items!));
        Assert.Equal("child", splitItem.Id);

        TableComponent table = new TableComponent("table")
            .BindItems(nameof(PhaseThreeController.Rows))
            .AddTextColumn("Name", "Title", key: "name");
        _ = Compile(new ContainerComponent()
            .SetDefaults<TableComponent>(static t => t.AddTextColumn("ID", "Id", key: "id", pinned: true))
            .AddChild(table)
        );

        Assert.Equal(["id", "name"], table.Columns.Select(static c => c.Key));

        ContainerComponent grid = new ContainerComponent("grid")
            .SetColumn(1, UIGridUnit.Absolute(200))
            .SetRow(1, UIGridUnit.Auto())
            .AddRow(UIGridUnit.Star());
        _ = Compile(new ContainerComponent()
            .SetDefaults<ContainerComponent>(static c => c.SetColumn(2, UIGridUnit.Absolute(120)))
            .AddChild(grid)
        );

        Assert.Equal(UIGridUnit.Absolute(200), grid.Columns[0].Base);
        Assert.Equal(UIGridUnit.Absolute(120), grid.Columns[1].Base);
        Assert.Equal(2, grid.Rows.Count);
        Assert.Equal(UIGridUnit.Auto(), grid.Rows[0].Base);

        PaneContainerComponent panes = new PaneContainerComponent("panes")
            .AddPane("right", UIGridPlacement.At(13, 1, 12, 1), new TextComponent("right-pane"));
        _ = Compile(new ContainerComponent()
            .SetDefaults<PaneContainerComponent>(static p => p.AddPane("left", UIGridPlacement.At(1, 1, 12, 1), new TextComponent("left-pane")))
            .AddChild(panes)
        );

        Assert.Equal(["left", "right"], panes.Places.Select(static p => p.Name));
        Assert.Equal(2, panes.Regions.Count);

        TabsComponent tabs = new TabsComponent("tabs")
            .AddTab("general", "General", new TextComponent("page"))
            .AddTabAction("general", new ButtonComponent("child-act").SetTitle("Child"));
        _ = Compile(new ContainerComponent()
            .SetDefaults<TabsComponent>(static t => t
                .AddTab("general", "Default", new TextComponent("def-page"))
                .AddTabAction("general", new ButtonComponent("anc-0").SetTitle("A0"))
                .AddTabAction("general", new ButtonComponent("anc-1").SetTitle("A1"))
            )
            .AddChild(tabs)
        );

        Assert.True(tabs.Regions.ContainsKey(TabRegionNames.TabAction("general", 0)));
        Assert.False(tabs.Regions.ContainsKey(TabRegionNames.TabAction("general", 1)));
        Assert.Equal("child-act", tabs.Regions[TabRegionNames.TabAction("general", 0)].Id);
    }

    [Fact]
    public void EditableOnDefaultTextTemplateAndTabCaptionRegionDefaultsToRelativeAcrossAllOverloads()
    {
        DefaultTextTemplate byString = new DefaultTextTemplate().Editable("Title");
        DefaultTextTemplate byPath = new DefaultTextTemplate().Editable(RecursivePath.Parse("Title"));
        DefaultTextTemplate byExpr = new DefaultTextTemplate().Editable<PhaseThreeRow>(static x => x.Title);

        TabCaptionRegion tabByString = new TabCaptionRegion().Editable("Title");
        TabCaptionRegion tabByPath = new TabCaptionRegion().Editable(RecursivePath.Parse("Title"));
        TabCaptionRegion tabByExpr = new TabCaptionRegion().Editable<PhaseThreeRow>(static x => x.Title);

        foreach (IVisualComponent component in new IVisualComponent[] { byString, byPath, byExpr, tabByString, tabByPath, tabByExpr })
        {
            Assert.All(component.Bindings, static binding => Assert.Equal(UIBindingScope.Relative, binding.Scope));
            Assert.Contains(component.Bindings, static binding => binding.Target == IRenamableComponent.RenamedTitleProperty && binding.Mode == UIBindingMode.TwoWay);
        }
    }

    [Fact]
    public void ObjectInitializerConfigurationsMenuEntryLabelsAndContractCompilerChecksHold()
    {
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new ParagraphComponent("bad-lines") { MaxLines = 0 }));
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new SearchComponent("bad-search") { MinSearchLength = -1 }));
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new TextInputComponent("bad-debounce") { DebounceMilliseconds = -5 }));
        _ = Assert.Throws<InvalidOperationException>(() => Compile(new DateInputComponent("bad-step") { Step = new UITemporalStep(UITemporalStepUnit.Day, 0) }));

        DefaultMenuItemTemplate header = new(binds: true, kind: UIMenuItemKind.Header);
        DefaultMenuItemTemplate select = new(binds: true, kind: UIMenuItemKind.Select);

        Assert.Contains(header.Bindings, static b => b.Target == ITextBaseComponent.IconShapeProperty && b.Optional);
        Assert.Contains(header.Bindings, static b => b.Target == ITextBaseComponent.IconFallbackProperty && b.Optional);
        Assert.Contains(select.Bindings, static b => b.Target == ITextBaseComponent.IconShapeProperty && b.Optional);
        Assert.Contains(select.Bindings, static b => b.Target == ITextBaseComponent.IconFallbackProperty && b.Optional);

        CustomOpenableComponent customOpenable = new CustomOpenableComponent("custom-open")
            .On(EventNames.Open, nameof(PhaseThreeController.Act))
            .On(EventNames.Close, nameof(PhaseThreeController.Act));
        CustomPickerComponent customPicker = new("custom-picker");
        ButtonComponent trigger = new ButtonComponent("pick-btn").InteractOn(EventNames.Click, new OpenPickerEffect(customPicker));

        CompiledView compiled = Compile(new StackPanelComponent().AddChild(customOpenable).AddChild(customPicker).AddChild(trigger));
        Assert.Equal(2, compiled.Events.All.Count);
        _ = Assert.Single(compiled.Interactions.All);
    }

    private static CompiledView Compile(IVisualComponent content)
        => UIViewCompiler.Compile(new PhaseThreeTestView(content), typeof(PhaseThreeController));

    private sealed class PhaseThreeTestView(IVisualComponent content) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase-three-components";

        protected override IVisualComponent CreateContent()
            => content;
    }

    private sealed class CustomOpenableComponent(string? id = null) : VisualComponentBase<CustomOpenableComponent>(id), IOpenableComponent, IUIComponentDefinition
    {
        public static string ComponentTypeKey => "test.custom.openable";

        public bool? IsOpen { get; set; }
    }

    private sealed class CustomPickerComponent(string? id = null) : InputComponentBase<CustomPickerComponent, string?>(id), IFilePickerInputComponent, IUIComponentDefinition
    {
        public static string ComponentTypeKey => "test.custom.picker";

        public string? Accept { get; set; }
        public long? MaxFileSize { get; set; }
        public bool? Multiple { get; set; }
        public string? DropTargetId { get; set; }
        public string? SelectionId { get; set; }
        public IReadOnlyList<string>? SelectionIds { get; set; }
        public string? PlaceholderIcon { get; set; }
        public bool? ShowSelectedList { get; set; }
        public bool? PasteFromClipboard { get; set; }
    }
}

internal sealed partial class PhaseThreeRow : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = "r1";

    [RecursiveMember]
    public partial string? Title { get; set; }
}

internal sealed partial class PhaseThreeController : UIControllerBase
{
    [RecursiveMember]
    public partial decimal MaxProgress { get; set; } = 1000m;

    [RecursiveMember]
    public partial int AreaRows { get; set; } = 1;

    [RecursiveMember]
    public partial decimal MaxNumber { get; set; } = 1000m;

    [RecursiveMember]
    public partial int MaxSelected { get; set; } = 5;

    [RecursiveMember(false)]
    public RecursiveCollection<PhaseThreeRow> Rows { get; } = [];

    [UICommand]
    internal void Act()
    {
    }
}
