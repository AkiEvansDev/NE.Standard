using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Authoring.Views;

/// <summary>
/// Defines a dialog declared by an authored UI view.
/// </summary>
/// <remarks>A record, so a preset's dialog takes what it does not set itself: <c>UIDialogs.Create(…) with { Placement = … }</c>.</remarks>
public sealed record UIDialog
{
    /// <summary>
    /// Gets the dialog's stable key — the same key <see cref="OpenDialogEffect"/>,
    /// <see cref="CloseDialogEffect"/>, and the dialog service address it by.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the component tree the dialog renders inside its panel.
    /// </summary>
    public required IVisualComponent Content { get; init; }

    /// <summary>
    /// Gets what the dialog's panel is made of.
    /// </summary>
    public UISurfaceStyle Surface { get; init; } = UISurfaceStyle.Surface;

    /// <summary>
    /// Gets where the panel stands: centred, or a sheet against one viewport edge; a shortcut over the size/alignment members
    /// below, which win when set.
    /// </summary>
    public UIDialogPlacement Placement { get; init; } = UIDialogPlacement.Center;

    /// <summary>
    /// Gets the panel's width on the overlay, per tier; unset, a centred panel is sized to its content under the platform's cap.
    /// </summary>
    public UIResponsive<UILayoutLength>? Width { get; init; }

    /// <summary>
    /// Gets the least width the panel takes, per tier.
    /// </summary>
    public UIResponsive<UILayoutLength>? MinWidth { get; init; }

    /// <summary>
    /// Gets the most width the panel takes, per tier.
    /// </summary>
    public UIResponsive<UILayoutLength>? MaxWidth { get; init; }

    /// <summary>
    /// Gets the panel's height on the overlay, per tier; unset, the panel is as tall as its content.
    /// </summary>
    public UIResponsive<UILayoutLength>? Height { get; init; }

    /// <summary>
    /// Gets the least height the panel takes, per tier.
    /// </summary>
    public UIResponsive<UILayoutLength>? MinHeight { get; init; }

    /// <summary>
    /// Gets the most height the panel takes, per tier.
    /// </summary>
    public UIResponsive<UILayoutLength>? MaxHeight { get; init; }

    /// <summary>
    /// Gets where the panel stands across the overlay; unset, <see cref="Placement"/> decides.
    /// </summary>
    public UIAlignment? HorizontalAlignment { get; init; }

    /// <summary>
    /// Gets where the panel stands down the overlay; unset, <see cref="Placement"/> decides.
    /// </summary>
    public UIAlignment? VerticalAlignment { get; init; }

    /// <summary>
    /// Gets the room kept between the panel and the overlay's edges, per tier.
    /// </summary>
    public UIResponsive<UIThickness>? Margin { get; init; }

    /// <summary>
    /// Gets whether the dialog blocks interaction with the underlying view.
    /// </summary>
    public bool Modal { get; init; } = true;

    /// <summary>
    /// Gets whether clicking the backdrop closes the dialog.
    /// </summary>
    public bool CloseOnBackdrop { get; init; } = true;

    /// <summary>
    /// Gets whether pressing Escape closes the dialog.
    /// </summary>
    public bool CloseOnEscape { get; init; } = true;

    /// <summary>
    /// Gets the name a screen reader announces for a dialog that shows no title of its own, translated for the page's language as a
    /// component's <c>AccessibleName</c> is; <see cref="TitleId"/> wins over it.
    /// </summary>
    public UIPhrase? AccessibleName { get; init; }

    /// <summary>
    /// Gets how the dialog panel indicates loading while <c>OnOpen</c> or a frame-0 opening command runs.
    /// </summary>
    public UISurfaceLoadingMode LoadingMode { get; init; } = UISurfaceLoadingMode.Subtle;

    /// <summary>
    /// Gets the id of the component in <see cref="Content"/> whose words name the dialog (<c>aria-labelledby</c>), so a bound title
    /// names it as it changes; the <c>UIDialogs</c> presets name theirs by their title (<c>UIDialogs.TitleId</c>).
    /// </summary>
    /// <remarks>The view does not compile where the id names nothing inside the content, or a component standing in a template.</remarks>
    public string? TitleId { get; init; }

    /// <summary>
    /// Registers a command invoked when the dialog opens.
    /// </summary>
    public UIDialog OnOpen(string command)
        => OnOpen(command, []);

    /// <summary>
    /// Registers a command invoked when the dialog opens, with bound action arguments.
    /// </summary>
    /// <remarks>The event is registered on the dialog's content component, which is what the client raises it on.</remarks>
    public UIDialog OnOpen(string command, params KeyValuePair<string, UIActionArgument>[] arguments)
    {
        _ = Content.On(EventNames.Open, command, arguments);
        return this;
    }

    /// <summary>
    /// Registers a command invoked when the dialog opens, with literal argument values.
    /// </summary>
    public UIDialog OnOpenLiteral(string command, params KeyValuePair<string, object?>[] arguments)
        => OnOpen(command, UIActionArgument.Literals(arguments));

    /// <summary>
    /// Binds the dialog surface's non-blocking top-center three-dot loading wave to a boolean path on the controller or scope.
    /// </summary>
    public UIDialog BindSurfaceLoading(string path, UIBindingScope scope = UIBindingScope.Root, bool optional = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return BindSurfaceLoading(RecursivePath.Parse(path), scope, optional);
    }

    /// <summary>
    /// Binds the dialog surface's non-blocking top-center three-dot loading wave to a boolean path on the controller or scope.
    /// </summary>
    public UIDialog BindSurfaceLoading(RecursivePath path, UIBindingScope scope = UIBindingScope.Root, bool optional = false)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (Content is not IPropertyBindingComponent bindable)
            throw new InvalidOperationException($"Dialog '{Key}' content '{Content.Id}' does not support property bindings.");

        _ = bindable.BindProperty(IVisualComponent.SurfaceLoadingProperty, path, scope, optional: optional);
        return this;
    }

    /// <summary>
    /// Binds the dialog surface's non-blocking top-center three-dot loading wave to a boolean expression on <typeparamref name="TSource"/>.
    /// </summary>
    public UIDialog BindSurfaceLoading<TSource>(Expression<Func<TSource, object?>> path, UIBindingScope scope = UIBindingScope.Root, bool optional = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        return BindSurfaceLoading(RecursivePath.FromExpression(path), scope, optional);
    }

    /// <summary>
    /// Registers a command invoked when the viewer dismisses the dialog (Escape or a backdrop click); a server-requested close
    /// raises nothing.
    /// </summary>
    /// <remarks>The event is registered on the dialog's content component, which is what the client raises it on.</remarks>
    public UIDialog OnClose(string command, params KeyValuePair<string, UIActionArgument>[] arguments)
    {
        _ = Content.On(EventNames.Close, command, arguments);
        return this;
    }

    /// <summary>
    /// Registers a command invoked when the viewer dismisses the dialog, with literal argument values.
    /// </summary>
    public UIDialog OnCloseLiteral(string command, params KeyValuePair<string, object?>[] arguments)
        => OnClose(command, UIActionArgument.Literals(arguments));
}
