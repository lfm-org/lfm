// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Microsoft.Playwright;

namespace Lfm.E2E.Pages;

public class GuildPage(IPage page)
{
    private readonly IPage _page = page;

    // Page heading rendered by FluentText As=H1. Level 1 disambiguates it from nav links.
    public ILocator Heading =>
        _page.GetByRole(AriaRole.Heading, new() { Name = "Guild", Exact = true, Level = 1 });

    // The guild name heading rendered inside the card (H4)
    public ILocator GuildNameHeading =>
        _page.GetByRole(AriaRole.Heading, new() { Name = "Test Guild" });

    public ILocator SummaryHeading =>
        _page.GetByRole(AriaRole.Heading, new() { Name = "Guild summary" });

    public ILocator SettingsHeading =>
        _page.GetByRole(AriaRole.Heading, new() { Name = "Guild settings" });

    // "No guild found" card when the raider has no guild
    public ILocator NoGuildCard =>
        _page.GetByText("No guild found");

    public async Task GotoAsync(string appBaseUrl)
    {
        await _page.GotoAsync($"{appBaseUrl}/guild",
            new() { WaitUntil = WaitUntilState.NetworkIdle });
    }

    public async Task<bool> IsLoadedAsync()
    {
        return await Heading.IsVisibleAsync();
    }
}
