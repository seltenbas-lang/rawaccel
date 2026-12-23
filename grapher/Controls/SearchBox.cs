using grapher.Models.Theming;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace grapher.Controls
{
    public class SearchItem
    {
        public string Title { get; set; }
        /// <summary>What kind of thing it is: Profile, Setting, Page or Action. Also searched.</summary>
        public string Kind { get; set; }
        public string Glyph { get; set; }
        public Action Run { get; set; }

        /// <summary>True when every word typed appears somewhere in the title or kind.</summary>
        public bool Matches(string query) =>
            query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .All(word => (Title + " " + Kind).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);

        public override string ToString() => $"{Title}, {Kind}";
    }

    /// <summary>One search for profiles, settings, pages and actions. Closes when it loses focus.</summary>
    public class SearchBox : Form
    {
        private readonly List<SearchItem> all;
        private bool closing;

        internal TextBox Query { get; }
        internal ListBox Results { get; }

        public SearchBox(Form owner, IEnumerable<SearchItem> items)
        {
            var scheme = Theme.CurrentScheme;
            all = items.ToList();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Text = "Search";
            BackColor = Ui.Border;
            Padding = new Padding(1);
            Size = new Size(Math.Min(560, owner.ClientSize.Width - 40), Math.Min(420, owner.ClientSize.Height - 80));
            Location = owner.PointToScreen(new Point((owner.ClientSize.Width - Width) / 2, 60));

            var body = new Panel { Dock = DockStyle.Fill, BackColor = scheme.Surface };
            var top = new SmoothPanel { Dock = DockStyle.Top, Height = 50, BackColor = scheme.Surface, Lines = AnchorStyles.Bottom };
            top.Controls.Add(new Label { Text = Ui.Glyph.Search, Font = Ui.Icons, ForeColor = Ui.Muted, Bounds = new Rectangle(14, 0, 28, 48), TextAlign = ContentAlignment.MiddleCenter });

            Query = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 12f),
                BackColor = scheme.Surface,
                ForeColor = scheme.OnBackground,
                AccessibleName = "Search profiles, settings and pages",
                Bounds = new Rectangle(50, 13, Width - 70, 24),
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right
            };
            top.Controls.Add(Query);

            Results = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 40,
                IntegralHeight = false,
                BackColor = scheme.Surface,
                TabStop = false,
                AccessibleName = "Results"
            };
            Results.HandleCreated += (s, e) => Ui.StyleScrollbars(Results);
            Results.DrawItem += DrawResult;
            Results.MouseMove += (s, e) =>
            {
                var index = Results.IndexFromPoint(e.Location);
                if (index >= 0 && index < Results.Items.Count && index != Results.SelectedIndex) Results.SelectedIndex = index;
            };
            Results.MouseClick += (s, e) => RunSelected();

            body.Controls.Add(Results);
            body.Controls.Add(top);
            Controls.Add(body);

            Query.TextChanged += (s, e) => Filter();
            Query.KeyDown += OnQueryKey;
            Filter();
            ActiveControl = Query;
        }

        private void Filter()
        {
            Results.BeginUpdate();
            Results.Items.Clear();
            Results.Items.AddRange(all.Where(i => i.Matches(Query.Text)).ToArray<object>());
            if (Results.Items.Count == 0) Results.Items.Add($"Nothing matches \"{Query.Text.Trim()}\"");
            Results.SelectedIndex = 0;
            Results.EndUpdate();
        }

        private void OnQueryKey(object sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Down:
                    if (Results.SelectedIndex < Results.Items.Count - 1) Results.SelectedIndex++;
                    break;
                case Keys.Up:
                    if (Results.SelectedIndex > 0) Results.SelectedIndex--;
                    break;
                case Keys.Enter:
                    RunSelected();
                    break;
                case Keys.Escape:
                    Close();
                    break;
                default:
                    return;
            }
            e.Handled = e.SuppressKeyPress = true;
        }

        internal void RunSelected()
        {
            if (!(Results.SelectedItem is SearchItem item)) return;
            var owner = Owner;
            Close();
            owner.Activate();
            owner.BeginInvoke(item.Run);
        }

        private void DrawResult(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Results.Items.Count) return;
            var scheme = Theme.CurrentScheme;
            const TextFormatFlags left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            var r = e.Bounds;

            using (var brush = new SolidBrush(scheme.Surface)) e.Graphics.FillRectangle(brush, r);

            if (!(Results.Items[e.Index] is SearchItem item))
            {
                TextRenderer.DrawText(e.Graphics, Results.Items[e.Index].ToString(), Ui.Text, new Rectangle(r.Left + 20, r.Top, r.Width - 40, r.Height), Ui.Muted, left);
                return;
            }

            if ((e.State & DrawItemState.Selected) != 0) Ui.FillRounded(e.Graphics, new Rectangle(r.Left + 6, r.Top + 2, r.Width - 12, r.Height - 4), 6, Ui.Selected);
            TextRenderer.DrawText(e.Graphics, item.Glyph, Ui.Icons, new Rectangle(r.Left + 16, r.Top, 26, r.Height), Ui.Muted, left);
            TextRenderer.DrawText(e.Graphics, item.Title, Ui.Text, new Rectangle(r.Left + 48, r.Top, r.Width - 140, r.Height), scheme.OnBackground, left);
            TextRenderer.DrawText(e.Graphics, item.Kind, Ui.Small, new Rectangle(r.Right - 90, r.Top, 72, r.Height), Ui.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }

        protected override void OnFormClosing(FormClosingEventArgs e) { closing = true; base.OnFormClosing(e); }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!closing) Close();
        }
    }
}
