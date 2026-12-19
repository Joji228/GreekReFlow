using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using GreekFlow.Core.Updates;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac.Ui
{
    /// <summary>A short message with OK, or a question with Yes and No (the Windows version's MessageBox).</summary>
    internal sealed class MessageDialog : AppWindow
    {
        private readonly string _text;
        private readonly bool _question;
        private readonly Action<bool>? _answered;
        private bool _yes;

        private MessageDialog(string text, bool question, Action<bool>? answered)
        {
            Title = "GreekReFlow";
            _text = text;
            _question = question;
            _answered = answered;
            Closed += (_, _) => _answered?.Invoke(_yes);
        }

        public static void Show(string text) => new MessageDialog(text, false, null).ShowInFront();

        /// <summary>Asks; <paramref name="answered"/> gets true for Yes (false for No or closing the window).</summary>
        public static void Ask(string text, Action<bool> answered) => new MessageDialog(text, true, answered).ShowInFront();

        protected override Control Build()
        {
            StackPanel buttons = Kit.Row(8);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            if (_question)
            {
                buttons.Children.Add(Kit.OutlineButton(L.No, Close));
                buttons.Children.Add(Kit.AccentButton(L.Yes, () => { _yes = true; Close(); }));
            }
            else buttons.Children.Add(Kit.AccentButton(L.GotIt, Close));

            return new DockPanel
            {
                Margin = new Thickness(24, 20),
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 16,
                        [DockPanel.DockProperty] = Dock.Top,
                        Children = { Kit.Logo(40), Kit.Label(_text, Kit.Body, Palette.Text, FontWeight.Normal, 380) },
                    },
                    new Border { Height = 18, [DockPanel.DockProperty] = Dock.Top },
                    buttons,
                },
            };
        }
    }

    internal sealed record DialogContent(
        string Title,
        string Subtitle,
        string[] Paragraphs,
        (string Keys, string Action)[]? Shortcuts = null,
        string? Footnote = null,
        (string Text, string Url)[]? Links = null,
        string? ButtonText = null,
        (string Text, Action Run)? SecondButton = null);

    /// <summary>How to use, and About: a title, paragraphs, shortcuts on key caps, a footnote and links.</summary>
    internal sealed class InfoDialog : AppWindow
    {
        private readonly Func<DialogContent> _content;

        public InfoDialog(Func<DialogContent> content)
        {
            _content = content;
        }

        protected override Control Build()
        {
            DialogContent c = _content();
            Title = c.Title;
            const double width = 440;
            StackPanel page = Kit.Column(10);
            page.Margin = new Thickness(24, 20);
            page.Children.Add(Kit.Row(14, Kit.Logo(44), Kit.Column(2, Kit.Label(c.Title, Kit.Title, Palette.Text, FontWeight.SemiBold), Kit.Detail(c.Subtitle))));
            foreach (string paragraph in c.Paragraphs) page.Children.Add(Kit.Label(paragraph, Kit.Body, Palette.Text, FontWeight.Normal, width));
            if (c.Shortcuts != null)
            {
                Grid table = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(0, 4) };
                for (int i = 0; i < c.Shortcuts.Length; i++)
                {
                    table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                    Border cap = Kit.KeyCap(c.Shortcuts[i].Keys);
                    cap.Margin = new Thickness(0, 4, 12, 4);
                    Grid.SetRow(cap, i);
                    TextBlock action = Kit.Label(c.Shortcuts[i].Action, Kit.Body, Palette.Text, FontWeight.Normal, width - 140);
                    action.VerticalAlignment = VerticalAlignment.Center;
                    Grid.SetRow(action, i);
                    Grid.SetColumn(action, 1);
                    table.Children.Add(cap);
                    table.Children.Add(action);
                }
                page.Children.Add(table);
            }
            if (c.Footnote != null) page.Children.Add(Kit.Detail(c.Footnote, width));
            if (c.Links != null)
            {
                WrapPanel links = new WrapPanel();
                foreach ((string text, string url) in c.Links)
                {
                    Button link = Kit.Link(text, () => Native.Open(url));
                    link.Margin = new Thickness(0, 0, 16, 0);
                    links.Children.Add(link);
                }
                page.Children.Add(links);
            }
            StackPanel buttons = Kit.Row(8);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 8, 0, 0);
            if (c.SecondButton is var (secondText, run)) buttons.Children.Add(Kit.OutlineButton(secondText, () => { Close(); run(); }));
            buttons.Children.Add(Kit.AccentButton(c.ButtonText ?? L.GotIt, Close));
            page.Children.Add(buttons);
            return page;
        }
    }

    /// <summary>The words in How to use and About, in the language in use.</summary>
    internal static class HelpContent
    {
        public static string Version => Updater.Current.ToString();

        public static DialogContent Help()
        {
            MacSettings s = MacApp.Settings;
            bool keyboardFix = s.Mode == Mode.KeyboardFix;
            string? onOff = Hotkey.CurrentText;
            List<(string Keys, string Action)> shortcuts = new List<(string, string)> { (onOff ?? L.HelpClickAlpha, L.ShortcutToggleTitle) };
            if (s.UndoWithBackspace) shortcuts.Add((ShortcutsGuide.UndoKeys, L.ShortcutUndoTitle));
            if (keyboardFix && s.DoubleShift) shortcuts.Add((ShortcutsGuide.DoubleShiftKeys, L.ShortcutSwapTitle));
            if (!keyboardFix) shortcuts.Add(("Control+Space", L.HelpGreekKeyboard));
            return new DialogContent(
                Title: L.HelpTitle,
                Subtitle: L.HelpSubtitle(Version, keyboardFix),
                Paragraphs: new[] { keyboardFix ? L.HelpKeyboardFix : L.HelpGreeklish },
                Shortcuts: shortcuts.ToArray(),
                Footnote: keyboardFix ? L.HelpKeyboardFixNote(onOff) : L.HelpGreeklishNote,
                ButtonText: L.GotIt);
        }

        public static DialogContent About(Action checkForUpdates) => new DialogContent(
            Title: "GreekReFlow",
            Subtitle: L.VersionLine(Version),
            Paragraphs: new[] { L.AboutWhat },
            Footnote: L.AboutCredits,
            Links: new[]
            {
                (L.AboutProjectPage, Updater.ProjectUrl),
                (L.AboutWhatsNew, Updater.ReleasesUrl),
                (L.AboutLicense, Updater.ProjectUrl + "/blob/main/LICENSE"),
            },
            ButtonText: L.Close,
            SecondButton: (L.MenuCheckUpdates, checkForUpdates));
    }

    internal enum UpdateChoice { Later, Update, Skip }

    /// <summary>A new version: what's new, and Update, Later or Skip this version.</summary>
    internal sealed class UpdateDialog : AppWindow
    {
        public ReleaseInfo Release { get; }
        public UpdateChoice Choice { get; private set; } = UpdateChoice.Later;

        public UpdateDialog(ReleaseInfo release)
        {
            Release = release;
        }

        protected override Control Build()
        {
            Title = L.UpdateWindowTitle;
            const double width = 460;
            StackPanel page = Kit.Column(10);
            page.Margin = new Thickness(24, 20);
            page.Children.Add(Kit.Row(14, Kit.Logo(44), Kit.Column(2,
                Kit.Label(L.UpdateHeadline(Release.Version.ToString()), Kit.Title, Palette.Text, FontWeight.SemiBold),
                Kit.Label(L.UpdateYouHave(Updater.Current.ToString()), Kit.Body, Palette.MutedText))));
            page.Children.Add(Kit.StrongLabel(L.UpdateWhatsNew));
            page.Children.Add(new Border
            {
                Background = Palette.Background,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 8),
                Width = width,
                MaxHeight = 220,
                Child = new ScrollViewer { Content = Kit.Label(Release.Notes.Length > 0 ? Release.Notes : L.UpdateNoNotes, Kit.Body, Palette.Text, FontWeight.Normal, width - 30) },
            });
            page.Children.Add(Kit.Detail(L.UpdateHow, width));
            page.Children.Add(Kit.Link(L.UpdateDownloadPage, () => Native.Open(Release.PageUrl)));

            DockPanel bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0), Width = width };
            Button skip = Kit.Link(L.UpdateSkip, () => Choose(UpdateChoice.Skip));
            skip.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(skip, Dock.Left);
            bottom.Children.Add(skip);
            StackPanel buttons = Kit.Row(8, Kit.OutlineButton(L.UpdateLater, () => Choose(UpdateChoice.Later)), Kit.AccentButton(L.UpdateNow, () => Choose(UpdateChoice.Update)));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            bottom.Children.Add(buttons);
            page.Children.Add(bottom);
            return page;
        }

        private void Choose(UpdateChoice choice)
        {
            Choice = choice;
            Close();
        }
    }
}
