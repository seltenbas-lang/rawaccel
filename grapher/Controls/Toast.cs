using grapher.Models.Theming;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace grapher.Controls
{
    /// <summary>A short message that slides in at the bottom of the window and leaves by itself.</summary>
    public class Toast : Control
    {
        private const int Edge = 20;
        private readonly Timer slide = new Timer { Interval = 15 };
        private readonly Timer life = new Timer();
        private readonly FlatButton action = new FlatButton { Kind = FlatButtonKind.Ghost, Height = 30, TabStop = false };
        private Action onAction;
        private bool error;
        private bool leaving;

        public Toast(Control parent)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            Visible = false;
            Font = Ui.Text;
            AccessibleRole = AccessibleRole.Alert;
            Controls.Add(action);
            Parent = parent;

            slide.Tick += (s, e) => Slide();
            life.Tick += (s, e) => Dismiss();
            parent.Resize += (s, e) => { if (Visible) Place(Resting); };
            Click += (s, e) => Dismiss();
            action.Click += (s, e) =>
            {
                var run = onAction;
                Hide();
                run?.Invoke();
            };
        }

        private int Resting => Parent.ClientSize.Height - Height - Edge;

        public void Show(string message, bool isError = false, string actionText = null, Action run = null)
        {
            error = isError;
            onAction = run;
            Text = message;
            AccessibleName = message;
            BackColor = ColorScheme.Mix(Theme.CurrentScheme.Surface, Theme.CurrentScheme.OnBackground, 0.16);

            action.Visible = actionText != null;
            action.Text = actionText ?? "";
            action.Width = actionText == null ? 0 : action.FitWidth;

            var room = Math.Max(200, Parent.ClientSize.Width - Edge * 2);
            var textWidth = Math.Min(room - 72 - action.Width, 460);
            var measured = TextRenderer.MeasureText(message, Font, new Size(textWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Size = new Size(measured.Width + 72 + action.Width, Math.Max(46, measured.Height + 26));
            action.Location = new Point(Width - action.Width - 8, (Height - action.Height) / 2);

            leaving = false;
            Region = new Region(Ui.Rounded(new RectangleF(0, 0, Width, Height), 8));
            Place(SystemInformation.UIEffectsEnabled ? Parent.ClientSize.Height : Resting);
            base.Show();
            BringToFront();
            Invalidate();
            slide.Start();

            life.Stop();
            life.Interval = isError ? 9000 : actionText != null ? 7000 : 3500;
            life.Start();
            AccessibilityNotifyClients(AccessibleEvents.SystemAlert, -1);
        }

        public new void Hide()
        {
            life.Stop();
            slide.Stop();
            base.Hide();
        }

        private void Dismiss()
        {
            life.Stop();
            leaving = true;
            slide.Start();
        }

        private void Slide()
        {
            var target = leaving ? Parent.ClientSize.Height : Resting;
            var distance = target - Top;
            if (Math.Abs(distance) <= 1)
            {
                slide.Stop();
                Place(target);
                if (leaving) base.Hide();
                return;
            }
            Place(Top + distance / 4 + Math.Sign(distance));
        }

        private void Place(int top) => Location = new Point((Parent.ClientSize.Width - Width) / 2, top);

        protected override void OnPaint(PaintEventArgs e)
        {
            var scheme = Theme.CurrentScheme;
            e.Graphics.Clear(BackColor);
            TextRenderer.DrawText(e.Graphics, error ? Ui.Glyph.Warning : Ui.Glyph.Check, Ui.Icons, new Rectangle(14, 0, 24, Height),
                error ? Ui.Danger : scheme.Primary, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(46, 0, Width - 54 - action.Width, Height), scheme.OnBackground,
                TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { slide.Dispose(); life.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
