using Newtonsoft.Json;
using System;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Text;
using System.Drawing;
using grapher.Models.Devices;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using grapher.Models.Theming;
using grapher.Common;

namespace grapher.Models.Serialized
{
    public class SettingsManager
    {
        #region Constructors

        public SettingsManager(
            Field dpiField,
            Field pollRateField,
            ToolStripMenuItem autoWrite,
            ToolStripMenuItem showLastMouseMove,
            ToolStripMenuItem showVelocityAndGain,
            ToolStripMenuItem themeMenu,
            Form form
            )
        {
            DpiField = dpiField;
            PollRateField = pollRateField;
            AutoWriteMenuItem = autoWrite;
            ShowLastMouseMoveMenuItem = showLastMouseMove;
            ShowVelocityAndGainMoveMenuItem = showVelocityAndGain;
            ThemeMenu = themeMenu;
            Form = form;

            SystemDevices = new List<MultiHandleDevice>();
            ActiveNormTaggedHandles = new List<(IntPtr, bool)>();

            GuiSettings = GUISettings.MaybeLoad();

            SelectedTheme = GetSelectedTheme();
            AddEventsToThemeMenu();

            if (GuiSettings is null)
            {
                GuiSettings = MakeGUISettingsFromFields();
                GuiSettings.Save();
            }
            else
            {
                UpdateFieldsFromGUISettings();
            }

            UserConfigField = InitActiveAndGetUserConfig();
        }

        #endregion Constructors

        #region Fields

        private EventHandler DeviceChangeField;

        private DriverConfig ActiveConfigField;
        private DriverConfig UserConfigField;

        private ManagedAccel ActiveAccelForGraphingField;

        #endregion Fields

        #region Properties

        public GUISettings GuiSettings { get; private set; }

        public event EventHandler DeviceChange
        {
            add => DeviceChangeField += value;
            remove => DeviceChangeField -= value;
        }

        public DriverConfig ActiveConfig 
        {
            get => ActiveConfigField;

            private set
            {
                if (ActiveConfigField != value)
                {
                    ActiveConfigField = value;
                    ActiveProfileNamesSet = new HashSet<string>(value.profiles.Select(p => p.name));
                }

                ActiveAccelForGraphingField = value.accels[0].CreateStatelessCopy();
            }
        }

        public Profile ActiveProfile 
        {
            get => ActiveConfigField.profiles[0];
            private set => ActiveConfigField.SetProfileAt(0, value);
        }

        public ManagedAccel ActiveAccel
        {
            get => ActiveConfig.accels[0];
        }

        /// <summary>
        /// Version of active accel modified to be appropriate for graphing (stateless)
        /// </summary>
        public ManagedAccel ActiveAccelForGraphing
        {
            get => ActiveAccelForGraphingField;
        }

        public DriverConfig UserConfig 
        { 
            get => UserConfigField;
            private set => UserConfigField = value;
        }

        public Profile UserProfile 
        {
            get => UserConfigField.profiles[0];
            private set => UserConfigField.SetProfileAt(0, value);
        }

        public HashSet<string> ActiveProfileNamesSet { get; private set; }

        public Field DpiField { get; private set; }

        public Field PollRateField { get; private set; }

        public IList<MultiHandleDevice> SystemDevices { get; private set; }

        public List<(IntPtr, bool)> ActiveNormTaggedHandles { get; }

        private ToolStripMenuItem AutoWriteMenuItem { get; set; }

        private ToolStripMenuItem ShowLastMouseMoveMenuItem { get; set; }

        private ToolStripMenuItem ShowVelocityAndGainMoveMenuItem { get; set; }
        private ToolStripMenuItem ThemeMenu { get; set; }
        private string SelectedTheme { get; set; }
        private Form Form { get; set; }

        #endregion Properties

        #region Methods

        public void ResetDriver()
        {
            ActiveConfig = DriverConfig.GetDefault();
            WriteToDriver(DriverConfig.Deactivate);
        }

        public void UpdateFieldsFromGUISettings()
        {
            DpiField.SetToEntered(GuiSettings.DPI);
            PollRateField.SetToEntered(GuiSettings.PollRate);
            ShowLastMouseMoveMenuItem.Checked = GuiSettings.ShowLastMouseMove;
            ShowVelocityAndGainMoveMenuItem.Checked = GuiSettings.ShowVelocityAndGain;
            AutoWriteMenuItem.Checked = GuiSettings.AutoWriteToDriverOnStartup;
        }

