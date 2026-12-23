using grapher.Models.Theming;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace grapher.Controls
{
    /// <summary>Shared fonts, icons and shades, all taken from the current theme so every control matches.</summary>
    public static class Ui
    {
        public static readonly Font Text = new Font("Segoe UI", 9.75f);
        public static readonly Font Small = new Font("Segoe UI", 8.75f);
        public static readonly Font Strong = new Font("Segoe UI Semibold", 9.75f);
        public static readonly Font Title = new Font("Segoe UI Semibold", 15f);
        /// <summary>The icon font that ships with Windows 10 and 11.</summary>
        public static readonly Font Icons = new Font("Segoe MDL2 Assets", 11f);
        public static readonly Font SmallIcons = new Font("Segoe MDL2 Assets", 8.5f);

        public static class Glyph
        {
            public const string Menu = "\uE700", Curve = "\uE9D2", Angle = "\uE7AD", Rules = "\uE8AB", History = "\uE81C",
                Settings = "\uE713", Search = "\uE721", Undo = "\uE7A7", Redo = "\uE7A6", Add = "\uE710", Sort = "\uE8CB",
                Pin = "\uE718", Down = "\uE70D", Right = "\uE76C", Check = "\uE73E", Warning = "\uE7BA", Folder = "\uE8B7",
                Delete = "\uE74D", Rename = "\uE8AC", Copy = "\uE8C8", Import = "\uE8B5", Export = "\uE74E", Power = "\uE7E8",
                Info = "\uE946", Reset = "\uE72C", Mouse = "\uE962";
        }

        private static ColorScheme Scheme => Theme.CurrentScheme;

        public static Color Border => ColorScheme.Mix(Scheme.Surface, Scheme.OnBackground, 0.14);
        public static Color Muted => ColorScheme.Mix(Scheme.OnBackground, Scheme.Surface, 0.36);
        public static Color Hover => ColorScheme.Mix(Scheme.Surface, Scheme.OnBackground, 0.08);
        public static Color Selected => ColorScheme.Mix(Scheme.Surface, Scheme.OnBackground, 0.13);
        public static Color Danger => Scheme.IsDark ? Color.FromArgb(255, 107, 107) : Color.FromArgb(196, 43, 28);

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, Rectangle r, float radius, Color fill, Color? border = null)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Rounded(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), radius))
            {
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (border != null) using (var pen = new Pen(border.Value)) g.DrawPath(pen, path);
            }
            g.SmoothingMode = old;
        }

        /// <summary>Gives a menu the theme's colors, submenus included.</summary>
        public static T StyleMenu<T>(T menu) where T : ToolStrip
        {
            menu.Renderer = new StyledMenuRenderer();
            menu.Font = Text;
            menu.BackColor = Scheme.Control;
            menu.ForeColor = Scheme.OnControl;

            foreach (ToolStripItem item in menu.Items)
            {
                item.ForeColor = Scheme.OnControl;
                item.BackColor = Scheme.Control;
                if (item is ToolStripMenuItem parent && parent.HasDropDownItems) StyleMenu(parent.DropDown);
            }
            return menu;
        }

        /// <summary>Colors a number box. Windows always draws its border and arrows light, so they are drawn over.</summary>
        public static void StyleNumber(NumericUpDown box)
        {
            box.BackColor = Scheme.Field;
            box.ForeColor = Scheme.OnField;

            var arrows = box.Controls[0];
            box.Paint -= DrawNumberBorder;
            box.Paint += DrawNumberBorder;
            arrows.Paint -= DrawNumberArrows;
            arrows.Paint += DrawNumberArrows;
            box.Invalidate(true);
        }

        private static void DrawNumberBorder(object sender, PaintEventArgs e)
        {
            var box = (Control)sender;
            using (var pen = new Pen(Scheme.Field)) e.Graphics.DrawRectangle(pen, 1, 1, box.Width - 3, box.Height - 3);
            using (var pen = new Pen(Scheme.ControlBorder)) e.Graphics.DrawRectangle(pen, 0, 0, box.Width - 1, box.Height - 1);
        }

        private static void DrawNumberArrows(object sender, PaintEventArgs e)
        {
            var arrows = (Control)sender;
            e.Graphics.Clear(Scheme.Field);
            int x = arrows.Width / 2, up = arrows.Height / 4, down = arrows.Height * 3 / 4;
            using (var brush = new SolidBrush(arrows.Enabled ? Scheme.OnBackground : Scheme.ControlBorder))
            {
                e.Graphics.FillPolygon(brush, new[] { new Point(x - 4, up + 2), new Point(x + 4, up + 2), new Point(x, up - 2) });
                e.Graphics.FillPolygon(brush, new[] { new Point(x - 3, down - 2), new Point(x + 4, down - 2), new Point(x, down + 2) });
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string app, string id);

        /// <summary>Dark scrollbars on dark themes (Windows 10 1809 and later; older versions keep the light ones).</summary>
        public static void StyleScrollbars(Control control)
        {
            if (control.IsHandleCreated) SetWindowTheme(control.Handle, Scheme.IsDark ? "DarkMode_Explorer" : "Explorer", null);
        }
    }

    /// <summary>A short fade between two states. Skipped when Windows' visual effects are turned off.</summary>
    public sealed class Fade : IDisposable
    {
        private const float Step = 0.2f;
        private readonly Timer timer = new Timer { Interval = 15 };
        private readonly Control control;
        private float target;

        public float Value { get; private set; }

        public Fade(Control control)
        {
            this.control = control;
            timer.Tick += (s, e) =>
            {
                Value = Value < target ? Math.Min(target, Value + Step) : Math.Max(target, Value - Step);
                if (Value == target) timer.Stop();
                control.Invalidate();
            };
            control.Disposed += (s, e) => Dispose();
        }

        public void To(bool on)
        {
            target = on ? 1 : 0;
            if (SystemInformation.UIEffectsEnabled && control.Visible)
            {
                timer.Start();
                return;
            }

            Value = target;
            control.Invalidate();
        }

        public void Dispose() => timer.Dispose();
    }

    /// <summary>A scrolling panel that repaints without flicker.</summary>
    public class SmoothPanel : Panel
    {
        /// <summary>Sides that get a thin divider line.</summary>
        public AnchorStyles Lines { get; set; }

        public SmoothPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Ui.Border))
            {
                if (Lines.HasFlag(AnchorStyles.Top)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
                if (Lines.HasFlag(AnchorStyles.Bottom)) e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
                if (Lines.HasFlag(AnchorStyles.Left)) e.Graphics.DrawLine(pen, 0, 0, 0, Height);
                if (Lines.HasFlag(AnchorStyles.Right)) e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Ui.StyleScrollbars(this);
        }

        // Keeps the scroll position when a control inside gets focus by a click.
        protected override Point ScrollToControl(Control activeControl) =>
            MouseButtons == MouseButtons.None ? base.ScrollToControl(activeControl) : DisplayRectangle.Location;
    }
}
