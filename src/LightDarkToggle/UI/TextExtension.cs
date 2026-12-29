// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System;
using System.Windows.Markup;

namespace LightDarkToggle.UI
{
    /// <summary>The XAML markup extension ui:Text: the string with an ID, in the display language.</summary>
    [MarkupExtensionReturnType(typeof(string))]
    public sealed class TextExtension : MarkupExtension
    {
        public TextExtension(string id) => Id = id;

        [ConstructorArgument("id")]
        public string Id { get; }

        public override object ProvideValue(IServiceProvider serviceProvider) => Text.Get(Id);
    }
}
