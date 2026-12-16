using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Contents.Image;
using DemoApp.Views.Base;

namespace DemoApp.Views.Contents.Image;

/// <summary>
/// One picture and every property that can be bound to it; then the jobs a picture is given, and the one decision every one
/// of them turns on.
/// </summary>
/// <remarks>The preview is given a box of its own, since every question an image answers is about a box that is not its shape: a picture is never alone, the box is decided by the layout, and the picture has to answer to it. A picture as a text's mark is the Icon page's.</remarks>
internal sealed class ImageView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ImageGroup = nameof(ImageController.ImageGroup);

    /// <summary>The four the tiles show and the lightbox walks, each with the words under it.</summary>
    private static readonly UILightboxImage[] Gallery =
    [
        new(DemoImages.SunsetRuins, "Sunset over the ruins"),
        new(DemoImages.NightStreet, "A street at night"),
        new(DemoImages.HarbourSky, "The harbour under an open sky"),
        new(DemoImages.MeteorShore, "A meteor over the shore")
    ];

    public static string ViewKey => "demo.contents.image";

    protected override string ComponentRoute => "/contents/image";
    protected override string Header => "demo.contents.image.header";
    protected override string HeaderDescription => "demo.contents.image.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/catalogue", "demo.nav.screens.catalogue");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new ImageComponent()
            .BindStandard()
            .BindSource<ImageController>(static x => x.ImageGroup.Source)
            .BindFit<ImageController>(static x => x.ImageGroup.Fit)
            .BindBorderRadius<ImageController>(static x => x.ImageGroup.BorderRadius)
            .BindAspectRatio<ImageController>(static x => x.ImageGroup.AspectRatio)
            .BindShape<ImageController>(static x => x.ImageGroup.Shape)
            .BindAltText<ImageController>(static x => x.ImageGroup.AltText)
            .BindTooltip<ImageController>(static x => x.ImageGroup.Tooltip)
            .BindTooltipPlacement<ImageController>(static x => x.ImageGroup.TooltipPlacement)
            // The preview's own box, not a row; Width and Height stay the standard rows and work inside it.
            .SetMaxWidth(UILayoutLength.Absolute(320))
            .SetMaxHeight(UILayoutLength.Absolute(180))
            // Not bindable: a source that does not resolve draws the author's own stand-in, tried before the framework's glyph.
            .SetFallbackSource(DemoImages.Logo)
            .SetPlacement(1, 1, 24, 1)
        ));

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ImageGroup, "Image")
        );

    protected override IVisualComponent[] CreateExamples()
        // Two matched rows of two: banner beside the four-tile grid, then avatars beside the client lightbox.
        => DemoUI.CreateColumns([CreateBannerGroup(), CreateAvatarGroup()], [CreateGridGroup(), CreateLightboxGroup()]);

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateFitAndShapeMatrixGroup()])];

    /// <summary>
    /// A banner: a box the layout decided, filled by a picture that was never that shape, so <c>Cover</c>.
    /// </summary>
    private static ContainerComponent CreateBannerGroup()
    {
        return DemoUI.CreateExample("Card hero banner (UIImageFit.Cover)",
            new CardComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .SetPadding(UIThickness.Uniform(0))
                .SetContent(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Vertical)
                    .AddChild(new ImageComponent()
                        .SetSource(DemoImages.SunsetRuins)
                        .SetAltText("Europe North's banner")
                        // The card's own radius, on the two corners the picture actually touches.
                        .SetBorderRadius(UICornerRadius.Top(8))
                        .SetFit(UIImageFit.Cover)
                        .SetHeight(UILayoutLength.Absolute(160))
                        .SetHorizontalAlignment(UIAlignment.Stretch)
                    )
                    .AddChild(new ParagraphComponent()
                        .SetTitle("Europe North — Stockholm")
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetDescription("Opened in 2023. Every plan from Starter to Dedicated is sold here.")
                        .SetDescriptionType(UITextAppearance.Body)
                        .SetDescriptionColor(UIThemeColor.Muted)
                        .SetMargin(UIThickness.Uniform(16))
                    )
                )
        );
    }

    /// <summary>
    /// Four uniform square cells — three distinct aspect ratios plus one missing-image fallback — keeping one level row.
    /// </summary>
    private static ContainerComponent CreateGridGroup()
    {
        return DemoUI.CreateExample("Uniform thumbnail grid & missing-image fallback",
            new ContainerComponent()
                .SetWidth(UILayoutLength.Fill())
                .SetSpacing(12)
                .AddChild(CreateTile(0).SetPlacement(1, 1, 12, 1, md: UIGridPlacement.At(1, 1, 6, 1)))
                .AddChild(CreateTile(1).SetPlacement(13, 1, 12, 1, md: UIGridPlacement.At(7, 1, 6, 1)))
                .AddChild(CreateTile(2).SetPlacement(1, 2, 12, 1, md: UIGridPlacement.At(13, 1, 6, 1)))
                .AddChild(CreateTile(DemoImages.Missing, "A picture that no longer loads").SetPlacement(13, 2, 12, 1, md: UIGridPlacement.At(19, 1, 6, 1))),
            note: "Landscapes and portraits in fluid `UIAspectRatio.Square` grid cells: Cover fills each box and crops what is left over, where Contain would leave every tile bands of its own. A picture that fails keeps its box and shows a picture's glyph on the wash; `SetIconFallback` names another glyph."
        );
    }

    private static ImageComponent CreateTile(int index)
        => CreateTile(Gallery[index].Source, Gallery[index].Caption);

    private static ImageComponent CreateTile(string source, UIPhrase? caption)
        => new ImageComponent()
            .SetSource(source)
            .SetAltText(caption)
            .SetFit(UIImageFit.Cover)
            .SetBorderRadius(UICornerRadius.Uniform(6))
            .SetWidth(UILayoutLength.Fill())
            .SetAspectRatio(UIAspectRatio.Square);

    /// <summary>
    /// A face in a row: small and round, its shape a circle — the box squared and the picture cropped to its middle, not fitted.
    /// </summary>
    private static ContainerComponent CreateAvatarGroup()
    {
        return DemoUI.CreateExample("Circular avatars (UIShape.Circle)",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new StackPanelComponent()
                        .SetOrientation(UIOrientation.Horizontal)
                        .SetSpacing(12)
                        .AddChild(new ImageComponent()
                            .SetSource(DemoImages.Avatar)
                            .SetAltText("Robin Hale")
                            .SetShape(UIShape.Circle)
                            .SetWidth(UILayoutLength.Absolute(40))
                        )
                        .AddChild(new TextComponent()
                            .SetTitle("Robin Hale")
                            .SetDescription("Admin")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .SetVerticalAlignment(UIAlignment.Center)
                        )
                    )
                    // A portrait photograph: the circle takes the middle of it.
                    .AddChild(new StackPanelComponent()
                        .SetOrientation(UIOrientation.Horizontal)
                        .SetSpacing(12)
                        .AddChild(new ImageComponent()
                            .SetSource(DemoImages.NightStreet)
                            .SetAltText("Alex Warren")
                            .SetShape(UIShape.Circle)
                            .SetWidth(UILayoutLength.Absolute(40))
                        )
                        .AddChild(new TextComponent()
                            .SetTitle("Alex Warren")
                            .SetDescription("Admin")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .SetVerticalAlignment(UIAlignment.Center)
                        )
                    )
                    .AddChild(CreateFacelessRow(null, "Jordan Lee", "No picture yet"))
                    .AddChild(CreateFacelessRow(DemoImages.Missing, "Casey Moore", "A picture that no longer loads"))
                ),
            note: "A round picture with no picture — none given, or one that fails — shows the person's glyph on a neutral circle, with no visibility binding in the controller; `SetIconFallback` names another glyph."
        );
    }

    /// <summary>A row whose face is missing: the circle keeps its place and size, the person's glyph standing in it.</summary>
    private static StackPanelComponent CreateFacelessRow(string? source, string name, string description)
        => new StackPanelComponent()
            .SetOrientation(UIOrientation.Horizontal)
            .SetSpacing(12)
            .AddChild(new ImageComponent()
                .SetSource(source)
                .SetAltText(name)
                .SetShape(UIShape.Circle)
                .SetWidth(UILayoutLength.Absolute(40))
            )
            .AddChild(new TextComponent()
                .SetTitle(name)
                .SetDescription(description)
                .SetDescriptionType(UITextAppearance.Caption)
                .SetDescriptionColor(UIThemeColor.Muted)
                .SetVerticalAlignment(UIAlignment.Center)
            );

    /// <summary>
    /// A picture full size over the page at a press, drawn by the page with no round trip: one picture read off the surface that holds
    /// it, or a set walked from the one pressed.
    /// </summary>
    private static ContainerComponent CreateLightboxGroup()
    {
        return DemoUI.CreateExample("Client lightbox (OnClickShowImage & ShowImageEffect)",
            UILayout.Stack(16)
                .AddChild(DemoUI.CreateLabelled("One picture: the image's own", new ImageComponent()
                    .SetSource(DemoImages.SunsetRuins)
                    .SetAltText("Europe North's banner")
                    .SetFit(UIImageFit.Cover)
                    .SetBorderRadius(UICornerRadius.Uniform(8))
                    .SetWidth(UILayoutLength.Absolute(260))
                    .SetHeight(UILayoutLength.Absolute(120))
                    .OnClickShowImage()
                    )
                )
                .AddChild(DemoUI.CreateLabelled("A set, from the one pressed", new StackPanelComponent()
                    .SetOrientation(UIOrientation.Horizontal)
                    .SetWrap(true)
                    .SetSpacing(8)
                    .AddChild(CreateThumbnail(0))
                    .AddChild(CreateThumbnail(1))
                    .AddChild(CreateThumbnail(2))
                    .AddChild(CreateThumbnail(3))
                    )
                ),
            note: "OnClickShowImage() makes an image (or a surface holding one) pressable and shows it full size; ShowImageEffect with a set and an index shows the set from that one, walked by the arrows at the picture's foot, ← and → or a swipe. A press beside the picture or Escape closes it. In a list, OnClickShowImage(amongRows: true) walks the pictures of the rows drawn — the Chat screen's photos."
        );
    }

    /// <summary>
    /// A thumbnail: a pressable image — a Tab stop Enter and Space press — so the keyboard opens it as the pointer does.
    /// </summary>
    private static ImageComponent CreateThumbnail(int index)
        => new ImageComponent()
            .SetSource(Gallery[index].Source)
            .SetAltText(Gallery[index].Caption)
            .SetFit(UIImageFit.Cover)
            .SetBorderRadius(UICornerRadius.Uniform(6))
            .SetWidth(UILayoutLength.Absolute(68))
            .SetHeight(UILayoutLength.Absolute(68))
            .InteractOn(EventNames.Click, new ShowImageEffect(Gallery, index));

    private static ContainerComponent CreateFitAndShapeMatrixGroup()
        => DemoUI.CreateExample("UIImageFit × CornerRadius × Circle & Dark-theme gallery matrix",
            UILayout.Stack(16,
                UILayout.Columns(16,
                    DemoUI.CreateLabelled("Cover · radius 0 px", CreateMatrixImage(UIImageFit.Cover, 0)),
                    DemoUI.CreateLabelled("Contain · radius 12 px", CreateMatrixImage(UIImageFit.Contain, 12)),
                    DemoUI.CreateLabelled("Fill · radius 20 px", CreateMatrixImage(UIImageFit.Fill, 20)),
                    DemoUI.CreateLabelled("UIShape.Circle · 96 px",
                        new ImageComponent()
                            .SetSource(DemoImages.HarbourSky)
                            .SetAltText("Circular harbour preview")
                            .SetShape(UIShape.Circle)
                            .SetWidth(UILayoutLength.Absolute(96))
                    )
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Row(12,
                        new ImageComponent()
                            .SetSource(DemoImages.NightStreet)
                            .SetAltText("Night street on dark")
                            .SetFit(UIImageFit.Cover)
                            .SetBorderRadius(UICornerRadius.Uniform(8))
                            .SetWidth(UILayoutLength.Absolute(180))
                            .SetHeight(UILayoutLength.Absolute(104))
                            .OnClickShowImage(),
                        new ImageComponent()
                            .SetSource(DemoImages.MeteorShore)
                            .SetAltText("Meteor shore on dark")
                            .SetFit(UIImageFit.Cover)
                            .SetBorderRadius(UICornerRadius.Uniform(8))
                            .SetWidth(UILayoutLength.Absolute(180))
                            .SetHeight(UILayoutLength.Absolute(104))
                            .OnClickShowImage()
                    ).SetWrap(true))
            ),
            columns: 24
        );

    private static ImageComponent CreateMatrixImage(UIImageFit fit, double radius)
        => new ImageComponent()
            .SetSource(DemoImages.SunsetRuins)
            .SetAltText($"Sunset fit {fit}")
            .SetFit(fit)
            .SetBorderRadius(UICornerRadius.Uniform(radius))
            .SetWidth(UILayoutLength.Fill())
            .SetHeight(UILayoutLength.Absolute(104));
}
