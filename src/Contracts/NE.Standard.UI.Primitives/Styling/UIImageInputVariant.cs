namespace NE.Standard.UI.Primitives.Styling;

/// <summary>
/// What an image input is drawn as.
/// </summary>
public enum UIImageInputVariant
{
    /// <summary>
    /// A large picture: a drop area with the picture as its preview.
    /// </summary>
    Picture = 0,

    /// <summary>
    /// A small round picture replaced in place — a person, a team, a project.
    /// </summary>
    Avatar = 1,

    /// <summary>
    /// A row like the file input's: a thumbnail, the picture's name, and the pick control at the end.
    /// </summary>
    Inline = 2,

    /// <summary>
    /// Several pictures as square tiles, each with a remove button, followed by a tile that picks more.
    /// </summary>
    Tiles = 3,

    /// <summary>
    /// A shelf of chosen picture tiles with no pick tile of its own, hidden while empty and fed from an external drop target or button.
    /// </summary>
    Shelf = 4
}
