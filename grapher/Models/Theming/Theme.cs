using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using grapher.Controls;
using grapher.Models.Theming.Controls;
using Cursor = System.Windows.Forms.Cursor;

namespace grapher.Models.Theming
{
    public class Theme
    {
        private const TextFormatFlags TextFormatFlags = System.Windows.Forms.TextFormatFlags.HorizontalCenter |
                                                        System.Windows.Forms.TextFormatFlags.VerticalCenter |
                                                        System.Windows.Forms.TextFormatFlags.WordBreak;

        public static ColorScheme CurrentScheme
        {
            get => _currentScheme;
            set
            {
                _previousScheme = _currentScheme;
                _currentScheme = value;
            }
        }

        private static readonly ConditionalWeakTable<Button, object> StyledButtons = new ConditionalWeakTable<Button, object>();

        private static ColorScheme _previousScheme = null;
        private static ColorScheme _currentScheme;

        public static void Apply(Form form, MenuStrip menu = null)
        {
            form.BackColor = CurrentScheme.Background;
            form.ForeColor = CurrentScheme.OnBackground;
            ApplyTitleBar(form);

            if (form.HasChildren)
            {
                if (_previousScheme != null)
                {
                    RemoveEvents(form.Controls);
                }

                ApplyTheme(form.Controls);
            }

            if (menu == null)
            {
                return;
            }

            menu.BackColor = CurrentScheme.MenuBackground;
            menu.ForeColor = CurrentScheme.OnControl;

            var menuRenderer = new StyledMenuRenderer();
            menu.Renderer = menuRenderer;

            foreach (ToolStripMenuItem item in menu.Items)
            {
                ApplyTheme(item);
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>
        /// Dark themes get a dark window title bar (Windows 10 1809 and later). Older Windows
        /// simply ignores the request and keeps the standard title bar.
        /// </summary>
        private static void ApplyTitleBar(Form form)
        {
            if (!form.IsHandleCreated)
            {
                form.HandleCreated -= Form_HandleCreated;
                form.HandleCreated += Form_HandleCreated;
                return;
            }

            var useDark = CurrentScheme.IsDark ? 1 : 0;

            try
            {
                // 20 is DWMWA_USE_IMMERSIVE_DARK_MODE; builds before Windows 10 20H1 used 19.
                if (DwmSetWindowAttribute(form.Handle, 20, ref useDark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(form.Handle, 19, ref useDark, sizeof(int));
                }
            }
            catch (DllNotFoundException)
            {
                return;
            }
            catch (EntryPointNotFoundException)
            {
                return;
            }

            // Windows 10 only repaints an open window's title bar when the window gains or loses focus.
            if (!form.Visible) return;
            const int WM_NCACTIVATE = 0x86;
            var active = Form.ActiveForm == form;
            SendMessage(form.Handle, WM_NCACTIVATE, (IntPtr)(active ? 0 : 1), IntPtr.Zero);
            SendMessage(form.Handle, WM_NCACTIVATE, (IntPtr)(active ? 1 : 0), IntPtr.Zero);
        }

        private static void Form_HandleCreated(object sender, EventArgs e)
        {
            var form = (Form)sender;
            form.HandleCreated -= Form_HandleCreated;
            ApplyTitleBar(form);
        }

        private static void ApplyTheme(ToolStripDropDownItem item)
        {
            item.BackColor = CurrentScheme.MenuBackground;
            item.ForeColor = CurrentScheme.OnControl;

            if (!item.HasDropDownItems) return;

            foreach (ToolStripItem child in item.DropDownItems)
            {
                if (child is ToolStripMenuItem toolStripItem)
                {
                    ApplyTheme(toolStripItem);
                }
            }
        }

        public static void ApplyTheme(Control.ControlCollection container)
        {
            foreach (Control control in container)
            {
                switch (control)
                {
                    // These read the theme every time they paint.
                    case FlatButton _:
                    case Toggle _:
                    case ProfileList _:
                    case ThemedList _:
                        control.Invalidate();
                        continue;
                    case Chart chart:
                    {
                        SetChartColors(chart);

                        chart.Series[0].Color = CurrentScheme.Primary;
                        chart.Series[1].Color = CurrentScheme.MouseMovement;
                        chart.Series[2].Color = CurrentScheme.Secondary;
                        if (chart.Series.Count > 3)
                        {
                            chart.Series[3].Color = CurrentScheme.MouseMovement;
                        }

                        break;
                    }
                    case Label _:
                    {
                        control.ForeColor = CurrentScheme.OnBackground;
                        break;
                    }
                    case CheckBox checkBox:
                    {
                        checkBox.Appearance = Appearance.Button;
                        checkBox.FlatStyle = FlatStyle.Flat;
                        checkBox.TextAlign = ContentAlignment.MiddleLeft;
                        checkBox.FlatAppearance.BorderSize = 0;
                        checkBox.AutoSize = false;
                        checkBox.BackColor = CurrentScheme.Background;
                        checkBox.ForeColor = CurrentScheme.OnControl;
                        checkBox.Paint += CheckBox_Paint;
                        break;
                    }
                    case Panel _:
                    {
                        control.BackColor = CurrentScheme.Surface;
                        control.ForeColor = CurrentScheme.OnBackground;
                        break;
                    }
                    case Button button:
                    {
                        if (button.FlatStyle == FlatStyle.Flat && !StyledButtons.TryGetValue(button, out var _))
                        {
                            // Handle this button like a Label instead.
                            control.ForeColor = CurrentScheme.OnBackground;
                            control.BackColor = CurrentScheme.Surface;
                            button.FlatAppearance.MouseOverBackColor = Ui.Hover;
                            button.FlatAppearance.MouseDownBackColor = Ui.Selected;
                            break;
                        }

                        // Styling makes a button flat, so remember which ones didn't start out that way.
                        StyledButtons.GetValue(button, _ => new object());
                        button.FlatStyle = FlatStyle.Flat;
                        button.FlatAppearance.BorderColor = CurrentScheme.ButtonBorder;
                        button.ForeColor = CurrentScheme.OnControl;
                        button.BackColor = CurrentScheme.ButtonFace;
                        button.FlatAppearance.BorderSize = 1;
                        button.FlatAppearance.MouseOverBackColor =
                            ColorScheme.Mix(CurrentScheme.ButtonFace, CurrentScheme.Primary, 0.22);
                        button.FlatAppearance.MouseDownBackColor =
                            ColorScheme.Mix(CurrentScheme.ButtonFace, CurrentScheme.Primary, 0.40);
                        button.Paint += Button_Paint;
                        button.EnabledChanged += Button_EnabledChanged;

                        break;
                    }
                    case ThemeableRichTextBox richTextBox:
                    {
                        control.BackColor = CurrentScheme.Field;
                        control.ForeColor = CurrentScheme.OnField;
                        richTextBox.BorderStyle = BorderStyle.Fixed3D;
                        richTextBox.BorderColor = CurrentScheme.ControlBorder;
                        richTextBox.ReadOnlyBackColor = CurrentScheme.DisabledControl;
                        break;
                    }
                    case ThemeableComboBox comboBox:
                    {
                        comboBox.BackColor = CurrentScheme.Field;
                        comboBox.ForeColor = CurrentScheme.OnField;
                        comboBox.BorderColor = CurrentScheme.ControlBorder;
                        comboBox.ButtonColor = CurrentScheme.Control;
                        break;
                    }
                    case ThemeableTextBox textBox:
                    {
                        textBox.BackColor = CurrentScheme.Field;
                        textBox.ForeColor = CurrentScheme.OnField;
                        textBox.BorderStyle = BorderStyle.Fixed3D;
                        textBox.BorderColor = CurrentScheme.ControlBorder;
                        break;
                    }
                    case ListBox list:
                    {
                        list.BackColor = CurrentScheme.Field;
                        list.ForeColor = CurrentScheme.OnField;
                        list.BorderStyle = BorderStyle.FixedSingle;
                        break;
                    }
                    case NumericUpDown number:
                    {
                        Ui.StyleNumber(number);
                        continue;
                    }
                    case TextBox textBox when textBox.ReadOnly:
                    {
                        control.BackColor = CurrentScheme.Surface;
                        control.ForeColor = CurrentScheme.OnBackground;
                        break;
                    }
                    case ComboBox _:
                    {
                        Console.WriteLine(
                            "Please replace all ComboBoxes with the ThemeambleComboBox, so theming can be applied"
                        );
                        break;
                    }
                    case TextBox _:
                    {
                        Console.WriteLine(
                            "Please replace all TextBoxes with the ThemeambleTextBox, so theming can be correctly applied"
                        );

                        break;
                    }
                    case RichTextBox _:
                    {
                        Console.WriteLine(
                            "Please replace all RichTextBoxes with the ThemeambleRichTextBox, so theming can be correctly applied"
                        );

                        break;
                    }
                }

                if (control.HasChildren)
                {
                    ApplyTheme(control.Controls);
                }
            }
        }

        private static void RemoveEvents(Control.ControlCollection container)
        {
            foreach (Control control in container)
            {
                switch (control)
                {
                    case CheckBox checkBox:
                    {
                        checkBox.Paint -= CheckBox_Paint;
                        break;
                    }
                    case Button button:
                    {
                        button.Paint -= Button_Paint;
                        button.EnabledChanged -= Button_EnabledChanged;

                        break;
                    }
                }

                if (control.HasChildren)
                {
                    RemoveEvents(control.Controls);
                }
            }
        }

        private static void Button_EnabledChanged(object sender, EventArgs e)
        {
            var button = (Button)sender;

            button.BackColor = !button.Enabled ? CurrentScheme.DisabledControl : CurrentScheme.ButtonFace;
        }

        private static void Button_Paint(object sender, PaintEventArgs e)
        {
            var button = (Button)sender;

            if (!button.Enabled)
            {
                e.Graphics.Clear(button.BackColor);

                TextRenderer.DrawText(e.Graphics, button.Text, button.Font, e.ClipRectangle, button.ForeColor,
                    TextFormatFlags);

                return;
            }

            var hovered = button.ClientRectangle.Contains(button.PointToClient(Cursor.Position));
            var pressed = hovered && (Control.MouseButtons & MouseButtons.Left) != 0;

            e.Graphics.Clear(button.Parent?.BackColor ?? CurrentScheme.Background);
            Ui.FillRounded(e.Graphics, button.ClientRectangle, 6, pressed ? Ui.Selected : hovered ? Ui.Hover : CurrentScheme.Surface, Ui.Border);
            TextRenderer.DrawText(e.Graphics, button.Text, button.Font, button.ClientRectangle, CurrentScheme.OnBackground, TextFormatFlags);
        }

        private static void CheckBox_Paint(object sender, PaintEventArgs e)
        {
            var checkBox = (CheckBox)sender;
            var g = e.Graphics;

            g.Clear(checkBox.Parent?.BackColor ?? CurrentScheme.Surface);

            const int checkBoxSize = 14;
            const int textSpacing = 6;

            // Center the box on the text line instead of pinning it to the top edge.
            var box = new Rectangle(0, Math.Max(0, (checkBox.Height - checkBoxSize) / 2),
                checkBoxSize - 1, checkBoxSize - 1);

            const int textOffset = checkBoxSize + textSpacing;
            var textBounds = new Rectangle(textOffset, 0, checkBox.Width - textOffset, checkBox.Height);
            var textColor = checkBox.Enabled ? checkBox.ForeColor : CurrentScheme.OnDisabledControl;
            TextRenderer.DrawText(g, checkBox.Text, checkBox.Font, textBounds, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);

            var isHovering = checkBox.Enabled && checkBox.ClientRectangle.Contains(checkBox.PointToClient(Cursor.Position));

            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (checkBox.Checked)
            {
                var fill = isHovering
                    ? ColorScheme.Mix(CurrentScheme.CheckBoxChecked, CurrentScheme.OnBackground, 0.15)
                    : CurrentScheme.CheckBoxChecked;

                if (CurrentScheme.UseAccentGradientsForCheckboxes)
                {
                    using (var brush = GetGradientBrush(box, fill, CurrentScheme.Secondary))
                    {
                        g.FillRectangle(brush, box);
                    }
                }
                else
                {
                    using (var brush = new SolidBrush(fill))
                    {
                        g.FillRectangle(brush, box);
                    }
                }

                using (var pen = new Pen(ColorScheme.ReadableTextOn(fill), 2f))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new[]
                    {
                        new PointF(box.Left + box.Width * 0.22f, box.Top + box.Height * 0.52f),
                        new PointF(box.Left + box.Width * 0.42f, box.Top + box.Height * 0.72f),
                        new PointF(box.Left + box.Width * 0.78f, box.Top + box.Height * 0.30f)
                    });
                }
            }
            else
            {
                using (var brush = new SolidBrush(isHovering ? CurrentScheme.CheckBoxHover : CurrentScheme.CheckBoxBackground))
                {
                    g.FillRectangle(brush, box);
                }
            }

            g.SmoothingMode = SmoothingMode.None;

            using (var pen = new Pen(isHovering ? CurrentScheme.Primary : CurrentScheme.CheckBoxBorder))
            {
                g.DrawRectangle(pen, box);
            }
        }

        private static LinearGradientBrush GetGradientBrush(
            Rectangle rect, Color primary, Color secondary, int angle = 315
        )
        {
            return new LinearGradientBrush(rect,
                primary,
                secondary,
                angle
            );
        }

        private static void SetChartColors(Chart chart)
        {
            chart.ForeColor = CurrentScheme.ChartForeground;
            chart.BackColor = CurrentScheme.ChartBackground;

            chart.Titles[0].ForeColor = CurrentScheme.ChartForeground;

            chart.ChartAreas[0].AxisX.LabelStyle.ForeColor = CurrentScheme.ChartForeground;
            chart.ChartAreas[0].AxisY.LabelStyle.ForeColor = CurrentScheme.ChartForeground;

            chart.ChartAreas[0].AxisX.LineColor = CurrentScheme.ChartForeground;
            chart.ChartAreas[0].AxisY.LineColor = CurrentScheme.ChartForeground;
            chart.ChartAreas[0].AxisY.MajorTickMark.LineColor = CurrentScheme.ChartForeground;
            chart.ChartAreas[0].AxisX.MajorTickMark.LineColor = CurrentScheme.ChartForeground;

            // Grid lines are blended into the background so the curves stand out, not the grid.
            var majorGrid = ColorScheme.Mix(CurrentScheme.ChartBackground, CurrentScheme.ChartForeground, 0.22);
            var minorGrid = ColorScheme.Mix(CurrentScheme.ChartBackground, CurrentScheme.ChartForeground, 0.12);
            chart.ChartAreas[0].AxisX.MajorGrid.LineColor = majorGrid;
            chart.ChartAreas[0].AxisY.MajorGrid.LineColor = majorGrid;

            chart.ChartAreas[0].AxisX.MinorGrid.LineColor = minorGrid;
            chart.Legends[0].ForeColor = CurrentScheme.ChartForeground;

            chart.ChartAreas[0].AxisX.TitleForeColor = CurrentScheme.ChartForeground;
            chart.ChartAreas[0].AxisY.TitleForeColor = CurrentScheme.ChartForeground;

            chart.ChartAreas[0].BorderColor = majorGrid;
        }
    }
}