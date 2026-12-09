using grapher.Models.Serialized;
using grapher.Models.Theming;
using grapher.Models.Theming.Controls;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace grapher
{
    /// <summary>The Rules, History and Options pages, shown in the chart area like the Angle page.</summary>
    public partial class RawAcceleration
    {
        private static readonly Font PageFont = new Font("Segoe UI", 9.75f);

        private Panel RulesPage;
        private Panel HistoryPage;
        private Panel OptionsPage;
        private ListView RulesList;
        private ListView HistoryList;
        private ComboBox RuleApp;
        private ComboBox RuleProfile;
        private CheckBox RulesOn;
        private ComboBox StartupChoice;
        private ComboBox ThemeChoice;
        private ToolStripMenuItem ThemeMenuItem;
        private ProfileRules Rules;
        private List<HistoryEntry> History = new List<HistoryEntry>();
        private readonly Timer RulesTimer = new Timer { Interval = 2000 };

        private Panel[] Pages => new[] { AnglePage, RulesPage, HistoryPage, OptionsPage };

        private void BuildPages()
        {
            BuildRulesPage();
            BuildHistoryPage();
            BuildOptionsPage();

            foreach (var page in new[] { RulesPage, HistoryPage, OptionsPage })
            {
                Theme.ApplyTheme(page.Controls);
            }
        }

        /// <summary>A hidden page filling the chart area: an intro line on top, the body, and a row of controls below.</summary>
        private static Panel MakePage(string intro, Control body, params Control[] bottomRow)
        {
            var page = new Panel { Dock = DockStyle.Fill, Visible = false, Padding = new Padding(12) };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 10, 0, 0) };
            bar.Controls.AddRange(bottomRow);
            body.Dock = DockStyle.Fill;

            // The last control added is docked first, so the intro takes the top and the body fills what is left.
            page.Controls.AddRange(new Control[] { body, bar, new Label { Dock = DockStyle.Top, Height = 44, Font = PageFont, Text = intro } });
            return page;
        }

        private static ListView MakeList(params (string name, int width)[] columns)
        {
            var list = new ListView
            {
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                BorderStyle = BorderStyle.None,
                Font = PageFont
            };
            foreach (var (name, width) in columns) list.Columns.Add(name, width);
            return list;
        }

        private static Button MakeButton(string text, EventHandler click)
        {
            var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(110, 32), Font = PageFont };
            button.Click += click;
            return button;
        }

        private void BuildRulesPage()
        {
            Rules = ProfileRules.Load();

            RulesList = MakeList(("App", 240), ("Profile", 220));
            // Theme.ApplyTheme turns AutoSize off on checkboxes, so they get a fixed size.
            RulesOn = new CheckBox { Text = "Rules on", Size = new Size(100, 26), Font = PageFont, Checked = Rules.Enabled, Margin = new Padding(0, 4, 12, 0) };
            RulesOn.CheckedChanged += (s, e) =>
            {
                Rules.Enabled = RulesOn.Checked;
                Rules.Save();
            };

            RuleApp = new ThemeableComboBox { Width = 200, Font = PageFont };
            RuleApp.DropDown += (s, e) =>
            {
                var typed = RuleApp.Text;
                RuleApp.Items.Clear();
                RuleApp.Items.AddRange(WindowedAppNames().ToArray<object>());
                RuleApp.Text = typed;
            };
            RuleProfile = new ThemeableComboBox { Width = 180, Font = PageFont, DropDownStyle = ComboBoxStyle.DropDownList };

            RulesPage = MakePage(
                "Switch to a profile while an app or game is running, and back when it closes. " +
                "Pick a running app or type its .exe name. Raw Accel must stay open for this (minimized is fine).",
                RulesList,
                RulesOn, RuleApp, RuleProfile,
                MakeButton("Add rule", (s, e) => AddRule()),
                MakeButton("Remove", (s, e) => RemoveRule()));

            RulesTimer.Tick += (s, e) => CheckRules();
            RulesTimer.Start();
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

            Rules.Rules.RemoveAll(r => ProfileRules.Normalize(r.Process) == app);
            Rules.Rules.Add(new ProfileRule { Process = app + ".exe", Profile = (string)RuleProfile.SelectedItem });
            Rules.Save();
            RefreshRules();
        }

        private void RemoveRule()
        {
            if (RulesList.SelectedIndices.Count == 0) return;

            Rules.Rules.RemoveAt(RulesList.SelectedIndices[0]);
            Rules.Save();
            RefreshRules();
        }

        private void CheckRules()
        {
            var running = new HashSet<string>();
            foreach (var process in Process.GetProcesses())
            {
                using (process) running.Add(process.ProcessName.ToLowerInvariant());
            }

            var profiles = AccelGUI.Settings.UserConfig.profiles.Select(p => p.name).ToList();
            var next = Rules.Next(running, profiles[0], profiles);
            if (next != null) AccelGUI.SwitchProfile(next);
        }

        private void RefreshRules()
        {
            var profiles = AccelGUI.Settings.UserConfig.profiles.Select(p => p.name).ToArray();
            var chosen = RuleProfile.SelectedItem;
            RuleProfile.Items.Clear();
            RuleProfile.Items.AddRange(profiles);
            RuleProfile.SelectedItem = profiles.Contains(chosen) ? chosen : profiles.FirstOrDefault();

            RulesList.Items.Clear();
            foreach (var rule in Rules.Rules)
            {
                var item = new ListViewItem(new[] { rule.Process, rule.Profile });
                // A rule whose profile was renamed or deleted does nothing; show it dimmed.
                if (!profiles.Contains(rule.Profile)) item.ForeColor = SystemColors.GrayText;
                RulesList.Items.Add(item);
            }
        }

        private void BuildHistoryPage()
        {
            HistoryList = MakeList(("Applied", 180), ("Profile in use", 220), ("Profiles", 80));

            HistoryPage = MakePage(
                "Each time settings are applied, a copy is kept here (the last " + SettingsHistory.MaxEntries + "). " +
                "Pick one and click Restore to apply it again.",
                HistoryList,
                MakeButton("Restore", (s, e) => RestoreHistory()),
                MakeButton("Clear history", (s, e) =>
                {
                    if (MessageBox.Show("Delete the whole settings history?", "History", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                    SettingsHistory.Clear();
                    RefreshHistory();
                }));
        }

        private void RefreshHistory()
        {
            History = SettingsHistory.Load();
            HistoryList.Items.Clear();
            foreach (var entry in History)
            {
                var count = DriverConfig.Convert(entry.Settings).Item1?.profiles.Count.ToString() ?? "?";
                HistoryList.Items.Add(new ListViewItem(new[] { entry.Time.ToString("g"), entry.Profile, count }));
            }
        }

        private void RestoreHistory()
        {
            if (HistoryList.SelectedIndices.Count == 0) return;

            var (config, errors) = DriverConfig.Convert(History[HistoryList.SelectedIndices[0]].Settings);
            if (config == null)
            {
                MessageBox.Show(errors, "Can't restore these settings");
                return;
            }

            AccelGUI.ApplyProfiles(profiles =>
            {
                profiles.Clear();
                profiles.AddRange(config.profiles);
            });
            RefreshHistory();
        }

        private void BuildOptionsPage()
        {
            var body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };

            StartupChoice = new ThemeableComboBox { Width = 300, Font = PageFont, DropDownStyle = ComboBoxStyle.DropDownList };
            StartupChoice.Items.AddRange(new object[] { "Do nothing", "Apply my settings (no window)", "Open Raw Accel (needed for rules)" });
            StartupChoice.SelectedIndex = CurrentStartupChoice();
            StartupChoice.SelectionChangeCommitted += (s, e) => SetStartupChoice(StartupChoice.SelectedIndex);

            var themes = ThemeMenuItem.DropDownItems.OfType<ToolStripMenuItem>().ToList();
            ThemeChoice = new ThemeableComboBox { Width = 300, Font = PageFont, DropDownStyle = ComboBoxStyle.DropDownList };
            ThemeChoice.Items.AddRange(themes.Select(t => (object)t.Text).ToArray());
            ThemeChoice.SelectedIndex = themes.FindIndex(t => t.Checked);
            ThemeChoice.SelectionChangeCommitted += (s, e) => themes[ThemeChoice.SelectedIndex].PerformClick();

            body.Controls.AddRange(new Control[]
            {
                Heading("When Windows starts"), StartupChoice,
                Heading("Theme"), ThemeChoice,
                Heading("Charts and startup"),
                MirrorMenuItem(showLastMouseMoveToolStripMenuItem, "Show the last mouse move on the chart"),
                MirrorMenuItem(AutoWriteMenuItem, "Apply settings.json when Raw Accel opens"),
                Heading("Devices"),
                MakeButton("Device menu...", (s, e) => AccelGUI.DeviceMenuItem.PerformClick())
            });

            OptionsPage = MakePage("App settings. Your curve settings are on the right.", body);
        }

        private static Label Heading(string text) =>
            new Label { Text = text, AutoSize = true, Font = new Font(PageFont, FontStyle.Bold), Margin = new Padding(0, 14, 0, 6) };

        /// <summary>A checkbox kept in step with an existing menu item, so the menu's own handlers do the work.</summary>
        private static CheckBox MirrorMenuItem(ToolStripMenuItem item, string text)
        {
            var box = new CheckBox { Text = text, Size = new Size(380, 26), Font = PageFont, Checked = item.Checked, Margin = new Padding(0, 0, 0, 6) };
            box.CheckedChanged += (s, e) => { if (item.Checked != box.Checked) item.PerformClick(); };
            item.CheckedChanged += (s, e) => box.Checked = item.Checked;
            return box;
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
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Couldn't change the startup setting");
            }

            StartupChoice.SelectedIndex = CurrentStartupChoice();
        }

        /// <summary>Recolors a page after a theme change; buttons keep the styling Theme.ApplyTheme gave them.</summary>
        private static void RecolorPage(Control parent, ColorScheme scheme)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is ListView || control is ComboBox || control is NumericUpDown)
                {
                    control.BackColor = scheme.Field;
                    control.ForeColor = scheme.OnField;
                }
                else if (control is Label || control is CheckBox)
                {
                    control.ForeColor = scheme.OnBackground;
                }
                else if (control is Panel)
                {
                    control.BackColor = scheme.Surface;
                    RecolorPage(control, scheme);
                }
            }
        }
    }
}
