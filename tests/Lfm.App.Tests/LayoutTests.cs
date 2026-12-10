// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Bunit;
using Bunit.TestDoubles;
using Lfm.App.Auth;
using Lfm.App.Layout;
using Lfm.App.Services;
using Lfm.App.i18n;
using Lfm.Contracts.Characters;
using Lfm.Contracts.Media;
using Lfm.Contracts.Me;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Lfm.App.Tests;

public class LayoutTests : ComponentTestBase
{
    private static string CachedMediaUrl(string sourceUrl) =>
        $"http://localhost:7071/api/v1/wow/media/cache?source={BlizzardMediaCache.EncodeSource(sourceUrl)}";

    // Matches a whole declaration inside one rule block, so "inline-size" does
    // not match "min-inline-size".
    private static void AssertDeclaration(string rule, string declaration) =>
        Assert.Matches($@"(?m)^\s*{Regex.Escape(declaration)}", rule);

    [Fact]
    public void MainLayout_Renders_App_Name()
    {
        this.AddAuthorization();
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        Assert.Contains(Loc("nav.logo"), cut.Markup);
    }

    [Fact]
    public void MainLayout_Shows_SignIn_When_Unauthenticated()
    {
        this.AddAuthorization();
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() => Assert.Contains(Loc("nav.signIn"), cut.Markup));
    }

    [Fact]
    public void MainLayout_Shows_Nav_Links_When_Authenticated()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains(Loc("nav.runs"), cut.Markup);
            Assert.Contains(Loc("nav.guild"), cut.Markup);
            Assert.Contains(Loc("nav.characters"), cut.Markup);
        });
    }

    [Fact]
    public void MainLayout_Marks_Current_Desktop_Nav_Link()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        nav.NavigateTo("/guild");

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() =>
        {
            var active = cut.Find($".desktop-nav {FluentLinkSelector}.nav-link--active");
            Assert.Contains(Loc("nav.guild"), active.TextContent);
            Assert.Equal("page", active.GetAttribute("aria-current"));
        });
    }

    [Fact]
    public void MainLayout_Shows_Sign_Out_When_Authenticated()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() => Assert.Contains(Loc("nav.signOut"), cut.Markup));
    }

    [Fact]
    public void MainLayout_Renders_Body_Content()
    {
        this.AddAuthorization();
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "unique-page-marker")));

        Assert.Contains("unique-page-marker", cut.Markup);
    }

    [Fact]
    public void MainLayout_Renders_Footer_With_Language_Toggle()
    {
        this.AddAuthorization();
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        Assert.Contains(Loc("footer.privacyPolicy"), cut.Markup);
        Assert.Contains(Loc("locale.en"), cut.Markup);
        Assert.Contains(Loc("locale.fi"), cut.Markup);
    }

    [Fact]
    public void MainLayout_Marks_Current_Footer_Language()
    {
        this.AddAuthorization();
        SetTestLocale("fi");

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        var activeLanguage = cut.Find("fluent-button.footer-language--active");
        Assert.Equal("true", activeLanguage.GetAttribute("aria-pressed"));
        Assert.Contains(Loc("locale.fi"), activeLanguage.TextContent);
    }

    [Fact]
    public async Task MainLayout_Footer_Language_Click_Renders_After_Locale_File_Loads()
    {
        this.AddAuthorization();
        var localeService = new LocaleService();
        using var handler = new DeferredLocaleHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var localizer = new JsonStringLocalizer(http, localeService);
        await localizer.LoadLocaleAsync("en");
        Services.RemoveAll<ILocaleService>();
        Services.RemoveAll<IStringLocalizer>();
        Services.AddSingleton<ILocaleService>(localeService);
        Services.AddSingleton<IStringLocalizer>(localizer);

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        Assert.Contains("Privacy Notice", cut.Markup);

        cut.Find("fluent-button[title='FI']").Click();
        await handler.WaitForFinnishRequestAsync();
        Assert.DoesNotContain("Tietosuojaseloste", cut.Markup);

        handler.ReleaseFinnishLocale();

        cut.WaitForAssertion(() => Assert.Contains("Tietosuojaseloste", cut.Markup));
    }

    [Fact]
    public void MainLayout_Footer_Language_Click_Persists_Authenticated_User_Locale()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");
        var meClient = new RecordingMeClient(new UpdateMeResponse("fi"));
        Services.RemoveAll<IMeClient>();
        Services.AddSingleton<IMeClient>(meClient);

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.Find("fluent-button[title='FI']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("fi", meClient.LastLocale);
            Assert.Equal(1, meClient.UpdateCalls);
        });
    }

    [Fact]
    public void MainLayout_Footer_Language_Click_Does_Not_Persist_Anonymous_Locale()
    {
        this.AddAuthorization();
        var meClient = new RecordingMeClient(new UpdateMeResponse("fi"));
        Services.RemoveAll<IMeClient>();
        Services.AddSingleton<IMeClient>(meClient);

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.Find("fluent-button[title='FI']").Click();

        cut.WaitForAssertion(() =>
        {
            var localeService = Services.GetRequiredService<ILocaleService>();
            Assert.Equal("fi", localeService.CurrentLocale);
        });
        Assert.Equal(0, meClient.UpdateCalls);
    }

    [Fact]
    public void MainLayout_Renders_Skip_To_Content_Link()
    {
        this.AddAuthorization();
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        Assert.Contains(Loc("a11y.skipToContent"), cut.Markup);
    }

    [Fact]
    public void MainLayout_Renders_Theme_Toggle_Button()
    {
        this.AddAuthorization();
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        var toggle = cut.Find("fluent-button[aria-label*='mode']");
        Assert.NotNull(toggle);
    }

    [Fact]
    public void MainLayout_Default_Dark_Mode_Shows_Switch_To_Light_Tooltip()
    {
        this.AddAuthorization();
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        var toggle = cut.Find("fluent-button[aria-label='Switch to light mode']");
        Assert.NotNull(toggle);
    }

    [Fact]
    public void MainLayout_Desktop_Nav_Is_A_Plain_Div_So_Display_None_Wins_On_Mobile()
    {
        // The desktop nav must be a plain <div class="desktop-nav"> — wrapping
        // it in a FluentStack injects inline display:flex, which would outrank
        // the `.desktop-nav { display: none }` rule at narrow viewports and
        // cause both the desktop links and the hamburger to render at the same
        // time on mobile (the bug the screenshot was pointing at).
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() =>
        {
            var desktopNav = cut.Find("div.desktop-nav");
            Assert.Equal("div", desktopNav.TagName, ignoreCase: true);
        });
    }

    [Fact]
    public void MainLayout_Shows_Mobile_Nav_Toggle_Button_When_Authenticated()
    {
        // The hamburger is what users tap on narrow viewports once the
        // desktop nav hides. Its accessible state must expose the controlled
        // navigation region and whether the disclosure is open.
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() =>
        {
            var toggle = cut.Find(".mobile-nav-toggle");
            var mobileNav = cut.Find("nav#mobile-navigation.mobile-menu");

            Assert.NotNull(toggle);
            Assert.NotNull(mobileNav);
            Assert.False(string.IsNullOrWhiteSpace(toggle.GetAttribute("aria-label")));
            Assert.Equal("mobile-navigation", toggle.GetAttribute("aria-controls"));
            Assert.Equal("false", toggle.GetAttribute("aria-expanded"));
        });

        cut.Find(".mobile-nav-toggle").Click();

        cut.WaitForAssertion(() =>
        {
            var toggle = cut.Find(".mobile-nav-toggle");
            Assert.Equal("true", toggle.GetAttribute("aria-expanded"));
        });
    }

    [Fact]
    public void MainLayout_Renders_Account_Menu_Button_With_Selected_Character_Name()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");
        auth.SetClaims(
            new Claim(AppAuthenticationStateProvider.SelectedCharacterNameClaim, "Aelrin"),
            new Claim(
                AppAuthenticationStateProvider.SelectedCharacterPortraitUrlClaim,
                "https://render.worldofwarcraft.com/eu/aelrin-avatar.jpg"));

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find("fluent-button.account-menu-trigger");
            Assert.Contains("Aelrin", trigger.TextContent);
            Assert.Equal("Account menu for Aelrin", trigger.GetAttribute("aria-label"));
            Assert.Contains(CachedMediaUrl("https://render.worldofwarcraft.com/eu/aelrin-avatar.jpg"), cut.Markup);
            Assert.DoesNotContain("https://render.worldofwarcraft.com/eu/aelrin-avatar.jpg", cut.Markup);
        });
    }

    [Fact]
    public void MainLayout_Account_Menu_Button_Groups_Avatar_And_Name_For_Alignment()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");
        auth.SetClaims(
            new Claim(AppAuthenticationStateProvider.SelectedCharacterNameClaim, "Aelrin"),
            new Claim(
                AppAuthenticationStateProvider.SelectedCharacterPortraitUrlClaim,
                "https://render.worldofwarcraft.com/eu/aelrin-avatar.jpg"));

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find("fluent-button.account-menu-trigger");
            var content = trigger.QuerySelector(".account-menu-trigger__content");

            Assert.NotNull(content);
            Assert.NotNull(content.QuerySelector("img.account-avatar"));
            Assert.NotNull(content.QuerySelector(".account-character-name"));
        });
    }

    [Fact]
    public void MainLayout_Account_Toolbar_Controls_Use_Compact_Chrome()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");
        auth.SetClaims(
            new Claim(AppAuthenticationStateProvider.SelectedCharacterNameClaim, "Aelrin"),
            new Claim(
                AppAuthenticationStateProvider.SelectedCharacterPortraitUrlClaim,
                "https://render.worldofwarcraft.com/eu/aelrin-avatar.jpg"));

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(cut.Find("fluent-button.toolbar-icon-button[aria-label='Switch to light mode']"));
            Assert.NotNull(cut.Find("fluent-button.account-menu-trigger"));
            var iconRule = MessageBarCssContractTests.ExtractRule(cut.Markup, "fluent-button.toolbar-icon-button {");
            AssertDeclaration(iconRule, "inline-size: 32px;");
            AssertDeclaration(iconRule, "block-size: 32px;");
            var triggerRule = MessageBarCssContractTests.ExtractRule(cut.Markup, "fluent-button.account-menu-trigger {");
            AssertDeclaration(triggerRule, "padding-inline: 4px 8px;");
            AssertDeclaration(triggerRule, "padding-block: 2px;");
        });
    }

    [Fact]
    public void MainLayout_Account_Disclosure_Does_Not_Advertise_Menu_Pattern()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");
        auth.SetClaims(new Claim(AppAuthenticationStateProvider.SelectedCharacterNameClaim, "Aelrin"));

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() =>
        {
            var trigger = cut.Find("fluent-button.account-menu-trigger");
            Assert.Null(trigger.GetAttribute("aria-haspopup"));
            Assert.Empty(cut.FindAll("[role='menu']"));
            Assert.Empty(cut.FindAll("[role='menuitem']"));
        });
    }

    [Fact]
    public void MainLayout_Keeps_Theme_Locale_Source_And_Sign_Out_Controls_With_Account_Menu()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");
        auth.SetClaims(new Claim(AppAuthenticationStateProvider.SelectedCharacterNameClaim, "Aelrin"));

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(cut.Find(".mobile-nav-toggle"));
            Assert.NotNull(cut.Find("fluent-button[aria-label='Switch to light mode']"));
            Assert.Contains(Loc("footer.source"), cut.Markup);
            Assert.Contains(Loc("locale.en"), cut.Markup);
            Assert.Contains(Loc("locale.fi"), cut.Markup);
            Assert.Contains(Loc("nav.signOut"), cut.Markup);
        });
    }

    [Fact]
    public void MainLayout_Account_Menu_Hides_Admin_Item_For_Non_Site_Admins()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("player#1234");
        auth.SetClaims(new Claim(AppAuthenticationStateProvider.SelectedCharacterNameClaim, "Aelrin"));

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() => Assert.DoesNotContain("/admin/reference", cut.Markup));
    }

    [Fact]
    public void MainLayout_Account_Menu_Shows_Admin_Item_For_Site_Admins()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("admin#1234");
        auth.SetRoles("SiteAdmin");
        auth.SetClaims(new Claim(AppAuthenticationStateProvider.SelectedCharacterNameClaim, "Aelrin"));

        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        cut.WaitForAssertion(() => Assert.Contains("/admin/reference", cut.Markup));
    }

    [Fact]
    public void MainLayout_Main_Element_Has_Ref_For_Focus_Management()
    {
        this.AddAuthorization();
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        // The <main> must exist and be focusable (tabindex=-1).
        var main = cut.Find("main#main-content");
        Assert.NotNull(main);
        Assert.Equal("-1", main.GetAttribute("tabindex"));
        // The FocusOnNavigate component with Selector="h1" must be gone — focus is now driven by MainLayout's LocationChanged handler.
        Assert.DoesNotContain("FocusOnNavigate", cut.Markup);
    }

    [Fact]
    public void MainLayout_Main_Content_Uses_Centered_Readable_Rail()
    {
        this.AddAuthorization();
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        var main = cut.Find("main#main-content.app-main");

        Assert.Contains("page content", main.TextContent);
        Assert.Contains(".app-main", cut.Markup);
        Assert.Contains("inline-size: min(100%, 90rem);", cut.Markup);
        Assert.Contains("margin-inline: auto;", cut.Markup);
        Assert.Contains("box-sizing: border-box;", cut.Markup);
        Assert.Contains("padding-inline: 16px;", cut.Markup);
    }

    [Fact]
    public void MainLayout_Locale_Change_Survives_JSDisconnectedException()
    {
        // Regression: HandleLocaleChanged is `async void` and crosses JS interop.
        // An unhandled JSDisconnectedException during teardown would escape to
        // the SynchronizationContext and crash the WASM circuit. The handler
        // must catch it.
        this.AddAuthorization();
        // Render first (under default Loose JSInterop, the initial-render
        // lfmSetDocumentLang call succeeds), then arm the exception for the
        // subsequent locale-change call.
        var cut = Render<MainLayout>(p =>
            p.Add(x => x.Body, builder => builder.AddContent(0, "page content")));

        JSInterop.SetupVoid("lfmSetDocumentLang", "fi")
            .SetException(new Microsoft.JSInterop.JSDisconnectedException("test: channel disposed"));

        var localeService = Services.GetRequiredService<ILocaleService>();

        // Triggering the locale change fires HandleLocaleChanged. The handler
        // is async void; without the try/catch, the JSDisconnectedException
        // raised by the test's strict JSInterop setup propagates out of the
        // event invocation. With the fix it is swallowed.
        Exception? caught = null;
        try
        {
            localeService.SetLocale("fi");
        }
        catch (Exception ex)
        {
            caught = ex;
        }
        Assert.Null(caught);
    }

    private sealed class DeferredLocaleHandler : HttpMessageHandler
    {
        private readonly TaskCompletionSource _finnishRequested =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _releaseFinnish =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task WaitForFinnishRequestAsync() => _finnishRequested.Task;

        public void ReleaseFinnishLocale() => _releaseFinnish.TrySetResult();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var locale = Path.GetFileNameWithoutExtension(request.RequestUri?.AbsolutePath);
            if (locale == "fi")
            {
                _finnishRequested.TrySetResult();
                await _releaseFinnish.Task.WaitAsync(cancellationToken);
            }

            var strings = locale switch
            {
                "fi" => new Dictionary<string, string>
                {
                    ["a11y.skipToContent"] = "Siirry sisaltoon",
                    ["footer.privacyPolicy"] = "Tietosuojaseloste",
                    ["footer.source"] = "Lahdekoodi",
                    ["locale.en"] = "EN",
                    ["locale.fi"] = "FI",
                    ["nav.logo"] = "LFM",
                    ["nav.signIn"] = "Kirjaudu",
                    ["theme.switchToDark"] = "Vaihda tummaan tilaan",
                    ["theme.switchToLight"] = "Vaihda vaaleaan tilaan",
                },
                _ => new Dictionary<string, string>
                {
                    ["a11y.skipToContent"] = "Skip to content",
                    ["footer.privacyPolicy"] = "Privacy Notice",
                    ["footer.source"] = "Source",
                    ["locale.en"] = "EN",
                    ["locale.fi"] = "FI",
                    ["nav.logo"] = "LFM",
                    ["nav.signIn"] = "Sign in",
                    ["theme.switchToDark"] = "Switch to dark mode",
                    ["theme.switchToLight"] = "Switch to light mode",
                },
            };

            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(strings)),
            };
        }
    }

    private sealed class RecordingMeClient(UpdateMeResponse? updateResponse) : IMeClient
    {
        public int UpdateCalls { get; private set; }
        public string? LastLocale { get; private set; }

        public Task<MeResponse?> GetAsync(CancellationToken ct) =>
            Task.FromResult<MeResponse?>(null);

        public Task<UpdateMeResponse?> UpdateAsync(UpdateMeRequest request, CancellationToken ct)
        {
            UpdateCalls++;
            LastLocale = request.Locale;
            return Task.FromResult(updateResponse);
        }

        public Task<bool> SelectCharacterAsync(string id, CancellationToken ct) =>
            Task.FromResult(false);

        public Task<bool> DeleteAsync(CancellationToken ct) =>
            Task.FromResult(false);

        public Task<CharacterDto?> EnrichCharacterAsync(string id, CancellationToken ct) =>
            Task.FromResult<CharacterDto?>(null);
    }
}
