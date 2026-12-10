// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Microsoft.FluentUI.AspNetCore.Components;

namespace Lfm.App.Services;

/// <summary>
/// Convenience wrapper around <see cref="INotificationService"/> for common
/// success/error toast notifications.
/// </summary>
/// <remarks>
/// Fluent UI v5's <c>Show*ToastAsync</c> tasks complete only when the toast
/// closes, so they are deliberately not awaited: callers keep the
/// fire-and-forget behaviour of the v4 <c>IToastService</c>.
/// </remarks>
public sealed class ToastHelper(INotificationService notificationService)
{
    public void ShowSuccess(string message)
    {
        _ = notificationService.ShowSuccessToastAsync(message);
    }

    public void ShowError(string message)
    {
        _ = notificationService.ShowErrorToastAsync(message);
    }
}
