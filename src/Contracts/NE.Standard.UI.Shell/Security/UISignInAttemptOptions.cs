using System;

namespace NE.Standard.UI.Shell.Security;

/// <summary>
/// Configures bounded brute-force protection for sign-in attempts tracked by <see cref="IUISignInAttemptLimiter"/>.
/// </summary>
public sealed class UISignInAttemptOptions
{
    /// <summary>
    /// Gets or sets how many failed attempts one <c>(subject, remoteAddress)</c> pair may make within <see cref="FailureWindow"/>
    /// before locking out; zero disables the pair limit.
    /// </summary>
    public int MaxFailedAttempts
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = 6;

    /// <summary>
    /// Gets or sets how many failed attempts one <c>remoteAddress</c> may make across all subjects within <see cref="FailureWindow"/>
    /// before locking out; zero disables the per-address limit.
    /// </summary>
    public int MaxFailedAttemptsPerAddress
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = 24;

    /// <summary>
    /// Gets or sets how many failed attempts one <c>subject</c> may sustain across all addresses within <see cref="FailureWindow"/>
    /// before locking out; zero disables the per-subject limit.
    /// </summary>
    public int MaxFailedAttemptsPerSubject
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = 24;

    /// <summary>Gets or sets the rolling observation window in which failed attempts accumulate before resetting.</summary>
    public TimeSpan FailureWindow
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = TimeSpan.FromMinutes(10);

    /// <summary>Gets or sets how long a tripped bucket stays locked before attempts may resume.</summary>
    public TimeSpan LockoutDuration
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = TimeSpan.FromMinutes(10);

    /// <summary>Gets or sets the maximum number of active buckets kept in memory before expired or oldest entries are evicted.</summary>
    public int MaxTrackedEntries
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 8_000;
}
