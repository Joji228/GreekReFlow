using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac.Ui
{
    /// <summary>The building blocks every window uses, styled as the Windows version's (ThemedForm).</summary>
    internal static class Kit
    {
        public const double Small = 12, Body = 13.5, Strong = 14, Title = 20;

        public static TextBlock Label(string text, double size = Body, IBrush? color = null, FontWeight weight = FontWeight.Normal, double maxWidth = double.PositiveInfinity) => new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = weight,
            Foreground = color ?? Palette.Text,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = maxWidth,
        };

        public static TextBlock StrongLabel(string text, double maxWidth = double.PositiveInfinity) => Label(text, Strong, Palette.Text, FontWeight.SemiBold, maxWidth);
        public static TextBlock Detail(string text, double maxWidth = double.PositiveInfinity) => Label(text, Small, Palette.MutedText, FontWeight.Normal, maxWidth);

        /// <summary>A small grey title in capitals above a group: "ΓΕΝΙΚΑ".</summary>
        public static TextBlock Heading(string text) => new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.MutedText,
            LetterSpacing = 0.6,
            Margin = new Thickness(0, 18, 0, 6),
        };

        public static Button AccentButton(string text, Action onClick)
        {
            Button button = new Button
            {
                Content = text,
                Background = Palette.Accent,
                Foreground = Brushes.White,
                FontWeight = FontWeight.SemiBold,
                Padding = new Thickness(16, 6),
                CornerRadius = new CornerRadius(6),
            };
            button.Click += (_, _) => onClick();
            return button;
        }

        public static Button OutlineButton(string text, Action onClick)
        {
            Button button = new Button
            {
                Content = text,
                Background = Brushes.Transparent,
                Foreground = Palette.Text,
                BorderBrush = Palette.Border,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 6),
                CornerRadius = new CornerRadius(6),
            };
            button.Click += (_, _) => onClick();
            return button;
        }

        /// <summary>Text that acts as a link.</summary>
        public static Button Link(string text, Action onClick)
        {
            Button button = new Button
            {
                Content = new TextBlock { Text = text, Foreground = Palette.Accent, FontSize = Body, TextDecorations = TextDecorations.Underline },
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0, 2),
                Cursor = new Cursor(StandardCursorType.Hand),
            };
            button.Click += (_, _) => onClick();
            return button;
        }

        public static CheckBox Check(string text, bool value, Action<bool> changed)
        {
            CheckBox box = new CheckBox { Content = Label(text), IsChecked = value };
            box.IsCheckedChanged += (_, _) => changed(box.IsChecked == true);
            return box;
        }

        public static RadioButton Radio(string group, string text, bool value, Action chosen)
        {
            RadioButton radio = new RadioButton { GroupName = group, Content = StrongLabel(text), IsChecked = value };
            radio.IsCheckedChanged += (_, _) => { if (radio.IsChecked == true) chosen(); };
            return radio;
        }

        /// <summary>A key on a key cap: "Shift × 2".</summary>
        public static Border KeyCap(string text) => new Border
        {
            Background = Palette.KeyCap,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1, 1, 1, 2),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = text, FontSize = Small, FontWeight = FontWeight.SemiBold, Foreground = Palette.Text },
        };

        public static StackPanel Column(double spacing = 0, params Control[] children)
        {
            StackPanel panel = new StackPanel { Orientation = Orientation.Vertical, Spacing = spacing };
            foreach (Control child in children) panel.Children.Add(child);
            return panel;
        }

        public static StackPanel Row(double spacing = 8, params Control[] children)
        {
            StackPanel panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
            foreach (Control child in children) panel.Children.Add(child);
            return panel;
        }

        /// <summary>A rounded box in the background color, for the status bar and groups.</summary>
        public static Border Box(Control child, Thickness? padding = null) => new Border
        {
            Background = Palette.Background,
            CornerRadius = new CornerRadius(8),
            Padding = padding ?? new Thickness(14, 10),
            Child = child,
        };

        /// <summary>A round dot of a color: the status light.</summary>
        public static Avalonia.Controls.Shapes.Ellipse Dot(IBrush color, double size = 12) => new Avalonia.Controls.Shapes.Ellipse
        {
            Width = size,
            Height = size,
            Fill = color,
            VerticalAlignment = VerticalAlignment.Center,
        };

        private static Bitmap? _logo;

        /// <summary>The app's logo (docs/logo.svg, drawn once at 128 px).</summary>
        public static Image Logo(double size)
        {
            _logo ??= LogoBitmap.Render(128);
            return new Image { Source = _logo, Width = size, Height = size };
        }

        /// <summary>ΕΛ | EN: switches the language of every window at once.</summary>
        public static Control LanguageSwitch(Action changed)
        {
            StackPanel row = Row(0);
            foreach ((string text, bool english) in new[] { ("ΕΛ", false), ("EN", true) })
            {
                bool on = L.English == english;
                Button button = new Button
                {
                    Content = text,
                    FontSize = Small,
                    FontWeight = FontWeight.SemiBold,
                    Padding = new Thickness(10, 4),
                    Background = on ? Palette.Accent : Palette.Background,
                    Foreground = on ? Brushes.White : Palette.MutedText,
                    CornerRadius = english ? new CornerRadius(0, 6, 6, 0) : new CornerRadius(6, 0, 0, 6),
                };
                button.Click += (_, _) =>
                {
                    if (L.English == english) return;
                    MacApp.Settings.Language = english ? "English" : "Greek";
                    MacApp.Settings.Save();
                    L.English = english;
                    changed();
                };
                row.Children.Add(button);
            }
            return row;
        }
    }

    /// <summary>
    /// A GreekReFlow window: fixed size to its content, themed, built by <see cref="Build"/> and built again when the
    /// language or the colors change. Brings the app to the front when shown, as it has no Dock icon.
    /// </summary>
    internal abstract class AppWindow : Window
    {
        protected AppWindow()
        {
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            KeyDown += (_, e) => { if (e.Key == Key.Escape && Hotkey.Recording == null) Close(); };
        }

        /// <summary>The window's content, in the language and colors in use.</summary>
        protected abstract Control Build();

        public void Rebuild()
        {
            Palette.Refresh();
            Background = Palette.Surface;
            Content = Build();
        }

        public void ShowInFront()
        {
            if (Content == null) Rebuild();
            Native.ActivateApp();
            Show();
            Activate();
        }
    }

    /// <summary>Draws docs/logo.svg's picture (a rounded blue square with a white α and a bar) with Avalonia, no SVG library needed.</summary>
    internal static class LogoBitmap
    {
        public static Bitmap Render(int size)
        {
            RenderTargetBitmap bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
            using (DrawingContext context = bitmap.CreateDrawingContext())
            {
                double s = size / 256.0;
                LinearGradientBrush background = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Color.Parse("#3D8BFF"), 0), new GradientStop(Color.Parse("#1546D6"), 1) },
                };
                context.DrawRectangle(background, null, new RoundedRect(new Rect(8 * s, 8 * s, 240 * s, 240 * s), 60 * s));
                Geometry alpha = Geometry.Parse("M605 -24C882 -24 969 154 1009 308L1075 0H1357L1201 559L1342 1118H1063L1008 831C966 977 870 1132 609 1132C291 1132 81 904 81 555C81 207 290 -24 605 -24ZM955 559V556C925 399 830 222 643 222C483 222 386 347 386 557C386 767 486 892 652 892C838 892 921 725 955 562Z");
                using (context.PushTransform(Matrix.CreateScale(0.10208, -0.10208) * Matrix.CreateTranslation(42.11, 188.55) * Matrix.CreateScale(s, s)))
                    context.DrawGeometry(Brushes.White, null, alpha);
                context.DrawRectangle(new SolidColorBrush(Color.Parse("#9CD3FF")), null, new RoundedRect(new Rect(190.6 * s, 50 * s, 15 * s, 164 * s), 7.5 * s));
            }
            return bitmap;
        }
    }
}
