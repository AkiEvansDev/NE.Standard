using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Html;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

public sealed class WebRenderContext
{
    public required UIViewResolution ViewResolution { get; init; }

    public required UIComponentNode Node { get; init; }

    public required IReadOnlyList<UIDynamicParameterScope> Parameters { get; init; }

    public required IHtmlElementBuilder Html { get; init; }

    public required IWebViewRenderer Renderer { get; init; }

    /// <summary>The registered component renderers, when available, so layout passes can query add-on renderer metadata without coupling.</summary>
    public IWebRendererRegistry? Renderers { get; init; }

    public required WebRenderMetadata Metadata { get; init; }

    public required ITranslator Translator { get; init; }

    /// <summary>The application's theme, for a renderer that writes what the theme's own stylesheet cannot say — the length of the series run.</summary>
    public required UITheme Theme { get; init; }

    /// <summary>The application's dates and times, for a field with no pattern of its own; none is the framework's canonical patterns.</summary>
    public UITemporalOptions? Temporal { get; init; }

    /// <summary>
    /// Translates <paramref name="key"/> for this session's language; the key itself when nothing translates it.
    /// </summary>
    public string Translate(string key)
        => Translator.Translate(ViewResolution.Session.Language, key) ?? key;

    /// <summary>
    /// Translates <paramref name="key"/> for this session's language and fills its <c>{name}</c> slots from
    /// <paramref name="arguments"/>; a numeric <c>count</c> picks the key's plural form, and a moment is its first paint
    /// (<see cref="WebMoments"/>), which the page writes again in the reader's zone.
    /// </summary>
    public string Translate(string key, IReadOnlyDictionary<string, object?>? arguments)
        => Translate(key, arguments, markup: false);

    /// <summary>
    /// <see cref="Translate(string, IReadOnlyDictionary{string, object?})"/>, and with <paramref name="markup"/>, for words read as inline
    /// markup, every argument written as text escaped (<see cref="UIWords.EscapeMarkup"/>).
    /// </summary>
    public string Translate(string key, IReadOnlyDictionary<string, object?>? arguments, bool markup)
    {
        var language = ViewResolution.Session.Language;
        // Before the moments are painted: a moment is no text argument, and its paint stays the text the boot script looks for.
        IReadOnlyDictionary<string, object?>? data = markup ? UIWords.EscapeMarkup(arguments, Translate) : arguments;

        return Translator.Translate(language, key, WebMoments.Paint(data, language, Temporal)) ?? key;
    }

    /// <summary>Translates a phrase — its key with its arguments — for this session's language; an author's text as a plain value.</summary>
    public string Translate(UIPhrase phrase)
        => Translate(phrase, markup: false);

    /// <summary>
    /// <see cref="Translate(UIPhrase)"/>, and with <paramref name="markup"/> a phrase's arguments written as text escaped, its own text never.
    /// </summary>
    public string Translate(UIPhrase phrase, bool markup)
    {
        ArgumentNullException.ThrowIfNull(phrase);

        return phrase.IsText ? Translate(phrase.Key) : Translate(phrase.Key, phrase.Arguments, markup);
    }

    /// <summary>
    /// This session's values, when the render is painting them rather than leaving them to the client — see <see cref="IWebRenderValues"/>.
    /// </summary>
    public IWebRenderValues? Values { get; init; }

    /// <summary>
    /// Whether this subtree is a copy shown somewhere else, rather than the component itself; carries no identity of its own.
    /// </summary>
    public bool IsPresentationCopy { get; init; }

    /// <summary>
    /// Whether this subtree is a template the client clones, once per use: every identity is kept, but nothing that must be unique
    /// on the page — an element id — is written.
    /// </summary>
    public bool IsTemplate { get; init; }

    /// <summary>
    /// Whether this subtree is a popup menu's content — a right-click menu's, named or not — whose entries are menu items to a
    /// screen reader.
    /// </summary>
    public bool IsPopupMenu { get; init; }

    /// <summary>
    /// Whether this subtree is drawn inside an anchor — a component whose root is a link, or its descendants — where no anchor of its
    /// own may stand: a description's link is its words there.
    /// </summary>
    public bool IsInsideLink { get; init; }

    public WebRenderContext ForHtml(IHtmlElementBuilder html)
        => Copy(Node, Parameters, html, IsPresentationCopy, IsTemplate, IsPopupMenu, IsInsideLink);

    public WebRenderContext ForNode(UIComponentNode node, IHtmlElementBuilder html)
        => Copy(node, Parameters, html, IsPresentationCopy, IsTemplate, IsPopupMenu, IsInsideLink);

    /// <summary>Renders into <paramref name="html"/> as a picture of a component — see <see cref="IsPresentationCopy"/>.</summary>
    public WebRenderContext AsPresentationCopy(IHtmlElementBuilder html)
        => Copy(Node, Parameters, html, isPresentationCopy: true, IsTemplate, IsPopupMenu, IsInsideLink);

    /// <summary>Renders into <paramref name="html"/> as a template the client clones — see <see cref="IsTemplate"/>.</summary>
    public WebRenderContext AsTemplate(IHtmlElementBuilder html)
        => Copy(Node, Parameters, html, IsPresentationCopy, isTemplate: true, IsPopupMenu, IsInsideLink);

    /// <summary>
    /// Renders into <paramref name="html"/> as a popup menu's content — see <see cref="IsPopupMenu"/>; a popup is no part of the link
    /// around its owner, so its entries keep their own.
    /// </summary>
    public WebRenderContext AsPopupMenu(IHtmlElementBuilder html)
        => Copy(Node, Parameters, html, IsPresentationCopy, IsTemplate, isPopupMenu: true, isInsideLink: false);

    /// <summary>Renders the component and what it holds as standing inside an anchor — see <see cref="IsInsideLink"/>.</summary>
    public WebRenderContext AsInsideLink()
        => Copy(Node, Parameters, Html, IsPresentationCopy, IsTemplate, IsPopupMenu, isInsideLink: true);

    public WebRenderContext WithParameters(IReadOnlyList<UIDynamicParameterScope> parameters)
        => Copy(Node, parameters, Html, IsPresentationCopy, IsTemplate, IsPopupMenu, IsInsideLink);

    // The one place every member is carried over, so a member added later cannot be dropped by one of the copies.
    private WebRenderContext Copy(UIComponentNode node, IReadOnlyList<UIDynamicParameterScope> parameters, IHtmlElementBuilder html, bool isPresentationCopy, bool isTemplate, bool isPopupMenu, bool isInsideLink)
        => new()
        {
            ViewResolution = ViewResolution,
            Node = node,
            Parameters = parameters,
            Html = html,
            Renderer = Renderer,
            Renderers = Renderers,
            Metadata = Metadata,
            Translator = Translator,
            Theme = Theme,
            Temporal = Temporal,
            Values = Values,
            IsPresentationCopy = isPresentationCopy,
            IsTemplate = isTemplate,
            IsPopupMenu = isPopupMenu,
            IsInsideLink = isInsideLink
        };

    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(ViewResolution);
        ArgumentNullException.ThrowIfNull(Node);
        ArgumentNullException.ThrowIfNull(Parameters);
        ArgumentNullException.ThrowIfNull(Html);
        ArgumentNullException.ThrowIfNull(Renderer);
        ArgumentNullException.ThrowIfNull(Metadata);
        ArgumentNullException.ThrowIfNull(Translator);
        ArgumentNullException.ThrowIfNull(Theme);

        ViewResolution.Validate();
    }
}
