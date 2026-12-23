using grapher.Models.Theming;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace grapher.Controls
{
    /// <summary>The app's message, question and name prompts, in the current theme.</summary>
    public class AppDialog : Form
    {
        private const int ContentWidth = 400;

        internal TextBox Input { get; private set; }
        internal Label Problem { get; private set; }
        internal FlatButton MainButton { get; private set; }

        private AppDialog(string title, string message)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            ShowIcon = false;
            AutoScaleMode = AutoScaleMode.None;
            Theme.Apply(this);
            BackColor = Theme.CurrentScheme.Surface;

            Controls.Add(new Label
            {
                Text = message,
                Font = Ui.Text,
                UseMnemonic = false,
                ForeColor = Theme.CurrentScheme.OnBackground,
                Location = new Point(24, 22),
                Size = new Size(ContentWidth, TextRenderer.MeasureText(message, Ui.Text, new Size(ContentWidth - 8, 0),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 4)
            });
        }

        private int ContentBottom => Controls[Controls.Count - 1].Bottom;

        /// <summary>Adds the buttons, main one rightmost, and sizes the window to fit.</summary>
        private void AddButtons(params (string text, DialogResult result, FlatButtonKind kind)[] buttons)
        {
            var top = ContentBottom + 24;
            var right = ContentWidth + 24;

            foreach (var (text, result, kind) in buttons)
            {
                var button = new FlatButton { Text = text, Kind = kind, DialogResult = result };
                button.Size = new Size(Math.Max(92, button.FitWidth + 8), 34);
                right -= button.Width;
                button.Location = new Point(right, top);
                right -= 10;
                Controls.Add(button);

                if (MainButton == null)
                {
                    MainButton = button;
                    AcceptButton = button;
                }
                if (result == DialogResult.Cancel) CancelButton = button;
            }

            ClientSize = new Size(ContentWidth + 48, top + 34 + 20);
        }

        public static void Tell(IWin32Window owner, string title, string message)
        {
            using (var dialog = new AppDialog(title, message))
            {
                dialog.AddButtons(("Close", DialogResult.Cancel, FlatButtonKind.Secondary));
                dialog.ShowDialog(owner);
            }
        }

        /// <summary>Asks before something that removes or replaces. Cancel has the focus, so Enter alone never confirms.</summary>
        public static bool Confirm(IWin32Window owner, string title, string message, string confirm)
        {
            using (var dialog = new AppDialog(title, message))
            {
                dialog.AddButtons((confirm, DialogResult.OK, FlatButtonKind.Primary), ("Cancel", DialogResult.Cancel, FlatButtonKind.Secondary));
                dialog.ActiveControl = (Control)dialog.CancelButton;
                return dialog.ShowDialog(owner) == DialogResult.OK;
            }
        }

        /// <summary>A choice between two actions, or Cancel.</summary>
        public static DialogResult Choose(IWin32Window owner, string title, string message, string yes, string no)
        {
            using (var dialog = new AppDialog(title, message))
            {
                dialog.AddButtons((yes, DialogResult.Yes, FlatButtonKind.Primary), (no, DialogResult.No, FlatButtonKind.Secondary),
                    ("Cancel", DialogResult.Cancel, FlatButtonKind.Secondary));
                return dialog.ShowDialog(owner);
            }
        }

        /// <summary>Asks for a name. Returns null when cancelled. <paramref name="problem"/> explains what is wrong with an entry.</summary>
        public static string Prompt(IWin32Window owner, string title, string label, string initial, string confirm, Func<string, string> problem)
        {
            using (var dialog = new AppDialog(title, label))
            {
                var scheme = Theme.CurrentScheme;
                dialog.Input = new TextBox
                {
                    Text = initial,
                    AccessibleName = label,
                    Font = new Font("Segoe UI", 11f),
                    BorderStyle = BorderStyle.FixedSingle,
                    BackColor = scheme.Field,
                    ForeColor = scheme.OnBackground,
                    Location = new Point(24, dialog.ContentBottom + 10),
                    Width = ContentWidth
                };
                dialog.Controls.Add(dialog.Input);
                dialog.Problem = new Label { Font = Ui.Small, ForeColor = Ui.Danger, Location = new Point(24, dialog.Input.Bottom + 6), Size = new Size(ContentWidth, 18), UseMnemonic = false };
                dialog.Controls.Add(dialog.Problem);
                dialog.AddButtons((confirm, DialogResult.OK, FlatButtonKind.Primary), ("Cancel", DialogResult.Cancel, FlatButtonKind.Secondary));

                void Check()
                {
                    var found = problem(dialog.Input.Text);
                    dialog.MainButton.Enabled = found == null;
                    // An empty box needs no error text, only a disabled button.
                    dialog.Problem.Text = dialog.Input.Text.Trim().Length == 0 ? "" : found;
                }
                dialog.Input.TextChanged += (s, e) => Check();
                Check();
                dialog.ActiveControl = dialog.Input;
                dialog.Input.SelectAll();

                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Input.Text.Trim() : null;
            }
        }
    }
}
