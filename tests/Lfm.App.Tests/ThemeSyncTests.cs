// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Bunit;
using Lfm.App.Components;
using Microsoft.Extensions.DependencyInjection;
using IThemeService = Lfm.App.Services.IThemeService;
using Xunit;

namespace Lfm.App.Tests;

public class ThemeSyncTests : ComponentTestBase
{
    private const string FluentSetThemeMode = "Blazor.theme.setThemeMode";
    private const string StoreTheme = "lfmSetStoredTheme";
    private const string ReadStoredTheme = "lfmGetStoredTheme";
    private const string FluentClearStoredSettings = "Blazor.theme.clearStoredThemeSettings";

    [Fact]
    public void First_Render_Applies_Mode_Without_Persisting()
    {
        Render<ThemeSync>();

        var applied = JSInterop.VerifyInvoke(FluentSetThemeMode);
        Assert.Equal("dark", applied.Arguments[0]);
        JSInterop.VerifyNotInvoke(StoreTheme);
    }

    [Fact]
    public void First_Render_Without_Stored_Choice_Clears_Fluent_Stored_Settings()
    {
        // Fluent stores every applied mode and then ignores OS changes; with no
        // explicit LFM choice the browser preference must keep winning.
        Render<ThemeSync>();

        JSInterop.VerifyInvoke(FluentClearStoredSettings);
    }

    [Fact]
    public void First_Render_With_Stored_Choice_Keeps_Fluent_Stored_Settings()
    {
        JSInterop.Setup<string?>(ReadStoredTheme).SetResult("{\"mode\":\"light\"}");

        Render<ThemeSync>();

        JSInterop.VerifyInvoke(FluentSetThemeMode);
        JSInterop.VerifyNotInvoke(FluentClearStoredSettings);
    }

    [Fact]
    public void Startup_Light_Mode_Is_Applied()
    {
        Services.GetRequiredService<IThemeService>().SetMode(Microsoft.FluentUI.AspNetCore.Components.ThemeMode.Light);

        Render<ThemeSync>();

        Assert.Equal("light", JSInterop.VerifyInvoke(FluentSetThemeMode).Arguments[0]);
    }

    [Fact]
    public void Toggle_Applies_And_Persists_New_Mode()
    {
        var cut = Render<ThemeSync>();
        var theme = Services.GetRequiredService<IThemeService>();

        theme.Toggle();

        cut.WaitForAssertion(() =>
        {
            var applied = JSInterop.Invocations[FluentSetThemeMode];
            Assert.Equal(2, applied.Count);
            Assert.Equal("light", applied[1].Arguments[0]);
            Assert.Equal("{\"mode\":\"light\"}", JSInterop.VerifyInvoke(StoreTheme).Arguments[0]);
            // Only the startup apply clears Fluent's copy; the toggle keeps it.
            JSInterop.VerifyInvoke(FluentClearStoredSettings, calledTimes: 1);
        });
    }

    [Fact]
    public void Dispose_Stops_Following_Mode_Changes()
    {
        var cut = Render<ThemeSync>();
        var theme = Services.GetRequiredService<IThemeService>();

        cut.Instance.Dispose();
        theme.Toggle();

        Assert.Single(JSInterop.Invocations[FluentSetThemeMode]);
        JSInterop.VerifyNotInvoke(StoreTheme);
    }
}
