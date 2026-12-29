using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Components.BuiltIns.Layouts;

/// <summary>
/// A popup surface anchored to another component that opens/closes on interaction and hosts arbitrary content.
/// </summary>
/// <remarks>
/// Its panel is a dialog a screen reader names by what opened it — the anchor's button and its words — unless <c>AccessibleName</c>
/// names it otherwise.
/// </remarks>
[UIComponentPropertyBlock(typeof(IPopupPlacementComponent))]
[UIComponentPropertyBlock(typeof(IAccessibleNameComponent))]
public abstract partial class FlyoutComponent<T>(string? id = null) : RegionContainerComponentBase<T>(id), IOpenableComponent, IPopupPlacementComponent, IAccessibleNameComponent
    where T : FlyoutComponent<T>, IUIComponentDefinition
{
    /// <summary>
    /// Whether the flyout is open; two-way, so an anchor click, an outside click or Escape syncs back.
    /// </summary>
    [UIComponentProperty(Contract = typeof(IOpenableComponent), DefaultValue = false, BindingCapabilities = UIBindingCapabilities.SourceToTarget | UIBindingCapabilities.TargetToSource, DefaultBindingMode = UIBindingMode.TwoWay)]
    public bool? IsOpen { get; set; }

    /// <summary>
    /// Gets or sets whether clicking outside the flyout closes it.
    /// </summary>
    [UIComponentProperty(DefaultValue = true)]
    public bool? CloseOnBackdrop { get; set; }

    /// <summary>
    /// Gets or sets whether pressing Escape closes the flyout.
    /// </summary>
    [UIComponentProperty(DefaultValue = true)]
    public bool? CloseOnEscape { get; set; }

    /// <summary>
    /// Gets or sets how the flyout panel indicates loading while <c>OnOpen</c> runs.
    /// </summary>
    [UIComponentProperty(IsBindable = false, DefaultValue = UISurfaceLoadingMode.Subtle)]
    public UISurfaceLoadingMode? LoadingMode { get; set; }

    /// <summary>
    /// Gets the anchor region the flyout is positioned relative to.
    /// </summary>
    public virtual IVisualComponent? Anchor => GetRegionOrDefault(RegionNames.Anchor);

    /// <summary>
    /// Gets the content region shown inside the flyout.
    /// </summary>
    public virtual IVisualComponent? Content => GetRegionOrDefault(RegionNames.Content);

    /// <summary>
    /// Sets the anchor region the flyout is positioned relative to.
    /// </summary>
    public virtual T SetAnchor(IVisualComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        SetRegion(RegionNames.Anchor, component);
        return Self;
    }

    /// <summary>
    /// Sets the content region shown inside the flyout.
    /// </summary>
    public virtual T SetContent(IVisualComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        SetRegion(RegionNames.Content, component);
        return Self;
    }

    /// <summary>
    /// Sets <see cref="IsOpen"/> to <see langword="true"/>.
    /// </summary>
    public T Open()
    {
        IsOpen = true;
        RemoveNonOptionalBinding(IsOpenProperty);
        return Self;
    }

    /// <summary>
    /// Sets <see cref="IsOpen"/> to <see langword="false"/>.
    /// </summary>
    public T Close()
    {
        IsOpen = false;
        RemoveNonOptionalBinding(IsOpenProperty);
        return Self;
    }

    // Two events, not three: a `Toggle` beside these would dispatch two commands per gesture in no promised order.

    /// <summary>
    /// Registers a command to invoke when the flyout is opened.
    /// </summary>
    public T OnOpen(string command)
        => On(EventNames.Open, command);
    /// <summary>
    /// Registers a command with bound arguments to invoke when the flyout is opened.
    /// </summary>
    public T OnOpen(string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        => On(EventNames.Open, command, arguments);
    /// <summary>
    /// Registers a command with literal arguments to invoke when the flyout is opened.
    /// </summary>
    public T OnOpenLiteral(string command, params KeyValuePair<string, object?>[] arguments)
        => OnLiteral(EventNames.Open, command, arguments);

    /// <summary>
    /// Registers a command to invoke when the flyout is closed.
    /// </summary>
    public T OnClose(string command)
        => On(EventNames.Close, command);
    /// <summary>
    /// Registers a command with bound arguments to invoke when the flyout is closed.
    /// </summary>
    public T OnClose(string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        => On(EventNames.Close, command, arguments);
    /// <summary>
    /// Registers a command with literal arguments to invoke when the flyout is closed.
    /// </summary>
    public T OnCloseLiteral(string command, params KeyValuePair<string, object?>[] arguments)
        => OnLiteral(EventNames.Close, command, arguments);
}

/// <summary>
/// A popup surface anchored to another component that opens/closes on interaction and hosts arbitrary content.
/// </summary>
public sealed class FlyoutComponent(string? id = null) : FlyoutComponent<FlyoutComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.flyout";

    /// <summary>The button a flyout among <paramref name="host"/> actions opens from: they are buttons, so one on anything else is refused.</summary>
    internal static IButtonComponent ButtonAnchorOf(FlyoutComponent flyout, string host)
    {
        ArgumentNullException.ThrowIfNull(flyout);

        return flyout.Anchor as IButtonComponent
            ?? throw new ArgumentException($"A flyout among {host} actions opens from a button: set its anchor to one before adding it.", nameof(flyout));
    }
}
