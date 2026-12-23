using grapher.Models.Theming;
using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace grapher.Controls
{
    /// <summary>A table in the current theme. Its columns share the width, and an empty table says what goes in it.</summary>
    public class ThemedList : ListView
    {
        private const int WM_PAINT = 0xF;
        private const int SB_HORZ = 0;

        [DllImport("user32.dll")]
        private static extern bool ShowScrollBar(IntPtr hwnd, int bar, bool show);

        private readonly int[] shares;
        private int filled = -1;

        public string EmptyText { get; set; } = "";

        public ThemedList(params (string name, int share)[] columns)
        {
            shares = columns.Select(c => c.share).ToArray();
            View = View.Details;
            FullRowSelect = true;
            MultiSelect = false;
            HideSelection = false;
            BorderStyle = BorderStyle.None;
            OwnerDraw = true;
            DoubleBuffered = true;
            Font = Ui.Text;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;
            // Rows are as tall as the image list, so an empty one sets the row height.
            SmallImageList = new ImageList { ImageSize = new Size(1, 34) };
            foreach (var (name, share) in columns) Columns.Add(name, share);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Ui.StyleScrollbars(this);
            FillWidth();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            FillWidth();
        }

        private void FillWidth()
        {
            // Raised while the base class is being built, and whenever the scrollbar comes or goes.
            var room = ClientSize.Width;
            if (shares == null || Columns.Count < shares.Length || room == filled) return;
            filled = room;

            for (int i = 0; i < shares.Length - 1; i++) Columns[i].Width = room * shares[i] / shares.Sum();
            Columns[shares.Length - 1].Width = room - Columns.Cast<ColumnHeader>().Take(shares.Length - 1).Sum(c => c.Width);
            // The columns always fit, but Windows can keep a sideways scrollbar from a wider size.
            if (IsHandleCreated) ShowScrollBar(Handle, SB_HORZ, false);
        }

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
        {
            using (var brush = new SolidBrush(BackColor)) e.Graphics.FillRectangle(brush, e.Bounds);
            using (var pen = new Pen(Ui.Border)) e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            DrawCell(e.Graphics, e.Header.Text, Ui.Small, e.Bounds, Ui.Muted);
        }

        protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
        {
            using (var brush = new SolidBrush(e.Item.Selected ? Ui.Selected : BackColor)) e.Graphics.FillRectangle(brush, e.Bounds);
            DrawCell(e.Graphics, e.SubItem.Text, Font, e.Bounds, e.Item.ForeColor);
        }

        private static void DrawCell(Graphics g, string text, Font font, Rectangle bounds, Color color) =>
            TextRenderer.DrawText(g, text, font, new Rectangle(bounds.Left + 10, bounds.Top, bounds.Width - 14, bounds.Height), color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != WM_PAINT) return;
            FillWidth();
            if (Items.Count > 0) return;

            using (var g = Graphics.FromHwnd(Handle))
            {
                TextRenderer.DrawText(g, EmptyText, Font, new Rectangle(40, 40, ClientSize.Width - 80, Math.Max(80, ClientSize.Height - 80)), Ui.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            }
        }
    }
}
