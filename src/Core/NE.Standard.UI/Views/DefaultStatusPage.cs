using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;

namespace NE.Standard.UI.Views;

/// <summary>
/// The default not-found and error pages' frame: their status a step down from the top of the window, as an in-shell status screen stands.
/// </summary>
internal static class DefaultStatusPage
{
    public static ContainerComponent Create(StatusComponent status)
        => new ContainerComponent()
            .SetPadding(UIThickness.All(24, 64, 24, 24))
            .AddChild(status
                .SetVerticalAlignment(UIAlignment.Start)
                .SetPlacement(1, 1, 24, 1)
            );

    /// <summary>The way back to the application's root, raising <paramref name="command"/>.</summary>
    public static ButtonComponent HomeButton(string command)
        => new ButtonComponent()
            .SetTitle(UIStrings.StatusHome)
            .SetVariant(UIButtonVariant.Primary)
            .OnClick(command);
}
