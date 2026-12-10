// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Lfm.E2E.Pages;

/// <summary>
/// Role-style locators for Fluent UI v5 web components.
/// </summary>
/// <remarks>
/// Fluent UI v5 renders <c>fluent-button</c>, <c>fluent-link</c> and
/// <c>fluent-anchor-button</c> without an inner native control and exposes
/// their ARIA role through <c>ElementInternals</c>. Browsers put those roles in
/// the accessibility tree, but Playwright's role engine only reads DOM
/// attributes, so <c>GetByRole</c> misses them. These helpers match native or
/// explicit-role elements through <c>GetByRole</c> and the Fluent hosts by
/// their text, keeping the accessible-name contract of the old locators.
/// </remarks>
public static class FluentLocators
{
    private const string ButtonHosts = "fluent-button";
    private const string LinkHosts = "fluent-link, fluent-anchor-button";

    public static ILocator FluentButton(this IPage page, string name, bool exact = false) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = exact })
            .Or(page.Locator(ButtonHosts).Filter(new() { HasTextRegex = NameRegex(name, exact), Visible = true }));

    public static ILocator FluentButton(this IPage page, Regex name) =>
        page.GetByRole(AriaRole.Button, new() { NameRegex = name })
            .Or(page.Locator(ButtonHosts).Filter(new() { HasTextRegex = name, Visible = true }));

    public static ILocator FluentButton(this ILocator scope, string name, bool exact = false) =>
        scope.GetByRole(AriaRole.Button, new() { Name = name, Exact = exact })
            .Or(scope.Locator(ButtonHosts).Filter(new() { HasTextRegex = NameRegex(name, exact), Visible = true }));

    public static ILocator FluentLink(this IPage page, string name, bool exact = false) =>
        page.GetByRole(AriaRole.Link, new() { Name = name, Exact = exact })
            .Or(page.Locator(LinkHosts).Filter(new() { HasTextRegex = NameRegex(name, exact), Visible = true }));

    /// <summary>
    /// Exact-text match for a <c>fluent-label</c>. Its shadow DOM holds a hidden
    /// required-marker span (<c>*</c>), so Playwright reads the text as
    /// <c>Name*</c> and <c>GetByText(name, Exact = true)</c> misses it.
    /// </summary>
    public static ILocator FluentLabel(this IPage page, string text) =>
        page.Locator("fluent-label").Filter(new()
        {
            HasTextRegex = new Regex($@"^\s*{Regex.Escape(text)}\s*\*?\s*$"),
        });

    /// <summary>
    /// Fluent hosts carry <c>disabled</c> as an attribute; Playwright's
    /// enabled/disabled checks only honour it on native form controls.
    /// </summary>
    public static async Task ExpectEnabledAsync(ILocator control, float timeout = 5000)
    {
        await Assertions.Expect(control).ToBeEnabledAsync(new() { Timeout = timeout });
        await Assertions.Expect(control).Not.ToHaveAttributeAsync(
            "disabled", new Regex(".*"), new() { Timeout = timeout });
    }

    private static Regex NameRegex(string name, bool exact) =>
        exact
            ? new Regex($@"^\s*{Regex.Escape(name)}\s*$")
            : new Regex(Regex.Escape(name), RegexOptions.IgnoreCase);
}
