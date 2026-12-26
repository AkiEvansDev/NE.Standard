namespace NE.Standard.UI.Server.Hosting;

/// <summary>
/// Configures the framework's server transport endpoints: ASP.NET authorization on the SignalR hub and view descriptor endpoint,
/// and passive content sandboxing on served files and content.
/// </summary>
public class UIServerEndpointOptions
{
    /// <summary>
    /// Gets or sets whether the hub and the framework routes require an authorized request.
    /// </summary>
    public bool RequireAuthorization { get; set; }

    /// <summary>
    /// Gets or sets the authorization policy name to require; the default policy when unset.
    /// </summary>
    public string? AuthorizationPolicy { get; set; }

    /// <summary>
    /// Gets or sets whether content and an upload served back that run nothing — a PDF, a raster picture, plain text, audio, video —
    /// are shown in the page's own origin rather than sandboxed, so Chromium opens a PDF inline. Off by default. Whatever it says,
    /// HTML, XML, SVG and an unparsed type go sandboxed and as an attachment, and a type a page could run as bytes to save.
    /// </summary>
    public bool InlinePassiveContent { get; set; }
}
