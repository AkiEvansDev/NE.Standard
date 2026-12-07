using System.Globalization;

namespace NE.Standard.UI.Abstractions.Styling;

/// <summary>
/// A box's width-to-height proportion, or <see cref="Auto"/> to clear a narrower breakpoint's ratio.
/// </summary>
/// <param name="Width">The horizontal proportion; <c>0</c> with <see cref="Height"/> at <c>0</c> for <see cref="Auto"/>.</param>
/// <param name="Height">The vertical proportion; <c>0</c> with <see cref="Width"/> at <c>0</c> for <see cref="Auto"/>.</param>
public readonly record struct UIAspectRatio(double Width, double Height)
{
    /// <summary>
    /// A <c>1:1</c> square box proportion.
    /// </summary>
    public static UIAspectRatio Square => new(1, 1);

    /// <summary>
    /// Clears a narrower breakpoint's aspect ratio so the box sizes from its content or dimensions.
    /// </summary>
    public static UIAspectRatio Auto()
        => default;

    /// <summary>
    /// Creates a positive finite width-to-height aspect ratio.
    /// </summary>
    public static UIAspectRatio Of(double width, double height)
    {
        UICornerRadius.ValidatePositiveFinite(width, nameof(width));
        UICornerRadius.ValidatePositiveFinite(height, nameof(height));

        return new(width, height);
    }

    /// <summary>
    /// Gets whether this value clears an inherited aspect ratio to automatic sizing.
    /// </summary>
    public bool IsAuto => Width == 0 && Height == 0;

    /// <summary>
    /// Validates that the aspect ratio is either <see cref="Auto"/> or positive finite numbers on both axes.
    /// </summary>
    public void Validate()
    {
        if (IsAuto)
            return;

        UICornerRadius.ValidatePositiveFinite(Width, nameof(Width));
        UICornerRadius.ValidatePositiveFinite(Height, nameof(Height));
    }

    /// <summary>
    /// Formats the aspect ratio as <c>Width / Height</c>, or <c>Auto</c>.
    /// </summary>
    public override string ToString()
        => IsAuto ? "Auto" : string.Create(CultureInfo.InvariantCulture, $"{Width} / {Height}");
}
