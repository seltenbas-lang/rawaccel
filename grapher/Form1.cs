using System;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using grapher.Models;
using System.IO;
using grapher.Models.Serialized;
using grapher.Models.Theming;
using grapher.Common;

namespace grapher
{
    public partial class RawAcceleration : Form
    {

        #region Constructor


        public RawAcceleration()
        {
            InitializeComponent();

            Version driverVersion = VersionHelper.ValidOrThrow();

            ToolStripMenuItem HelpMenuItem = new ToolStripMenuItem("&Help");

            HelpMenuItem.DropDownItems.AddRange(new ToolStripItem[] {
                    new ToolStripMenuItem("&About", null, (s, e) => {
                        using (var form = new AboutBox(driverVersion))
                        {
                            Theme.Apply(form);

                            form.ShowDialog();
                        }
                    })
            });
            
            // Light themes first, then dark, each alphabetical.
            var schemes = ColorSchemeManager.LoadSchemes().OrderBy(s => s.IsDark).ThenBy(s => s.Name).ToList();
            var themeMenuItem = new ToolStripMenuItem("&Themes");

            themeMenuItem.DropDownItemClicked += (s, e) =>
            {
                if (e.ClickedItem == null) return;

                foreach (ToolStripMenuItem item in themeMenuItem.DropDownItems)
                {
                    item.Checked = e.ClickedItem.Text == item.Text;
                }
            };

            var settings = GUISettings.MaybeLoad();

            Theme.CurrentScheme = ColorSchemeManager.GetSelected(settings, schemes);
            
            foreach (var colorScheme in schemes)
            {
                var menuItem = new ToolStripMenuItem(colorScheme.Name);

                menuItem.Checked = settings?.CurrentColorScheme == colorScheme.Name;
                themeMenuItem.DropDownItems.Add(menuItem);
            }

            menuStrip1.Items.AddRange(new ToolStripItem[] { themeMenuItem, HelpMenuItem });

            Theme.Apply(this, menuStrip1);

            AccelGUI = AccelGUIFactory.Construct(
                this,
                AccelerationChart,
                AccelerationChartY,
                VelocityChart,
                VelocityChartY,
                GainChart,
                GainChartY,
                chartContainer,
                accelTypeDropX,
                accelTypeDropY,
                XLutApplyDropdown,
                YLutApplyDropdown,
                CapTypeDropdownXClassic,
                CapTypeDropdownYClassic,
                CapTypeDropdownXPower,
                CapTypeDropdownYPower,
                writeButton,
                toggleButton,
                showVelocityGainToolStripMenuItem,
                showLastMouseMoveToolStripMenuItem,
                AutoWriteMenuItem,
                DeviceMenuItem,
                ScaleMenuItem,
                themeMenuItem,
                DPITextBox,
                PollRateTextBox,
                DirectionalityPanel,
                sensitivityBoxX,
                VertHorzRatioBox,
                rotationBox,
                inCapBoxXClassic,
                inCapBoxYClassic,
                outCapBoxXClassic,
                outCapBoxYClassic,
                inCapBoxXPower,
                inCapBoxYPower,
                outCapBoxXPower,
                outCapBoxYPower,
                inputJumpBoxX,
                inputJumpBoxY,
                outputJumpBoxX,
                outputJumpBoxY,
                inputOffsetBoxX,
                inputOffsetBoxY,
                outputOffsetBoxX,
                outputOffsetBoxY,
                accelerationBoxX,
                accelerationBoxY,
                decayRateBoxX,
                decayRateBoxY,
                gammaBoxX,
                gammaBoxY,
                smoothBoxX,
                smoothBoxY,
                scaleBoxX,
                scaleBoxY,
                limitBoxX,
                limitBoxY,
                powerBoxX,
                powerBoxY,
                expBoxX,
                expBoxY,
                syncSpeedBoxX,
                syncSpeedBoxY,
                DomainBoxX,
                DomainBoxY,
                RangeBoxX,
                RangeBoxY,
                LpNormBox,
                sensXYLock,
                ByComponentXYLock,
                FakeBox,
                WholeCheckBox,
                ByComponentCheckBox,
                gainSwitchX,
                gainSwitchY,
                XLutActiveValuesBox,
                YLutActiveValuesBox,
                XLutPointsBox,
                YLutPointsBox,
                LockXYLabel,
                sensitivityLabel,
                VertHorzRatioLabel,
                rotationLabel,
                inCapLabelXClassic,
                inCapLabelYClassic,
                outCapLabelXClassic,
                outCapLabelYClassic,
                CapTypeLabelXClassic,
                CapTypeLabelYClassic,
                inCapLabelXPower,
                inCapLabelYPower,
                outCapLabelXPower,
                outCapLabelYPower,
                CapTypeLabelXPower,
                CapTypeLabelYPower,
                inputJumpLabelX,
                inputJumpLabelY,
                outputJumpLabelX,
                outputJumpLabelY,
                inputOffsetLabelX,
                inputOffsetLabelY,
                outputOffsetLabelX,
                outputOffsetLabelY,
                constantOneLabelX,
                constantOneLabelY,
                decayRateLabelX,
                decayRateLabelY,
                gammaLabelX,
                gammaLabelY,
                smoothLabelX,
                smoothLabelY,
                scaleLabelX,
                scaleLabelY,
                limitLabelX,
                limitLabelY,
                powerLabelX,
                powerLabelY,
                expLabelX,
                expLabelY,
                LUTTextLabelX,
                LUTTextLabelY,
                constantThreeLabelX,
                constantThreeLabelY,
                ActiveValueTitle,
                ActiveValueTitleY,
                SensitivityMultiplierActiveLabel,
                VertHorzRatioActiveLabel,
                RotationActiveLabel,
                InCapActiveXLabelClassic,
                InCapActiveYLabelClassic,
                OutCapActiveXLabelClassic,
                OutCapActiveYLabelClassic,
                CapTypeActiveXLabelClassic,
                CapTypeActiveYLabelClassic,
                InCapActiveXLabelPower,
                InCapActiveYLabelPower,
                OutCapActiveXLabelPower,
                OutCapActiveYLabelPower,
                CapTypeActiveXLabelPower,
                CapTypeActiveYLabelPower,
                InputJumpActiveXLabel,
                InputJumpActiveYLabel,
                OutputJumpActiveXLabel,
                OutputJumpActiveYLabel,
                InputOffsetActiveXLabel,
                InputOffsetActiveYLabel,
                OutputOffsetActiveXLabel,
                OutputOffsetActiveYLabel,
                AccelerationActiveLabelX,
                AccelerationActiveLabelY,
                DecayRateActiveXLabel,
                DecayRateActiveYLabel,
                GammaActiveXLabel,
                GammaActiveYLabel,
                SmoothActiveXLabel,
                SmoothActiveYLabel,
                ScaleActiveXLabel,
                ScaleActiveYLabel,
                LimitActiveXLabel,
                LimitActiveYLabel,
                PowerClassicActiveXLabel,
                PowerClassicActiveYLabel,
                ExpActiveXLabel,
                ExpActiveYLabel,
                SyncSpeedActiveXLabel,
                SyncSpeedActiveYLabel,
                AccelTypeActiveLabelX,
                AccelTypeActiveLabelY,
                gainSwitchActiveLabelX,
                gainSwitchActiveLabelY,
                OptionSetXTitle,
                OptionSetYTitle,
                MouseLabel,
                DirectionalityLabel,
                DirectionalityX,
                DirectionalityY,
                DirectionalityActiveValueTitle,
                LPNormLabel,
                LpNormActiveValue,
                DirectionalDomainLabel,
                DomainActiveValueX,
                DomainActiveValueY,
                DirectionalityRangeLabel,
                RangeActiveValueX,
                RangeActiveValueY,
                XLutApplyLabel,
                YLutApplyLabel,
                LutApplyActiveXLabel,
                LutApplyActiveYLabel);

            menuStrip1.Items.Insert(menuStrip1.Items.IndexOf(themeMenuItem), AccelGUI.MakeProfilesMenu());
            BuildShell();
            // Theme.Apply resets label colors, so restyle the shell once the theme switch has finished.
            themeMenuItem.DropDownItemClicked += (s, e) => BeginInvoke((Action)RefreshShell);

        }

