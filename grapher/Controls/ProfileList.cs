using grapher.Models.Serialized;
using grapher.Models.Theming;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace grapher.Controls
{
    /// <summary>
    /// The profile list: folders, pins and the profile in use. Built on ListBox so scrolling, arrow keys and
    /// screen readers work as they do everywhere else.
    /// </summary>
    public class ProfileList : ListBox
    {
        private const int HeaderHeight = 32;
        private const int RowHeight = 46;

        private int hot = -1;
        private int pressedRow = -1;
        private Point pressedAt;
        private bool dragging;
        private int dropIndex = -1;
        private string active;

        /// <summary>The second line of a row, such as the curve type.</summary>
        public Func<string, string> Describe { get; set; } = name => "";

        public event Action<string> Activated;
        public event Action<ProfileRow> HeaderClicked;
        public event Action<ProfileRow, Point> MenuRequested;
        /// <summary>Profile name, the row it was dropped on, and the profile it goes in front of (null for the end).</summary>
        public event Action<string, ProfileRow, string> Moved;

        public ProfileList()
        {
            DrawMode = DrawMode.OwnerDrawVariable;
            BorderStyle = BorderStyle.None;
            IntegralHeight = false;
            Font = Ui.Text;
            AccessibleName = "Profiles";
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        public ProfileRow SelectedRow => SelectedItem as ProfileRow;
        public string SelectedProfile => SelectedRow?.Profile?.Name;

        public void SetRows(IEnumerable<ProfileRow> rows, string activeName)
        {
            var keep = SelectedProfile ?? activeName;
            var top = TopIndex;
            active = activeName;

            BeginUpdate();
            Items.Clear();
            Items.AddRange(rows.ToArray<object>());
            SelectProfile(keep);
            if (Items.Count > 0) TopIndex = Math.Min(top, Items.Count - 1);
            EndUpdate();
            Invalidate();
        }

        public void SelectProfile(string name) =>
            SelectedIndex = Items.Cast<ProfileRow>().ToList().FindIndex(r => r.Profile?.Name == name);

        private ProfileRow RowAt(int index) => index >= 0 && index < Items.Count ? (ProfileRow)Items[index] : null;

        /// <summary>The row under a point, or -1 for the empty space below the last one.</summary>
        private int IndexAt(Point p)
        {
            var index = IndexFromPoint(p);
            return index >= 0 && index < Items.Count && GetItemRectangle(index).Contains(p) ? index : -1;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Ui.StyleScrollbars(this);
        }

        protected override void OnMeasureItem(MeasureItemEventArgs e) =>
            e.ItemHeight = RowAt(e.Index)?.IsHeader == true ? HeaderHeight : RowHeight;

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        #region Mouse and keyboard

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressedRow = IndexAt(e.Location);
            pressedAt = e.Location;

            if (e.Button == MouseButtons.Right && pressedRow >= 0)
            {
                SelectedIndex = pressedRow;
                MenuRequested?.Invoke(RowAt(pressedRow), e.Location);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            var over = IndexAt(e.Location);
            if (over != hot)
            {
                hot = over;
                Cursor = hot >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }

            if (e.Button != MouseButtons.Left || RowAt(pressedRow)?.Profile == null) return;

            if (!dragging && (Math.Abs(e.X - pressedAt.X) > SystemInformation.DragSize.Width ||
                              Math.Abs(e.Y - pressedAt.Y) > SystemInformation.DragSize.Height))
            {
                dragging = true;
            }
            if (!dragging) return;

            if (e.Y < 12 && TopIndex > 0) TopIndex--;
            else if (e.Y > Height - 12) TopIndex++;

            dropIndex = DropIndexAt(e.Location);
            Invalidate();
        }

        /// <summary>The gap a drop would land in, counted as the row below it.</summary>
        private int DropIndexAt(Point p)
        {
            var index = IndexAt(p);
            if (index < 0) return p.Y < 0 ? 0 : Items.Count;

            var bounds = GetItemRectangle(index);
            return p.Y < bounds.Top + bounds.Height / 2 && !RowAt(index).IsHeader ? index : index + 1;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var row = RowAt(pressedRow);
            var wasDragging = dragging;
            var target = dropIndex;
            var sameRow = pressedRow >= 0 && pressedRow == IndexAt(e.Location);
            EndDrag();

            if (e.Button != MouseButtons.Left || row == null) return;

            if (wasDragging) Drop(row.Profile.Name, target);
            else if (sameRow && row.IsHeader) HeaderClicked?.Invoke(row);
            else if (sameRow) Activated?.Invoke(row.Profile.Name);
        }

        /// <summary>Drops a profile into the gap above row <paramref name="index"/>.</summary>
        internal void Drop(string name, int index)
        {
            // The row above the gap decides the section; the row below decides the position, if it is in that section.
            var above = RowAt(Math.Min(index, Items.Count) - 1) ?? RowAt(0);
            if (above == null) return;

            var below = RowAt(index);
            var sameSection = below?.Profile != null && below.Section == above.Section && below.Group == above.Group;
            Moved?.Invoke(name, above, sameSection ? below.Profile.Name : null);
        }

        private void EndDrag()
        {
            dragging = false;
            dropIndex = -1;
            pressedRow = -1;
            Invalidate();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (dragging && !Capture) EndDrag();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hot = -1;
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            var row = SelectedRow;

            if (e.KeyCode == Keys.Escape && dragging)
            {
                EndDrag();
                e.Handled = true;
            }
            else if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && row != null)
            {
                if (row.IsHeader) HeaderClicked?.Invoke(row);
                else Activated?.Invoke(row.Profile.Name);
                e.Handled = e.SuppressKeyPress = true;
            }
            else if ((e.KeyCode == Keys.Apps || (e.KeyCode == Keys.F10 && e.Shift)) && row != null)
            {
                var bounds = GetItemRectangle(SelectedIndex);
                MenuRequested?.Invoke(row, new Point(bounds.Left + 24, bounds.Bottom - 8));
                e.Handled = true;
            }

            base.OnKeyDown(e);
        }

        #endregion Mouse and keyboard

        #region Painting

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // The list scrolls by copying pixels, which would smear the drop line and hover shading.
            if (m.Msg == 0x115 || m.Msg == 0x20A) Invalidate();
        }

        // ListBox also draws single rows by itself, outside a normal repaint.
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (RowAt(e.Index) == null) return;
            using (var brush = new SolidBrush(BackColor)) e.Graphics.FillRectangle(brush, e.Bounds);
            DrawRow(e.Graphics, RowAt(e.Index), e.Bounds, e.Index);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);

            for (int i = Math.Max(0, TopIndex); i < Items.Count; i++)
            {
                var bounds = GetItemRectangle(i);
                if (bounds.Top > ClientSize.Height) break;
                DrawRow(g, RowAt(i), bounds, i);
            }

            if (dragging && dropIndex >= 0 && Items.Count > 0)
            {
                var y = dropIndex < Items.Count ? GetItemRectangle(dropIndex).Top : GetItemRectangle(Items.Count - 1).Bottom;
                using (var pen = new Pen(Theme.CurrentScheme.Primary, 2)) g.DrawLine(pen, 8, Math.Max(1, y), ClientSize.Width - 8, Math.Max(1, y));
            }
        }

        private void DrawRow(Graphics g, ProfileRow row, Rectangle bounds, int index)
        {
            var scheme = Theme.CurrentScheme;
            const TextFormatFlags left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            var inner = new Rectangle(8, bounds.Top + 1, ClientSize.Width - 16, bounds.Height - 2);
            var focused = Focused && index == SelectedIndex;

            if (row.IsHeader)
            {
                var color = index == hot || focused ? scheme.OnBackground : Ui.Muted;
                TextRenderer.DrawText(g, row.Collapsed ? Ui.Glyph.Right : Ui.Glyph.Down, Ui.SmallIcons,
                    new Rectangle(inner.Left + 2, inner.Top, 18, inner.Height), color, left);
                TextRenderer.DrawText(g, row.Title, Ui.Small, new Rectangle(inner.Left + 20, inner.Top, inner.Width - 50, inner.Height), color, left);
                TextRenderer.DrawText(g, row.Count.ToString(), Ui.Small, new Rectangle(inner.Right - 32, inner.Top, 26, inner.Height), Ui.Muted,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                return;
            }

            var isActive = row.Profile.Name == active;
            if (isActive || index == hot || focused)
            {
                Ui.FillRounded(g, inner, 6, isActive ? Ui.Selected : Ui.Hover, focused && ShowFocusCues ? scheme.OnBackground : (Color?)null);
            }
            if (isActive) Ui.FillRounded(g, new Rectangle(inner.Left + 1, inner.Top + 11, 4, inner.Height - 22), 2, scheme.Primary);

            var pinned = row.Profile.Pinned ? 22 : 0;
            var textWidth = inner.Width - 22 - pinned;
            TextRenderer.DrawText(g, row.Profile.Name, isActive ? Ui.Strong : Ui.Text, new Rectangle(inner.Left + 12, inner.Top + 4, textWidth, 20), scheme.OnBackground, left);
            TextRenderer.DrawText(g, (isActive ? "In use  ·  " : "") + Describe(row.Profile.Name), Ui.Small,
                new Rectangle(inner.Left + 12, inner.Top + 22, textWidth, 18), Ui.Muted, left);

            if (row.Profile.Pinned)
            {
                TextRenderer.DrawText(g, Ui.Glyph.Pin, Ui.SmallIcons, new Rectangle(inner.Right - 26, inner.Top, 20, inner.Height), Ui.Muted, left);
            }
        }

        #endregion Painting
    }
}
