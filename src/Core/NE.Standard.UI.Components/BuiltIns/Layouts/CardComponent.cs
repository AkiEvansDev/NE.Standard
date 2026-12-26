using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;

namespace NE.Standard.UI.Components.BuiltIns.Layouts;

/// <summary>
/// A <see cref="SurfaceComponent{T}"/> with optional header and footer bands; the header may carry a control at its far edge.
/// </summary>
/// <remarks>
/// Fill, edge and click come from the surface. No header region until one is asked for, or the card draws an empty band above its
/// content.
/// </remarks>
public abstract partial class CardComponent<T>(string? id = null) : SurfaceComponent<T>(id), IHeaderActionComponent<T>
    where T : CardComponent<T>, IUIComponentDefinition
{
    /// <summary>
    /// Gets or sets whether a horizontal divider line is drawn below the card's header band.
    /// </summary>
    [UIComponentProperty(DefaultValue = false)]
    public bool? ShowHeaderSeparator { get; set; }
    /// <summary>
    /// Gets the header region.
    /// </summary>
    public virtual IVisualComponent? Header => GetRegionOrDefault(RegionNames.Header);

    /// <summary>
    /// Gets the control the header carries at its far edge; with none, nothing reserves room for one.
    /// </summary>
    public virtual IVisualComponent? HeaderAction => GetRegionOrDefault(RegionNames.HeaderAction);

    /// <summary>
    /// Gets the footer region.
    /// </summary>
    public virtual IVisualComponent? Footer => GetRegionOrDefault(RegionNames.Footer);

    /// <summary>
    /// Configures the built-in default header region, creating it on first use.
    /// </summary>
    public T ConfigureDefaultHeader(Action<CardHeaderRegion> configure)
    {
        if (Header is null)
            SetRegion(RegionNames.Header, new CardHeaderRegion());

        T result = Self.ConfigureTemplate(Header as CardHeaderRegion, configure, "header");
        MarkRegionAuthored(RegionNames.Header);
        return result;
    }

    /// <summary>
    /// Sets the control the header carries at its far edge.
    /// </summary>
    public virtual T SetHeaderAction(IVisualComponent action)
    {
        ArgumentNullException.ThrowIfNull(action);

        SetRegion(RegionNames.HeaderAction, action);
        return Self;
    }

    /// <summary>
    /// Sets the footer region.
    /// </summary>
    public virtual T SetFooter(IVisualComponent footer)
    {
        SetRegion(RegionNames.Footer, footer);
        return Self;
    }
}

/// <summary>
/// A bordered surface with an optional header and footer region, optionally clickable as a whole.
/// </summary>
public sealed class CardComponent(string? id = null) : CardComponent<CardComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.card";
}
