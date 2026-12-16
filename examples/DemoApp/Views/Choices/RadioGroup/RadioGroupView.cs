using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Choices.RadioGroup;
using DemoApp.Views.Base;
using NE.Standard.UI.Components.Foundation;

namespace DemoApp.Views.Choices.RadioGroup;

/// <summary>
/// One radio group and every property that can be bound to it; then one question with several answers, all on screen at once, which is the choice against a dropdown.
/// </summary>
/// <remarks>Every option is on screen, so there is no placeholder, nothing to clear and no field to border — only <c>Orientation</c> and <c>Spacing</c>.</remarks>
internal sealed class RadioGroupView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ValueGroup = nameof(RadioGroupController.ValueGroup);
    private const string OptionsGroup = nameof(RadioGroupController.OptionsGroup);
    private const string LabelGroup = nameof(RadioGroupController.LabelGroup);

    public static string ViewKey => "demo.choices.radio-group";

    protected override string ComponentRoute => "/choices/radio-group";
    protected override string Header => "demo.choices.radio-group.header";
    protected override string HeaderDescription => "demo.choices.radio-group.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/checkout", "demo.nav.screens.checkout");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new RadioGroupComponent()
            .BindStandard()
            .BindValue<RadioGroupController>(static x => x.ValueGroup.Value)
            .BindIsReadOnly<RadioGroupController>(static x => x.ValueGroup.IsReadOnly)
            .BindSize<RadioGroupController>(static x => x.OptionsGroup.Size)
            .BindItems<RadioGroupController>(static x => x.OptionsGroup.Options)
            .BindOrientation<RadioGroupController>(static x => x.OptionsGroup.Orientation)
            .BindSpacing<RadioGroupController>(static x => x.OptionsGroup.Spacing)
            .BindLabel(LabelGroup)
            .SetPlacement(1, 1, 24, 1)
        ));

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ValueGroup, "Value"),
            DemoUI.CreateOptionSection(OptionsGroup, "Options"),
            DemoUI.CreateOptionSection(LabelGroup, "Label")
        );

    protected override IVisualComponent[] CreateExamples()
        => [.. DemoUI.CreateColumns([CreatePlainGroup()], [CreateOrientationGroup()]), CreateTierGridGroup(), CreateItemGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateSizeAndThemeMatrixGroup()])];

    /// <summary>The ordinary case: a name per answer, and the same question with nothing answered yet.</summary>
    /// <remarks>Across rather than down, since a group of short answers is a third of its column wide.</remarks>
    private static ContainerComponent CreatePlainGroup()
    {
        return DemoUI.CreateExample("Single-choice group",
            new SurfaceComponent()
                .SetContent(UILayout.Columns(24,
                    new RadioGroupComponent()
                        .SetTitle("Deploy strategy")
                        .SetOptions(Strategies())
                        .SetValue("rolling"),
                    new RadioGroupComponent()
                        .SetTitle("Nothing chosen yet")
                        .SetOptions(Strategies())
                ))
        );
    }

    /// <summary>
    /// Laid out across instead of down, which suits short answers and never two-line ones.
    /// </summary>
    private static ContainerComponent CreateOrientationGroup()
    {
        // Both from the top: a row centres its children, which would drop the shorter group's title below the taller one's.
        return DemoUI.CreateExample("Vertical & horizontal orientation",
            new SurfaceComponent()
                .SetContent(UILayout.Columns(24, UIAlignment.Start,
                    new RadioGroupComponent()
                        .SetTitle("Vertical — the default")
                        .SetOptions(Plans())
                        .SetValue("standard"),
                    new RadioGroupComponent()
                        .SetTitle("Horizontal")
                        .SetOrientation(UIOrientation.Horizontal)
                        .SetOptions(Plans())
                        .SetValue("standard")
                )),
            note: "Horizontal is for answers of a word or two: a second line under one of them puts the row's baselines out."
        );
    }

    /// <summary>
    /// What an option carries beyond its name, drawn by the default row and then by a template of the author's own.
    /// </summary>
    /// <remarks>The same three options both times, or the difference between the two rows cannot be read.</remarks>
    private static ContainerComponent CreateItemGroup()
    {
        return DemoUI.CreateExample("Rich options & custom item template",
            UILayout.Columns(24,
                DemoUI.CreateLabelled("The default row — glyph, second line and badge", new RadioGroupComponent()
                    .SetTitle("Target environment")
                    .SetIcon(DemoIcons.Navigation)
                    .SetOptions(DemoSamples.Environments())
                    .SetValue("staging")
                ),
                DemoUI.CreateLabelled("A template of your own, over the same options", new RadioGroupComponent()
                    .SetTitle("Target environment")
                    .SetIcon(DemoIcons.Navigation)
                    .SetTemplate(new TextComponent()
                        .BindText()
                        .SetIconSize(UISize.Large)
                        .SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Accent))
                        .SetTitleType(UITextAppearance.Body)
                        .SetDescriptionType(UITextAppearance.Caption)
                        .SetDescriptionColor(UIThemeColor.Muted)
                        .SetBadgePlacement(UITextBadgePlacement.Trailing)
                    )
                    .SetOptions(DemoSamples.Environments())
                    .SetValue("staging")
                )
            ),
            columns: 24,
            note: "The template binds what the item says and decides everything the item does not: the glyph's size, which line is quiet, where the badge sits."
        );
    }

    private static OptionItem[] Strategies()
        => [
            new() { Id = "rolling", Title = "Rolling" },
            new() { Id = "blue-green", Title = "Blue / green" },
            new() { Id = "recreate", Title = "Recreate" }
        ];

    private static OptionItem[] Plans()
        => [
            new() { Id = "starter", Title = "Starter" },
            new() { Id = "standard", Title = "Standard" },
            new() { Id = "pro", Title = "Pro" }
        ];

    private static ContainerComponent CreateTierGridGroup()
        => DemoUI.CreateExample("Multi-column SetItemMinWidth grid & disabled option",
            UILayout.Stack(12,
                new RadioGroupComponent()
                    .SetTitle("Compute tier")
                    .SetOrientation(UIOrientation.Horizontal)
                    .SetItemMinWidth(180)
                    .SetSpacing(12)
                    .SetOptions(
                    [
                        new OptionItem { Id = "starter", Title = "Starter", Description = "2 vCPU · 4 GB", BadgeTitle = "18 €", BadgeVariant = UIBadgeVariant.Surface },
                        new OptionItem { Id = "standard", Title = "Standard", Description = "4 vCPU · 16 GB", BadgeTitle = "64 €", BadgeVariant = UIBadgeVariant.Primary },
                        new OptionItem { Id = "dedicated", Title = "Dedicated", Description = "16 vCPU · 64 GB", BadgeTitle = "240 €", BadgeVariant = UIBadgeVariant.Info },
                        new OptionItem { Id = "gpu", Title = "GPU H100", Description = "Capacity exhausted in eu-west", BadgeTitle = "Full", BadgeVariant = UIBadgeVariant.Warning, Enabled = false }
                    ])
                    .BindValue<ComputeTierRadioGroupContext>(static x => x.Tier, UIBindingScope.Relative)
                    .OnChange(nameof(RadioGroupController.SelectComputeTier)),
                new BadgeComponent()
                    .SetHorizontalAlignment(UIAlignment.Start)
                    .SetVariant(UIBadgeVariant.Primary)
                    .BindTitle<ComputeTierRadioGroupContext>(static x => x.PriceSummary, UIBindingScope.Relative)
            ),
            columns: 24,
            context: nameof(RadioGroupController.TierGroup),
            note: "`SetItemMinWidth(180)` arranges horizontal options into an even responsive grid; `Enabled = false` dims unavailable capacity and skips it in arrow navigation."
        );

    private static ContainerComponent CreateSizeAndThemeMatrixGroup()
        => DemoUI.CreateExample("Size × orientation & dark-theme matrix",
            UILayout.Columns(24,
                UILayout.Stack(14,
                    new RadioGroupComponent().SetSize(UISize.Small).SetOrientation(UIOrientation.Horizontal).SetTitle("Small · Horizontal").SetOptions(Plans()).SetValue("starter"),
                    new RadioGroupComponent().SetSize(UISize.Medium).SetOrientation(UIOrientation.Horizontal).SetTitle("Medium · Horizontal").SetOptions(Plans()).SetValue("standard"),
                    new RadioGroupComponent().SetSize(UISize.Large).SetOrientation(UIOrientation.Horizontal).SetTitle("Large · Horizontal").SetOptions(Plans()).SetValue("pro")
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(new RadioGroupComponent()
                        .SetTitle("Dark theme island")
                        .SetOptions(Strategies())
                        .SetValue("blue-green")
                    )
            ),
            columns: 24
        );
}
