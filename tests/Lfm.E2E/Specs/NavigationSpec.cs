// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using System.Text.Json;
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

    // E2E scope: proves the browser accessibility tree exposes role, name and
    // current-page state for Fluent v5 controls. Fluent sets roles through
    // ElementInternals, which Playwright's role engine and aria snapshots cannot
    // read, so FluentLocators fall back to tag plus text; this spec reads
    // Chromium's own tree over CDP with no fallback.
    // Shared data: read-only.
    [Fact]
    public async Task FluentControls_ExposeRoleNameAndCurrentPage_InAccessibilityTree()
    {
        await Page!.GotoAsync($"{fixture.Stack.AppBaseUrl}/", new() { WaitUntil = WaitUntilState.NetworkIdle });
        await FindAxNodeAsync(Page, "button", "Sign in with Battle.net");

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
            await authPage.GotoAsync($"{fixture.Stack.AppBaseUrl}/runs", new() { WaitUntil = WaitUntilState.NetworkIdle });

            var runs = await FindAxNodeAsync(authPage, "link", "Runs");
            var guild = await FindAxNodeAsync(authPage, "link", "Guild");
            var characters = await FindAxNodeAsync(authPage, "link", "Characters");

            // CDP does not report aria-current as an AX property, so read it
            // from the element backing each accessible link: that element is
            // the accessible object, not a shadow or inner anchor.
            Assert.Equal("fluent-link[aria-current=page]", await DescribeBackingElementAsync(authPage, runs));
            Assert.Equal("fluent-link[aria-current=]", await DescribeBackingElementAsync(authPage, guild));
            Assert.Equal("fluent-link[aria-current=]", await DescribeBackingElementAsync(authPage, characters));
        }
        finally
        {
            await authContext.CloseAsync();
        }
    }

    /// <summary>
    /// Waits for exactly one non-ignored node with <paramref name="role"/> and
    /// <paramref name="name"/> in Chromium's accessibility tree and returns its
    /// backend DOM node id.
    /// </summary>
    private async Task<int> FindAxNodeAsync(IPage page, string role, string name)
    {
        var cdp = await page.Context.NewCDPSessionAsync(page);
        var deadline = DateTime.UtcNow.AddSeconds(15);
        List<int> matches = [];
        while (DateTime.UtcNow < deadline)
        {
            var tree = await cdp.SendAsync("Accessibility.getFullAXTree");
            matches = tree!.Value.GetProperty("nodes").EnumerateArray()
                .Where(n => !n.GetProperty("ignored").GetBoolean()
                    && AxValue(n, "role") == role
                    && AxValue(n, "name") == name
                    && n.TryGetProperty("backendDOMNodeId", out _))
                .Select(n => n.GetProperty("backendDOMNodeId").GetInt32())
                .ToList();
            if (matches.Count > 0)
                break;
            await page.WaitForTimeoutAsync(250);
        }

        Output.WriteLine($"[AX] {role} \"{name}\": {matches.Count} node(s)");
        return Assert.Single(matches);
    }

    private static string? AxValue(JsonElement node, string property) =>
        node.TryGetProperty(property, out var value) && value.TryGetProperty("value", out var inner)
            ? inner.GetString()
            : null;

    private static async Task<string> DescribeBackingElementAsync(IPage page, int backendNodeId)
    {
        var cdp = await page.Context.NewCDPSessionAsync(page);
        var resolved = await cdp.SendAsync("DOM.resolveNode", new Dictionary<string, object>
        {
            ["backendNodeId"] = backendNodeId,
        });
        var objectId = resolved!.Value.GetProperty("object").GetProperty("objectId").GetString()!;
        var described = await cdp.SendAsync("Runtime.callFunctionOn", new Dictionary<string, object>
        {
            ["objectId"] = objectId,
            ["functionDeclaration"] =
                "function() { return `${this.localName}[aria-current=${this.getAttribute('aria-current') ?? ''}]`; }",
            ["returnByValue"] = true,
        });
        return described!.Value.GetProperty("result").GetProperty("value").GetString()!;
    }
}
