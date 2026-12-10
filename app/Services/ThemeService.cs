// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Microsoft.FluentUI.AspNetCore.Components;

namespace Lfm.App.Services;

public interface IThemeService
{
    ThemeMode Mode { get; }
    event Action? OnChange;
    void Toggle();
    void SetMode(ThemeMode mode);
}

public sealed class ThemeService : IThemeService
{
    public ThemeMode Mode { get; private set; } = ThemeMode.Dark;

    public event Action? OnChange;

    public void Toggle()
    {
        Mode = Mode == ThemeMode.Dark
            ? ThemeMode.Light
            : ThemeMode.Dark;
        OnChange?.Invoke();
    }

    public void SetMode(ThemeMode mode)
    {
        if (Mode != mode)
        {
            Mode = mode;
            OnChange?.Invoke();
        }
    }
}
