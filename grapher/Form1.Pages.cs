using grapher.Common;
using grapher.Controls;
using grapher.Models.Serialized;
using grapher.Models.Theming;
using grapher.Models.Theming.Controls;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace grapher
{
    /// <summary>The Rules, History and Preferences pages.</summary>
    public partial class RawAcceleration
    {
        private Panel RulesPage;
        private Panel HistoryPage;
        private Panel OptionsPage;
        private ThemedList RulesList;
        private ThemedList HistoryList;
        private ComboBox RuleApp;
        private ComboBox RuleProfile;
        private Toggle RulesOn;
        private FlatButton AddRuleButton;
        private FlatButton RemoveRuleButton;
        private FlatButton RestoreButton;
        private FlatButton ClearHistoryButton;
        private ComboBox StartupChoice;
        private ComboBox ThemeChoice;
        private NumericUpDown DpiBox;
        private NumericUpDown PollRateBox;
        private ToolStripMenuItem ThemeMenuItem;
        private List<HistoryEntry> History = new List<HistoryEntry>();
        private readonly List<(string name, Control control)> PreferenceRows = new List<(string, Control)>();
        private readonly Timer RulesTimer = new Timer { Interval = 2000 };

        private void BuildPages()
        {
            BuildRulesPage();
            BuildHistoryPage();
            BuildPreferencesPage();
        }

        /// <summary>A page with a table and a row of controls above it that wraps in narrow windows.</summary>
        private static Panel MakePage(Control body, params Control[] tools)
        {
            var page = new Panel { Dock = DockStyle.Fill, Visible = false, Padding = new Padding(20, 4, 20, 20) };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 12) };
            bar.Controls.AddRange(tools);
            body.Dock = DockStyle.Fill;
            // The last control added is docked first.
            page.Controls.AddRange(new[] { body, bar });
            return page;
        }

        private static FlatButton MakeButton(string text, EventHandler click, FlatButtonKind kind = FlatButtonKind.Secondary)
        {
            var button = new FlatButton { Text = text, Kind = kind };
            button.Size = new Size(button.FitWidth + 8, 34);
            button.Click += click;
            return button;
        }

        private static ComboBox MakeCombo(int width, ComboBoxStyle style, string name) =>
            new ThemeableComboBox { Width = width, Font = Ui.Text, DropDownStyle = style, AccessibleName = name, Margin = new Padding(3, 5, 6, 3) };

        #region Rules

        private void BuildRulesPage()
        {
            RulesList = new ThemedList(("App", 260), ("Profile while it runs", 260))
            {
                EmptyText = "No rules yet. Open your game, pick it above, choose a profile and click Add rule.\n\n" +
                            "Raw Accel has to stay open for rules to work. Minimized is fine."
            };
            RulesOn = new Toggle { AccessibleName = "Rules on", Checked = AccelGUI.Rules.Enabled, Margin = new Padding(3, 4, 3, 0) };
            RulesOn.CheckedChanged += (s, e) =>
            {
                AccelGUI.Rules.Enabled = RulesOn.Checked;
                AccelGUI.SaveRules();
            };
            var onLabel = new Label { Text = "Rules on", Font = Ui.Text, AutoSize = true, Margin = new Padding(3, 8, 20, 0) };
            onLabel.Click += (s, e) => RulesOn.Checked = !RulesOn.Checked;

            RuleApp = MakeCombo(220, ComboBoxStyle.DropDown, "App, such as game.exe");
            RuleApp.DropDown += (s, e) =>
            {
                var typed = RuleApp.Text;
                RuleApp.Items.Clear();
                RuleApp.Items.AddRange(WindowedAppNames().ToArray<object>());
                RuleApp.Text = typed;
            };
            RuleApp.TextChanged += (s, e) => UpdateRuleButtons();
            Tips.SetToolTip(RuleApp, "Pick a running app, or type its name, such as game.exe");
            RuleProfile = MakeCombo(180, ComboBoxStyle.DropDownList, "Profile");
            AddRuleButton = MakeButton("Add rule", (s, e) => AddRule(), FlatButtonKind.Primary);
            RemoveRuleButton = MakeButton("Delete rule", (s, e) => RemoveRule());
            RulesList.SelectedIndexChanged += (s, e) => UpdateRuleButtons();

            RulesPage = MakePage(RulesList, RulesOn, onLabel, RuleApp, RuleProfile, AddRuleButton, RemoveRuleButton);
            UpdateRuleButtons();

            RulesTimer.Tick += (s, e) => CheckRules();
            RulesTimer.Start();
        }

        private void UpdateRuleButtons()
        {
            AddRuleButton.Enabled = ProfileRules.Normalize(RuleApp.Text).Length > 0;
            RemoveRuleButton.Enabled = RulesList.SelectedIndices.Count > 0;
        }

        private static List<string> WindowedAppNames()
        {
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        if (process.MainWindowHandle != IntPtr.Zero) names.Add(process.ProcessName + ".exe");
                    }
                    catch (InvalidOperationException)
                    {
                        // The process exited while being listed.
                    }
                }
            }
            return names.ToList();
        }

        private void AddRule()
        {
            var app = ProfileRules.Normalize(RuleApp.Text);
            if (app.Length == 0 || RuleProfile.SelectedItem == null) return;

            if (app.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                Notify("That isn't an app name. Use the file name, such as game.exe.", true);
                return;
            }

            var profile = (string)RuleProfile.SelectedItem;
            var replaced = false;
            AccelGUI.EditRules($"add a rule for {app}.exe", rules =>
            {
                replaced = rules.RemoveAll(r => ProfileRules.Normalize(r.Process) == app) > 0;
                rules.Add(new ProfileRule { Process = app + ".exe", Profile = profile });
            });
            RuleApp.Text = "";
            Notify(replaced ? $"Updated the rule for {app}.exe" : $"\"{profile}\" will be used while {app}.exe is running");
        }

        private void RemoveRule()
        {
            if (RulesList.SelectedIndices.Count == 0) return;

            var index = RulesList.SelectedIndices[0];
            var rule = AccelGUI.Rules.Rules[index];
            AccelGUI.EditRules($"delete the rule for {rule.Process}", rules => rules.RemoveAt(index));
            // Puts back only this rule, so unapplied changes on the Curve page stay.
            Notify($"Deleted the rule for {rule.Process}", false, "Undo", () =>
                AccelGUI.EditRules($"restore the rule for {rule.Process}", rules => rules.Insert(Math.Min(index, rules.Count), rule)));
        }

        private void CheckRules()
        {
            // Wait for unapplied changes to be applied or discarded, and for open questions to be answered.
            // Off means off: the rule runs once acceleration is turned on again.
            if (AccelGUI.IsDirty || !CanFocus || AccelGUI.Status == DriverStatus.Off) return;

            var running = new HashSet<string>();
            if (AccelGUI.Rules.Enabled && AccelGUI.Rules.Rules.Count > 0)
            {
                foreach (var process in Process.GetProcesses())
                {
                    using (process) running.Add(process.ProcessName.ToLowerInvariant());
                }
            }

            var next = AccelGUI.Rules.Next(running, AccelGUI.ActiveName, AccelGUI.ProfileNames);
            if (next != null) AccelGUI.SwitchByRule(next);
        }

        private void RefreshRules()
        {
            var profiles = AccelGUI.ProfileNames;
            var chosen = RuleProfile.SelectedItem as string;
            RuleProfile.Items.Clear();
            RuleProfile.Items.AddRange(profiles.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray<object>());
            RuleProfile.SelectedItem = profiles.Contains(chosen) ? chosen : profiles[0];

            RulesList.Items.Clear();
            foreach (var rule in AccelGUI.Rules.Rules)
            {
                var exists = profiles.Contains(rule.Profile);
                RulesList.Items.Add(new ListViewItem(new[] { rule.Process, exists ? rule.Profile : $"{rule.Profile} (missing, so this rule does nothing)" })
                {
                    ForeColor = exists ? Theme.CurrentScheme.OnBackground : Ui.Muted
                });
            }
            UpdateRuleButtons();
        }

        #endregion Rules

        #region History

        private void BuildHistoryPage()
        {
            HistoryList = new ThemedList(("Applied", 190), ("Profile in use", 220), ("Curve", 150), ("Profiles saved", 130))
            {
                EmptyText = "Nothing here yet. Each time you apply settings, that version is kept here."
            };
            RestoreButton = MakeButton("Restore", (s, e) => RestoreHistory(), FlatButtonKind.Primary);
            ClearHistoryButton = MakeButton("Clear history", (s, e) =>
            {
                if (!AppDialog.Confirm(this, "Clear history", "Delete every version in the history? This can't be undone. Your profiles aren't changed.", "Clear history")) return;
                SettingsHistory.Clear();
                RefreshHistory();
                Notify("History cleared");
            });
            HistoryList.SelectedIndexChanged += (s, e) => RestoreButton.Enabled = HistoryList.SelectedIndices.Count > 0;
            HistoryList.DoubleClick += (s, e) => RestoreHistory();
            HistoryPage = MakePage(HistoryList, RestoreButton, ClearHistoryButton);
        }

        private void RefreshHistory()
        {
            History = SettingsHistory.Load();
            HistoryList.BeginUpdate();
            HistoryList.Items.Clear();
            foreach (var entry in History)
            {
                string curve = "", count = "";
                try
                {
                    var profiles = (JArray)JObject.Parse(entry.Settings)["profiles"];
                    curve = CurveName(profiles[0]["Whole or horizontal accel parameters"].ToObject<AccelArgs>());
                    count = profiles.Count.ToString();
                }
                catch (Exception e) when (e is JsonException || e is NullReferenceException || e is ArgumentException)
                {
                    curve = "Can't be read";
                }
                HistoryList.Items.Add(new ListViewItem(new[] { entry.Time.ToString("MMM d, yyyy  HH:mm"), entry.Profile, curve, count }) { ForeColor = Theme.CurrentScheme.OnBackground });
            }
            HistoryList.EndUpdate();
            RestoreButton.Enabled = false;
            ClearHistoryButton.Enabled = History.Count > 0;
        }

        private void RestoreHistory()
        {
            if (HistoryList.SelectedIndices.Count > 0) AccelGUI.RestoreFromHistory(History[HistoryList.SelectedIndices[0]]);
        }

        #endregion History

        #region Preferences

        private void BuildPreferencesPage()
        {
            StartupChoice = MakeCombo(250, ComboBoxStyle.DropDownList, "When Windows starts");
            StartupChoice.Items.AddRange(new object[] { "Do nothing", "Apply my settings", "Open Raw Accel" });
            StartupChoice.SelectedIndex = CurrentStartupChoice();
            StartupChoice.SelectionChangeCommitted += (s, e) => SetStartupChoice(StartupChoice.SelectedIndex);

            var themes = ThemeMenuItem.DropDownItems.OfType<ToolStripMenuItem>().ToList();
            ThemeChoice = MakeCombo(250, ComboBoxStyle.DropDownList, "Theme");
            ThemeChoice.Items.AddRange(themes.Select(t => (object)t.Text).ToArray());
            ThemeChoice.SelectionChangeCommitted += (s, e) =>
            {
                ApplyThemeItem(themes[ThemeChoice.SelectedIndex]);
            };

            DpiBox = MakeNumber("Mouse DPI for charts", 1, 100000, AccelGUI.Settings.DpiField);
            PollRateBox = MakeNumber("Polling rate for charts", 1, 16000, AccelGUI.Settings.PollRateField);

            var shortcuts = MakeButton("Show shortcuts", (s, e) => AppDialog.Tell(this, "Keyboard shortcuts",
                "Ctrl+S   Apply\nCtrl+Shift+S   Save as new profile\nCtrl+N   New profile\nCtrl+F   Search\nCtrl+Z, Ctrl+Y   Undo, redo\n" +
                "Ctrl+B   Show or hide profiles\nCtrl+1 to Ctrl+5   Switch page\nF2   Rename profile\n\n" +
                "In the profile list:\nEnter   Use profile\nCtrl+D   Duplicate\nDelete   Delete\nRight-click   More actions\n\n" +
                "Right-click any curve setting to revert it or reset it to its default."));

            var page = new SmoothPanel { Dock = DockStyle.Fill, Visible = false, AutoScroll = true };
            var column = new Panel { Location = new Point(20, 0) };

            var rows = new List<Control>
            {
                Section("Appearance"),
                Row("Theme", "Colors for the whole app and its charts.", ThemeChoice),
                Section("Startup"),
                Row("When Windows starts", "Rules only work while Raw Accel is open.", StartupChoice),
                Row("Apply saved settings when Raw Accel opens", "Off leaves the driver as it is until you click Turn on or Apply.", MirrorMenuItem(AutoWriteMenuItem)),
                Section("Charts"),
                Row("Show your last mouse move", "Draws a dot on the curve as you move the mouse.", MirrorMenuItem(showLastMouseMoveToolStripMenuItem)),
                Row("Mouse DPI", "Sets the scale of the charts. It doesn't change your mouse.", DpiBox),
                Row("Polling rate", "In Hz. Sets the scale of the charts. It doesn't change your mouse.", PollRateBox),
                Section("Mouse and files"),
                Row("Mouse settings", "Set DPI, polling rate and profile per mouse, or turn Raw Accel off for one.", MakeButton("Open mouse settings", (s, e) => AccelGUI.DeviceMenuItem.PerformClick())),
                Row("Backups", "Copies made before deleting, resetting or restoring. Bring one back with Import.", MakeButton("Open backups folder", (s, e) => OpenBackups())),
                Section("Help"),
                Row("Keyboard shortcuts", "", shortcuts),
                Row("About Raw Accel", "Version and driver information.", MakeButton("Open about", (s, e) => AboutMenuItem.PerformClick())),
            };

            // The last control added is docked first, so the first row goes in last.
            column.Controls.AddRange(((IEnumerable<Control>)rows).Reverse().ToArray());
            column.Height = rows.Sum(r => r.Height);
            page.Controls.Add(column);
            // Leaves room below the last row when scrolled to the end.
            page.AutoScrollMargin = new Size(0, 24);
            page.ClientSizeChanged += (s, e) => column.Width = Math.Max(420, Math.Min(760, page.ClientSize.Width - 40));
            OptionsPage = page;
        }

        private static Control Section(string text) =>
            new Label { Text = text, Font = Ui.Strong, Dock = DockStyle.Top, Height = 46, TextAlign = ContentAlignment.BottomLeft, Padding = new Padding(0, 0, 0, 8) };

        /// <summary>One preference: its name and an explanation on the left, its control on the right.</summary>
        private Control Row(string title, string about, Control control)
        {
            var row = new SmoothPanel { Dock = DockStyle.Top, Height = 62, Lines = AnchorStyles.Top };
            var name = new Label { Text = title, Font = Ui.Text, AutoEllipsis = true };
            var note = new Label { Text = about, Font = Ui.Small, AutoEllipsis = true, Tag = "muted" };
            control.Margin = Padding.Empty;
            control.AccessibleName = control.AccessibleName ?? title;
            row.Controls.AddRange(new[] { name, note, control });
            row.Layout += (s, e) =>
            {
                control.Location = new Point(row.ClientSize.Width - control.Width - 2, (row.Height - control.Height) / 2);
                var room = Math.Max(80, control.Left - 16);
                name.SetBounds(0, about.Length == 0 ? 20 : 10, room, 22);
                note.SetBounds(0, 33, room, 20);
            };
            Tips.SetToolTip(note, about);
            PreferenceRows.Add((title, control));
            return row;
        }

        private NumericUpDown MakeNumber(string name, int min, int max, Field field)
        {
            var box = new NumericUpDown { Minimum = min, Maximum = max, Width = 110, Font = Ui.Text, BorderStyle = BorderStyle.FixedSingle, AccessibleName = name };
            box.Value = Math.Max(min, Math.Min(max, (decimal)field.Data));
            box.ValueChanged += (s, e) =>
            {
                field.SetToEntered((double)box.Value);
                AccelGUI.UpdateGraph();
                AccelGUI.Settings.SaveGuiSettings();
            };
            return box;
        }

        /// <summary>A switch kept in step with an existing menu item, whose handlers do the work.</summary>
        private Toggle MirrorMenuItem(ToolStripMenuItem item)
        {
            var toggle = new Toggle { Checked = item.Checked };
            toggle.CheckedChanged += (s, e) =>
            {
                item.Checked = toggle.Checked;
                AccelGUI.Settings.SaveGuiSettings();
            };
            item.CheckedChanged += (s, e) => toggle.Checked = item.Checked;
            return toggle;
        }

        private void ApplyThemeItem(ToolStripMenuItem theme)
        {
            Toasts.Hide();
            theme.PerformClick();
            foreach (var item in ThemeMenuItem.DropDownItems.OfType<ToolStripMenuItem>()) item.Checked = item == theme;
            RefreshShell();
        }

        private void RefreshPreferences() => ThemeChoice.SelectedItem = Theme.CurrentScheme.Name;

        private static void OpenBackups()
        {
            Directory.CreateDirectory(SafeFile.BackupFolder);
            Process.Start("explorer.exe", $"\"{Path.GetFullPath(SafeFile.BackupFolder)}\"").Dispose();
        }

        private static string StartupFolder => Environment.GetFolderPath(Environment.SpecialFolder.Startup);

        private static int CurrentStartupChoice() =>
            File.Exists(Path.Combine(StartupFolder, "rawaccel.lnk")) ? 2 :
            File.Exists(Path.Combine(StartupFolder, "writer.lnk")) ? 1 : 0;

        private void SetStartupChoice(int choice)
        {
            try
            {
                if (choice == 0)
                {
                    File.Delete(Path.Combine(StartupFolder, "rawaccel.lnk"));
                    File.Delete(Path.Combine(StartupFolder, "writer.lnk"));
                }
                else
                {
                    // Replaces any other Raw Accel startup shortcut.
                    MakeStartupShortcut(gui: choice == 2);
                }
                Notify("Startup setting saved");
            }
            catch (Exception ex)
            {
                AppDialog.Tell(this, "Couldn't change the startup setting", ex.Message);
            }

            StartupChoice.SelectedIndex = CurrentStartupChoice();
        }

        #endregion Preferences

        /// <summary>Gives a page the current theme's colors.</summary>
        private static void RecolorPage(Control parent, ColorScheme scheme)
        {
            foreach (Control control in parent.Controls)
            {
                switch (control)
                {
                    case ListView _:
                        control.BackColor = scheme.Surface;
                        control.ForeColor = scheme.OnBackground;
                        break;
                    case ThemeableComboBox combo:
                        combo.BackColor = scheme.Field;
                        combo.ForeColor = scheme.OnBackground;
                        combo.BorderColor = scheme.ControlBorder;
                        combo.ButtonColor = scheme.Field;
                        break;
                    case NumericUpDown number:
                        Ui.StyleNumber(number);
                        break;
                    case Label _:
                        control.ForeColor = Equals(control.Tag, "muted") ? Ui.Muted : scheme.OnBackground;
                        break;
                    case Panel _:
                        control.BackColor = scheme.Background;
                        RecolorPage(control, scheme);
                        break;
                }
            }
        }
    }
}
