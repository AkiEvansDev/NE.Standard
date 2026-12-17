using System.Collections.Generic;
using DemoApp.Controllers.Mechanisms;
using DemoApp.Views.Base;

namespace DemoApp.Views.Mechanisms;

/// <summary>
/// The language switcher, and every kind of word a switch writes again where it stands: a key and content, which no switch touches, a
/// key a command set, a phrase with a count and one with a name, phrases in options and in a field, the framework's own words, a
/// rule's message, rows built after the page loaded and a moment inside a sentence — one to a section.
/// </summary>
/// <remarks>The demo carries whole zh-Hans and Russian tables of its own (<see cref="DemoTranslations"/>); the framework ships English only.</remarks>
internal sealed class WordsView : DemoMechanismView, IUIViewDefinition
{
    private const string Words = "demo.language.";

    public static string ViewKey => "demo.mechanisms.words";

    protected override string ComponentRoute => "/mechanisms/words";
    protected override string Header => "demo.mechanisms.words.header";
    protected override string HeaderDescription => "demo.mechanisms.words.description";

    // Organised into two query-synced tabs: core keys, plurals, sizes and moments first, then components, validation rules and dynamic rows.
    protected override void DrawContent(WrapPanelComponent container)
    {
        TabsComponent tabs = new TabsComponent()
            .SetAddressKey("tab")
            .SetPlacement(1, 1, 24, 1)
            .AddTab("phrases", Words + "tab.phrases", DemoUI.CreateTabPanel(
            [
                .. DemoUI.CreateColumns(
                    [CreateSwitcherGroup(), CreateCommandKeyGroup(), CreateNameGroup(), CreateCommandGroup()],
                    [CreateContentGroup(), CreateCountGroup(), CreateSizeGroup()]
                ),
                CreateMomentGroup()
            ]))
            .AddTab("controls", Words + "tab.controls", DemoUI.CreateTabPanel(
            [
                CreateChromeGroup(),
                DemoUI.CreateHalf(CreateFieldWordsGroup(), CreateRulesGroup()),
                CreatePhraseGroup(),
                CreateRowsGroup()
            ]));

        _ = container.AddChild(tabs);
    }

