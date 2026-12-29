using NE.Standard.UI.Shell.Localization;

namespace NE.Standard.UI.Application;

/// <summary>
/// How failures are surfaced: the routes used for unresolvable requests, and what a failed command tells the user.
/// </summary>
public sealed class UIErrorHandlingOptions
{
    /// <summary>
    /// Gets or sets the route used when a requested route was not registered, when configured.
    /// </summary>
    public string? NotFoundRoute { get; set; }

    /// <summary>
    /// Gets or sets the route used when resolving a view throws, when configured; a command that throws reports to the user
    /// instead.
    /// </summary>
    public string? ErrorRoute { get; set; }

    /// <summary>
    /// Gets or sets whether a failed command with no effects of its own is reported to the user; a command that
    /// returns its own effects is left alone.
    /// </summary>
    public bool NotifyOnCommandFailure { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the real exception message reaches the client; must stay off in production, since
    /// exceptions routinely carry connection strings, table names or file paths.
    /// </summary>
    public bool IncludeExceptionDetail { get; set; }

    /// <summary>
    /// Gets or sets what a command refused by an authorization check tells the user.
    /// </summary>
    public string CommandRefusedMessage { get; set; } = UIStrings.CommandRefused;

    /// <summary>
    /// Gets or sets what a background command refused for having as many runs under way as its <c>MaxConcurrent</c> allows tells the user.
    /// </summary>
    public string CommandBusyMessage { get; set; } = UIStrings.CommandBusy;

    /// <summary>
    /// Gets or sets what a command refused by a <c>[UIRateLimit]</c> filter tells the user.
    /// </summary>
    public string CommandRateLimitedMessage { get; set; } = UIStrings.CommandRateLimited;

    /// <summary>
    /// Gets or sets what a command that failed for any other reason tells the user.
    /// </summary>
    public string CommandFailedMessage { get; set; } = UIStrings.CommandFailed;

    /// <summary>
    /// Gets or sets what the default error page shows: always, unless <see cref="IncludeExceptionDetail"/> is on and the failure
    /// handed over its own text.
    /// </summary>
    public string ErrorPageMessage { get; set; } = UIStrings.ErrorMessage;
}
