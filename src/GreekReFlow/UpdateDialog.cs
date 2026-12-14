using System;
using System.Drawing;
using System.Windows.Forms;
using GreekFlow.Core.Updates;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>What the user chose in the <see cref="UpdateDialog"/>.</summary>
    internal enum UpdateChoice { Later, Update, Skip }

    /// <summary>
    /// "GreekReFlow 1.3.0 is out": the new version, what changed, and Update, Later or Skip this version.
    /// Closing the window counts as "later".
    /// When it comes up by itself (the daily check) it doesn't take the keyboard: whatever the user is typing
    /// stays where it was, and Enter or Space can't press Update by accident. It has no default button then,
    /// and once clicked into, the keyboard starts on Later.
    /// </summary>
    internal sealed class UpdateDialog : ThemedForm
    {
        private readonly Bitmap _logo;
        private readonly bool _unasked;

        /// <summary>Shown without taking the keyboard from the app in use, when nobody asked for it.</summary>
        protected override bool ShowWithoutActivation => _unasked;

        /// <summary>
        /// On top of other windows. Set here rather than with TopMost, which moves the window in a way that can
        /// also activate it, and so take the keyboard after all.
        /// </summary>
        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_TOPMOST = 0x8;
                CreateParams p = base.CreateParams;
                p.ExStyle |= WS_EX_TOPMOST;
                return p;
            }
        }

        public UpdateChoice Choice { get; private set; } = UpdateChoice.Later;
        /// <summary>The version this window offers (the one Update installs).</summary>
        public ReleaseInfo Release { get; }

        /// <param name="unasked">It came up by itself, from the daily check (not from a click).</param>
        public UpdateDialog(ReleaseInfo release, Version current, Icon icon, bool unasked = false)
        {
            _unasked = unasked;
            Release = release;
            Text = L.UpdateWindowTitle;
            Icon = icon;
            MinimizeBox = false;
            int width = LogicalToDeviceUnits(460);

            TableLayoutPanel page = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = Scale(new Padding(28, 22, 28, 20)), BackColor = Theme.Surface };

            TableLayoutPanel header = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = Scale(new Padding(0, 0, 0, 14)) };
            int logoSize = LogicalToDeviceUnits(44);
            using (Icon big = new Icon(icon, logoSize, logoSize)) _logo = big.ToBitmap();
            PictureBox logo = new PictureBox { Image = _logo, SizeMode = PictureBoxSizeMode.Zoom, Size = _logo.Size, Margin = Scale(new Padding(0, 0, 14, 0)) };
            header.Controls.Add(logo, 0, 0);
            header.SetRowSpan(logo, 2);
            header.Controls.Add(Label(L.UpdateHeadline(release.Version.ToString()), TitleFont, Theme.Text, width - logoSize), 1, 0);
            header.Controls.Add(Label(L.UpdateYouHave(Normalize(current).ToString()), BodyFont, Theme.MutedText, width - logoSize), 1, 1);
            page.Controls.Add(header);

            Label whatsNew = Label(L.UpdateWhatsNew, StrongFont, Theme.Text, width);
            whatsNew.Margin = Scale(new Padding(0, 0, 0, 6));
            page.Controls.Add(whatsNew);
            TextBox notes = new TextBox
            {
                Text = (release.Notes.Length > 0 ? release.Notes : L.UpdateNoNotes).Replace("\n", Environment.NewLine),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Background,
                ForeColor = Theme.Text,
                Font = BodyFont,
                Size = new Size(width, LogicalToDeviceUnits(150)),
                Margin = Padding.Empty,
                TabStop = false,
            };
            page.Controls.Add(notes);

            Label how = Label(L.UpdateHow, SmallFont, Theme.MutedText, width);
            how.Margin = Scale(new Padding(0, 10, 0, 0));
            page.Controls.Add(how);
            LinkLabel download = Link(L.UpdateDownloadPage, () => Updater.OpenInBrowser(release.PageUrl), SmallFont);
            download.Margin = Scale(new Padding(0, 4, 0, 0));
            page.Controls.Add(download);

            // Skip on the left; Later and Update on the right.
            TableLayoutPanel buttons = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, Dock = DockStyle.Fill, Margin = Scale(new Padding(0, 18, 0, 0)) };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            LinkLabel skip = Link(L.UpdateSkip, () => Choose(UpdateChoice.Skip), SmallFont);
            skip.Anchor = AnchorStyles.Left;
            buttons.Controls.Add(skip, 0, 0);
            Button later = OutlineButton(L.UpdateLater);
            later.Anchor = AnchorStyles.Right;
            later.Margin = Scale(new Padding(0, 0, 10, 0));
            later.Click += (s, e) => Choose(UpdateChoice.Later);
            buttons.Controls.Add(later, 2, 0);
            Button update = AccentButton(L.UpdateNow);
            update.Anchor = AnchorStyles.Right;
            update.Click += (s, e) => Choose(UpdateChoice.Update);
            buttons.Controls.Add(update, 3, 0);
            page.Controls.Add(buttons);

            Controls.Add(page);
            CancelButton = later; // Esc: later
            if (unasked)
            {
                ActiveControl = later; // clicked into, the keyboard starts on Later; Enter isn't Update
            }
            else
            {
                AcceptButton = update; // asked for: Enter updates
                Shown += (s, e) => update.Focus();
            }
        }

        private void Choose(UpdateChoice choice)
        {
            Choice = choice;
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _logo.Dispose();
        }

        private static Version Normalize(Version v) => new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
    }
}
