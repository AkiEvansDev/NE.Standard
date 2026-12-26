using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// An option-choosing input that can also accept reader-typed values beyond the offered options.
/// </summary>
public interface IFreeTextOptionsComponent
{
    /// <summary>
    /// Gets the registered property key for <see cref="AllowFreeText"/>.
    /// </summary>
    static UIProperty AllowFreeTextProperty { get; } = new(nameof(AllowFreeText));

    /// <summary>
    /// Gets or sets whether the reader may commit text of their own in addition to choosing from the options.
    /// </summary>
    [UIComponentProperty(IsBindable = false, DefaultValue = false, GenerateSetter = false)]
    bool? AllowFreeText { get; set; }
}
