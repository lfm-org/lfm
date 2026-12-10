// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Lfm.App.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;
using Moq;
using Xunit;

namespace Lfm.App.Tests;

public class ToastHelperTests
{
    // The real Fluent notification service faults the toast task when no
    // FluentToastProvider is rendered. ToastHelper does not await that task,
    // so it must observe the fault and log it rather than drop it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Faulted_Toast_Task_Is_Logged(bool success)
    {
        var sink = new CapturingLoggerProvider();
        using var provider = new ServiceCollection()
            .AddLogging(b => b.AddProvider(sink))
            .AddSingleton(Mock.Of<IJSRuntime>())
            .AddFluentUIComponents()
            .AddScoped<ToastHelper>()
            .BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sut = scope.ServiceProvider.GetRequiredService<ToastHelper>();

        if (success)
            sut.ShowSuccess("Saved");
        else
            sut.ShowError("Failed");

        var entry = Assert.Single(sink.Entries, e => e.Category == typeof(ToastHelper).FullName);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.NotNull(entry.Exception);
    }

    private sealed record LogEntry(string Category, LogLevel Level, Exception? Exception);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<LogEntry> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Entries);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(string category, List<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (entries)
                entries.Add(new LogEntry(category, logLevel, exception));
        }
    }
}

public class ToastHelperRenderingTests : ComponentTestBase
{
    // ToastHelper passes the text as the v5 toast title, as v4's
    // ShowSuccess/ShowError(title) did. The title labels the toast for
    // assistive tech; a body-only toast would have no accessible name.
    [Fact]
    public void Toast_Text_Is_The_Title_That_Labels_The_Toast()
    {
        var cut = Render<FluentToastProvider>();

        Services.GetRequiredService<ToastHelper>().ShowError("Could not save.");

        cut.WaitForAssertion(() =>
        {
            var toast = cut.Find("fluent-toast-b");
            var title = cut.Find("fluent-toast-b [slot='title']");
            Assert.Equal("Could not save.", title.TextContent.Trim());
            Assert.Equal(title.Id, toast.GetAttribute("aria-labelledby"));
            Assert.Empty(cut.FindAll("fluent-toast-b [id$='-body']"));
        });
    }
}
