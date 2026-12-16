using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Controllers;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A controller whose initialization can be held open, so one attach stays suspended while a second runs;
/// no other test uses its route, so the static gate is safe under parallel runs.
/// </summary>
internal sealed class UITestSlowInitController : UIControllerBase
{
    private static TaskCompletionSource? _gate;
    private static TaskCompletionSource? _entered;

    /// <summary>Arms the gate and returns a task that completes once an initialization has reached it.</summary>
    public static Task ArmAsync()
    {
        _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        return _entered.Task;
    }

    public static void Release()
    {
        _ = _gate?.TrySetResult();
        _gate = null;
        _entered = null;
    }

    protected override async Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource? gate = _gate;

        if (gate is null)
            return;

        _ = _entered?.TrySetResult();

        await gate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }
}
