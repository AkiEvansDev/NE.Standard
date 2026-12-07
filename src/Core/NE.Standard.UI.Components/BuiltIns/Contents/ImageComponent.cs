using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Components.BuiltIns.Contents;

/// <summary>
/// A visual component that renders a bitmap image from a source URL, optionally pressable as a whole or linking to an address.
/// </summary>
[UIComponentPropertyDefault(nameof(IVisualComponent.HorizontalAlignment), nameof(DefaultAlignment))]
[UIComponentPropertyDefault(nameof(IVisualComponent.VerticalAlignment), nameof(DefaultAlignment))]
[UIComponentPropertyBlock(typeof(ITooltipComponent))]
[UIComponentPropertyBlock(typeof(IClickableComponent))]
[UIComponentPropertyBlock(typeof(ILinkableComponent))]
[UIComponentPropertyBlock(typeof(IAccessibleNameComponent))]
public abstract partial class ImageComponent<T>(string? id = null) : VisualComponentBase<T>(id), ITooltipComponent, IClickableComponent, ILinkableComponent, IAccessibleNameComponent
    where T : ImageComponent<T>, IUIComponentDefinition
{
    private static readonly UIResponsive<UIAlignment> DefaultAlignment = UIAlignment.Center;

    /// <summary>
    /// Gets or sets the picture's source — a URL or a data URI.
    /// </summary>
    [Translatable]
    [UIComponentProperty(DefaultValue = null)]
    public string? Source { get; set; }

    /// <summary>
    /// Gets or sets the source URL used when <see cref="Source"/> fails to load.
    /// </summary>
    [UIComponentProperty(IsBindable = false, DefaultValue = null)]
    public string? FallbackSource { get; set; }

    /// <summary>
    /// Gets or sets the glyph the picture shows over its box while it has none — no <see cref="Source"/>, or one that fails, and
    /// <see cref="FallbackSource"/> too; unset, <c>UIGlyphs.Person</c> on a round one (<see cref="Shape"/> Circle) and
    /// <c>UIGlyphs.Image</c> on any other.
    /// </summary>
    [UIComponentProperty(IsBindable = false, DefaultValue = null)]
    public string? IconFallback { get; set; }

    /// <summary>
    /// Gets or sets the alternate text describing the image.
    /// </summary>
    [Translatable]
    [UIComponentProperty(DefaultValue = null)]
    public UIPhrase? AltText { get; set; }

    /// <summary>
    /// Gets or sets how the image content is fit within its bounds.
    /// </summary>
    [UIComponentProperty(DefaultValue = null)]
    public UIImageFit? Fit { get; set; }

    /// <summary>
    /// Gets or sets the picture's corner rounding, optionally overridden per breakpoint — the same corners a bordered component's
    /// <c>BorderRadius</c> sets; unset, square.
    /// </summary>
    /// <remarks>Only the corners: a picture draws no border, so it takes no border colour or thickness.</remarks>
    [UIComponentProperty(DefaultValue = null)]
    public UIResponsive<UICornerRadius>? BorderRadius { get; set; }

    /// <summary>
    /// Gets or sets the box's width-to-height proportion, optionally overridden per breakpoint; <see cref="UIShape.Circle"/> outranks it.
    /// </summary>
    [UIComponentProperty(DefaultValue = null)]
    public UIResponsive<UIAspectRatio>? AspectRatio { get; set; }

    /// <summary>
    /// Gets or sets the image's shape — <see cref="UIShape.Circle"/> for a person's avatar: a square box, cropped to its middle
    /// unless <see cref="Fit"/> says otherwise; a circle outranks <see cref="BorderRadius"/>.
    /// </summary>
    [UIComponentProperty(DefaultValue = null)]
    public UIShape? Shape { get; set; }

    /// <summary>
    /// Gets or sets whether the browser defers loading the image until it approaches the viewport; <see langword="false"/> loads it eagerly.
    /// </summary>
    [UIComponentProperty(DefaultValue = true)]
    public bool? Lazy { get; set; }

    /// <summary>
    /// Registers a command to invoke when the image is pressed; the image is pressable unless its author set or bound <c>Clickable</c>.
    /// </summary>
    public T OnClick(string command)
        => On(EventNames.Click, command);

    /// <summary>
    /// Registers a command with bound arguments to invoke when the image is pressed.
    /// </summary>
    public T OnClick(string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        => On(EventNames.Click, command, arguments);

    /// <summary>
    /// Registers a command with literal arguments to invoke when the image is pressed.
    /// </summary>
    public T OnClickLiteral(string command, params KeyValuePair<string, object?>[] arguments)
        => OnLiteral(EventNames.Click, command, arguments);

    /// <summary>
    /// Runs the command on press with the key of the item the image is drawn for — a row's avatar or thumbnail.
    /// </summary>
    public T OnClickWithItemKey(string command, string argumentName = "id")
        => OnClick(command, UIAction.ArgCurrentItemKey(argumentName));

    /// <summary>
    /// Shows the image full size on a press, on the page alone (<see cref="ShowImageEffect"/>); <paramref name="amongRows"/> shows it
    /// among the pictures of the image's other drawn rows.
    /// </summary>
    public T OnClickShowImage(bool amongRows = false)
        => InteractOn(EventNames.Click, amongRows ? ShowImageEffect.AmongRows(Id) : ShowImageEffect.Of(Id));
}

/// <summary>
/// A visual component that renders a bitmap image from a source URL.
/// </summary>
public sealed class ImageComponent(string? id = null) : ImageComponent<ImageComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.image";
}