        #endregion Constructor

        #region Properties

        public AccelGUI AccelGUI { get; }

        #endregion Properties

        #region Methods

        protected override void WndProc(ref Message m)
        {
            if (!(AccelGUI is null))
            {
                if (m.Msg == 0x00ff) // WM_INPUT
                {
                    AccelGUI.MouseWatcher.ReadMouseMove(m);
                }
                else if (m.Msg == 0x00fe) // WM_INPUT_DEVICE_CHANGE
                {
                    AccelGUI.Settings.OnDeviceChangeMessage();
                }
            }

            base.WndProc(ref m);
        }

        private Panel Header;
        private Label HeaderTitle;
        private Label HeaderSubtitle;
        private FlowLayoutPanel HeaderButtons;
        private FlowLayoutPanel ProfileRail;
        private FlowLayoutPanel ChartTabs;
        private int SelectedChartTab;

        /// <summary>
        /// Arranges the window as: menu and header across the top, profiles on the left,
        /// one chart with tabs in the middle and the settings on the right.
        /// </summary>
        private void BuildShell()
        {
            var uiFont = new Font("Segoe UI", 9.75f);

            Header = new Panel { Dock = DockStyle.Top, Height = 64 };
            HeaderTitle = new Label { AutoSize = true, Location = new Point(16, 6), Font = new Font("Segoe UI", 15f, FontStyle.Bold) };
            HeaderSubtitle = new Label { AutoSize = true, Location = new Point(18, 38), Font = uiFont };

            HeaderButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                Padding = new Padding(0, 14, 12, 0)
            };
            // The flow panel places these, so the old Top/Left set on them elsewhere no longer applies.
            writeButton.Parent = HeaderButtons;
            toggleButton.Parent = HeaderButtons;

