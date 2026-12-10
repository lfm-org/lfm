// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using System.Text.RegularExpressions;
using Xunit;

namespace Lfm.App.Tests;

public class FluentTokenCssContractTests
{
    // Fluent UI v4 (FAST) design tokens. Fluent UI v5 no longer defines them, so a
    // leftover reference resolves to nothing: borders vanish and colours fall back
    // to inherited values without any build or runtime error.
    private static readonly Regex LegacyToken = new(
        @"var\(--(?:neutral-|accent-|fill-color|stroke-width|design-unit|type-ramp-|" +
        @"base-height-multiplier|control-corner-radius|layer-corner-radius|body-font|" +
        @"foreground-on-accent|focus-stroke-|(?:error|warning|success|info)(?=[\s,)]))",
        RegexOptions.CultureInvariant);

    [Fact]
    public void App_styles_and_markup_do_not_reference_fluent_v4_tokens()
    {
        var appRoot = FindRepoDirectory("app");
        var offenders = Directory
            .EnumerateFiles(appRoot, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".css", StringComparison.Ordinal)
                || path.EndsWith(".razor", StringComparison.Ordinal)
                || path.EndsWith(".html", StringComparison.Ordinal))
            .Where(path => !IsBuildOutput(appRoot, path))
            .SelectMany(path => File.ReadLines(path)
                .Select((line, index) => (path, line, number: index + 1)))
            .Where(entry => LegacyToken.IsMatch(entry.line))
            .Select(entry => $"{Path.GetRelativePath(appRoot, entry.path)}:{entry.number}: {entry.line.Trim()}")
            .ToArray();

        Assert.True(
            offenders.Length == 0,
            "Fluent UI v4 tokens are undefined under v5:\n" + string.Join("\n", offenders));
    }

    private static bool IsBuildOutput(string appRoot, string path)
    {
        var relative = Path.GetRelativePath(appRoot, path);
        var first = relative.Split(Path.DirectorySeparatorChar)[0];
        return first is "bin" or "obj" or "publish";
    }

    private static string FindRepoDirectory(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory != null)
        {
            var candidate = Path.Combine(directory.FullName, name);
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(directory.FullName, "lfm.sln")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException($"Could not find repository directory {name}.");
    }
}
