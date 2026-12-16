using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Shell.Commands;
using Xunit;

namespace NE.Test.Standard.UI.Commands;

/// <summary>A command's argument takes the one coercion every bound value takes, so a row's key reads as the row's own property would.</summary>
public sealed class UICommandInvokerArgumentTests
{
    [Fact]
    public async Task ADayArgumentReadsTheWiresDay()
    {
        UICommandArgumentTarget target = new();

        _ = await InvokeAsync(target, nameof(UICommandArgumentTarget.ShowDay), "day", "2026-09-29");

        Assert.Equal(new DateOnly(2026, 9, 29), target.Day);
    }

    /// <summary>"1,5" is a decimal comma typed in another culture: refused, never fifteen.</summary>
    [Fact]
    public async Task AFractionalArgumentWithACommaIsRefused()
    {
        UICommandArgumentTarget target = new();

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => InvokeAsync(target, nameof(UICommandArgumentTarget.SetAmount), "amount", "1,5"));
        Assert.Equal(0m, target.Amount);
    }

    [Fact]
    public async Task AFractionalArgumentWithAPointIsRead()
    {
        UICommandArgumentTarget target = new();

        _ = await InvokeAsync(target, nameof(UICommandArgumentTarget.SetAmount), "amount", "1.5");

        Assert.Equal(1.5m, target.Amount);
    }

    /// <summary>A key that arrived as a number reaches a text parameter as its invariant text, as it did before the coercion took over.</summary>
    [Fact]
    public async Task ANumberReachesATextArgumentAsItsText()
    {
        UICommandArgumentTarget target = new();

        _ = await InvokeAsync(target, nameof(UICommandArgumentTarget.Open), "key", 42L);

        Assert.Equal("42", target.Key);
    }

    private static Task<UICommandResult> InvokeAsync(UICommandArgumentTarget target, string command, string parameter, object? value)
        => UICommandInvoker
            .Create(typeof(UICommandArgumentTarget), typeof(UICommandArgumentTarget).GetMethod(command)!, command)
            .Invoke(target, new Dictionary<string, object?> { [parameter] = value }, TestContext.Current.CancellationToken);
}

internal sealed class UICommandArgumentTarget
{
    public DateOnly Day { get; private set; }

    public decimal Amount { get; private set; }

    public string? Key { get; private set; }

    public void ShowDay(DateOnly day)
        => Day = day;

    public void SetAmount(decimal amount)
        => Amount = amount;

    public void Open(string key)
        => Key = key;
}
