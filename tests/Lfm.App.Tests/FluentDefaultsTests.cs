// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 LFM contributors

using Bunit;
using Microsoft.FluentUI.AspNetCore.Components;
using Xunit;

namespace Lfm.App.Tests;

public class FluentDefaultsTests : ComponentTestBase
{
    [Fact]
    public void Input_fields_do_not_add_default_vertical_margin()
    {
        // Fluent UI v5 wraps every input in a FluentField with a 12px block
        // margin ("my-3-o"). The app spaces forms with FluentStack gaps, so the
        // extra margin doubled field spacing; FluentDefaults turns it off.
        var cut = Render<FluentTextInput>(p => p
            .Add(x => x.Label, "Name")
            .Add(x => x.Value, string.Empty));

        var field = cut.Find("fluent-field");
        Assert.DoesNotContain("my-3-o", field.ClassList);
    }
}
