// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Microsoft.FluentUI.AspNetCore.Components;

namespace Lfm.App;

/// <summary>
/// Library-wide Fluent UI defaults shared by the app host and component tests.
/// </summary>
public static class FluentDefaults
{
    /// <summary>
    /// Fluent UI v4 gave every <see cref="FluentStack"/> a 10px gap; v5 dropped
    /// that default. Restore it so existing layouts keep their spacing. v5 also
    /// adds a 12px block margin to every input field; forms already space
    /// fields with stack gaps, so drop it.
    /// </summary>
    public static void Configure(LibraryConfiguration config)
    {
        config.DefaultValues.For<FluentStack>().Set(p => p.HorizontalGap, "10px");
        config.DefaultValues.For<FluentStack>().Set(p => p.VerticalGap, "10px");
        config.DefaultStyles.FluentFieldClass = null;
    }
}
