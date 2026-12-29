using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Security;

namespace NE.Standard.UI.Security;

/// <summary>
/// Finds a <c>[UIAuthorize]</c> or closed <see cref="UIResourceAuthorizeAttribute"/> that a <c>[UIAllowAnonymous]</c> quietly opens:
/// the anonymous one wins, so what asked for an identity would take anyone. The command's override chain and the route's type chain both ask it.
/// </summary>
internal static class UIAuthorizeOpening
{
    /// <summary>
    /// Walks <paramref name="member"/> up its chain (<paramref name="up"/>) to the first level carrying <c>[UIAllowAnonymous]</c>; true
    /// where a level at or below it closes anonymous access. One declared above a lower level's closing attribute opens it on purpose and stands.
    /// </summary>
    public static bool TryFind<TMember>(TMember member, Func<TMember, TMember?> up, [NotNullWhen(true)] out TMember? authorizing, [NotNullWhen(true)] out TMember? opening)
        where TMember : MemberInfo
    {
        authorizing = null;

        for (TMember? level = member; level is not null; level = up(level))
        {
            if (authorizing is null && ClosesAnonymous(level, inherit: false))
                authorizing = level;

            if (!level.IsDefined(typeof(UIAllowAnonymousAttribute), inherit: false))
                continue;

            opening = level;
            return authorizing is not null;
        }

        opening = null;
        return false;
    }

    /// <summary>
    /// Whether <paramref name="member"/> declares <c>[UIAuthorize]</c> or a <see cref="UIResourceAuthorizeAttribute"/> that requires authentication.
    /// </summary>
    public static bool ClosesAnonymous(MemberInfo member, bool inherit)
    {
        if (member.IsDefined(typeof(UIAuthorizeAttribute), inherit))
            return true;

        foreach (UIResourceAuthorizeAttribute resource in member.GetCustomAttributes<UIResourceAuthorizeAttribute>(inherit))
        {
            if (!resource.AllowAnonymous)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Formats the first attribute on <paramref name="member"/> that closes anonymous access for startup diagnostics.
    /// </summary>
    public static string ClosingAttributeName(MemberInfo member, bool inherit)
    {
        if (member.IsDefined(typeof(UIAuthorizeAttribute), inherit))
            return "[UIAuthorize]";

        foreach (UIResourceAuthorizeAttribute resource in member.GetCustomAttributes<UIResourceAuthorizeAttribute>(inherit))
        {
            if (!resource.AllowAnonymous)
            {
                var name = resource.GetType().Name;
                return name.EndsWith("Attribute", StringComparison.Ordinal) && name.Length > "Attribute".Length
                    ? $"[{name[..^"Attribute".Length]}]"
                    : $"[{name}]";
            }
        }

        return "[UIAuthorize]";
    }
}
