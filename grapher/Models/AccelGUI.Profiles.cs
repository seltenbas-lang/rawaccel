using grapher.Controls;
using grapher.Models.Serialized;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace grapher
{
    /// <summary>Whether the profile in use is what the driver is running.</summary>
    public enum DriverStatus
    {
        Applied,
        /// <summary>Turned off with the Turn off button.</summary>
        Off,
        /// <summary>The app opened without applying, or the driver refused a change, so it is running something else.</summary>
        Different
    }

    /// <summary>
    /// Everything that changes profiles. Each change goes through <see cref="Commit"/>, which validates, saves,
    /// applies and records an undo step, so no operation can skip one of those.
    /// </summary>
    public partial class AccelGUI
    {
        private const int MaxUndo = 50;

        private class Snapshot
        {
            public string Settings;
            public string Library;
            public string Rules;
            public string What;
        }

        private readonly LinkedList<Snapshot> undo = new LinkedList<Snapshot>();
        private readonly Stack<Snapshot> redo = new Stack<Snapshot>();
        private string cleanFields;

        public ProfileLibrary Library { get; private set; }

        public ProfileRules Rules { get; private set; }

        public DriverStatus Status { get; private set; }

        public bool CanUndo => undo.Count > 0 || IsDirty;

        public bool CanRedo => redo.Count > 0;

        public string ActiveName => Settings.UserProfile.name;

        public List<string> ProfileNames => Settings.UserConfig.profiles.Select(p => p.name).ToList();

        public Profile GetProfile(string name) => Settings.UserConfig.profiles.First(p => p.name == name);

        private void InitProfiles()
        {
            Library = ProfileLibrary.Load();
            Library.Sync(ProfileNames);
            Rules = ProfileRules.Load();

            // The fields show the saved profile, even when the driver is running something else. Showing the driver's
            // values there would let the next Apply overwrite the profile with them.
            Status = Fingerprint(Settings.ActiveProfile) == Fingerprint(Settings.UserProfile) ? DriverStatus.Applied : DriverStatus.Different;
            RefreshFields();
        }

        #region Unapplied changes

        /// <summary>A profile as JSON. Its table is padded for the driver, and other curves use it as scratch space.</summary>
        private static JObject ProfileJson(Profile profile)
        {
            var json = JObject.FromObject(profile);
            foreach (var (key, args) in new[] { ("Whole or horizontal accel parameters", profile.argsX), ("Vertical accel parameters", profile.argsY) })
            {
                json[key]["data"] = new JArray(args.data.Take(args.mode == AccelMode.lut ? args.length : 0));
            }
            return json;
        }

        /// <summary>A profile's settings as text, without its name, for telling two of them apart.</summary>
        private static string Fingerprint(Profile profile)
        {
            var json = ProfileJson(profile);
            json.Remove("name");
            return json.ToString(Formatting.None);
        }

        private string FieldsFingerprint()
        {
            try { return Fingerprint(MakeSettingsFromFields()); }
            catch (ApplicationException) { return "invalid"; } // such as a lookup table that is half typed
        }

        /// <summary>True when the fields hold changes that haven't been applied.</summary>
        public bool IsDirty => FieldsFingerprint() != cleanFields;

        private void MarkClean() => cleanFields = FieldsFingerprint();

        private void RefreshFields()
        {
            UpdateShownActiveValues(Settings.UserProfile);
            MarkClean();
        }

        /// <summary>A field only takes its text when it loses focus, so shortcuts do that first.</summary>
        private void FinishTyping()
        {
            if (AccelForm.ActiveControl is TextBoxBase) AccelForm.ActiveControl = null;
        }

        /// <summary>Asks what to do with unapplied changes before they would be lost. False means stay.</summary>
        public bool LeaveFields()
        {
            FinishTyping();
            if (!IsDirty) return true;

            switch (AppDialog.Choose(AccelForm, "Unapplied changes",
                $"You changed settings in \"{ActiveName}\" but haven't applied them.", "Apply changes", "Discard changes"))
            {
                case DialogResult.Yes: return Apply();
                case DialogResult.No: return true;
                default: return false;
            }
        }

        #endregion Unapplied changes

        #region Saving, undo and redo

        private Snapshot Capture(string what) => new Snapshot
        {
            Settings = Settings.UserConfig.ToJSON(),
            Library = Library.ToJson(),
            Rules = JsonConvert.SerializeObject(Rules.Rules),
            What = what
        };

        /// <summary>
        /// Makes one change to the settings. <paramref name="reload"/> loads the profile in use into the fields and
        /// applies it; without it, unapplied changes in the fields stay and a driver that is off stays off.
        /// </summary>
        private bool Commit(string what, Action<DriverConfig> edit, bool reload, Action editLibrary = null)
        {
            var before = Capture(what);
            var wasDirty = !reload && IsDirty;

            if (!TryChange(() =>
            {
                var ok = Settings.TryEdit(edit, reload || Status == DriverStatus.Applied, out var errors);
                return ok ? null : errors;
            })) return false;

            undo.AddLast(before);
            if (undo.Count > MaxUndo) undo.RemoveFirst();
            redo.Clear();

            editLibrary?.Invoke();
            FinishChange(reload, wasDirty);
            return true;
        }

        /// <summary>Runs a change that returns an error message or null, and shows whatever goes wrong.</summary>
        private bool TryChange(Func<string> change)
        {
            string problem;
            try
            {
                problem = change();
            }
            catch (Exception e) when (e is ApplicationException || e is JsonException || e is IOException || e is UnauthorizedAccessException)
            {
                problem = e.Message;
            }

            if (problem == null) return true;
            AppDialog.Tell(AccelForm, "Couldn't save that", problem.Trim());
            return false;
        }

        private void FinishChange(bool reload, bool wasDirty, bool stayOff = false)
        {
            Library.Sync(ProfileNames);
            SaveLibrary();

            if (reload)
            {
                if (!stayOff) Status = DriverStatus.Applied;
                RefreshFields();
                if (!stayOff) ButtonDelay();
            }
            else if (!wasDirty) MarkClean();

            UpdateGraph();
            Settings.SetActiveHandles();
            AccelForm.RefreshShell();
        }

        private void SaveLibrary() => TryChange(() => { Library.Save(); return null; });

        /// <summary>A change to folders, order or pins. Undoable, but nothing is sent to the driver.</summary>
        public void Organize(string what, Action<ProfileLibrary> edit)
        {
            undo.AddLast(Capture(what));
            if (undo.Count > MaxUndo) undo.RemoveFirst();
            redo.Clear();
            edit(Library);
            SaveLibrary();
            AccelForm.RefreshShell();
        }

        /// <summary>A change to the rules, as an undo step.</summary>
        public void EditRules(string what, Action<List<ProfileRule>> edit) => Organize(what, _ =>
        {
            edit(Rules.Rules);
            SaveRules();
        });

        /// <summary>Folding a section is a view change, so it isn't an undo step.</summary>
        public void ToggleSection(ProfileRow row)
        {
            Library.ToggleCollapsed(row.Section, row.Group);
            SaveLibrary();
            AccelForm.RefreshShell();
        }

        public void Undo()
        {
            FinishTyping();
            if (IsDirty)
            {
                RefreshFields();
                AccelForm.RefreshShell();
                AccelForm.Notify("Unapplied changes discarded");
                return;
            }

            if (undo.Count == 0)
            {
                AccelForm.Notify("Nothing to undo");
                return;
            }

            var step = undo.Last.Value;
            var now = Capture(step.What);
            if (!Restore(step)) return;
            undo.RemoveLast();
            redo.Push(now);
            AccelForm.RefreshShell();
            AccelForm.Notify($"Undid: {step.What}", false, "Redo", Redo);
        }

        public void Redo()
        {
            if (redo.Count == 0)
            {
                AccelForm.Notify("Nothing to redo");
                return;
            }
            if (!LeaveFields()) return;
            // Applying from that question starts a new history, which leaves nothing to redo.
            if (redo.Count == 0) return;

            var step = redo.Peek();
            var now = Capture(step.What);
            if (!Restore(step)) return;
            redo.Pop();
            undo.AddLast(now);
            AccelForm.RefreshShell();
            AccelForm.Notify($"Redid: {step.What}");
        }

        private bool Restore(Snapshot step)
        {
            var sameSettings = step.Settings == Settings.UserConfig.ToJSON();
            var stayOff = Status == DriverStatus.Off;
            if (!sameSettings && !TryChange(() => Settings.TryReplace(step.Settings, !stayOff, out var errors) ? null : errors)) return false;

            Library = ProfileLibrary.Parse(step.Library);
            Rules.Rules = JsonConvert.DeserializeObject<List<ProfileRule>>(step.Rules);
            SaveRules();
            FinishChange(!sameSettings, false, stayOff);
            return true;
        }

        public void SaveRules() => TryChange(() => { Rules.Save(); return null; });

        private void Backup() => TryChange(() =>
        {
            SafeFile.Backup(Common.Constants.DefaultSettingsFileName);
            SafeFile.Backup(ProfileLibrary.FileName);
            return null;
        });

        #endregion Saving, undo and redo

        #region Profile in use

        /// <summary>Saves the fields to the profile in use and sends it to the driver.</summary>
        public bool Apply()
        {
            FinishTyping();
            Profile fromFields = null;
            if (!TryChange(() => { fromFields = MakeSettingsFromFields(); return null; })) return false;

            var name = ActiveName;
            if (!Commit($"apply to \"{name}\"", cfg => cfg.profiles[0] = fromFields, true)) return false;
            AccelForm.Notify($"Applied to \"{name}\"", false, "Undo", Undo);
            return true;
        }

        public void SwitchProfile(string name)
        {
            if (!ProfileNames.Contains(name)) return;
            if (name == ActiveName)
            {
                if (Status != DriverStatus.Applied) TurnOn();
                return;
            }
            if (LeaveFields()) SwitchTo(name);
        }

        /// <summary>The Rules page's switch. Never asks anything, because a game may be on screen.</summary>
        public void SwitchByRule(string name)
        {
            if (!IsDirty) SwitchTo(name);
        }

        private void SwitchTo(string name)
        {
            if (Commit($"switch to \"{name}\"", cfg =>
            {
                var chosen = cfg.profiles.First(p => p.name == name);
                cfg.profiles.Remove(chosen);
                cfg.profiles.Insert(0, chosen);
            }, true, () => Library.Find(name).LastUsed = DateTime.Now))
            {
                AccelForm.Notify($"Now using \"{name}\"");
            }
        }

        public void TurnOff()
        {
            Settings.ResetDriver();
            Status = DriverStatus.Off;
            ButtonDelay();
            UpdateGraph();
            AccelForm.RefreshShell();
            AccelForm.Notify("Acceleration is off. Your profiles are unchanged.", false, "Turn on", TurnOn);
        }

        public void DriverRefused(string message)
        {
            Status = DriverStatus.Different;
            // While the timer runs, it updates the buttons when it ends.
            if (!ButtonTimer.Enabled) SetButtonDefaults();
            AccelForm.RefreshShell();
            AccelForm.Notify($"The driver didn't accept the change: {message}", true);
        }

        /// <summary>Sends the saved profile to the driver again. Unapplied changes in the fields stay there.</summary>
        public void TurnOn()
        {
            if (!TryChange(() => Settings.TryEdit(_ => { }, true, out var errors) ? null : errors)) return;
            Status = DriverStatus.Applied;
            ButtonDelay();
            UpdateGraph();
            Settings.SetActiveHandles();
            AccelForm.RefreshShell();
            AccelForm.Notify($"\"{ActiveName}\" is on");
        }

        /// <summary>Changes the profile in use from a page other than Curve, without touching unapplied changes.</summary>
        public void EditActive(string what, Action<Profile> edit)
        {
            var keepFields = IsDirty;
            if (!Commit(what, cfg => edit(cfg.profiles[0]), !keepFields)) return;

            // The rotation box would otherwise put its old value back on the next Apply.
            if (keepFields) ApplyOptions.Rotation.SetActiveValue(Settings.UserProfile.rotation);
            AccelForm.Notify("Applied", false, "Undo", Undo);
        }

        #endregion Profile in use

        #region Create, copy, rename, delete

        /// <summary>Starting points. Each uses Raw Accel's own default values for that curve.</summary>
        public static readonly (string name, AccelMode mode)[] Templates =
        {
            ("No acceleration", AccelMode.noaccel),
            ("Linear", AccelMode.classic),
            ("Natural", AccelMode.natural),
            ("Synchronous", AccelMode.synchronous),
            ("Jump", AccelMode.jump),
            ("Power", AccelMode.power),
        };

        private string AskName(string title, string suggested, string confirm, string current = null) =>
            AppDialog.Prompt(AccelForm, title, "Profile name", suggested, confirm,
                text => ProfileLibrary.NameProblem(text, ProfileNames, current));

        public void CreateFromTemplate(string template, AccelMode mode, string group = null)
        {
            var name = AskName($"New profile: {template}", ProfileLibrary.UniqueName(template, ProfileNames), "Create profile");
            if (name == null || !LeaveFields()) return;

            var profile = new Profile { name = name };
            profile.argsX.mode = mode;
            profile.argsY.mode = mode;
            AddAndUse(name, profile, group);
        }

        /// <summary>Saves what is in the fields as a new profile. The current profile keeps its last applied settings.</summary>
        public void SaveProfileAs()
        {
            FinishTyping();
            Profile profile = null;
            if (!TryChange(() => { profile = MakeSettingsFromFields(); return null; })) return;

            var name = AskName("Save as new profile", ProfileLibrary.UniqueName(ActiveName, ProfileNames), "Save profile");
            if (name == null) return;

            profile.name = name;
            AddAndUse(name, profile, Library.Find(ActiveName)?.Group);
        }

        private void AddAndUse(string name, Profile profile, string group)
        {
            if (Commit($"create \"{name}\"", cfg => cfg.profiles.Insert(0, profile), true, () =>
            {
                Library.Profiles.Add(new ProfileEntry { Name = name, Group = group, LastUsed = DateTime.Now });
            }))
            {
                AccelForm.Notify($"Created \"{name}\"", false, "Undo", Undo);
            }
        }

        public void Duplicate(string name)
        {
            var copyName = ProfileLibrary.UniqueName(name + " copy", ProfileNames);
            if (Commit($"duplicate \"{name}\"", cfg =>
            {
                var copy = ProfileJson(cfg.profiles.First(p => p.name == name)).ToObject<Profile>();
                copy.name = copyName;
                cfg.profiles.Add(copy);
            }, false, () => Library.AddAfter(copyName, name)))
            {
                AccelForm.SelectProfile(copyName);
                AccelForm.Notify($"Created \"{copyName}\"", false, "Undo", Undo);
            }
        }

        public void Rename(string name)
        {
            var newName = AskName("Rename profile", name, "Rename", name);
            if (newName == null || newName == name) return;

            if (Commit($"rename \"{name}\"", cfg =>
            {
                cfg.profiles.First(p => p.name == name).name = newName;
                foreach (var device in cfg.devices.Where(d => d.profile == name)) device.profile = newName;
            }, false, () =>
            {
                Library.Rename(name, newName);
                foreach (var rule in Rules.Rules.Where(r => r.Profile == name)) rule.Profile = newName;
                SaveRules();
            }))
            {
                AccelForm.SelectProfile(newName);
                AccelForm.Notify($"Renamed to \"{newName}\"", false, "Undo", Undo);
            }
        }

        public void Delete(string name)
        {
            if (name == ActiveName)
            {
                AccelForm.Notify($"\"{name}\" is in use. Switch to another profile before deleting it.", true);
                return;
            }

            var rules = Rules.Rules.Count(r => r.Profile == name);
            var devices = Settings.UserConfig.devices.Count(d => d.profile == name);
            var message = $"Delete the profile \"{name}\"?" +
                (rules > 0 ? $"\n\n{Count(rules, "rule")} for this profile will be deleted too." : "") +
                (devices > 0 ? $"\n\n{Count(devices, "mouse", "mice")} set to this profile will use the active one." : "") +
                "\n\nYou can undo this until you close Raw Accel. A copy is also kept in the backups folder.";
            if (!AppDialog.Confirm(AccelForm, "Delete profile", message, "Delete profile")) return;

            Backup();
            if (Commit($"delete \"{name}\"", cfg =>
            {
                cfg.profiles.RemoveAll(p => p.name == name);
                foreach (var device in cfg.devices.Where(d => d.profile == name)) device.profile = "";
            }, false, () =>
            {
                Rules.Rules.RemoveAll(r => r.Profile == name);
                SaveRules();
            }))
            {
                AccelForm.Notify($"Deleted \"{name}\"", false, "Undo", Undo);
            }
        }

        private static string Count(int n, string one, string many = null) => n == 1 ? $"1 {one}" : $"{n} {many ?? one + "s"}";

        public void ResetProfile(string name)
        {
            if (!AppDialog.Confirm(AccelForm, "Reset profile",
                $"Reset every setting in \"{name}\" to its default, with no acceleration?\n\nOther profiles aren't changed, and you can undo this.",
                "Reset profile")) return;

            Backup();
            var active = name == ActiveName;
            if (Commit($"reset \"{name}\"", cfg =>
            {
                var index = cfg.profiles.FindIndex(p => p.name == name);
                cfg.profiles[index] = new Profile { name = name };
            }, active))
            {
                AccelForm.Notify($"Reset \"{name}\"", false, "Undo", Undo);
            }
        }

        #endregion Create, copy, rename, delete

        #region Import, export, history

        /// <summary>Writes profiles as a normal Raw Accel settings file, so the official app can open it too.</summary>
        public bool Export(IEnumerable<string> names, string path) => TryChange(() =>
        {
            var chosen = names.ToList();
            var cfg = DriverConfig.FromProfile(GetProfile(chosen[0]));
            foreach (var name in chosen.Skip(1)) cfg.profiles.Add(GetProfile(name));
            SafeFile.Write(path, cfg.ToJSON());
            return null;
        });

        public void ExportWithDialog(params string[] names)
        {
            var fileName = names.Length == 1 ? string.Join("_", names[0].Split(Path.GetInvalidFileNameChars())) : "raw-accel-profiles";
            using (var dialog = new SaveFileDialog { Title = "Export", FileName = fileName + ".json", Filter = "Raw Accel profile (*.json)|*.json", RestoreDirectory = true })
            {
                if (dialog.ShowDialog(AccelForm) == DialogResult.OK && Export(names, dialog.FileName))
                {
                    AccelForm.Notify($"Exported {Count(names.Length, "profile")}");
                }
            }
        }

        public void ImportWithDialog()
        {
            using (var dialog = new OpenFileDialog { Title = "Import profiles", Filter = "Raw Accel profiles (*.json)|*.json|All files (*.*)|*.*", RestoreDirectory = true })
            {
                if (dialog.ShowDialog(AccelForm) == DialogResult.OK) Import(dialog.FileName);
            }
        }

        /// <summary>Adds the profiles in a file next to the existing ones. A name already used gets a number.</summary>
        public bool Import(string path)
        {
            List<Profile> imported = null;
            if (!TryChange(() =>
            {
                try
                {
                    var (cfg, errors) = DriverConfig.Convert(File.ReadAllText(path));
                    imported = cfg?.profiles;
                    return errors;
                }
                catch (JsonException)
                {
                    return $"{Path.GetFileName(path)} isn't a Raw Accel settings or profile file.";
                }
            })) return false;

            var taken = ProfileNames;
            foreach (var profile in imported)
            {
                profile.name = ProfileLibrary.UniqueName(profile.name, taken);
                taken.Add(profile.name);
            }

            if (!Commit($"import {Count(imported.Count, "profile")}", cfg => cfg.profiles.AddRange(imported), false)) return false;
            AccelForm.SelectProfile(imported[0].name);
            AccelForm.Notify($"Imported {Count(imported.Count, "profile")}", false, "Undo", Undo);
            return true;
        }

        /// <summary>Goes back to an earlier set of profiles from the History page.</summary>
        public void RestoreFromHistory(HistoryEntry entry)
        {
            if (!LeaveFields()) return;

            DriverConfig earlier = null;
            if (!TryChange(() =>
            {
                var (cfg, errors) = DriverConfig.Convert(entry.Settings);
                earlier = cfg;
                return errors;
            })) return;

            Backup();
            if (Commit($"restore settings from {entry.Time:g}", cfg =>
            {
                cfg.profiles.Clear();
                cfg.profiles.AddRange(earlier.profiles);
            }, true))
            {
                AccelForm.Notify($"Restored settings from {entry.Time:g}", false, "Undo", Undo);
            }
        }

        #endregion Import, export, history
    }
}
