using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Inputs;

/// <summary>A picture over a hidden native picker; <see cref="UIImageInputVariant.Tiles"/> and <see cref="UIImageInputVariant.Shelf"/> draw a shelf of pictures instead.</summary>
/// <remarks><c>Value</c> paints the picture and the upload rides back on its own hidden input, as <c>SelectionId</c> or, on a tile shelf, <c>SelectionIds</c> as a JSON list.</remarks>
public sealed class ImageInputComponentRenderer : TextContentRendererBase
{
    private const string RootClassName = WebClassNames.ImageInput;
    private const string MultipleClassName = WebClassNames.ImageInputMultiple;
    // Read by the stylesheet alone, so a named constant here rather than one in WebAttributes, which holds what the client script reads.
    private const string PlaceholderAttribute = "data-ui-image-placeholder";

    // Every variant's pick is the one [data-ui-file-pick], and the thumbnails-only shelf has none.
    private static readonly WebDomOperation[] ReadOnlyOperations = NativeInputRendererBase.PickReadOnlyOperations([$"[{WebAttributes.FilePick}]"], $".{RootClassName}__native", optional: true);

    // Every image input registers these same lists, so they are built once rather than per instance.
    private static readonly WebDomOperation[] FitOperations = [WebDomOperation.Class(target: $".{RootClassName}__picture", converter: WebDomConverters.ImageFitClass)];
    private static readonly WebDomOperation[] CaptionOperations = [WebDomOperation.Attribute(WebAttributes.ImageCaption, converter: WebDomConverters.NonEmptyText)];
    private static readonly WebDomOperation[] PlaceholderIconOperations =
    [
        .. IconValueRenderer.Operations,
        WebDomOperation.ToggleAttribute(WebAttributes.Icon, target: "root", condition: WebValueCondition.DrawsIcon)
    ];

    private static readonly WebDomOperation[] PlaceholderOperations = [WebDomOperation.Attribute(PlaceholderAttribute, converter: WebDomConverters.NonEmptyText)];

    private static readonly WebDomOperation[] ValueOperations =
    [
        WebDomOperation.Property("value", converter: WebDomConverters.SafeImageSource),
        WebDomOperation.Attribute(WebAttributes.ImageSource, target: "root", converter: WebDomConverters.SafeImageSource)
    ];

    private static readonly WebDomOperation[] SelectionsOperations =
    [
        WebDomOperation.Attribute(WebAttributes.SelectedKeys),
        WebDomOperation.Attribute(WebAttributes.SelectedKeys, target: "root")
    ];

    public static ImageInputComponentRenderer Shared { get; } = new();

    public override string ComponentTypeKey => ImageInputComponent.ComponentTypeKey;

    protected override string ClassName => RootClassName;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        // Render-time only: the variant is how the control is built.
        _ = ResolveRenderValue(context, ImageInputComponent.VariantProperty, out UIImageInputVariant? variant, out _);
        UIImageInputVariant resolvedVariant = variant ?? UIImageInputVariant.Picture;
        var shelf = resolvedVariant is UIImageInputVariant.Tiles or UIImageInputVariant.Shelf;

        RenderCrop(context, root, shelf);

        if (shelf)
        {
            RenderTileShelfComponent(context, root, withPick: resolvedVariant == UIImageInputVariant.Tiles);
            return;
        }

        RenderTooltip(context, root);

        _ = root.Class(WebClassNames.ImageInputVariant(resolvedVariant));

        RenderInputAppearance(context, root);

        // Only the inline row is a single-line field; Picture and Avatar keep the caption on top since it would crowd a drop
        // area or circle with no room for it.
        RenderInputHeader(context, root, titleCanGoInside: resolvedVariant == UIImageInputVariant.Inline);

        NativeInputRendererBase.RenderMaxFileSize(context, root);
        NativeInputRendererBase.RenderDropTargetId(context, root);

        (IHtmlElementBuilder surface, IHtmlElementBuilder picture) = RenderSurface(context, root, resolvedVariant);
        RenderNative(context, root, surface, multiple: false);
        RenderValues(context, root, picture);

