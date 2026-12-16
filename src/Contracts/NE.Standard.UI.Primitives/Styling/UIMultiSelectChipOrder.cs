namespace NE.Standard.UI.Primitives.Styling;

/// <summary>
/// How a multi-select orders its chosen chips.
/// </summary>
public enum UIMultiSelectChipOrder
{
    /// <summary>
    /// Orders chosen options as they stand in the options list; free-text tags without a matching option follow in the order entered.
    /// </summary>
    Options = 0,

    /// <summary>
    /// Keeps chosen chips strictly in the order the reader picked or entered them.
    /// </summary>
    Chosen = 1
}
