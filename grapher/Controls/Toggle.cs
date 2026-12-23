using grapher.Models.Theming;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace grapher.Controls
{
    /// <summary>An on/off switch. Still a CheckBox, so the keyboard and screen readers treat it as one.</summary>
    public class Toggle : CheckBox
    {
        private readonly Fade hover;

        public Toggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            hover = new Fade(this);
            AutoSize = false;
            Size = new Size(46, 26);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover.To(true); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover.To(false); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var scheme = Theme.CurrentScheme;
            var back = Parent?.BackColor ?? scheme.Surface;
            e.Graphics.Clear(back);

            var track = new Rectangle(2, 3, Width - 4, Height - 6);
            var on = ColorScheme.Mix(scheme.Primary, scheme.OnBackground, hover.Value * 0.12);
            var off = ColorScheme.Mix(back, scheme.OnBackground, 0.12 + hover.Value * 0.08);
            Ui.FillRounded(e.Graphics, track, track.Height / 2f, Checked ? on : off, Checked ? on : ColorScheme.Mix(back, scheme.OnBackground, 0.45));

            var knob = track.Height - 8;
            Ui.FillRounded(e.Graphics, new Rectangle(Checked ? track.Right - knob - 5 : track.Left + 4, track.Top + 4, knob, knob), knob / 2f,
                Checked ? ColorScheme.ReadableTextOn(on) : scheme.OnBackground);

            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle, scheme.OnBackground, back);
        }
    }
}