        /// <summary>Validates and saves settings, and sends them to the driver unless told not to.</summary>
        private bool TryActivate(DriverConfig settings, bool activate, out string errors)
        {
            errors = settings.Errors();
            if (errors != null) return false;

            // Save first: if the disk refuses, nothing has changed yet.
            var json = settings.ToJSON();
            SafeFile.Write(Constants.DefaultSettingsFileName, json);
            SettingsHistory.Record(json, settings.profiles[0].name);

            GuiSettings = MakeGUISettingsFromFields();
            GuiSettings.Save();

            UserConfig = settings;
            if (activate)
            {
                ActiveConfig = settings;
                WriteToDriver(settings.Activate);
            }

            return true;
        }

        /// <summary>
        /// Edits a separate copy of the settings and saves the result after the usual checks, so a change that fails
        /// leaves the current settings alone.
        /// </summary>
        public bool TryEdit(Action<DriverConfig> edit, bool activate, out string errors)
        {
            var (copy, copyErrors) = DriverConfig.Convert(UserConfig.ToJSON());
            if (copy == null)
            {
                errors = copyErrors;
                return false;
            }

            edit(copy);
            // Convert again to check the result and rebuild the data the driver needs for each profile.
            var (cfg, err) = DriverConfig.Convert(copy.ToJSON());
            errors = err;
            return cfg != null && TryActivate(cfg, activate, out errors);
        }

        public bool TryReplace(string json, bool activate, out string errors)
        {
            var (cfg, err) = DriverConfig.Convert(json);
            errors = err;
            return cfg != null && TryActivate(cfg, activate, out errors);
        }

        /// <summary>Raised on a background thread when the driver refuses a change.</summary>
        public event Action<string> DriverFailed;

        /// <summary>What went wrong while loading settings.json, or null.</summary>
        public string LoadProblem { get; private set; }

        private readonly object driverLock = new object();
        private Action nextDriverWrite;
        private bool writingToDriver;

        /// <summary>
        /// Runs driver writes one at a time in the background. The driver holds each write for a second, so when several
        /// arrive meanwhile only the newest is sent.
        /// </summary>
        private void WriteToDriver(Action write)
        {
            lock (driverLock)
            {
                nextDriverWrite = write;
                if (writingToDriver) return;
                writingToDriver = true;
            }

            new Thread(() =>
            {
                while (true)
                {
                    Action next;
                    lock (driverLock)
                    {
                        next = nextDriverWrite;
                        nextDriverWrite = null;
                        if (next == null)
                        {
                            writingToDriver = false;
                            return;
                        }
                    }

                    try { next(); }
                    catch (Exception e)
                    {
                        // When a newer change is waiting, only its result matters.
                        bool newest;
                        lock (driverLock) newest = nextDriverWrite == null;
                        if (newest) DriverFailed?.Invoke(e.Message);
                    }
                }
            }).Start();
        }

        public void SetHiddenOptions(Profile settings)
        {
            // Keep the profile's name, or every Apply renames it to "default" and breaks device assignments.
            settings.name = UserProfile.name;
            settings.snap = UserProfile.snap;
            settings.maximumSpeed = UserProfile.maximumSpeed;
            settings.minimumSpeed = UserProfile.minimumSpeed;
            settings.lrOutputDPIRatio = UserProfile.lrOutputDPIRatio;
            settings.udOutputDPIRatio = UserProfile.udOutputDPIRatio;
            settings.inputSpeedArgs.inputSmoothHalflife = UserProfile.inputSpeedArgs.inputSmoothHalflife;
            settings.inputSpeedArgs.scaleSmoothHalflife = UserProfile.inputSpeedArgs.scaleSmoothHalflife;
            settings.inputSpeedArgs.outputSmoothHalflife = UserProfile.inputSpeedArgs.outputSmoothHalflife;
        }

        public void SaveGuiSettings()
        {
            GuiSettings = MakeGUISettingsFromFields();
            GuiSettings.Save();
        }

        public GUISettings MakeGUISettingsFromFields()
        {
            return new GUISettings
            {
                DPI = (int)DpiField.Data,
                PollRate = (int)PollRateField.Data,
                ShowLastMouseMove = ShowLastMouseMoveMenuItem.Checked,
                ShowVelocityAndGain = ShowVelocityAndGainMoveMenuItem.Checked,
                AutoWriteToDriverOnStartup = AutoWriteMenuItem.Checked,
                CurrentColorScheme = SelectedTheme
            };
        }

