using grapher.Models.Theming;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace grapher.Controls
{
    public enum FlatButtonKind
    {
        /// <summary>Filled with the accent color. One per view.</summary>
        Primary,
        Secondary,
        /// <summary>No outline until the pointer is over it.</summary>
        Ghost,
        /// <summary>Navigation: the selected one is underlined in the accent color.</summary>
        Tab,
        /// <summary>One choice out of a small set: the selected one is filled.</summary>
        Choice
    }

    /// <summary>The app's button: an icon, a label or both, drawn in the current theme with a short hover fade.</summary>
    public class FlatButton : Button
    {
        private const int Pad = 12;
        private const int IconWidth = 18;
        private const int Gap = 7;

        private readonly Fade hover;
        private bool pressed;
        private bool selected;
        private bool compact;
        private string glyph;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            hover = new Fade(this);
            Font = Ui.Text;
            Margin = new Padding(3, 0, 3, 0);
            Size = new Size(96, 34);
        }

        [DefaultValue(FlatButtonKind.Primary)]
        public FlatButtonKind Kind { get; set; } = FlatButtonKind.Secondary;

        [DefaultValue(null)]
        public string Glyph { get => glyph; set { glyph = value; Invalidate(); } }

        [DefaultValue(false)]
        public bool Selected
        {
            get => selected;
            set
            {
                selected = value;
                AccessibleDescription = value ? "Selected" : null;
                Invalidate();
            }
        }

        /// <summary>Shows only the icon, for narrow windows. The label stays available to screen readers.</summary>
        [DefaultValue(false)]
        public bool Compact { get => compact; set { compact = value; Invalidate(); } }

        private bool ShowsText => Text.Length > 0 && !(Compact && Glyph != null);

        /// <summary>The width that fits the content.</summary>
        public int FitWidth
        {
            get
            {
                if (!ShowsText) return 36;
                return TextRenderer.MeasureText(Text, Font).Width + Pad * 2 + (Glyph == null ? 0 : IconWidth + Gap);
            }
        }

        public override Size GetPreferredSize(Size proposedSize) => new Size(Math.Max(FitWidth, MinimumSize.Width), Math.Max(34, MinimumSize.Height));

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover.To(true); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover.To(false); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = e.Button == MouseButtons.Left; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var scheme = Theme.CurrentScheme;
            var back = Parent?.BackColor ?? scheme.Surface;
            var tone = Enabled ? hover.Value : 0f;

            g.Clear(back);

            Color fill = back, text = scheme.OnBackground;
            Color? border = null;

            switch (Kind)
            {
                case FlatButtonKind.Primary:
                    fill = ColorScheme.Mix(scheme.Primary, ColorScheme.ReadableTextOn(scheme.Primary), pressed ? 0.18 : tone * 0.10);
                    text = ColorScheme.ReadableTextOn(scheme.Primary);
                    break;
                case FlatButtonKind.Secondary:
                    fill = ColorScheme.Mix(back, scheme.OnBackground, 0.05 + tone * 0.06 + (pressed ? 0.05 : 0));
                    border = ColorScheme.Mix(back, scheme.OnBackground, 0.20);
                    break;
                case FlatButtonKind.Ghost:
                    fill = ColorScheme.Mix(back, scheme.OnBackground, tone * 0.09 + (pressed ? 0.05 : 0));
                    break;
                case FlatButtonKind.Tab:
                    fill = ColorScheme.Mix(back, scheme.OnBackground, tone * 0.07);
                    text = Selected ? scheme.OnBackground : ColorScheme.Mix(Ui.Muted, scheme.OnBackground, tone);
                    break;
                case FlatButtonKind.Choice:
                    fill = ColorScheme.Mix(back, scheme.OnBackground, Selected ? 0.15 : tone * 0.07);
                    text = Selected ? scheme.OnBackground : ColorScheme.Mix(Ui.Muted, scheme.OnBackground, tone);
                    break;
            }

            if (!Enabled)
            {
                fill = ColorScheme.Mix(back, scheme.OnBackground, Kind == FlatButtonKind.Primary ? 0.10 : 0);
                text = ColorScheme.Mix(back, scheme.OnBackground, 0.45);
            }

            var body = Kind == FlatButtonKind.Tab ? new Rectangle(0, 6, Width, Height - 12) : ClientRectangle;
            Ui.FillRounded(g, body, 6, fill, border);

            if (Kind == FlatButtonKind.Tab && Selected)
            {
                using (var brush = new SolidBrush(scheme.Primary)) g.FillRectangle(brush, Pad, Height - 3, Width - Pad * 2, 3);
            }

            const TextFormatFlags centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            var iconColor = Kind == FlatButtonKind.Tab && Selected ? scheme.Primary : text;

            if (!ShowsText)
            {
                TextRenderer.DrawText(g, Glyph, Ui.Icons, ClientRectangle, iconColor, centered);
            }
            else
            {
                var left = 0;
                if (Glyph != null)
                {
                    var content = TextRenderer.MeasureText(Text, Font).Width + IconWidth + Gap;
                    left = Math.Max(Pad / 2, (Width - content) / 2);
                    TextRenderer.DrawText(g, Glyph, Ui.Icons, new Rectangle(left, 0, IconWidth, Height), iconColor, centered);
                    left += IconWidth + Gap;
                }

                TextRenderer.DrawText(g, Text, Font, new Rectangle(left, 0, Width - left, Height), text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                    (Glyph == null ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
            }

            if (Focused && ShowFocusCues)
            {
                using (var path = Ui.Rounded(new RectangleF(1, 1, Width - 3, Height - 3), 6))
                using (var pen = new Pen(scheme.OnBackground, 1.5f))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.DrawPath(pen, path);
                }
            }
        }
    }
}
