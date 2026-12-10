// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using System.Text.Json;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Lfm.App.Services;

/// <summary>
/// Reads and writes the persisted theme choice in <c>localStorage["lfm-theme"]</c>.
/// The value keeps the JSON shape Fluent UI v4's <c>FluentDesignTheme</c> wrote
/// (<c>{"mode":"dark"}</c>) so choices saved before the v5 migration still load.
/// </summary>
public static class ThemeStorage
{
    /// <summary>
    /// Parses a stored value. Returns <see langword="false"/> when nothing usable is
    /// stored, so the caller falls back to the browser's colour-scheme preference.
    /// </summary>
    public static bool TryParse(string? stored, out ThemeMode mode)
    {
        mode = ThemeMode.Dark;
        if (string.IsNullOrWhiteSpace(stored))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(stored);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("mode", out var value) &&
                value.ValueKind == JsonValueKind.String)
            {
                return TryParseMode(value.GetString(), out mode);
            }
        }
        catch (JsonException)
        {
            // Not JSON: fall through to the bare-value form below.
        }

        return TryParseMode(stored, out mode);
    }

    /// <summary>Serializes a mode in the persisted JSON shape.</summary>
    public static string Serialize(ThemeMode mode) =>
        JsonSerializer.Serialize(new Dictionary<string, string> { ["mode"] = ToValue(mode) });

    private static bool TryParseMode(string? value, out ThemeMode mode)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "dark":
                mode = ThemeMode.Dark;
                return true;
            case "light":
                mode = ThemeMode.Light;
                return true;
            default:
                mode = ThemeMode.Dark;
                return false;
        }
    }

    private static string ToValue(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => "light",
        ThemeMode.Dark => "dark",
        _ => "system",
    };
}
