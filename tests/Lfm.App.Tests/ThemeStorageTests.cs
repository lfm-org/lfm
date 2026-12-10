// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Lfm.App.Services;
using Microsoft.FluentUI.AspNetCore.Components;
using Xunit;

namespace Lfm.App.Tests;

public class ThemeStorageTests
{
    [Theory]
    // Shape written by Fluent UI v4's FluentDesignTheme before the v5 migration.
    [InlineData("{\"mode\":\"dark\",\"primaryColor\":null,\"neutralColor\":null}", ThemeMode.Dark)]
    [InlineData("{\"mode\":\"light\",\"primaryColor\":null,\"neutralColor\":null}", ThemeMode.Light)]
    // Shape written by ThemeStorage.Serialize.
    [InlineData("{\"mode\":\"light\"}", ThemeMode.Light)]
    [InlineData("{\"mode\":\"Dark\"}", ThemeMode.Dark)]
    // Bare values.
    [InlineData("light", ThemeMode.Light)]
    [InlineData("dark", ThemeMode.Dark)]
    public void TryParse_Reads_Stored_Mode(string stored, ThemeMode expected)
    {
        Assert.True(ThemeStorage.TryParse(stored, out var mode));
        Assert.Equal(expected, mode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{\"mode\":null,\"primaryColor\":null}")]
    [InlineData("{\"mode\":\"system\"}")]
    [InlineData("{}")]
    [InlineData("[\"dark\"]")]
    [InlineData("{not json")]
    [InlineData("purple")]
    public void TryParse_Rejects_Missing_Or_Unknown_Values(string? stored)
    {
        Assert.False(ThemeStorage.TryParse(stored, out var mode));
        Assert.Equal(ThemeMode.Dark, mode);
    }

    [Theory]
    [InlineData(ThemeMode.Light, "{\"mode\":\"light\"}")]
    [InlineData(ThemeMode.Dark, "{\"mode\":\"dark\"}")]
    public void Serialize_Writes_Mode_Json(ThemeMode mode, string expected)
    {
        Assert.Equal(expected, ThemeStorage.Serialize(mode));
    }

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void Serialize_Round_Trips_Through_TryParse(ThemeMode mode)
    {
        Assert.True(ThemeStorage.TryParse(ThemeStorage.Serialize(mode), out var parsed));
        Assert.Equal(mode, parsed);
    }
}
