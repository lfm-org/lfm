// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Deque.AxeCore.Commons;
using Lfm.E2E.Helpers;
using Lfm.E2E.Infrastructure;
using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace Lfm.E2E.Specs;

[Trait("Category", E2ELanes.Accessibility)]
public sealed class AccessibilityHelperSpec(ITestOutputHelper output) : IAsyncLifetime
{
    // Two hosts share one selector; only the first is disabled.
    private const string AmbiguousHosts =
        """
        <main>
          <fluent-probe class="probe" disabled>Disabled</fluent-probe>
          <fluent-probe class="probe">Enabled</fluent-probe>
          <fluent-probe id="lone" disabled>Lone</fluent-probe>
        </main>
        """;

    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IPage? _page;

    public async Task InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        var chromiumExecutablePath = Environment.GetEnvironmentVariable("LFM_E2E_CHROMIUM_PATH");
        _browser = await _playwright.Chromium.LaunchAsync(new()
        {
            Headless = true,
            ExecutablePath = string.IsNullOrWhiteSpace(chromiumExecutablePath) ? null : chromiumExecutablePath,
        });
        _page = await _browser.NewPageAsync();
        await _page.SetContentAsync(AmbiguousHosts);
    }

    public async Task DisposeAsync()
    {
        if (_browser is not null)
            await _browser.CloseAsync();
        _playwright?.Dispose();
    }

    [Fact]
    public async Task ColorContrastExemption_AppliesToUniqueDisabledFluentHost()
    {
        var kept = await FilterAsync(["#lone", "span"]);

        Assert.Empty(kept);
    }

    [Fact]
    public async Task ColorContrastExemption_KeepsNodeWhenHostSelectorIsAmbiguous()
    {
        var kept = await FilterAsync(["fluent-probe.probe", "span"]);

        Assert.Single(kept);
    }

    [Fact]
    public async Task ColorContrastExemption_KeepsNodeInsideNestedFrame()
    {
        // The first frame entry names an iframe inside a disabled host, but the
        // node itself lives in the iframe's document, which the top-level
        // document query cannot inspect.
        var kept = await FilterAsync(["#lone", "iframe"], ["fluent-button", "span"]);

        Assert.Single(kept);
    }

    private Task<List<AxeResultNode>> FilterAsync(params string[][] frameShadowSelectors) =>
        AccessibilityHelper.WithoutDisabledFluentControlsAsync(
            _page!,
            output,
            [new AxeResultNode { Target = AxeSelector.FromFrameShadowSelectors(
                frameShadowSelectors.Select(IList<string> (path) => path).ToList()) }]);
}
