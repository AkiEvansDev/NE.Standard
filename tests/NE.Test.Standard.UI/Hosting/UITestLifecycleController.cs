using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Shell.Runtime;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Records what the runtime tells it about connections coming and going.</summary>
internal sealed class UITestLifecycleController : UIControllerBase
{
    private readonly Lock _sync = new();
    private readonly List<string?> _attached = [];
    private readonly List<bool> _viewersAtDetach = [];
    private readonly List<(UINotificationPermission Previous, UINotificationPermission Now, string InstanceId)> _permissions = [];
    private readonly List<(bool WasVisible, bool Now)> _visibility = [];
    private TaskCompletionSource _detached = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The <c>m</c> parameter of each attach's navigation, in order.</summary>
    public IReadOnlyList<string?> Attached
    {
        get
        {
            lock (_sync)
                return [.. _attached];
        }
    }

    /// <summary>What <see cref="UIControllerBase.HasViewers"/> said inside each detach.</summary>
    public IReadOnlyList<bool> ViewersAtDetach
    {
        get
        {
            lock (_sync)
                return [.. _viewersAtDetach];
        }
    }

    /// <summary>Each notification permission change heard: the one before, the context's now, and the connection it came from.</summary>
    public IReadOnlyList<(UINotificationPermission Previous, UINotificationPermission Now, string InstanceId)> PermissionChanges
    {
        get
        {
            lock (_sync)
                return [.. _permissions];
        }
    }

    /// <summary>Each flip of the runtime on or off screen heard: what it last heard, and <see cref="UIControllerBase.HasVisibleViewers"/> then.</summary>
    public IReadOnlyList<(bool WasVisible, bool Now)> VisibilityChanges
    {
        get
        {
            lock (_sync)
                return [.. _visibility];
        }
    }

    /// <summary>Completes on the next detach.</summary>
    public Task NextDetach
    {
        get
        {
            lock (_sync)
                return _detached.Task;
        }
    }

    protected override Task OnAttachedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        lock (_sync)
            _attached.Add(navigation.TryGetParameter("m", out var m) ? m : null);

        return Task.CompletedTask;
    }

    protected override Task OnNotificationPermissionChangedAsync(UINotificationPermission previous, CancellationToken cancellationToken)
    {
        lock (_sync)
            _permissions.Add((previous, Context.NotificationPermission, Context.Handle.Instance.Id));

        return Task.CompletedTask;
    }

    protected override Task OnVisibilityChangedAsync(bool wasVisible, CancellationToken cancellationToken)
    {
        lock (_sync)
            _visibility.Add((wasVisible, HasVisibleViewers));

        return Task.CompletedTask;
    }

    protected override Task OnDetachedAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource detached;

        lock (_sync)
        {
            _viewersAtDetach.Add(HasViewers);
            detached = _detached;
            _detached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        detached.SetResult();

        return Task.CompletedTask;
    }
}