        public void SetActiveHandles()
        {
            ActiveNormTaggedHandles.Clear();

            bool ActiveProfileIsFirst = ActiveProfile == ActiveConfig.profiles[0];

            foreach (var sysDev in SystemDevices)
            {
                void AddHandlesFromSysDev(bool normalized)
                {
                    ActiveNormTaggedHandles.AddRange(sysDev.handles.Select(h => (h, normalized)));
                }

                var settings = ActiveConfig.devices.Find(d => d.id == sysDev.id);

                if (settings is null)
                {
                    if (ActiveProfileIsFirst && !ActiveConfig.defaultDeviceConfig.disable)
                    {
                        AddHandlesFromSysDev(ActiveConfig.defaultDeviceConfig.dpi > 0);
                    }
                }
                else if (!settings.config.disable &&
                            ((ActiveProfileIsFirst &&
                                    (string.IsNullOrEmpty(settings.profile) ||
                                        !ActiveProfileNamesSet.Contains(settings.profile))) ||
                                ActiveProfile.name == settings.profile))
                {
                    AddHandlesFromSysDev(settings.config.dpi > 0);
                }
            }
        }

        public static void Submit(DriverConfig target, DeviceConfig newDefaultConfig, DeviceDialogItem[] items)
        {
            target.defaultDeviceConfig = newDefaultConfig;
            foreach (var item in items)
            {
                target.devices.RemoveAll(d => d.id == item.device.id);
                if (!item.overrideDefaultConfig) continue;

                target.devices.Add(new DeviceSettings
                {
                    name = item.oldSettings?.name ?? item.device.name,
                    profile = item.newProfile,
                    id = item.device.id,
                    config = item.newConfig
                });
            }
        }

        public void OnProfileSelectionChange()
        {
            SetActiveHandles();
        }

        public void OnDeviceChangeMessage()
        {
            SystemDevices = MultiHandleDevice.GetList();
            SetActiveHandles();

            DeviceChangeField?.Invoke(this, EventArgs.Empty);
        }

        private DriverConfig InitActiveAndGetUserConfig()
        {
            var path = Constants.DefaultSettingsFileName;
            if (File.Exists(path))
            {
                try
                {
                    var (cfg, err) = DriverConfig.Convert(File.ReadAllText(path));
                    if (cfg != null) cfg = WithUniqueNames(cfg);
                    LoadProblem = err;

                    if (err == null)
                    {
                        if (GuiSettings.AutoWriteToDriverOnStartup)
                        {
                            if (!TryActivate(cfg, true, out string _))
                            {
                                throw new Exception("deserialization succeeded but TryActivate failed");
                            }
                        }
                        else
                        {
                            ActiveConfig = DriverConfig.GetActive();
                        }

                        return cfg;
                    }
                }
                catch (JsonException e)
                {
                    System.Diagnostics.Debug.WriteLine($"bad settings: {e}");
                    LoadProblem = e.Message;
                }
            }

            // The file is about to be replaced with what the driver is running, so keep a copy of what was there.
            SafeFile.Backup(path);
            ActiveConfig = WithUniqueNames(DriverConfig.GetActive());
            SafeFile.Write(path, ActiveConfig.ToJSON());
            return ActiveConfig;
        }

        /// <summary>The app tells profiles apart by name, so files edited by hand get a number on repeated names.</summary>
        private static DriverConfig WithUniqueNames(DriverConfig cfg)
        {
            var taken = new List<string>();
            var changed = false;
            foreach (var profile in cfg.profiles)
            {
                if (string.IsNullOrWhiteSpace(profile.name) || taken.Contains(profile.name))
                {
                    profile.name = ProfileLibrary.UniqueName(profile.name, taken.Concat(cfg.profiles.Select(p => p.name)));
                    changed = true;
                }
                taken.Add(profile.name);
            }
            return changed ? DriverConfig.Convert(cfg.ToJSON()).Item1 : cfg;
        }

        private string GetSelectedTheme()
        {
            if (GuiSettings == null || string.IsNullOrEmpty(GuiSettings.CurrentColorScheme))
            {
                return "Charcoal";
            }

            return GuiSettings.CurrentColorScheme;
        }

        private void AddEventsToThemeMenu()
        {
            foreach (ToolStripMenuItem item in ThemeMenu.DropDownItems)
            {
                item.Click += (s, e) =>
                {
                    if (GuiSettings.CurrentColorScheme == item.Text)
                    {
                        return;
                    }

                    SelectedTheme = item.Text;
                    var colorScheme = ColorSchemeManager.FromName(item.Text);
                    Theme.CurrentScheme = colorScheme;
                    Theme.Apply(Form);
                    GuiSettings.CurrentColorScheme = colorScheme.Name;
                    GuiSettings.Save();
                };
            }
        }

        #endregion Methods
    }
}