        RenderValidationMessage(context, root);
    }

    /// <summary>Renders the tile shelf shared by image and file inputs under their <c>Tiles</c> and <c>Shelf</c> variants.</summary>
    internal void RenderTileShelfComponent(WebRenderContext context, IHtmlElementBuilder root, bool withPick, bool files = false)
    {
        RenderTooltip(context, root);

        _ = root.Class(withPick ? "ui-image-input--picture" : "ui-image-input--shelf");

        if (files)
            _ = root.Class("ui-image-input--files");

        RenderInputAppearance(context, root);
        RenderInputHeader(context, root, titleCanGoInside: false);

        NativeInputRendererBase.RenderMaxFileSize(context, root);
        NativeInputRendererBase.RenderDropTargetId(context, root);

        _ = root.Class(MultipleClassName);
        IHtmlElementBuilder? add = RenderShelf(context, root, withPick, files);
        RenderNative(context, root, add, multiple: true);
        RenderSelections(context, root);

        RenderValidationMessage(context, root);
    }

    /// <summary>The frame the client crops a chosen picture to before it uploads, and the side it writes it at; render-time only.</summary>
    /// <exception cref="InvalidOperationException">A shelf names a crop: it takes its pictures as they are.</exception>
    private static void RenderCrop(WebRenderContext context, IHtmlElementBuilder root, bool shelf)
    {
        _ = ResolveRenderValue(context, ImageInputComponent.CropProperty, out UIImageCrop? crop, out _);

        var frame = crop switch
        {
            UIImageCrop.Square => "square",
            UIImageCrop.Circle => "circle",
            _ => null
        };

        if (frame is null)
            return;

        // One dialog per picture: a crop asked of several at once would open a dialog per file, which no reader wants.
        if (shelf)
            throw new InvalidOperationException("Crop frames a single picture; a tile or shelf image input takes its pictures as they are.");

        _ = root.Attribute(WebAttributes.ImageCrop, frame);

        _ = ResolveRenderValue(context, ImageInputComponent.CropSizeProperty, out int? size, out _);

        if (size > 0)
            _ = root.Attribute(WebAttributes.ImageCropSize, size.Value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The button the viewer presses or drops on: the picture, the glyph shown without one, the text of the inline row, the pencil.</summary>
    private (IHtmlElementBuilder Surface, IHtmlElementBuilder Picture) RenderSurface(WebRenderContext context, IHtmlElementBuilder root, UIImageInputVariant variant)
    {
        IHtmlElementBuilder? surfaceElement = null;
        IHtmlElementBuilder? pictureElement = null;

        _ = root.Element("button", surface =>
        {
            surfaceElement = surface;
            _ = surface.Class($"{ClassName}__surface");
            _ = surface.Attribute("type", "button");
            _ = surface.Attribute(WebAttributes.FilePick);

            BorderStyleRenderer.RenderBorderStyle(context, surface);

            // The row's own caption, as FileInput's row carries its; Picture and Avatar never reach here since RenderInputHeader
            // above kept their caption on the root.
            if (variant == UIImageInputVariant.Inline)
                RenderInputHeaderInside(context, root, surface);

            // Named by the caption as every field is; the control's own word only while the field has no name.
            _ = ResolveRenderValue(context, IInputComponent.ValueProperty, out string? value, out _);
            RenderFieldLabel(context, surface, string.IsNullOrEmpty(value) ? UIStrings.ImageChoose : UIStrings.ImageChange);

            _ = surface.Element("img", picture =>
            {
                pictureElement = picture;
                _ = picture.Class($"{ClassName}__picture");
                _ = picture.Attribute("alt", string.Empty);

                _ = RenderProperty<UIImageFit?>(context, picture, ImageInputComponent.FitProperty, static (target, fit) =>
                {
                    if (fit is UIImageFit resolved)
                        _ = target.Class(WebClassNames.ImageFit(resolved));
                }, FitOperations);
            });

            RenderPlaceholderGlyph(context, root, surface);

            // On the root, where the engine watches attributes: the caption outranks the name read off the address.
            _ = RenderProperty<string?>(context, root, ImageInputComponent.CaptionProperty, static (target, caption) =>
            {
                if (!string.IsNullOrEmpty(caption))
                    _ = target.Attribute(WebAttributes.ImageCaption, caption);
            }, CaptionOperations);

            RenderPlaceholderText(context, surface);

            _ = surface.Element("span", edit =>
            {
                _ = edit.Class($"{ClassName}__edit");
                _ = edit.Attribute("aria-hidden", "true");
            });

            _ = surface.Element("span", pick => pick.Class($"{ClassName}__pick"));
        });

        // The tree is written out only once the whole component is built, so the value writes onto these after their callbacks returned.
        return (surfaceElement!, pictureElement!);
    }

    /// <summary>
    /// The shelf the viewer drops on: the squares the engine keeps and, <paramref name="withPick"/>, the square that opens the picker
    /// and the words while it is empty — the thumbnails-only shelf draws neither, its chooser opened from elsewhere.
    /// </summary>
    private IHtmlElementBuilder? RenderShelf(WebRenderContext context, IHtmlElementBuilder root, bool withPick, bool files)
    {
        IHtmlElementBuilder? addElement = null;

        _ = root.Element("div", surface =>
        {
            _ = surface.Class($"{ClassName}__surface");

            // The squares and the add are one answer to one caption: the shelf is the group the caption names.
            _ = surface.Attribute("role", "group");
            RenderFieldLabel(context, surface);

            BorderStyleRenderer.RenderBorderStyle(context, surface);

            _ = surface.Element("span", tiles => tiles.Class($"{ClassName}__tiles"));

            if (!withPick)
                return;

            _ = surface.Element("button", add =>
            {
                addElement = add;
                _ = add.Class($"{ClassName}__add");
                _ = add.Attribute("type", "button");
                _ = add.Attribute(WebAttributes.FilePick);
                WebWords.Write(context, add, "aria-label", files ? UIStrings.FileChoose : UIStrings.ImageChoose);

                RenderPlaceholderGlyph(context, root, add);
            });

            RenderPlaceholderText(context, surface);
        });

        return addElement;
    }

    /// <summary>The stand-in glyph: the variant's own drawn one until an icon is named; the attribute on the root is what the stylesheet reads.</summary>
    private void RenderPlaceholderGlyph(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder parent)
    {
        _ = parent.Element("span", placeholder =>
        {
            _ = placeholder.Class($"{ClassName}__placeholder");
            _ = placeholder.Class(WebClassNames.Icon);

            _ = RenderProperty<string?>(context, placeholder, ComponentTypeKey, IFilePickerInputComponent.PlaceholderIconProperty, (target, icon) =>
            {
                if (!IconValueRenderer.Draws(icon))
                    return;

                _ = root.Attribute(WebAttributes.Icon);
                IconValueRenderer.RenderIconValue(target, icon);
            }, PlaceholderIconOperations);
        });
    }

    /// <summary>The line of text the inline row and the empty shelf read; the placeholder rides on it as an attribute.</summary>
    private void RenderPlaceholderText(WebRenderContext context, IHtmlElementBuilder parent)
    {
        _ = parent.Element("span", text =>
        {
            _ = text.Class($"{ClassName}__text");

            _ = RenderProperty<string?>(context, text, ComponentTypeKey, IPlaceholderInputComponent.PlaceholderProperty, static (target, placeholder) =>
            {
                if (!string.IsNullOrEmpty(placeholder))
                    _ = target.Attribute(PlaceholderAttribute, placeholder);
            }, PlaceholderOperations);
        });
    }

    /// <summary>The native picker, present but hidden: only a real file input opens the OS dialog.</summary>
    private void RenderNative(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder? pick, bool multiple)
    {
        IHtmlElementBuilder? nativeInput = null;

        NativeInputRendererBase.RenderFilePicker(context, root, $"{ClassName}__native", native =>
        {
            nativeInput = native;

            if (multiple)
                _ = native.Attribute("multiple");
        });

        // The stylesheet cues the pointer by the root's mark.
        NativeInputRendererBase.RenderIsReadOnlyAsPick(context, root, pick is null ? [] : [pick], nativeInput, ReadOnlyOperations, ComponentTypeKey);
    }

    /// <summary>The picture's URL and the upload's handle, each on a hidden input the value engine writes and reads.</summary>
    private void RenderValues(WebRenderContext context, IHtmlElementBuilder root, IHtmlElementBuilder picture)
    {
        NativeInputRendererBase.RenderHiddenValueInput(context, root, $"{ClassName}__value", valueInput =>
        {
            // One registration, two targets: the hidden input holds the URL, the picture shows it.
            _ = RenderProperty<string?>(context, valueInput, IInputComponent.ValueProperty, (target, value) =>
            {
                if (!WebUrlSafety.IsSafeImageSource(value))
                    return;

                _ = target.Attribute("value", value);
                _ = root.Attribute(WebAttributes.ImageSource, value);

                // The picture itself too, or the placeholder glyph stands in for it until the engine copies the source over.
                _ = picture.Attribute("src", value);
            }, ValueOperations);
        });

        // The picture's URL above is the component's value; the handle is a second one beside it.
        NativeInputRendererBase.RenderSelectionInput(context, root, $"{ClassName}__selection", holdsValue: false);
    }

    /// <summary>
    /// The shelf's handles: a JSON list of selected keys, on a hidden input the value engine reads and on the root, where it
    /// removes squares when the controller drops their handles.
    /// </summary>
    private void RenderSelections(WebRenderContext context, IHtmlElementBuilder root)
    {
        _ = ResolveRenderValue(context, IFilePickerInputComponent.SelectionIdsProperty, out IReadOnlyList<string>? _, out CompiledUIBinding? binding);

        _ = root.Element("input", selections =>
        {
            _ = selections.Class($"{ClassName}__selections");
            _ = selections.Attribute("type", "hidden");
            _ = selections.Attribute(WebAttributes.ValueKind, WebValueKinds.SelectedKeys);
            // A shelf's form, as a single picture's hidden value carries it: a submit of the form waits for the squares on their way.
            NativeInputRendererBase.RenderFormId(context, selections);
            NativeInputRendererBase.RenderFieldName(context, selections, "selections");

            _ = RenderProperty<IReadOnlyList<string>?>(context, selections, IFilePickerInputComponent.SelectionIdsProperty, (target, value) =>
            {
                if (value is null)
                    return;

                var json = JsonSerializer.Serialize(value);

                _ = target.Attribute(WebAttributes.SelectedKeys, json);
                _ = root.Attribute(WebAttributes.SelectedKeys, json);
            }, SelectionsOperations);

            if (binding is not null)
                _ = selections.Attribute(WebAttributes.BindValue, binding.Id.Value.ToString(CultureInfo.InvariantCulture));
        });
    }
}
