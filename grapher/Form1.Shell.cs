using grapher.Controls;
using grapher.Models.Mouse;
using grapher.Models.Serialized;
using grapher.Models.Theming;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace grapher
{
    /// <summary>
    /// The window around the pages: navigation on top, profiles on the left, and a header with the page's name and
    /// main buttons. Everything is docked, so it adapts to any window size.
    /// </summary>
    public partial class RawAcceleration
    {
        /// <summary>Below this width the profile list folds away and labels turn into icons.</summary>
        private const int NarrowWidth = 1080;

        private SmoothPanel TopBar;
        private Label AppName;
        private FlatButton RailButton;
        private FlatButton SearchButton;
        private FlatButton UndoButton;
        private FlatButton RedoButton;
        private FlatButton[] NavButtons;

        private SmoothPanel Rail;
        private Label RailTitle;
        private ProfileList ProfileRail;
        private FlatButton SortButton;
        private FlatButton AddButton;
        private bool? RailWanted;
        private bool WasNarrow;

        private SmoothPanel Header;
        private Label HeaderTitle;
        private Label HeaderSubtitle;
        private FlatButton ApplyButton;
        private FlatButton PowerButton;

        private Panel CurvePage;
        private SmoothPanel ChartTabs;
        private FlatButton[] ChartButtons;
        private SmoothPanel SettingsHost;
        private Label SettingsTitle;

        private Toast Toasts;
        private ToolTip Tips;
        private ToolStripItem AboutMenuItem;
        private ContextMenuStrip OpenMenu;
        private int SelectedPage;
        private readonly Timer DirtyTimer = new Timer { Interval = 400 };

        private const int CurveIndex = 0, AngleIndex = 1, RulesIndex = 2, HistoryIndex = 3, PreferencesIndex = 4;

        private static readonly (string name, string glyph)[] PageNames =
        {
            ("Curve", Ui.Glyph.Curve), ("Angle", Ui.Glyph.Angle), ("Rules", Ui.Glyph.Rules),
            ("History", Ui.Glyph.History), ("Preferences", Ui.Glyph.Settings)
        };

        private Panel[] Pages => new[] { CurvePage, AnglePage, RulesPage, HistoryPage, OptionsPage };

        #region Building

        private void BuildShell()
        {
            SuspendLayout();
            MinimumSize = new Size(780, 540);
            KeyPreview = true;
            Text = "Raw Accel";

            Tips = new ToolTip { OwnerDraw = true, InitialDelay = 500 };
            Tips.Draw += (s, e) =>
            {
                e.DrawBackground();
                e.DrawBorder();
                e.DrawText(TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            BuildTopBar();
            BuildRail();
            BuildHeader();
            BuildCurvePage();
            BuildAnglePage();
            BuildPages();

            // Everything in the old menu bar now lives in the sidebar, on a page or in Preferences. The items stay,
            // because their handlers still do the work.
            menuStrip1.Visible = false;

            var content = new Panel { Dock = DockStyle.Fill };
            content.Controls.AddRange(Pages);
            var center = new Panel { Dock = DockStyle.Fill };
            // The last control added is docked first.
            center.Controls.AddRange(new Control[] { content, SettingsHost, Header });
            Controls.AddRange(new Control[] { center, Rail, TopBar });
            center.BringToFront();

            Toasts = new Toast(this);
            ResumeLayout(true);

            // Every shell control exists now, so style them once; RefreshShell keeps the colors up to date.
            Theme.Apply(this);
            SizeChanged += (s, e) => AdaptToWidth();
            AccelGUI.Settings.DriverFailed += message => BeginInvoke((Action)(() => Notify($"The driver didn't accept the change: {message}", true)));
            DirtyTimer.Tick += (s, e) => RefreshStatus();
            DirtyTimer.Start();
            FormClosed += (s, e) =>
            {
                DirtyTimer.Stop();
                RulesTimer.Stop();
            };

            SelectChart(0);
            SelectPage(CurveIndex);
            AdaptToWidth();
        }

        private FlatButton IconButton(string glyph, string tip, Action click)
        {
            var button = new FlatButton { Glyph = glyph, Kind = FlatButtonKind.Ghost, Size = new Size(36, 34), AccessibleName = tip };
            button.Click += (s, e) => click();
            Tips.SetToolTip(button, tip);
            return button;
        }

        private void BuildTopBar()
        {
            TopBar = new SmoothPanel { Dock = DockStyle.Top, Height = 54, Lines = AnchorStyles.Bottom };

            RailButton = IconButton(Ui.Glyph.Menu, "Show or hide profiles (Ctrl+B)", ToggleRail);
            AppName = new Label { Text = "Raw Accel", Font = new Font("Segoe UI Semibold", 11.5f), AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };

            NavButtons = PageNames.Select((page, index) =>
            {
                var button = new FlatButton { Text = page.name, Glyph = page.glyph, Kind = FlatButtonKind.Tab, Height = 52, AccessibleRole = AccessibleRole.PageTab };
                button.Click += (s, e) => SelectPage(index);
                Tips.SetToolTip(button, $"{page.name} (Ctrl+{index + 1})");
                return button;
            }).ToArray();

            SearchButton = new FlatButton { Text = "Search", Glyph = Ui.Glyph.Search, AccessibleName = "Search profiles and settings" };
            SearchButton.Click += (s, e) => OpenSearch();
            Tips.SetToolTip(SearchButton, "Search profiles and settings (Ctrl+F)");
            UndoButton = IconButton(Ui.Glyph.Undo, "Undo (Ctrl+Z)", () => AccelGUI.Undo());
            RedoButton = IconButton(Ui.Glyph.Redo, "Redo (Ctrl+Y)", () => AccelGUI.Redo());

            TopBar.Controls.AddRange(new Control[] { RailButton, AppName });
            TopBar.Controls.AddRange(NavButtons);
            TopBar.Controls.AddRange(new Control[] { UndoButton, RedoButton, SearchButton });
            TopBar.Layout += (s, e) => LayoutTopBar();
        }

        /// <summary>Places the bar's parts, dropping labels step by step as the window gets narrower.</summary>
        private void LayoutTopBar()
        {
            const int height = 34, top = 10;
            var width = TopBar.ClientSize.Width;

            int NavWidth(bool compact)
            {
                var total = 0;
                foreach (var button in NavButtons)
                {
                    button.Compact = compact;
                    total += (compact ? 44 : button.FitWidth) + 4;
                }
                return total;
            }

            SearchButton.Compact = false;
            var search = 150;
            var right = 12 + search + 8 + 36 + 36 + 8;
            var name = 110;
            var left = 12 + 36 + 8;
            var fullNav = NavWidth(false);

            if (left + name + fullNav + right > width)
            {
                SearchButton.Compact = true;
                right -= search - 36;
                search = 36;
            }
            if (left + name + fullNav + right > width) name = 0;
            var compactNav = left + name + fullNav + right > width;
            NavWidth(compactNav);

            RailButton.SetBounds(12, top, 36, height);
            AppName.Visible = name > 0;
            AppName.SetBounds(left, top, name, height);

            var x = left + name;
            foreach (var button in NavButtons)
            {
                var w = compactNav ? 44 : button.FitWidth;
                button.SetBounds(x, 1, w, TopBar.Height - 2);
                x += w + 4;
            }

            x = width - 12 - search;
            SearchButton.SetBounds(x, top, search, height);
            RedoButton.SetBounds(x -= 44, top, 36, height);
            UndoButton.SetBounds(x - 36, top, 36, height);
        }

        private void BuildRail()
        {
            Rail = new SmoothPanel { Dock = DockStyle.Left, Width = 236, Lines = AnchorStyles.Right, Padding = new Padding(0, 0, 1, 0) };

            var top = new Panel { Dock = DockStyle.Top, Height = 48 };
            RailTitle = new Label { Text = "Profiles", Font = Ui.Strong, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(16, 0, 120, 48) };
            SortButton = IconButton(Ui.Glyph.Sort, "Sort profiles", () => ShowMenu(SortMenu(), SortButton));
            AddButton = IconButton(Ui.Glyph.Add, "New profile (Ctrl+N)", () => ShowMenu(AddMenu(), AddButton));
            SortButton.Location = new Point(Rail.Width - 84, 7);
            AddButton.Location = new Point(Rail.Width - 46, 7);
            top.Controls.AddRange(new Control[] { RailTitle, SortButton, AddButton });

            ProfileRail = new ProfileList { Dock = DockStyle.Fill, Describe = DescribeProfile };
            ProfileRail.Activated += name => AccelGUI.SwitchProfile(name);
            ProfileRail.HeaderClicked += row => AccelGUI.ToggleSection(row);
            ProfileRail.MenuRequested += (row, at) => ShowMenu(row.IsHeader ? SectionMenu(row) : ProfileMenu(row.Profile.Name), ProfileRail, at);
            ProfileRail.Moved += (name, row, before) =>
                AccelGUI.Organize($"move \"{name}\"", library => library.Move(name, row.Section, row.Group, before));

            Rail.Controls.AddRange(new Control[] { ProfileRail, top });
        }

        private void BuildHeader()
        {
            Header = new SmoothPanel { Dock = DockStyle.Top, Height = 72 };
            HeaderTitle = new Label { Font = Ui.Title, AutoEllipsis = true, UseMnemonic = false };
            HeaderSubtitle = new Label { Font = Ui.Text, AutoEllipsis = true, UseMnemonic = false };

            // The two original buttons, whose click handlers AccelGUI already owns.
            ApplyButton = (FlatButton)writeButton;
            ApplyButton.Kind = FlatButtonKind.Primary;
            ApplyButton.Font = Ui.Strong;
            PowerButton = (FlatButton)toggleButton;
            PowerButton.Glyph = Ui.Glyph.Power;
            PowerButton.Font = Ui.Text;
            Tips.SetToolTip(ApplyButton, "Save these settings to the profile and use them now (Ctrl+S)");
            Tips.SetToolTip(PowerButton, "Turn acceleration off or back on. Your profiles aren't changed.");

            Header.Controls.AddRange(new Control[] { HeaderTitle, HeaderSubtitle, PowerButton, ApplyButton });
            Header.Layout += (s, e) =>
            {
                var x = Header.ClientSize.Width - 20;
                ApplyButton.SetBounds(x -= 108, 19, 108, 34);
                PowerButton.SetBounds(x -= 118, 19, 108, 34);
                var room = Math.Max(60, (SelectedPage == CurveIndex ? x : Header.ClientSize.Width) - 32);
                HeaderTitle.SetBounds(18, 9, room, 32);
                HeaderSubtitle.SetBounds(20, 42, room, 22);
            };
        }

        private void BuildCurvePage()
        {
            ChartTabs = new SmoothPanel { Dock = DockStyle.Top, Height = 42 };
            ChartButtons = new[] { "Sensitivity", "Velocity", "Gain" }.Select((name, index) =>
            {
                var button = new FlatButton { Text = name, Kind = FlatButtonKind.Choice, AccessibleRole = AccessibleRole.PageTab, Height = 30 };
                button.Click += (s, e) => SelectChart(index);
                return button;
            }).ToArray();

            var x = 16;
            foreach (var button in ChartButtons)
            {
                button.SetBounds(x, 4, button.FitWidth, 30);
                x += button.Width + 4;
            }
            ChartTabs.Controls.AddRange(ChartButtons);

            CurvePage = new Panel { Dock = DockStyle.Fill };
            CurvePage.Controls.AddRange(new Control[] { chartsPanel, ChartTabs });
            // One chart shows at a time and always fits, so the chart area never scrolls.
            chartsPanel.AutoScroll = false;
            chartsPanel.Padding = new Padding(12, 0, 12, 12);
            chartContainer.Dock = DockStyle.Fill;

            // The settings keep their own layout and scroll as one block when the window is too small for them.
            SettingsTitle = new Label { Text = "Curve settings", Font = Ui.Strong, Dock = DockStyle.Top, Height = 40, Padding = new Padding(16, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft };
            var scroller = new SmoothPanel { Dock = DockStyle.Fill, AutoScroll = true };
            SettingsHost = new SmoothPanel { Dock = DockStyle.Right, Lines = AnchorStyles.Left | AnchorStyles.Top, Padding = new Padding(1, 1, 0, 0) };
            optionsPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            optionsPanel.Dock = DockStyle.None;
            optionsPanel.Location = new Point(8, 0);
            scroller.Controls.Add(optionsPanel);
            SettingsHost.Controls.AddRange(new Control[] { scroller, SettingsTitle });
            optionsPanel.SizeChanged += (s, e) => FitSettings();
        }

        #endregion Building

        #region Adapting to the window

        private void AdaptToWidth()
        {
            if (WindowState == FormWindowState.Minimized || Rail == null) return;

            var narrow = ClientSize.Width < NarrowWidth;
            // Crossing the limit goes back to the automatic choice.
            if (narrow != WasNarrow) RailWanted = null;
            WasNarrow = narrow;
            Rail.Visible = RailWanted ?? !narrow;
            FitSettings();
        }

        private void FitSettings()
        {
            var wanted = optionsPanel.Width + SystemInformation.VerticalScrollBarWidth + 14;
            // The chart keeps at least 300 pixels; past that the settings scroll sideways.
            var room = ClientSize.Width - (Rail.Visible ? Rail.Width : 0) - 300;
            SettingsHost.Width = Math.Max(240, Math.Min(wanted, room));
        }

        private void ToggleRail()
        {
            RailWanted = !Rail.Visible;
            AdaptToWidth();
        }

        #endregion Adapting to the window

        #region Pages and refreshing

        private void SelectPage(int index)
        {
            SelectedPage = index;
            for (int i = 0; i < NavButtons.Length; i++) NavButtons[i].Selected = i == index;

            var pages = Pages;
            pages[index].Visible = true;
            for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
            SettingsHost.Visible = index == CurveIndex;
            ApplyButton.Visible = PowerButton.Visible = index == CurveIndex;

            if (index == HistoryIndex) RefreshHistory();
            RefreshStatus();
            Header.PerformLayout();
        }

        private void SelectChart(int index)
        {
            for (int i = 0; i < ChartButtons.Length; i++) ChartButtons[i].Selected = i == index;
            AccelGUI.AccelCharts.ShowOnly(index);
        }

        private string DescribeProfile(string name)
        {
            var profile = AccelGUI.Settings.UserConfig.profiles.FirstOrDefault(p => p.name == name);
            if (profile == null) return "";
            return $"{CurveName(profile.argsX)}, {Common.Helper.GetSensitivityFactor(profile):0.###}x";
        }

        private static string CurveName(AccelArgs args)
        {
            switch (args.mode)
            {
                case AccelMode.noaccel: return "No acceleration";
                case AccelMode.classic: return args.exponentClassic == 2 ? "Linear" : "Classic";
                case AccelMode.lut: return "Lookup table";
                default: return char.ToUpper(args.mode.ToString()[0]) + args.mode.ToString().Substring(1);
            }
        }

        public void Notify(string message, bool error = false, string actionText = null, Action action = null) =>
            Toasts?.Show(message, error, actionText, action);

        public void SelectProfile(string name) => ProfileRail.SelectProfile(name);

        /// <summary>Updates everything around the pages after a change to profiles or the theme.</summary>
        public void RefreshShell()
        {
            if (AccelGUI == null || Toasts == null) return;

            var scheme = Theme.CurrentScheme;
            BackColor = scheme.Background;

            foreach (var panel in new Control[] { TopBar, Rail, SettingsHost, optionsPanel })
            {
                panel.BackColor = scheme.Surface;
                foreach (Control child in panel.Controls) if (child is Panel) child.BackColor = scheme.Surface;
            }
            foreach (var panel in new Control[] { Header, CurvePage, chartsPanel, ChartTabs }) panel.BackColor = scheme.Background;
            foreach (var page in Pages.Skip(1))
            {
                page.BackColor = scheme.Background;
                RecolorPage(page, scheme);
            }
            foreach (var label in new[] { AppName, RailTitle, HeaderTitle, SettingsTitle }) label.ForeColor = scheme.OnBackground;
            ProfileRail.BackColor = scheme.Surface;
            Tips.BackColor = Ui.Selected;
            Tips.ForeColor = scheme.OnBackground;

            ProfileRail.SetRows(AccelGUI.Library.Rows(), AccelGUI.ActiveName);
            RefreshRules();
            RefreshPreferences();
            if (SelectedPage == HistoryIndex) RefreshHistory();
            SnapBox.Value = (decimal)Math.Max(0, Math.Min(45, AccelGUI.Settings.UserProfile.snap));
            UpdateAngleReadout();
            AngleCanvas.Invalidate();
            RefreshStatus();
            Invalidate(true);
        }

        /// <summary>The header text and the undo buttons. Runs on a timer, because typing in a field raises no event.</summary>
        private void RefreshStatus()
        {
            var scheme = Theme.CurrentScheme;
            var dirty = AccelGUI.IsDirty;
            string title, subtitle;
            var color = Ui.Muted;

            switch (SelectedPage)
            {
                case AngleIndex:
                    title = "Angle";
                    subtitle = "Level out your natural swipe, or snap small wobbles to straight lines.";
                    break;
                case RulesIndex:
                    title = "Rules";
                    subtitle = "Use a profile while an app or game is running, then switch back.";
                    break;
                case HistoryIndex:
                    title = "History";
                    subtitle = $"The last {SettingsHistory.MaxEntries} versions of your settings.";
                    break;
                case PreferencesIndex:
                    title = "Preferences";
                    subtitle = "How Raw Accel looks, starts and draws its charts.";
                    break;
                default:
                    title = AccelGUI.ActiveName;
                    subtitle = DescribeProfile(title);
                    if (dirty)
                    {
                        subtitle = "Unapplied changes. Apply to use and save them.";
                        color = scheme.IsDark ? scheme.Secondary : scheme.OnBackground;
                    }
                    else if (AccelGUI.Status == DriverStatus.Off)
                    {
                        subtitle = "Acceleration is off.";
                        color = Ui.Danger;
                    }
                    else if (AccelGUI.Status == DriverStatus.Different)
                    {
                        subtitle = "Not in use yet: the driver is running other settings. Turn on to use this profile.";
                        color = Ui.Danger;
                    }
                    break;
            }

            if (HeaderTitle.Text != title) HeaderTitle.Text = title;
            if (HeaderSubtitle.Text != subtitle) HeaderSubtitle.Text = subtitle;
            HeaderSubtitle.ForeColor = color;

            var windowTitle = $"Raw Accel - {AccelGUI.ActiveName}{(dirty ? " (unapplied changes)" : "")}";
            if (Text != windowTitle) Text = windowTitle;
            if (UndoButton.Enabled != AccelGUI.CanUndo) UndoButton.Enabled = AccelGUI.CanUndo;
            if (RedoButton.Enabled != AccelGUI.CanRedo) RedoButton.Enabled = AccelGUI.CanRedo;
        }

        #endregion Pages and refreshing

        #region Menus

        private void ShowMenu(ContextMenuStrip menu, Control at, Point? point = null)
        {
            OpenMenu?.Dispose();
            OpenMenu = Ui.StyleMenu(menu);
            menu.Show(at, point ?? new Point(0, at.Height + 4));
        }

        private static ToolStripMenuItem Item(string text, Action click, string shortcut = null, bool enabled = true, bool ticked = false)
        {
            // An ampersand in a profile name would otherwise turn into an underline.
            var item = new ToolStripMenuItem(text.Replace("&", "&&")) { ShortcutKeyDisplayString = shortcut, Enabled = enabled, Checked = ticked };
            if (click != null) item.Click += (s, e) => click();
            return item;
        }

        private ContextMenuStrip ProfileMenu(string name)
        {
            var library = AccelGUI.Library;
            var entry = library.Find(name);
            var active = name == AccelGUI.ActiveName;
            var menu = new ContextMenuStrip();

            var move = Item("Move to folder", null);
            move.DropDownItems.Add(Item("No folder", () => AccelGUI.Organize($"move \"{name}\"", l => l.SetGroup(name, null)), null, true, entry.Group == null));
            foreach (var group in library.Groups)
            {
                move.DropDownItems.Add(Item(group, () => AccelGUI.Organize($"move \"{name}\"", l => l.SetGroup(name, group)), null, true, entry.Group == group));
            }
            move.DropDownItems.Add(new ToolStripSeparator());
            move.DropDownItems.Add(Item("New folder...", () => NewFolder(name)));

            menu.Items.AddRange(new ToolStripItem[]
            {
                Item(active ? "In use" : "Use this profile", () => AccelGUI.SwitchProfile(name), "Enter", !active, active),
                new ToolStripSeparator(),
                Item("Rename...", () => AccelGUI.Rename(name), "F2"),
                Item("Duplicate", () => AccelGUI.Duplicate(name), "Ctrl+D"),
                Item(entry.Pinned ? "Unpin" : "Pin to top", () => AccelGUI.Organize(entry.Pinned ? $"unpin \"{name}\"" : $"pin \"{name}\"", l => l.Find(name).Pinned = !entry.Pinned)),
                move,
                Item("Export...", () => AccelGUI.ExportWithDialog(name)),
                new ToolStripSeparator(),
                Item("Reset to defaults...", () => AccelGUI.ResetProfile(name)),
                Item(active ? "Delete (switch to another profile first)" : "Delete...", () => AccelGUI.Delete(name), active ? null : "Del", !active)
            });
            return menu;
        }

        private ContextMenuStrip SectionMenu(ProfileRow row)
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add(Item(row.Collapsed ? "Expand" : "Collapse", () => AccelGUI.ToggleSection(row)));
            if (row.Section != ProfileSection.Group) return menu;

            var group = row.Group;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item("Rename folder...", () =>
            {
                var name = AskFolderName("Rename folder", group, "Rename", group);
                if (name != null && name != group) AccelGUI.Organize($"rename folder \"{group}\"", l => l.RenameGroup(group, name));
            }));
            menu.Items.Add(Item("Delete folder...", () =>
            {
                if (AppDialog.Confirm(this, "Delete folder", $"Delete the folder \"{group}\"?\n\nThe profiles in it are kept.", "Delete folder"))
                {
                    AccelGUI.Organize($"delete folder \"{group}\"", l => l.DeleteGroup(group));
                    Notify($"Deleted the folder \"{group}\"", false, "Undo", AccelGUI.Undo);
                }
            }));
            return menu;
        }

        private ContextMenuStrip AddMenu()
        {
            var menu = new ContextMenuStrip();
            foreach (var (template, mode) in AccelGUI.Templates)
            {
                menu.Items.Add(Item($"New: {template}...", () => AccelGUI.CreateFromTemplate(template, mode)));
            }
            menu.Items.AddRange(new ToolStripItem[]
            {
                new ToolStripSeparator(),
                Item("Save current settings as new profile...", () => AccelGUI.SaveProfileAs(), "Ctrl+Shift+S"),
                Item("New folder...", () => NewFolder(null)),
                new ToolStripSeparator(),
                Item("Import...", () => AccelGUI.ImportWithDialog()),
                Item("Export all...", () => AccelGUI.ExportWithDialog(AccelGUI.ProfileNames.ToArray()))
            });
            return menu;
        }

        private ContextMenuStrip SortMenu()
        {
            var menu = new ContextMenuStrip();
            foreach (var (text, sort) in new[] { ("My order", ProfileSort.Manual), ("Name", ProfileSort.Name), ("Recently used", ProfileSort.Recent) })
            {
                menu.Items.Add(Item(text, () => AccelGUI.Organize("sort profiles", l => l.Sort = sort), null, true, AccelGUI.Library.Sort == sort));
            }
            return menu;
        }

        private string AskFolderName(string title, string initial, string confirm, string current = null) =>
            AppDialog.Prompt(this, title, "Folder name", initial, confirm, text => ProfileLibrary.NameProblem(text, AccelGUI.Library.Groups, current));

        private void NewFolder(string profile)
        {
            var name = AskFolderName("New folder", "", "Create folder");
            if (name == null) return;
            AccelGUI.Organize($"create folder \"{name}\"", library =>
            {
                library.Groups.Add(name);
                if (profile != null) library.SetGroup(profile, name);
            });
            if (profile == null) Notify($"Created \"{name}\". Drag profiles into it.");
        }

        #endregion Menus

        #region Search and shortcuts

        private void OpenSearch()
        {
            var search = new SearchBox(this, SearchItems());
            search.Show(this);
        }

        private List<SearchItem> SearchItems()
        {
            var items = new List<SearchItem>();
            void Add(string title, string kind, string glyph, Action run) => items.Add(new SearchItem { Title = title, Kind = kind, Glyph = glyph, Run = run });

            foreach (var profile in AccelGUI.Library.Profiles.OrderByDescending(p => p.LastUsed))
            {
                Add(profile.Name, "Profile", Ui.Glyph.Mouse, () => AccelGUI.SwitchProfile(profile.Name));
            }

            foreach (var (name, target) in CurveSettings())
            {
                Add(name, "Setting", Ui.Glyph.Curve, () => { SelectPage(CurveIndex); target.Focus(); });
            }
            Add("Angle snapping", "Setting", Ui.Glyph.Angle, () => { SelectPage(AngleIndex); SnapBox.Focus(); });
            foreach (var (name, target) in PreferenceRows)
            {
                Add(name, "Setting", Ui.Glyph.Settings, () => { SelectPage(PreferencesIndex); target.Focus(); });
            }

            for (int i = 0; i < PageNames.Length; i++)
            {
                var index = i;
                Add(PageNames[i].name, "Page", PageNames[i].glyph, () => SelectPage(index));
            }

            Add("Apply", "Action", Ui.Glyph.Check, () => AccelGUI.Apply());
            Add("Save current settings as new profile", "Action", Ui.Glyph.Add, () => AccelGUI.SaveProfileAs());
            foreach (var (template, mode) in AccelGUI.Templates) Add($"New profile: {template}", "Action", Ui.Glyph.Add, () => AccelGUI.CreateFromTemplate(template, mode));
            Add("New folder", "Action", Ui.Glyph.Folder, () => NewFolder(null));
            Add("Import profiles", "Action", Ui.Glyph.Import, () => AccelGUI.ImportWithDialog());
            Add("Export all profiles", "Action", Ui.Glyph.Export, () => AccelGUI.ExportWithDialog(AccelGUI.ProfileNames.ToArray()));
            Add("Rename this profile", "Action", Ui.Glyph.Rename, () => AccelGUI.Rename(AccelGUI.ActiveName));
            Add("Reset this profile", "Action", Ui.Glyph.Reset, () => AccelGUI.ResetProfile(AccelGUI.ActiveName));
            return items;
        }

        /// <summary>The curve settings on screen for the current curve type, by the label next to them.</summary>
        private IEnumerable<(string, Control)> CurveSettings()
        {
            var apply = AccelGUI.ApplyOptions;
            var curve = apply.OptionSetX.Options;
            yield return ("Curve type", curve.AccelDropdown);

            var options = new[]
            {
                apply.Sensitivity, apply.Rotation, curve.DecayRate, curve.Gammma, curve.Smooth, curve.ClassicCap.Slope, curve.ClassicCap.In,
                curve.ClassicCap.Out, curve.PowerCap.Slope, curve.PowerCap.In, curve.PowerCap.Out, curve.InputJump, curve.OutputJump,
                curve.OutputOffset, curve.Limit, curve.PowerClassic, curve.Exponent, curve.SyncSpeed
            };
            foreach (var option in options.Where(o => o.Visible)) yield return (option.Label.Text, option.Field.Box);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var typing = ActiveControl is TextBoxBase || ActiveControl is ComboBox || ActiveControl is NumericUpDown;
            var inList = ActiveControl == ProfileRail;
            var selected = inList ? ProfileRail.SelectedProfile : null;

            switch (keyData)
            {
                case Keys.Control | Keys.S: AccelGUI.Apply(); return true;
                case Keys.Control | Keys.Shift | Keys.S: AccelGUI.SaveProfileAs(); return true;
                case Keys.Control | Keys.F:
                case Keys.Control | Keys.K: OpenSearch(); return true;
                case Keys.Control | Keys.B: ToggleRail(); return true;
                case Keys.Control | Keys.N:
                    if (!Rail.Visible) ToggleRail();
                    ShowMenu(AddMenu(), AddButton);
                    return true;
                // Inside a box that is being typed in, Ctrl+Z undoes the typing.
                case Keys.Control | Keys.Z when !(ActiveControl is TextBoxBase box && box.CanUndo): AccelGUI.Undo(); return true;
                case Keys.Control | Keys.Y when !typing: AccelGUI.Redo(); return true;
                case Keys.F2: AccelGUI.Rename(selected ?? AccelGUI.ActiveName); return true;
                case Keys.Control | Keys.D when selected != null: AccelGUI.Duplicate(selected); return true;
                case Keys.Delete when selected != null: AccelGUI.Delete(selected); return true;
            }

            for (int i = 0; i < PageNames.Length; i++)
            {
                if (keyData != (Keys.Control | (Keys.D1 + i))) continue;
                SelectPage(i);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        #endregion Search and shortcuts

        #region Angle page

        private Panel AnglePage;
        private PictureBox AngleCanvas;
        private Label AngleReadout;
        private FlatButton ApplyAngleButton;
        private NumericUpDown SnapBox;
        private readonly SwipeAngle Swipe = new SwipeAngle();
        private bool ShiftWasDown;

        /// <summary>
        /// The Angle page: a swipe detector that suggests a rotation, plus the angle snapping setting,
        /// which was only reachable in settings.json before.
        /// </summary>
        private void BuildAnglePage()
        {
            var uiFont = Ui.Text;

            AnglePage = new Panel { Dock = DockStyle.Fill, Visible = false, Padding = new Padding(20, 4, 20, 20) };

            var instructions = new Label
            {
                Dock = DockStyle.Top,
                Height = 44,
                Font = uiFont,
                Text = "Hold Shift and swipe your mouse left and right in what feels like a straight horizontal line. " +
                       "Let go of Shift, then click Apply correction. Pressing Shift again starts a new measurement."
            };

            AngleCanvas = new PictureBox { Dock = DockStyle.Fill };
            AngleCanvas.Paint += DrawAngleCanvas;

            var side = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 250,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(12, 0, 0, 0)
            };

            AngleReadout = new Label { AutoSize = true, Font = uiFont, Margin = new Padding(0, 0, 0, 10) };
            ApplyAngleButton = new FlatButton { Text = "Apply correction", Kind = FlatButtonKind.Primary, Size = new Size(200, 34) };
            ApplyAngleButton.Click += (s, e) =>
            {
                var rotation = Swipe.CorrectedRotation(AccelGUI.Settings.UserProfile.rotation);
                AccelGUI.EditActive("change rotation", profile => profile.rotation = rotation);
                Swipe.Reset();
                UpdateAngleReadout();
            };

            var snapLabel = new Label
            {
                AutoSize = true,
                Font = uiFont,
                Margin = new Padding(0, 24, 0, 4),
                Text = "Angle snapping (0 to 45 degrees)\nMoves this close to horizontal or\nvertical are made perfectly straight."
            };
            SnapBox = new NumericUpDown { Minimum = 0, Maximum = 45, DecimalPlaces = 1, Increment = 0.5m, Width = 90, Font = uiFont, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(3, 0, 3, 8), AccessibleName = "Angle snapping, in degrees" };
            var snapButton = new FlatButton { Text = "Set snapping", Size = new Size(200, 34) };
            snapButton.Click += (s, e) =>
            {
                var snap = (double)SnapBox.Value;
                AccelGUI.EditActive("change angle snapping", profile => profile.snap = snap);
            };

            side.Controls.AddRange(new Control[] { AngleReadout, ApplyAngleButton, snapLabel, SnapBox, snapButton });
            AnglePage.Controls.AddRange(new Control[] { AngleCanvas, side, instructions });

            AccelGUI.MouseWatcher.RelativeMove += OnAngleMove;
        }

        private void OnAngleMove(double x, double y)
        {
            if (!AnglePage.Visible) return;

            if ((ModifierKeys & Keys.Shift) == 0)
            {
                ShiftWasDown = false;
                return;
            }

            if (!ShiftWasDown)
            {
                Swipe.Reset();
                ShiftWasDown = true;
            }

            // Undo the vertical sensitivity multiplier, which would otherwise exaggerate or flatten the tilt.
            var yxRatio = AccelGUI.Settings.UserProfile.yxOutputDPIRatio;
            Swipe.Add(x, yxRatio > 0 ? y / yxRatio : y);

            AngleCanvas.Invalidate();
            UpdateAngleReadout();
        }

        private void UpdateAngleReadout()
        {
            var current = AccelGUI.Settings.UserProfile.rotation;
            ApplyAngleButton.Enabled = Swipe.HasReading;

            var tilt = Swipe.HasReading
                ? $"{Math.Abs(Swipe.Degrees):0.#}° {(Swipe.Degrees > 0 ? "down" : "up")} to the right"
                : "swipe to measure";
            var next = Swipe.HasReading ? $"{Swipe.CorrectedRotation(current):0.#}°" : "-";

            AngleReadout.Text = $"Current rotation: {current:0.#}°\nDetected tilt: {tilt}\nNew rotation: {next}";
        }

        private void DrawAngleCanvas(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var scheme = Theme.CurrentScheme;
            var size = AngleCanvas.ClientSize;
            var center = new PointF(size.Width / 2f, size.Height / 2f);

            g.Clear(scheme.Surface);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            using (var grid = new Pen(ColorScheme.Mix(scheme.Surface, scheme.OnBackground, 0.10f)))
            {
                for (int x = 0; x < size.Width; x += 40) g.DrawLine(grid, x, 0, x, size.Height);
                for (int y = 0; y < size.Height; y += 40) g.DrawLine(grid, 0, y, size.Width, y);
            }

            using (var level = new Pen(ColorScheme.Mix(scheme.Surface, scheme.OnBackground, 0.35f), 1.5f))
            {
                g.DrawLine(level, 0, center.Y, size.Width, center.Y);
            }

            if (!Swipe.HasReading) return;

            // Draw the swipe as the screen saw it: clockwise degrees with y pointing down.
            var radians = Swipe.Degrees * Math.PI / 180;
            var reach = (float)Math.Sqrt(size.Width * size.Width + size.Height * size.Height);
            var dx = (float)Math.Cos(radians) * reach;
            var dy = (float)Math.Sin(radians) * reach;

            using (var swipe = new Pen(scheme.Primary, 2.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
            {
                g.DrawLine(swipe, center.X - dx, center.Y - dy, center.X + dx, center.Y + dy);
                g.DrawEllipse(swipe, center.X - 10, center.Y - 10, 20, 20);
            }
        }

        #endregion Angle page
    }
}
