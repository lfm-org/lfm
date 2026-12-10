// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Lfm.E2E.Fixtures;
using Lfm.E2E.Helpers;
using Lfm.E2E.Infrastructure;
using Lfm.E2E.Pages;
using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace Lfm.E2E.Specs;

[Collection("Navigation")]
[Trait("Category", E2ELanes.Functional)]
public class NavigationSpec(NavigationFixture fixture, ITestOutputHelper output)
    : E2ETestBase(output), IAsyncLifetime
{
    protected override string[] IgnoredConsolePatterns => ["401", "/api/v1/me"];

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Context = await AuthHelper.AnonymousContextAsync(fixture.Stack.Browser);
        Page = await Context.NewPageAsync();
        AttachDiagnosticListeners();
        await StartTracingAsync();
    }

    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();
        if (Context is not null)
            await Context.CloseAsync();
    }

    // E2E scope: proves authenticated navigation renders seeded raid instances in the browser.
    // Cheaper lanes cannot prove this because the SPA, API, auth cookie, and storage read must work together.
    // Shared data: read-only.
    [Fact]
    public async Task InstancesPage_Loads_DisplaysRaidInstances()
    {
        var authContext = await AuthHelper.AuthenticatedContextAsync(
            fixture.Stack.Browser,
            fixture.Stack.ApiBaseUrl,
            fixture.Stack.AppBaseUrl);
        var authPage = await authContext.NewPageAsync();

        try
        {
            var instancesPage = new InstancesPage(authPage);
            await instancesPage.GotoAsync(fixture.Stack.AppBaseUrl);

            await Assertions.Expect(instancesPage.Heading).ToBeVisibleAsync(new() { Timeout = 15000 });

            // DefaultSeed seeds one instance ("Liberation of Undermine"); the test
            // name promises a data display, so assert the grid actually rendered it
            // instead of only pinning the page heading.
            await Assertions.Expect(instancesPage.Summary)
                .ToContainTextAsync("1 instance", new() { Timeout = 10000 });
            await Assertions.Expect(instancesPage.TableSurface)
                .ToContainTextAsync("Instance reference", new() { Timeout = 10000 });
            await Assertions.Expect(instancesPage.InstanceRows)
                .ToHaveCountAsync(1, new() { Timeout = 15000 });
            await Assertions.Expect(authPage.GetByText("Liberation of Undermine"))
                .ToBeVisibleAsync(new() { Timeout = 10000 });
        }
        finally
        {
            await authContext.CloseAsync();
        }
    }

    // E2E scope: proves authenticated desktop nav exposes browser-visible active state
    // after direct route visits. bUnit pins the markup contract; this confirms
    // routed browser navigation composes with the app shell.
    // Shared data: read-only.
    [Fact]
    public async Task AuthenticatedNav_ActiveState_Follows_Runs_Guild_And_Characters()
    {
        var authContext = await AuthHelper.AuthenticatedContextAsync(
            fixture.Stack.Browser,
            fixture.Stack.ApiBaseUrl,
            fixture.Stack.AppBaseUrl);
        var authPage = await authContext.NewPageAsync();

        try
        {
            await authPage.RouteAsync("**/api/v1/battlenet/character-portraits", async route =>
            {
                await route.FulfillAsync(new()
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = "{\"portraits\":{}}",
                });
            });

            var navBar = new NavBar(authPage);

            await authPage.GotoAsync($"{fixture.Stack.AppBaseUrl}/runs", new() { WaitUntil = WaitUntilState.NetworkIdle });
            await Assertions.Expect(navBar.RunsLink).ToHaveAttributeAsync("aria-current", "page", new() { Timeout = 10000 });
            // Desktop viewport (1280px): the mobile hamburger stays hidden.
            await Assertions.Expect(navBar.MobileNavToggle).ToHaveCountAsync(1);
            await Assertions.Expect(navBar.MobileNavToggle).ToBeHiddenAsync();

            // Footer language toggles size to their label, not Fluent's 96px button minimum.
            var languageButton = authPage.Locator("fluent-button.footer-language__button").First;
            await Assertions.Expect(languageButton).ToBeVisibleAsync();
            var languageBox = await languageButton.BoundingBoxAsync();
            Assert.NotNull(languageBox);
            Assert.True(languageBox.Width < 64, $"footer language button is {languageBox.Width}px wide");

            await authPage.GotoAsync($"{fixture.Stack.AppBaseUrl}/guild", new() { WaitUntil = WaitUntilState.NetworkIdle });
            await Assertions.Expect(navBar.GuildLink).ToHaveAttributeAsync("aria-current", "page", new() { Timeout = 10000 });

            await authPage.GotoAsync($"{fixture.Stack.AppBaseUrl}/characters", new() { WaitUntil = WaitUntilState.NetworkIdle });
            await Assertions.Expect(navBar.CharactersLink).ToHaveAttributeAsync("aria-current", "page", new() { Timeout = 10000 });
        }
        finally
        {
            await authContext.CloseAsync();
        }
    }

    // E2E scope: proves unknown browser routes render the app's 404 state.
    // Cheaper lanes cannot prove this because client-side routing decides the fallback UI.
    // Shared data: none.
    [Fact]
    public async Task NotFound_UnknownRoute_Shows404()
    {
        await Page!.GotoAsync(
            $"{fixture.Stack.AppBaseUrl}/nonexistent-route-that-does-not-exist",
            new() { WaitUntil = WaitUntilState.NetworkIdle });

        var notFoundPage = new NotFoundPage(Page);

        await Assertions.Expect(notFoundPage.Heading).ToBeVisibleAsync(new() { Timeout = 10000 });
        await Assertions.Expect(notFoundPage.Message).ToBeVisibleAsync(new() { Timeout = 10000 });
    }

    // E2E scope: proves the authenticated navbar characters link reaches the characters page UI.
    // Cheaper lanes cannot prove this because it depends on browser navigation and auth-scoped rendering.
    // Shared data: read-only.
    [Fact]
    public async Task NavbarCharactersLink_Click_NavigatesToCharactersPage()
    {
        var authContext = await AuthHelper.AuthenticatedContextAsync(
            fixture.Stack.Browser,
            fixture.Stack.ApiBaseUrl,
            fixture.Stack.AppBaseUrl);
        var authPage = await authContext.NewPageAsync();

        try
        {
            await authPage.RouteAsync("**/api/v1/battlenet/character-portraits", async route =>
            {
                await route.FulfillAsync(new()
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = "{\"portraits\":{}}",
                });
            });

            await authPage.GotoAsync($"{fixture.Stack.AppBaseUrl}/runs");

            var navBar = new NavBar(authPage);
            await Assertions.Expect(navBar.CharactersLink).ToBeVisibleAsync(new() { Timeout = 10000 });

            await navBar.CharactersLink.ClickAsync();

            // Prove the link reached the destination UI, not just the URL.
            var charactersPage = new CharactersPage(authPage);
            await Assertions.Expect(charactersPage.Heading).ToBeVisibleAsync(new() { Timeout = 15000 });
            await Assertions.Expect(authPage).ToHaveURLAsync(
                new System.Text.RegularExpressions.Regex(@"/characters$"),
                new() { Timeout = 10000 });
        }
        finally
        {
            await authContext.CloseAsync();
        }
    }

    // E2E scope: proves the authenticated navbar guild link reaches the guild page UI.
    // Cheaper lanes cannot prove this because it depends on browser navigation and auth-scoped rendering.
    // Shared data: read-only.
    [Fact]
    public async Task NavbarGuildLink_Click_NavigatesToGuildPage()
    {
        var authContext = await AuthHelper.AuthenticatedContextAsync(
            fixture.Stack.Browser,
            fixture.Stack.ApiBaseUrl,
            fixture.Stack.AppBaseUrl);
        var authPage = await authContext.NewPageAsync();

        try
        {
            await authPage.GotoAsync($"{fixture.Stack.AppBaseUrl}/runs");

            var navBar = new NavBar(authPage);
            await Assertions.Expect(navBar.GuildLink).ToBeVisibleAsync(new() { Timeout = 10000 });

            await navBar.GuildLink.ClickAsync();

            var guildPage = new GuildPage(authPage);
            await Assertions.Expect(guildPage.Heading).ToBeVisibleAsync(new() { Timeout = 15000 });
            await Assertions.Expect(authPage).ToHaveURLAsync(
                new System.Text.RegularExpressions.Regex(@"/guild$"),
                new() { Timeout = 10000 });
        }
        finally
        {
            await authContext.CloseAsync();
        }
    }
}
