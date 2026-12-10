// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Microsoft.Extensions.Logging;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Lfm.App.Services;

/// <summary>
/// Convenience wrapper around <see cref="INotificationService"/> for common
/// success/error toast notifications.
/// </summary>
/// <remarks>
/// Fluent UI v5's <c>Show*ToastAsync</c> tasks complete only when the toast
/// closes, so they are deliberately not awaited: callers keep the
/// fire-and-forget behaviour of the v4 <c>IToastService</c>. A faulted task is
/// still observed and logged so toast failures do not disappear silently.
/// </remarks>
public sealed class ToastHelper(INotificationService notificationService, ILogger<ToastHelper> logger)
{
    public void ShowSuccess(string message)
    {
        ObserveFault(notificationService.ShowSuccessToastAsync(message));
    }

    public void ShowError(string message)
    {
        ObserveFault(notificationService.ShowErrorToastAsync(message));
    }

    private void ObserveFault(Task toast)
    {
        _ = toast.ContinueWith(
            static (faulted, state) => ((ILogger)state!).LogError(
                faulted.Exception!.GetBaseException(),
                "Toast notification failed"),
            logger,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