    private static ContainerComponent CreateSwitcherGroup()
        => DemoUI.CreateExample(Words + "group.switcher",
            new SurfaceComponent()
                .SetContent(new LanguageSwitcherComponent()
                    .SetButtonVariant(UIButtonVariant.Outline)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Region))
                    .SetDisplay(UILanguageDisplay.Name)
                    .SetHorizontalAlignment(UIAlignment.Start)
                ),
            note: Words + "note.switcher"
        );

    /// <summary>A string with the demo's prefix is a key; marked content, it is shown as written. Without the prefix it is content everywhere.</summary>
    private static ContainerComponent CreateContentGroup()
        => DemoUI.CreateExample(Words + "group.content",
            new SurfaceComponent()
                .SetContent(UILayout.Row(24)
                    .AddChild(new TextComponent().SetTitle("demo.language.cards").AsSubtitle())
                    .AddChild(new TextComponent().SetTitle("demo.language.cards").AsSubtitle().AsContent(ITextBaseComponent.TitleProperty))
                ),
            note: Words + "note.content"
        );

    private static ContainerComponent CreateCommandKeyGroup()
        => DemoUI.CreateExample(Words + "group.command-key",
            new SurfaceComponent()
                .SetContent(UILayout.Row(8)
                    .AddChild(new BadgeComponent()
                        .SetVerticalAlignment(UIAlignment.Center)
                        .BindTitle<WordsController>(static x => x.Label)
                    )
                    .AddChild(new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetTitle("demo.language.cards").OnClick(nameof(WordsController.ShowCards)))
                    .AddChild(new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetTitle("demo.language.decks").OnClick(nameof(WordsController.ShowDecks)))
                ),
            note: Words + "note.command-key",
            controller: [DemoCode.Of<WordsController>(nameof(WordsController.Label), nameof(WordsController.ShowCards), nameof(WordsController.ShowDecks))]
        );

    private static ContainerComponent CreateCountGroup()
        => DemoUI.CreateExample(Words + "group.count",
            new SurfaceComponent()
                .SetContent(UILayout.Row(8)
                    .AddChild(new TextComponent()
                        .SetVerticalAlignment(UIAlignment.Center)
                        .AsSubtitle()
                        .BindTitle<WordsController>(static x => x.Files)
                    )
                    .AddChild(new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Remove).SetTooltip("demo.language.remove-file").OnClick(nameof(WordsController.RemoveFile)))
                    .AddChild(new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Add).SetTooltip("demo.language.add-file").OnClick(nameof(WordsController.AddFile)))
                ),
            note: Words + "note.count",
            controller: [DemoCode.Of<WordsController>("_files", nameof(WordsController.Files), nameof(WordsController.AddFile), nameof(WordsController.RemoveFile), "FilesPhrase")]
        );

    private static ContainerComponent CreateNameGroup()
        => DemoUI.CreateExample(Words + "group.name",
            new SurfaceComponent()
                .SetContent(new TextComponent().AsSubtitle().BindTitle<WordsController>(static x => x.Greeting)),
            note: Words + "note.name",
            controller: [DemoCode.Of<WordsController>(nameof(WordsController.Greeting), "OnAttachedAsync", "GreetingFor", "OnLanguageChangedAsync")]
        );

    private static ContainerComponent CreatePhraseGroup()
        => DemoUI.CreateExample(Words + "group.phrases",
            UILayout.Stack(12)
                .AddChild(new TextComponent()
                    .SetTitle(UIPhrase.Of("demo.choices.select.regions.heading", ("count", 4)))
                    .SetTitleType(UITextAppearance.Subtitle)
                )
                .AddChild(new SelectComponent()
                    .SetTitle(UIPhrase.Of("demo.choices.select.regions.title"))
                    .SetOptions(
                    [
                        new OptionItem { Id = "eu-west", Title = UIPhrase.Of("demo.choices.select.regions.servers", ("region", "Amsterdam"), ("count", 1)) },
                        new OptionItem { Id = "eu-central", Title = UIPhrase.Of("demo.choices.select.regions.servers", ("region", "Frankfurt"), ("count", 3)) },
                        new OptionItem { Id = "us-east", Title = UIPhrase.Of("demo.choices.select.regions.servers", ("region", "Ashburn"), ("count", 5)) },
                        new OptionItem { Id = "ap-south", Title = UIPhrase.Of("demo.choices.select.regions.servers", ("region", "Singapore"), ("count", 22)) }
                    ])
                    .SetValue("eu-central")
                ),
            note: Words + "note.phrases"
        );

    private static ContainerComponent CreateFieldWordsGroup()
        => DemoUI.CreateExample(Words + "group.field",
            new TextInputComponent()
                .SetTitle(UIPhrase.Of("demo.inputs.text-input.name.title"))
                .SetPlaceholder(UIPhrase.Of("demo.inputs.text-input.name.placeholder"))
                .SetHelp(UIPhrase.Of("demo.inputs.text-input.name.help", ("max", 32)))
                .SetMaxLength(32),
            note: Words + "note.field"
        );

    private static ContainerComponent CreateChromeGroup()
        => DemoUI.CreateExample(Words + "group.chrome",
            UILayout.Stack(12)
                .AddChild(new TextInputComponent().SetShowClearButton().SetPlaceholder("demo.language.placeholder"))
                .AddChild(new SelectComponent()
                    .SetShowClearButton()
                    .SetOptions(
                    [
                        new OptionItem { Id = "fire", Title = "demo.language.school.fire" },
                        new OptionItem { Id = "frost", Title = "demo.language.school.frost" }
                    ])
                )
                .AddChild(new MultiSelectComponent()
                    .SetValue(["arcane"])
                    .SetOptions(
                    [
                        new OptionItem { Id = "fire", Title = "demo.language.school.fire" },
                        new OptionItem { Id = "arcane", Title = "demo.language.school.arcane" }
                    ])
                )
                .AddChild(new ColorInputComponent()),
            note: Words + "note.chrome"
        );

    private static ContainerComponent CreateRulesGroup()
        => DemoUI.CreateExample(Words + "group.rules",
            new TextInputComponent()
                .SetTitle("demo.language.name")
                .Required("demo.language.name-required")
                .Regex("^.{0,12}$", UIPhrase.Of("demo.language.name-max", ("max", 12))),
            note: Words + "note.rules"
        );

    /// <summary>Every row's select shares its options from the root: a row added later is drawn with them, and its words switch with the rest.</summary>
    private static ContainerComponent CreateRowsGroup()
        => DemoUI.CreateExample(Words + "group.rows",
            UILayout.Stack(12)
                .AddChild(new ItemsViewComponent()
                    .BindItems<WordsController>(static x => x.Effects)
                    .SetSpacing(8)
                    .SetTemplate(UILayout.Columns(8,
                        new TextComponent()
                            .BindTitle<TextItem>(static x => x.Title, UIBindingScope.Relative)
                            .SetVerticalAlignment(UIAlignment.Center),
                        new SelectComponent()
                            .BindOptions<WordsController>(static x => x.Schools, UIBindingScope.Root)
                            .BindValue<LanguageEffectItem>(static x => x.School, UIBindingScope.Relative)
                    ))
                )
                .AddChild(UILayout.Row(8)
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetIcon(DemoIcons.Add)
                        .SetTitle("demo.language.add-effect")
                        .OnClick(nameof(WordsController.AddEffect))
                    )
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetIcon(DemoIcons.Add)
                        .SetTitle("demo.language.add-school")
                        .OnClick(nameof(WordsController.AddSchool))
                    )
                ),
            note: Words + "note.rows",
            controller: [DemoCode.Of<LanguageEffectItem>(), DemoCode.Of<WordsController>("_rows", nameof(WordsController.Effects), nameof(WordsController.Schools), nameof(WordsController.AddEffect), nameof(WordsController.AddSchool))]
        );

    private static ContainerComponent CreateMomentGroup()
        => DemoUI.CreateExample(Words + "group.moment",
            UILayout.Columns(16,
                new ActionComponent()
                    .SetIcon(DemoIcons.Mail)
                    .SetTitle("Release notes for 1.4")
                    .BindDescription<MomentWordsGroupContext>(static x => x.Sent, UIBindingScope.Relative),
                new ActionComponent()
                    .SetIcon(DemoIcons.Clock)
                    .SetTitle("Maintenance window")
                    .BindDescription<MomentWordsGroupContext>(static x => x.Starts, UIBindingScope.Relative)
            ),
            note: Words + "note.moment",
            columns: 24,
            context: nameof(WordsController.MomentGroup),
            initControls: controls => DemoUI.InitControls(controls, new Dictionary<string, string>
            {
                [Words + "back-up"] = nameof(WordsController.BackUpNow)
            }),
            controller: [DemoCode.Of<MomentWordsGroupContext>(), DemoCode.Of<WordsController>(nameof(WordsController.MomentGroup), nameof(WordsController.BackUpNow))]
        );

    private static ContainerComponent CreateCommandGroup()
        => DemoUI.CreateExample(Words + "group.command",
            new SurfaceComponent()
                .SetContent(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Outline)
                    .SetHorizontalAlignment(UIAlignment.Start)
                    .SetTitle("demo.language.switch-from-command")
                    .OnClick(nameof(WordsController.SwitchFromCommandAsync))
                ),
            note: Words + "note.command",
            controller: [DemoCode.Of<WordsController>(nameof(WordsController.SwitchFromCommandAsync))]
        );

    private static ContainerComponent CreateSizeGroup()
        => DemoUI.CreateExample(Words + "group.size",
            new SurfaceComponent()
                .SetContent(UILayout.Row(12)
                    .AddChild(new TextComponent()
                        .SetVerticalAlignment(UIAlignment.Center)
                        .AsSubtitle()
                        .BindTitle<WordsController>(static x => x.ArchiveLine)
                    )
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Refresh))
                        .SetTitle(Words + "cycle-size")
                        .OnClick(nameof(WordsController.CycleArchiveSize))
                    )
                ),
            note: Words + "note.size",
            controller: [DemoCode.Of<WordsController>("SampleByteSizes", nameof(WordsController.ArchiveLine), nameof(WordsController.CycleArchiveSize), "ArchivePhrase")]
        );
}
