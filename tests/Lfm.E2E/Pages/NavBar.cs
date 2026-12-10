// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Microsoft.Playwright;

namespace Lfm.E2E.Pages;

public class NavBar(IPage page)
{
    private readonly IPage _page = page;

    public ILocator AccountMenuButton =>
        _page.Locator(".account-menu-trigger");

    public ILocator SignOutButton =>
        _page.Locator(".account-menu").FluentButton("Sign Out");

    public ILocator SignInLink =>
        _page.Locator("fluent-link[href='/login']");

    // Located by class, not role or visible text: hidden-state assertions must
    // not pass just because the locator matches nothing.
    public ILocator MobileNavToggle =>
        _page.Locator("fluent-button.mobile-nav-toggle");

    public ILocator RunsLink =>
        _page.FluentLink("Runs", exact: true);

    public ILocator GuildLink =>
        _page.FluentLink("Guild", exact: true);

    public ILocator CharactersLink =>
        _page.FluentLink("Characters", exact: true);

    public async Task<bool> IsSignOutVisibleAsync()
    {
        return await SignOutButton.IsVisibleAsync();
    }

    public async Task ClickSignOutAsync()
    {
        await AccountMenuButton.ClickAsync();
        await SignOutButton.ClickAsync();
    }
}