            Header.Controls.AddRange(new Control[] { HeaderTitle, HeaderSubtitle, HeaderButtons });

            ProfileRail = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                Width = 176,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(8)
            };

            ChartTabs = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(12, 6, 0, 0) };
            var tabNames = new[] { "Sensitivity", "Velocity", "Gain" };
            for (int i = 0; i < tabNames.Length; i++)
            {
                var index = i;
                var tab = new Label { Text = tabNames[i], AutoSize = true, Font = uiFont, Cursor = Cursors.Hand, Margin = new Padding(0, 0, 18, 0) };
                tab.Click += (s, e) => SelectChartTab(index);
                ChartTabs.Controls.Add(tab);
            }

            menuStrip1.Parent = this;
            menuStrip1.Dock = DockStyle.Top;
            optionsPanel.Dock = DockStyle.Right;
            Controls.AddRange(new Control[] { Header, ProfileRail, ChartTabs });

            // Docking runs from the back of the z-order to the front, so the Fill panel must come last.
            foreach (var control in new Control[] { menuStrip1, Header, ProfileRail, optionsPanel, ChartTabs, chartsPanel })
            {
                control.BringToFront();
            }

            // The tabs replace the old "Show Velocity & Gain" stacked view.
            showVelocityGainToolStripMenuItem.Visible = false;

            SelectChartTab(0);
        }

        private void SelectChartTab(int index)
        {
            SelectedChartTab = index;
            AccelGUI.AccelCharts.ShowOnly(index);
            RefreshShell();
        }

        /// <summary>Updates the header, profile rail and chart tabs from the current profile and theme.</summary>
        public void RefreshShell()
        {
            if (AccelGUI == null || ProfileRail == null) return;

            var scheme = Theme.CurrentScheme;
            var names = AccelGUI.Settings.UserConfig.profiles.Select(p => p.name).ToList();

            // Colored here rather than by Theme.ApplyTheme: a second pass would restyle the moved buttons as labels.
            foreach (var panel in new Control[] { Header, HeaderButtons, ProfileRail, ChartTabs })
            {
                panel.BackColor = scheme.Surface;
            }

            HeaderTitle.Text = names[0];
            HeaderTitle.ForeColor = scheme.OnBackground;
            HeaderSubtitle.Text = $"{accelTypeDropX.Text} curve";
            HeaderSubtitle.ForeColor = ColorScheme.Mix(scheme.OnBackground, scheme.Surface, 0.35);

            ProfileRail.SuspendLayout();
            ProfileRail.Controls.Clear();

            foreach (var name in names)
            {
                var active = name == names[0];
                var item = new Label
                {
                    Text = name,
                    AutoSize = false,
                    Size = new Size(156, 40),
                    Margin = new Padding(0, 0, 0, 6),
                    Padding = new Padding(10, 0, 0, 0),
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    Cursor = Cursors.Hand,
                    Font = new Font("Segoe UI", 9.75f, active ? FontStyle.Bold : FontStyle.Regular),
                    BackColor = active ? scheme.Primary : scheme.Control,
                    ForeColor = active ? ColorScheme.ReadableTextOn(scheme.Primary) : scheme.OnBackground
                };
                item.Click += (s, e) => AccelGUI.SwitchProfile(name);
                ProfileRail.Controls.Add(item);
            }

            var add = new Label
            {
                Text = "+  Save as new",
                AutoSize = false,
                Size = new Size(156, 34),
                Padding = new Padding(10, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9.75f),
                ForeColor = scheme.Primary
            };
            add.Click += (s, e) => AccelGUI.SaveProfileAs();
            ProfileRail.Controls.Add(add);
            ProfileRail.ResumeLayout();

            for (int i = 0; i < ChartTabs.Controls.Count; i++)
            {
                var tab = ChartTabs.Controls[i];
                var selected = i == SelectedChartTab;
                tab.ForeColor = selected ? scheme.Primary : scheme.OnBackground;
                tab.Font = new Font(tab.Font, selected ? FontStyle.Bold | FontStyle.Underline : FontStyle.Regular);
            }
        }

        public void ResetAutoScroll()
        {
            chartsPanel.AutoScrollPosition = Constants.Origin;
        }

        public void ResizeAndCenter()
        {
            ResetAutoScroll();

            var workingArea = Screen.FromControl(this).WorkingArea;
            var chartsPreferredSize = chartsPanel.GetPreferredSize(Constants.MaxSize);

            Size = new Size
            {
                Width = Math.Min(workingArea.Width, ProfileRail.Width + optionsPanel.Size.Width + chartsPreferredSize.Width),
                Height = Math.Min(workingArea.Height, chartsPreferredSize.Height + 48 + menuStrip1.Height + Header.Height + ChartTabs.Height)
            };

            Location = new Point
            {
                X = workingArea.X + (workingArea.Width - Size.Width) / 2,
                Y = workingArea.Y + (workingArea.Height - Size.Height) / 2
            };

        }

        #endregion Method

        static void MakeStartupShortcut(bool gui)
        {
            var startupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);

            if (string.IsNullOrEmpty(startupFolder))
            {
                throw new Exception("Startup folder does not exist");
            }

            //Windows Script Host Shell Object
            Type t = Type.GetTypeFromCLSID(new Guid("72C24DD5-D70A-438B-8A42-98424B88AFB8"));
            dynamic shell = Activator.CreateInstance(t);

            try
            {
                // Delete any other RA related startup shortcuts
                var candidates = new[] { "rawaccel", "raw accel", "writer" };

                foreach (string path in Directory.EnumerateFiles(startupFolder, "*.lnk")
                    .Where(f => candidates.Any(f.Substring(startupFolder.Length).ToLower().Contains)))
                {
                    var link = shell.CreateShortcut(path);
                    try
                    {
                        string targetPath = link.TargetPath;

                        if (!(targetPath is null) && 
                            (targetPath.EndsWith("rawaccel.exe") ||
                                targetPath.EndsWith("writer.exe") &&
                                    new FileInfo(targetPath).Directory.GetFiles("rawaccel.exe").Any()))
                        {
                            File.Delete(path);
                        }
                    }
                    finally
                    {
                        Marshal.FinalReleaseComObject(link);
                    }
                }

                var name = gui ? "rawaccel" : "writer";

                var lnk = shell.CreateShortcut($@"{startupFolder}\{name}.lnk");

                try
                {
                    if (!gui) lnk.Arguments = Constants.DefaultSettingsFileName;
                    lnk.TargetPath = $@"{Application.StartupPath}\{name}.exe";
                    lnk.Save();
                }
                finally
                {
                    Marshal.FinalReleaseComObject(lnk);
                }

            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        private void RawAcceleration_FormClosing(object sender, FormClosingEventArgs e)
        {
            Properties.Settings.Default.Size = Size;
            Properties.Settings.Default.Location = Location;
            Properties.Settings.Default.Save();
        }

        private void RawAcceleration_Shown(object sender, EventArgs e)
        {
            var sizeDirect = chartsPanel.GetPreferredSize(Constants.MaxSize);
            Console.WriteLine($"[BeginInvoke] Direct size: {sizeDirect}");

            if (Properties.Settings.Default.HasRunBefore)
            {
                var savedSettingsRect = new Rectangle(Properties.Settings.Default.Location, Properties.Settings.Default.Size);
                bool isSavedSettingsVisible = Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(savedSettingsRect));
                if (isSavedSettingsVisible)
                {
                    //this.Location = Properties.Settings.Default.Location;
                    //this.Size = Properties.Settings.Default.Size;
                }
                else
                {
                    ResizeAndCenter();
                }
            }
            else
            {
                Properties.Settings.Default.HasRunBefore = true;
                Properties.Settings.Default.Save();
                IAsyncResult result = this.BeginInvoke(new MethodInvoker(() =>
                {
                    ResizeAndCenter();
                }));
                this.EndInvoke(result);
            }
        }
    }
}
