// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace Lfm.E2E.Helpers;

/// <summary>
/// Wraps Deque axe-core WCAG 2.2 AA scans with structured violation output.
/// </summary>
public static class AccessibilityHelper
{
    private static readonly AxeRunOptions WcagOptions = new()
    {
        RunOnly = new RunOnlyOptions
        {
            Type = "tag",
            Values = ["wcag2a", "wcag2aa", "wcag22aa"],
        },
    };

    /// <summary>
    /// Performs a user interaction and then re-runs the WCAG 2.2 AA scan,
    /// catching violations introduced by dynamic content (modals, dropdowns,
    /// dirty form state, focus traps) that a load-time scan cannot see.
    /// Most real a11y bugs live after the first interaction (`E-HC-A2`).
    /// </summary>
    /// <param name="page">The Playwright page to scan.</param>
    /// <param name="output">xUnit test output helper.</param>
    /// <param name="context">Human-readable label included in the assertion message — typically describes the post-interaction state.</param>
    /// <param name="interaction">The interaction to perform before scanning.</param>
    public static async Task ScanAfterAsync(
        IPage page,
        ITestOutputHelper output,
        string context,
        Func<Task> interaction)
    {
        await interaction();
        await ScanAndAssert(page, output, context);
    }

    /// <summary>
    /// Runs an axe-core scan on the current page with WCAG 2.2 AA tags and
    /// asserts there are zero violations. Violation details are written to
    /// <paramref name="output"/> for easy debugging in test output.
    /// </summary>
    /// <param name="page">The Playwright page to scan.</param>
    /// <param name="output">xUnit test output helper.</param>
    /// <param name="context">Optional human-readable label included in the assertion message.</param>
    public static async Task ScanAndAssert(IPage page, ITestOutputHelper output, string? context = null)
    {
        var results = await page.RunAxe(WcagOptions);
        var violationCount = 0;
        var exemptCount = 0;

        foreach (var v in results.Violations)
        {
            var nodes = v.Id == "color-contrast"
                ? await WithoutDisabledFluentControlsAsync(page, output, v.Nodes)
                : v.Nodes.ToList();
            exemptCount += v.Nodes.Count() - nodes.Count;
            if (nodes.Count == 0)
            {
                continue;
            }

            violationCount++;
            output.WriteLine($"[AXE VIOLATION] {v.Id} ({v.Impact})");
            output.WriteLine($"  Rule: {v.Description}");
            output.WriteLine($"  WCAG: {string.Join(", ", v.Tags)}");
            foreach (var node in nodes)
            {
                output.WriteLine($"  Target: {string.Join(" > ", node.Target)}");
                output.WriteLine($"  HTML: {node.Html}");
                var fixes = node.Any.Concat(node.All).Concat(node.None)
                    .Select(c => c.Message)
                    .Where(m => !string.IsNullOrWhiteSpace(m))
                    .Distinct();
                foreach (var fix in fixes)
                {
                    output.WriteLine($"  Fix: {fix}");
                }
            }
        }

        Assert.True(
            violationCount == 0,
            $"page {context ?? page.Url} has {violationCount} WCAG 2.2 AA violation rule(s) " +
            $"({exemptCount} disabled-Fluent color-contrast node(s) exempted)");
    }

    /// <summary>
    /// WCAG 1.4.3 exempts text in inactive (disabled) UI components, and axe
    /// already skips disabled native controls. Fluent UI v5 buttons have no
    /// inner native control: the disabled state lives on the
    /// <c>fluent-button</c> host while the text sits in its shadow DOM, so
    /// axe reports it. Drop only those color-contrast nodes whose shadow host
    /// is a disabled Fluent control.
    /// <para>
    /// The host selector must match exactly one element, so a stale or
    /// ambiguous selector never exempts an enabled control. Only nodes in the
    /// top-level document qualify: for a node inside an iframe the host lives
    /// in a nested document that a top-level query cannot reach, so those
    /// violations are kept (the app renders no iframes).
    /// </para>
    /// </summary>
    internal static async Task<List<AxeResultNode>> WithoutDisabledFluentControlsAsync(
        IPage page,
        ITestOutputHelper output,
        IEnumerable<AxeResultNode> nodes)
    {
        var kept = new List<AxeResultNode>();
        foreach (var node in nodes)
        {
            var frames = node.Target.FrameShadowSelectors;
            var shadowPath = frames is { Count: 1 } ? frames[0] : null;
            if (shadowPath is { Count: > 1 } &&
                await page.EvaluateAsync<bool>(DisabledFluentHostScript, shadowPath[0]))
            {
                output.WriteLine($"[AXE EXEMPT] color-contrast on disabled {shadowPath[0]}");
                continue;
            }

            kept.Add(node);
        }

        return kept;
    }

    private const string DisabledFluentHostScript =
        """
        selector => {
          const matches = document.querySelectorAll(selector);
          if (matches.length !== 1) return false;
          const host = matches[0];
          return host.localName.startsWith('fluent-') &&
            host.matches(':disabled, [disabled]');
        }
        """;
}
