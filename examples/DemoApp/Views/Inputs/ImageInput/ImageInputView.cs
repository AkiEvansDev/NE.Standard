using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Inputs.ImageInput;
using DemoApp.Views.Base;

namespace DemoApp.Views.Inputs.ImageInput;

/// <summary>
/// The three variants side by side, every one bound to the same rows; then each variant in the place it is made for, and a shelf of
/// several.
/// </summary>
/// <remarks>Choosing a file on any pane runs the controller's command, which reads the upload back and shows it on all three. The chat
/// screen's composer carries a shelf that takes any file.</remarks>
internal sealed class ImageInputView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ValueGroup = nameof(ImageInputController.ValueGroup);
    private const string ImageGroup = nameof(ImageInputController.ImageGroup);
    private const string LabelGroup = nameof(ImageInputController.LabelGroup);
    private const string BorderGroup = nameof(ImageInputController.BorderGroup);

    public static string ViewKey => "demo.inputs.image-input";

    protected override string ComponentRoute => "/inputs/image-input";
    protected override string Header => "demo.inputs.image-input.header";
    protected override string HeaderDescription => "demo.inputs.image-input.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/settings", "demo.nav.screens.settings");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(360,
            ("Avatar", frame => frame.AddChild(Bind(new ImageInputComponent().SetVariant(UIImageInputVariant.Avatar)))),
            ("Picture", frame => frame.AddChild(Bind(new ImageInputComponent().SetVariant(UIImageInputVariant.Picture)))),
            ("Inline", frame => frame.AddChild(Bind(new ImageInputComponent().SetVariant(UIImageInputVariant.Inline))))
        );

    /// <summary>The same rows on every pane: <c>Variant</c> is authoring-only, so each variant is its own instance.</summary>
    private static ImageInputComponent Bind(ImageInputComponent input)
        => input
            .BindStandard()
            .BindValue<ImageInputController>(static x => x.ValueGroup.Value)
            .BindSelectionId<ImageInputController>(static x => x.ValueGroup.SelectionId)
            .BindIsReadOnly<ImageInputController>(static x => x.ValueGroup.IsReadOnly)
            .OnChange(nameof(ImageInputController.TakePictureAsync))
            .SetMaxFileSize(DemoImages.MaxInlinePictureBytes)
            .BindAccept<ImageInputController>(static x => x.ImageGroup.Accept)
            .BindPlaceholderIcon<ImageInputController>(static x => x.ImageGroup.PlaceholderIcon)
            .BindPlaceholder<ImageInputController>(static x => x.ImageGroup.Placeholder)
            .BindFit<ImageInputController>(static x => x.ImageGroup.Fit)
            .BindAppearance<ImageInputController>(static x => x.ImageGroup.Appearance)
            .BindSize<ImageInputController>(static x => x.ImageGroup.Size)
            .BindLabel(LabelGroup)
            .BindBorder(BorderGroup)
            .SetPlacement(1, 1, 24, 1);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ValueGroup, "Value", "Value is the picture the controller shows; SelectionId is the handle the client writes once a chosen file is uploaded."),
            DemoUI.CreateOptionSection(ImageGroup, "Image", "Appearance dresses the inline row as it does a file input's; the picture and the avatar keep one look, whatever it says."),
            DemoUI.CreateOptionSection(LabelGroup, "Label"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        // Cover across the top, then two balanced pairs (Avatar | Inline, Removable | Shelf), closed by the full-width crop studio.
        => [CreateCoverGroup(), .. DemoUI.CreateColumns([CreateProfileGroup(), CreateRemovableGroup()], [CreateInlineGroup(), CreateShelfGroup()]), CreateCropGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateFitMatrixGroup()])];

    /// <summary>
    /// A cover picture over the width of its column: a drop area while empty, the picture itself once it has one.
    /// </summary>
    private static ContainerComponent CreateCoverGroup()
    {
        return DemoUI.CreateExample("Cover dropzone (filled & empty)",
            UILayout.Columns(24,
                new ImageInputComponent()
                    .SetTitle("Chosen")
                    .SetHeight(UILayoutLength.Absolute(180))
                    .SetValue(DemoImages.HarbourSky)
                    .SetFit(UIImageFit.Cover),
                new ImageInputComponent()
                    .SetTitle("Nothing chosen yet")
                    .SetHeight(UILayoutLength.Absolute(180))
                    .SetPlaceholder("Drop a picture here")
                    .SetBadgeTitle("optional")
                    .SetBadgeVariant(UIBadgeVariant.Info)
            ),
            columns: 24,
            note: "The same control either way: empty it is the drop area, filled it is the picture — nothing appears or disappears when a file is chosen."
        );
    }

    /// <summary>
    /// An avatar beside the name it belongs to: the picture is the whole control, the pencil appears over it.
    /// </summary>
    private static ContainerComponent CreateProfileGroup()
    {
        return DemoUI.CreateExample("Avatar variant",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(16)
                    .AddChild(UILayout.Row(16)
                        .AddChild(new ImageInputComponent()
                            .SetVariant(UIImageInputVariant.Avatar)
                            .SetTooltip("Change the photo")
                            .SetValue(DemoImages.Avatar)
                        )
                        .AddChild(UILayout.Stack(2)
                            .SetVerticalAlignment(UIAlignment.Center)
                            .AddChild(new ParagraphComponent()
                                .SetDescription("Sam Ortega")
                                .SetDescriptionType(UITextAppearance.Subtitle)
                                .SetDescriptionColor(UIThemeColor.FromStyle(UIColorStyle.OnSurface))
                            )
                            .AddChild(new ParagraphComponent()
                                .SetDescription("Owner")
                                .SetDescriptionType(UITextAppearance.Caption)
                                .SetDescriptionColor(UIThemeColor.Muted)
                            )
                        )
                    )
                    .AddChild(UIText.Label("The rest of the team, the same control at the same size").SetTitleWrap(true))
                    .AddChild(UILayout.Row(16)
                        .AddChild(new ImageInputComponent()
                            .SetVariant(UIImageInputVariant.Avatar)
                            .SetTooltip("Change the photo")
                        )
                        .AddChild(UILayout.Stack(2)
                            .SetVerticalAlignment(UIAlignment.Center)
                            .AddChild(new ParagraphComponent()
                                .SetDescription("Robin Hale")
                                .SetDescriptionType(UITextAppearance.Subtitle)
                            )
                            .AddChild(new ParagraphComponent()
                                .SetDescription("Admin · no photo yet")
                                .SetDescriptionType(UITextAppearance.Caption)
                                .SetDescriptionColor(UIThemeColor.Muted)
                            )
                        )
                    )
                ),
            note: "Avatar is the variant for a picture replaced where it is read: no drop area, no filename — the pencil appears over the photo itself."
        );
    }

    /// <summary>
    /// The row variant, for a form where a picture is one field among others — an invoice's settings, outlined throughout.
    /// </summary>
    private static ContainerComponent CreateInlineGroup()
    {
        return DemoUI.CreateExample("Inline field variant",
            UILayout.Stack(16)
                .AddChild(new TextInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("Customer")
                    .SetValue("Saltmarsh Media")
                )
                .AddChild(new ImageInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetVariant(UIImageInputVariant.Inline)
                    .SetTitle("Logo on invoices")
                    .SetPlaceholder("PNG or JPEG, two megabytes at most")
                    .SetAccept("image/png,image/jpeg")
                    // Refused in the browser before the upload; the endpoint's own limit still holds behind it.
                    .SetMaxFileSize(2 * 1024 * 1024)
                )
                .AddChild(new ImageInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetVariant(UIImageInputVariant.Inline)
                    .SetTitle("Already chosen")
                    .SetValue(DemoImages.NightStreet)
                    .SetPlaceholder("The thumbnail is the value")
                )
        );
    }

    /// <summary>
    /// A picture framed before it is sent: a profile photo under a circle, an album cover under a square — the crop dialog opens on
    /// the picture chosen, and the square under the frame is what uploads.
    /// </summary>
    private static ContainerComponent CreateCropGroup()
    {
        return DemoUI.CreateExample("Interactive crop dialog (Circle & Square)",
            UILayout.Row(32)
                .AddChild(UILayout.Row(16)
                    .AddChild(new ImageInputComponent()
                        .SetVariant(UIImageInputVariant.Avatar)
                        .SetCrop(UIImageCrop.Circle)
                        // An avatar is never drawn larger than this; a quarter of the default keeps the upload small.
                        .SetCropSize(256)
                        .SetTooltip("Change the photo")
                        .SetValue(DemoImages.Avatar)
                    )
                    .AddChild(UILayout.Stack(2)
                        .SetVerticalAlignment(UIAlignment.Center)
                        .AddChild(new ParagraphComponent()
                            .SetDescription("Sam Ortega")
                            .SetDescriptionType(UITextAppearance.Subtitle)
                            .SetDescriptionColor(UIThemeColor.FromStyle(UIColorStyle.OnSurface))
                        )
                        .AddChild(new ParagraphComponent()
                            .SetDescription("Circle, 256 px")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                        )
                    )
                )
                .AddChild(new ImageInputComponent()
                    .SetTitle("Album cover")
                    .SetCrop(UIImageCrop.Square)
                    .SetWidth(UILayoutLength.Absolute(200))
                    .SetHeight(UILayoutLength.Absolute(200))
                    .SetPlaceholder("Drop a picture here")
                    .SetValue(DemoImages.SunsetRuins)
                ),
            columns: 24,
            note: "SetCrop opens a dialog on the chosen picture — drag, wheel, pinch or the slider to frame it — and uploads the square under the frame; Cancel keeps the picture as it was. The circle is a frame for an avatar: the file sent is still square."
        );
    }

    /// <summary>
    /// Several pictures at once: a square per file chosen, each with a cross under the pointer, and a square that picks more. The
    /// handles arrive on <c>SelectionIds</c>, one upload per picture, in the order they were chosen.
    /// </summary>
    private static ContainerComponent CreateShelfGroup()
    {
        return DemoUI.CreateExample("Multi-image tile shelf",
            new ImageInputComponent()
                .SetVariant(UIImageInputVariant.Tiles)
                .SetTitle("Incident screenshots")
                .SetPlaceholder("Drop screenshots here, or pick them"),
            note: "UIImageInputVariant.Tiles draws a multi-picture shelf (Shelf hides the add tile while empty); bind SelectionIds to read the pictures back, and clear it to empty the shelf."
        );
    }

    private static ContainerComponent CreateRemovableGroup()
        => DemoUI.CreateExample("Server clear & restore photo",
            new SurfaceComponent()
                .SetContent(UILayout.Row(16)
                    .AddChild(new ImageInputComponent()
                        .SetVariant(UIImageInputVariant.Avatar)
                        .SetTooltip("Change profile photo")
                        .BindValue<RemovableAvatarGroupContext>(static x => x.Photo, UIBindingScope.Relative)
                        .BindSelectionId<RemovableAvatarGroupContext>(static x => x.SelectionId, UIBindingScope.Relative)
                    )
                    .AddChild(UILayout.Row(8)
                        .SetVerticalAlignment(UIAlignment.Center)
                        .AddChild(UIButtons.Outline("Remove photo").SetSize(UISize.Small).OnClick(nameof(ImageInputController.ClearRemovableAvatar)))
                        .AddChild(UIButtons.Ghost("Restore").SetSize(UISize.Small).OnClick(nameof(ImageInputController.RestoreRemovableAvatar)))
                    )
                ),
            context: nameof(ImageInputController.RemovableGroup),
            note: "Clearing `Value` and `SelectionId` on the controller returns the avatar to its placeholder glyph immediately."
        );

    private static ContainerComponent CreateFitMatrixGroup()
        => DemoUI.CreateExample("UIImageFit comparison & Inline appearance matrix",
            UILayout.Stack(20,
                UILayout.Row(16)
                    .AddChild(CreateFitSample("Cover (fills & crops)", UIImageFit.Cover))
                    .AddChild(CreateFitSample("Contain (letterboxed)", UIImageFit.Contain))
                    .AddChild(CreateFitSample("Fill (stretches)", UIImageFit.Fill))
                    .AddChild(CreateFitSample("None (natural)", UIImageFit.None)),
                UILayout.Columns(24,
                    new ImageInputComponent().SetVariant(UIImageInputVariant.Inline).SetAppearance(UIInputAppearance.Filled).SetTitle("Inline · Filled").SetValue(DemoImages.HarbourSky),
                    new ImageInputComponent().SetVariant(UIImageInputVariant.Inline).SetAppearance(UIInputAppearance.Outline).SetTitle("Inline · Outline").SetValue(DemoImages.NightStreet)
                )
            ),
            columns: 24
        );

    private static ImageInputComponent CreateFitSample(string title, UIImageFit fit)
        => new ImageInputComponent()
            .SetTitle(title)
            .SetFit(fit)
            .SetWidth(UILayoutLength.Absolute(200))
            .SetHeight(UILayoutLength.Absolute(120))
            .SetValue(DemoImages.HarbourSky);
}
