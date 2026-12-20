using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Inputs;

public sealed class TextInputComponentRenderer : TextContentRendererBase
{
    // Every field registers these same lists, so they are built once rather than per field.
    private static readonly WebDomOperation[] TypeOperations = [WebDomOperation.Attribute("type", converter: WebDomConverters.TextInputTypeAttribute)];
    private static readonly WebDomOperation[] AutocompleteOperations = [WebDomOperation.Attribute("autocomplete", converter: WebDomConverters.NonBlankText)];
    private static readonly WebDomOperation[] InputModeOperations = [WebDomOperation.Attribute("inputmode", converter: WebDomConverters.InputModeAttribute)];
    private static readonly WebDomOperation[] ValueOperations = [WebDomOperation.Property("value")];

    public override string ComponentTypeKey => TextInputComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.TextInput;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        var fieldId = ComponentPartId(context, "field");

        RenderTooltip(context, root);

        RenderInputAppearance(context, root);
        RenderInputHeader(context, root, titleCanGoInside: true, labelForId: fieldId);

        NativeInputRendererBase.RenderClearable(context, root);
        NativeInputRendererBase.RenderTriggers(context, root);

        FieldActionsRenderer.RenderActionsBelow(context, root, TextInputComponent.ActionsBelowProperty);

        _ = root.Element("span", row =>
        {
            _ = row.Class($"{ClassName}__row");

            BorderStyleRenderer.RenderBorderStyle(context, row);

            // Before a caption inside too, as they stand.
            FieldActionsRenderer.RenderLeadingGroups(context, row, $"{ClassName}__action", $"{ClassName}__below");

            RenderInputHeaderInside(context, root, row, labelForId: fieldId);

            _ = row.Element("span", icon => RenderInputAffixIcon(context, root, icon, suffix: false));

            _ = row.Element("span", prefix => RenderInputAffixText(context, prefix, suffix: false));

            _ = row.Element("input", input =>
            {
                if (fieldId is not null)
                    _ = input.Attribute("id", fieldId);

                _ = input.Class($"{ClassName}__field");
                _ = input.Class(WebClassNames.Field);

                _ = RenderProperty<UITextInputType?>(context, input, TextInputComponent.TypeProperty, static (target, value) =>
                {
                    _ = target.Attribute("type", WebClassNames.TextInputType(value ?? UITextInputType.Text));

                    // Not among the patch's operations: a push turning the type to text leaves the field marked as a secret.
                    if (value == UITextInputType.Password)
                        _ = target.Attribute(WebAttributes.SecretField);
                }, TypeOperations);

                NativeInputRendererBase.RenderMaxLength(context, input);

                // What the browser may fill in. A password manager reads the sign-in pair from these words and the form the
                // field stands in: the page's, or its FormId's, so a sign-in pair shares one.
                _ = RenderProperty<string?>(context, input, TextInputComponent.AutocompleteProperty, static (target, value) =>
                {
                    if (!string.IsNullOrWhiteSpace(value))
                        _ = target.Attribute("autocomplete", value);
                }, AutocompleteOperations);

                // The keyboard a phone raises, apart from the type: a one-time code stays text and asks for digits.
                _ = RenderProperty<UIInputMode?>(context, input, TextInputComponent.InputModeProperty, static (target, value) =>
                {
                    if (value is UIInputMode mode)
                        _ = target.Attribute("inputmode", WebClassNames.InputMode(mode));
                }, InputModeOperations);

                NativeInputRendererBase.RenderPlaceholder(context, input, marksEmpty: true);

                NativeInputRendererBase.RenderIsReadOnly(context, root, input);

                RenderFlagAttribute(context, input, TextInputComponent.TrimInputProperty, WebAttributes.TrimInput);

                NativeInputRendererBase.RenderDebounce(context, input);

                var runsOnEnter = NativeInputRendererBase.RenderRunsOnEnter(context, input);
                NativeInputRendererBase.RenderRunsOnEscape(context, input, TextInputComponent.CancelOnEscapeProperty);
                NativeInputRendererBase.RenderFormId(context, input);
                RenderMobileKeyboardHints(context, input, runsOnEnter);
                NativeInputRendererBase.RenderFieldName(context, input);
                RenderFieldLabel(context, input);

                _ = RenderProperty<string?>(context, input, IInputComponent.ValueProperty, static (target, value) =>
                {
                    if (!string.IsNullOrEmpty(value))
                        _ = target.Attribute("value", value);
                }, ValueOperations);
            });

            _ = row.Element("span", suffix => RenderInputAffixText(context, suffix, suffix: true));

            _ = row.Element("span", icon => RenderInputAffixIcon(context, root, icon, suffix: true));

            NativeInputRendererBase.RenderClearButton(context, row, $"{ClassName}__clear");

            if (ReadRenderValue<bool?>(context, ICopyableInputComponent.CopyableProperty, false) == true)
            {
                var silent = ReadRenderValue<bool?>(context, ICopyableInputComponent.CopyNotificationProperty, true) == false;
                RenderInputCopyButton(context, row, $"{ClassName}__copy", silent, ghostButton: false);
            }

            // After the clear, what the field can do with its value stands past what takes it away.
            FieldActionsRenderer.RenderTrailingGroups(context, row, $"{ClassName}__action", $"{ClassName}__below");
        });

        RenderValidationMessage(context, root);
    }

    private static void RenderMobileKeyboardHints(WebRenderContext context, IHtmlElementBuilder input, bool runsOnEnter)
    {
        UITextInputType type = ReadRenderValue<UITextInputType?>(context, TextInputComponent.TypeProperty, null) ?? UITextInputType.Text;
        var autocomplete = ReadRenderValue<string?>(context, TextInputComponent.AutocompleteProperty, null);
        var formId = ReadRenderValue<string?>(context, IInputComponent.FormIdProperty, null);

        if (type == UITextInputType.Search)
            _ = input.Attribute("enterkeyhint", "search");
        else if (runsOnEnter || !string.IsNullOrWhiteSpace(formId))
            _ = input.Attribute("enterkeyhint", "done");

        if (type is UITextInputType.Email or UITextInputType.Password or UITextInputType.Search or UITextInputType.Url
            || string.Equals(autocomplete, "username", StringComparison.OrdinalIgnoreCase)
            || string.Equals(autocomplete, "one-time-code", StringComparison.OrdinalIgnoreCase))
        {
            _ = input.Attribute("autocapitalize", "off").Attribute("spellcheck", "false");
        }
    }
}
