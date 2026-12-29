// Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin.
// Copyright © 2026 SIL Global
// SPDX-License-Identifier: MIT

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using LightDarkToggle.Core;

namespace LightDarkToggle.UI
{
    /// <summary>A small picture of the desktop in light or dark mode, with or without the accent color.</summary>
    public partial class ModePreview : UserControl
    {
        public static readonly DependencyProperty DarkProperty = Register(nameof(Dark), false);
        public static readonly DependencyProperty ShownProperty = Register(nameof(Shown), false);
        public static readonly DependencyProperty AccentProperty = Register(nameof(Accent), default(Rgb));

        // The palette entry Windows shows on the taskbar.
        private const int TaskbarShade = 5;

        public ModePreview()
        {
            InitializeComponent();
            Draw();
        }

        public bool Dark
        {
            get => (bool)GetValue(DarkProperty);
            set => SetValue(DarkProperty, value);
        }

        /// <summary>Whether the taskbar and title bars show the accent color in this mode.</summary>
        public bool Shown
        {
            get => (bool)GetValue(ShownProperty);
            set => SetValue(ShownProperty, value);
        }

        public Rgb Accent
        {
            get => (Rgb)GetValue(AccentProperty);
            set => SetValue(AccentProperty, value);
        }

        public Color TaskbarColor => ((SolidColorBrush)Taskbar.Background).Color;

        private static DependencyProperty Register<T>(string name, T start) => DependencyProperty.Register(
            name, typeof(T), typeof(ModePreview),
            new PropertyMetadata(start, (control, _) => ((ModePreview)control).Draw()));

        private static SolidColorBrush Brush(string color) =>
            new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

        private static SolidColorBrush Brush(Rgb color) =>
            new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));

        // The pictures have their own colors: they show Windows, not this window.
        private void Draw()
        {
            var mode = Text.Get(Dark ? "label_dark_mode" : "label_light_mode");
            Desk.Background = Brush(Dark ? "#26364A" : "#BCD3EA");
            Mini.Background = Brush(Dark ? "#2B2B2B" : "#FFFFFF");
            Label.Foreground = Brush(Dark ? "#FFFFFF" : "#1B1B1B");
            Label.Text = mode;
            TitleBar.Background = Shown ? Brush(Accent) : Brush(Dark ? "#444444" : "#E2E2E2");
            Taskbar.Background = Shown
                ? Brush(AccentShades.ShadeAt(AccentShades.PaletteFor(Accent), TaskbarShade))
                : Brush(Dark ? "#161616" : "#EEEEEE");
            AutomationProperties.SetName(this, Text.Get(Shown ? "name_preview_colored" : "name_preview_plain", mode));
        }
    }
}
