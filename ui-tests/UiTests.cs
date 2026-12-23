// Runs the real app with a pretend driver, uses it the way a person would, and checks the results.
// Usage: ui-tests.exe <screenshot folder>. Run it from an empty folder: it writes the app's settings files there.
using grapher;
using grapher.Controls;
using grapher.Models.Serialized;
using grapher.Models.Theming;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

static class UiTests
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    private static RawAcceleration app;
    private static string shots;
    private static int passed;
    private static readonly List<string> failed = new List<string>();

    private static AccelGUI Gui => app.AccelGUI;

    [STAThread]
    private static int Main(string[] args)
    {
        shots = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(shots);
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => failed.Add("Unhandled: " + e.Exception);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        try
        {
            CorruptSettings();
            Start(); // Nothing else can be tested if this fails.
    Check(Directory.GetFiles("backups", "rules-*").Length == 1, "a damaged rules file is backed up");
            Run("profiles", Profiles);
            Run("folders and order", Folders);
            Run("undo and redo", UndoRedo);
            Run("unapplied changes", Unapplied);
            Run("import and export", ImportExport);
            Run("lookup table copies", LookupTable);
            Run("field menu", FieldMenu);
            Run("rules", Rules);
            Run("history", History);
            Run("on and off", OnOff);
            Run("mouse settings", MouseSettings);
            Run("search", Search);
            Run("themes", Themes);
            Run("window sizes", Sizes);
            Run("restart", Restart);
        }
        catch (Exception e)
        {
            failed.Add(e.ToString());
        }

        foreach (var f in failed) Console.WriteLine("FAIL " + f);
        Console.WriteLine($"{passed} passed, {failed.Count} failed");
        return failed.Count == 0 ? 0 : 1;
    }

    #region Helpers

    private static void Run(string name, Action test)
    {
        Console.WriteLine("- " + name);
        try { test(); }
        catch (Exception e) { failed.Add($"{name}: {e}"); }
        foreach (var form in Application.OpenForms.Cast<Form>().Where(f => f != app).ToList()) form.Close();
    }

    private static void Check(bool ok, string what)
    {
        if (ok) passed++;
        else
        {
            failed.Add(what);
            Console.WriteLine("  FAIL " + what);
        }
    }

    private static void Same<T>(T expected, T actual, string what) =>
        Check(Equals(expected, actual), $"{what}: expected <{expected}>, got <{actual}>");

    private static T Get<T>(string field) => (T)typeof(RawAcceleration).GetField(field, All).GetValue(app);

    private static object Call(string method, params object[] args) => typeof(RawAcceleration).GetMethod(method, All).Invoke(app, args);

    private static void Wait(int ms = 60)
    {
        var until = DateTime.Now.AddMilliseconds(ms);
        do { Application.DoEvents(); System.Threading.Thread.Sleep(5); } while (DateTime.Now < until);
    }

    private static void Key(Keys keys)
    {
        var message = new Message();
        typeof(RawAcceleration).GetMethod("ProcessCmdKey", All).Invoke(app, new object[] { message, keys });
    }

    /// <summary>Does something that opens a dialog, then answers it.</summary>
    private static string Answer(Action open, DialogResult answer, string type = null, string shot = null)
    {
        string seen = null;
        var timer = new Timer { Interval = 60 };
        timer.Tick += (s, e) =>
        {
            var dialog = Application.OpenForms.OfType<AppDialog>().LastOrDefault();
            if (dialog == null) return;
            timer.Stop();
            seen = dialog.Controls.OfType<Label>().First().Text;
            var input = dialog.Controls.OfType<TextBox>().FirstOrDefault();
            if (type != null) input.Text = type;
            Application.DoEvents();
            if (shot != null) Shoot(dialog, shot);
            var button = dialog.Controls.OfType<FlatButton>().First(b => b.DialogResult == answer);
            if (button.Enabled) button.PerformClick();
            else
            {
                seen = "refused: " + dialog.Controls.OfType<Label>().Last().Text;
                dialog.Close();
            }
        };
        timer.Start();
        open();
        timer.Dispose();
        return seen;
    }

    private static IEnumerable<Control> Controls(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(Controls(c)));

    private static void Shoot(Form form, string name)
    {
        form.Refresh();
        Application.DoEvents();
        using (var image = new Bitmap(form.Width, form.Height))
        {
            using (var g = Graphics.FromImage(image)) g.CopyFromScreen(form.Location, Point.Empty, form.Size);
            image.Save(Path.Combine(shots, name + ".png"), ImageFormat.Png);
        }
    }

    private static void Start()
    {
        app = new RawAcceleration();
        app.Show();
        Wait(300);
        // Checked before anything else can refresh the window.
        var rail = Get<ProfileList>("ProfileRail");
        Same(string.Join(",", Gui.Library.Rows().Where(r => !r.IsHeader).Select(r => r.Profile.Name)),
            string.Join(",", rail.Items.Cast<ProfileRow>().Where(r => !r.IsHeader).Select(r => r.Profile.Name)), "profiles are listed at startup");
        Same(Theme.CurrentScheme.Surface, rail.BackColor, "the profile list has the theme's color at startup");
    }

    private static DriverConfig Saved()
    {
        var read = DriverConfig.Convert(File.ReadAllText("settings.json"));
        if (read.Item1 == null) throw new Exception("settings.json is invalid: " + read.Item2);
        return read.Item1;
    }

    private static string SavedNames() => string.Join(",", Saved().profiles.Select(p => p.name));

    private static string DriverProfile()
    {
        Wait(1300);
        return DriverConfig.GetActive().profiles[0].name;
    }

    private static string UndoName()
    {
        var last = ((IEnumerable<object>)typeof(AccelGUI).GetField("undo", All).GetValue(Gui)).Last();
        return (string)last.GetType().GetField("What").GetValue(last);
    }

    private static void SetSensitivity(double value) => Gui.ApplyOptions.Sensitivity.Field.SetToEntered(value);

    private static double SavedSensitivity(string name) => Saved().profiles.First(p => p.name == name).outputDPI / 1000;

    #endregion Helpers

    private static void CorruptSettings()
    {
        File.WriteAllText("settings.json", "{ broken");
        File.WriteAllText("profiles.json", "[not a library");
        File.WriteAllText("rules.json", "???");
        File.WriteAllText("history.json", "???");
        Directory.CreateDirectory("themes");
        File.WriteAllText("themes/Broken.xml", "<ColorScheme><Name>Broken</Name>");
    }

    private static void Profiles()
    {
        Check(Directory.GetFiles("backups").Any(f => File.ReadAllText(f) == "{ broken"), "a broken settings.json is backed up before it is replaced");
        Shoot(app, "01-first-start");
        Same("default", SavedNames(), "a working settings.json was written");

        Answer(() => Gui.CreateFromTemplate("Natural", AccelMode.natural), DialogResult.OK, "Aim", "02-new-profile");
        Same("Aim", Gui.ActiveName, "a new profile is used right away");
        Same(AccelMode.natural, Saved().profiles[0].argsX.mode, "the template's curve is saved");
        Same("Aim", DriverProfile(), "the driver runs the new profile");
        var limit = Gui.ApplyOptions.OptionSetX.Options.Limit.Field.Box;
        Check(limit.Visible && limit.Width > 30 && limit.Parent.ClientRectangle.Contains(limit.Bounds),
            $"the curve's own boxes are shown: {limit.Bounds} in {limit.Parent.Name} {limit.Parent.ClientRectangle}, visible {limit.Visible}");

        Check(Answer(() => Gui.CreateFromTemplate("Jump", AccelMode.jump), DialogResult.OK, "aim").StartsWith("refused"), "a name already used is refused");
        Check(Answer(() => Gui.CreateFromTemplate("Jump", AccelMode.jump), DialogResult.OK, "  ").StartsWith("refused"), "a blank name is refused");

        SetSensitivity(2);
        Gui.Apply();
        Same(2.0, SavedSensitivity("Aim"), "Apply saves to the profile in use");
        Same(1.0, SavedSensitivity("default"), "Apply leaves the other profile alone");

        Gui.Duplicate("Aim");
        Check(Gui.ProfileNames.Contains("Aim copy"), "duplicate adds a copy");
        Same(2.0, SavedSensitivity("Aim copy"), "the copy has the same settings");
        Same("Aim", Gui.ActiveName, "duplicating doesn't switch");

        Gui.Rules.Rules.Add(new ProfileRule { Process = "game.exe", Profile = "Aim copy" });
        Answer(() => Gui.Rename("Aim copy"), DialogResult.OK, "Tracking & flicks");
        Check(Gui.ProfileNames.Contains("Tracking & flicks") && !Gui.ProfileNames.Contains("Aim copy"), "rename changes the profile");
        Same("Tracking & flicks", Gui.Rules.Rules[0].Profile, "rename updates rules");
        Check(Gui.Library.Find("Tracking & flicks") != null, "rename updates the list");

        Gui.SwitchProfile("Tracking & flicks");
        Same("Tracking & flicks", Gui.ActiveName, "switching works");
        SetSensitivity(3);
        Gui.Apply();
        Same(2.0, SavedSensitivity("Aim"), "changing one profile doesn't change another");

        Gui.Delete(Gui.ActiveName);
        Same(3, Gui.ProfileNames.Count, "the profile in use can't be deleted");

        Gui.SwitchProfile("Aim");
        var message = Answer(() => Gui.Delete("Tracking & flicks"), DialogResult.Cancel, null, "03-delete");
        Check(message.Contains("\"Tracking & flicks\"") && message.Contains("1 rule"), "the question names the profile and its rule");
        Same(3, Gui.ProfileNames.Count, "Cancel keeps the profile");
        Answer(() => Gui.Delete("Tracking & flicks"), DialogResult.OK);
        Same("Aim,default", SavedNames(), "delete removes it from the file");
        Same(0, Gui.Rules.Rules.Count, "delete removes its rules");

        Gui.Undo();
        Same(3.0, SavedSensitivity("Tracking & flicks"), "undo brings it back with its settings");
        Same(1, Gui.Rules.Rules.Count, "undo brings its rule back");

        Answer(() => Gui.ResetProfile("Tracking & flicks"), DialogResult.OK);
        Same(1.0, SavedSensitivity("Tracking & flicks"), "reset restores that profile's defaults");
        Same(2.0, SavedSensitivity("Aim"), "reset leaves other profiles alone");
    }

    private static void Folders()
    {
        var list = Get<ProfileList>("ProfileRail");
        Gui.Organize("folder", l => { l.Groups.Add("Shooters"); l.SetGroup("Aim", "Shooters"); });
        Same("Shooters", ProfileLibrary.Load().Find("Aim").Group, "a folder is saved");

        var rows = list.Items.Cast<ProfileRow>().ToList();
        list.Drop("default", rows.FindIndex(r => r.Profile?.Name == "Aim"));
        var saved = ProfileLibrary.Load();
        Same("Shooters", saved.Find("default").Group, "dropping a profile in a folder moves it there");
        Check(saved.Profiles.FindIndex(p => p.Name == "default") < saved.Profiles.FindIndex(p => p.Name == "Aim"), "it lands in front of the row it was dropped on");

        Gui.Organize("pin", l => l.Find("default").Pinned = true);
        rows = list.Items.Cast<ProfileRow>().ToList();
        Check(rows[0].Title == "Pinned" && rows[1].Profile.Name == "default", "pinned profiles come first");

        Gui.Organize("sort", l => l.Sort = ProfileSort.Name);
        var names = list.Items.Cast<ProfileRow>().Where(r => !r.IsHeader).Select(r => r.Profile.Name).ToList();
        Same(3, names.Count, "every profile is listed once");

        Gui.ToggleSection(rows.First(r => r.IsHeader && r.Group == "Shooters"));
        Check(list.Items.Cast<ProfileRow>().All(r => r.Profile?.Name != "Aim"), "a folded folder hides its profiles");
        Gui.ToggleSection(rows.First(r => r.IsHeader && r.Group == "Shooters"));

        Gui.Organize("rename", l => l.RenameGroup("Shooters", "FPS"));
        Same("FPS", ProfileLibrary.Load().Find("Aim").Group, "renaming a folder keeps its profiles");
        Same("Aim", Gui.ActiveName, "organizing doesn't switch profiles");
        Shoot(app, "04-folders");

        var menu = (ContextMenuStrip)Call("ProfileMenu", "default");
        Call("ShowMenu", menu, list, new Point(40, 60));
        Wait(200);
        Shoot(app, "05-profile-menu");
        menu.Close();
    }

    private static void UndoRedo()
    {
        var before = Gui.Settings.UserConfig.ToJSON();
        SetSensitivity(4);
        Gui.Apply();
        Gui.Undo();
        Same(before, Gui.Settings.UserConfig.ToJSON(), "undo puts every setting back");
        Same(2.0, Gui.ApplyOptions.Sensitivity.Field.Data, "undo updates the fields");
        Gui.Redo();
        Same(4.0, SavedSensitivity("Aim"), "redo applies it again");
        Gui.Undo();
        Check(Gui.CanRedo, "redo is available after undo");
        Gui.Duplicate("Aim");
        Check(!Gui.CanRedo, "a new change clears redo");
        Gui.Undo();
        Check(!Gui.ProfileNames.Contains("Aim copy"), "undo removes the duplicate");
    }

    private static void Unapplied()
    {
        Check(!Gui.IsDirty, "nothing is unapplied after loading a profile");
        SetSensitivity(5);
        Check(Gui.IsDirty, "an edit counts as unapplied");
        Answer(() => Gui.SwitchProfile("default"), DialogResult.Cancel, null, "06-unapplied");
        Same("Aim", Gui.ActiveName, "Cancel stays on the profile");
        Same(5.0, Gui.ApplyOptions.Sensitivity.Field.Data, "Cancel keeps the edit");

        Gui.Duplicate("default");
        Same(5.0, Gui.ApplyOptions.Sensitivity.Field.Data, "changing another profile keeps the edit");
        Check(Gui.IsDirty, "and it still counts as unapplied");
        Gui.EditActive("rotation", p => p.rotation = 3);
        Same(3.0, Gui.ApplyOptions.Rotation.Field.Data, "the Angle page updates rotation next to an edit");
        Same(5.0, Gui.ApplyOptions.Sensitivity.Field.Data, "without losing the edit");
        Same(2.0, SavedSensitivity("Aim"), "and without applying it");

        Gui.SwitchByRule("default");
        Same("Aim", Gui.ActiveName, "rules wait while there are unapplied changes");

        Answer(() => Gui.SwitchProfile("default"), DialogResult.No);
        Same("default", Gui.ActiveName, "Discard switches");
        Same(2.0, SavedSensitivity("Aim"), "Discard doesn't save the edit");

        SetSensitivity(6);
        Answer(() => Gui.SwitchProfile("Aim"), DialogResult.Yes);
        Same(6.0, SavedSensitivity("default"), "Apply saves the edit to the profile it was made in");
        Same(2.0, SavedSensitivity("Aim"), "and not to the one switched to");

        SetSensitivity(9);
        Gui.Undo();
        Same(2.0, Gui.ApplyOptions.Sensitivity.Field.Data, "undo discards an unapplied edit first");

        SetSensitivity(0);
        Answer(() => Gui.Apply(), DialogResult.Cancel);
        Same(2.0, SavedSensitivity("Aim"), "settings the driver would refuse aren't saved");
        Gui.Undo();
    }

    private static void ImportExport()
    {
        Check(Gui.Export(new[] { "Aim" }, "one.json"), "export works");
        var count = Gui.ProfileNames.Count;
        Check(Gui.Import("one.json"), "import works");
        Check(Gui.ProfileNames.Contains("Aim (2)"), "an imported name already used gets a number");
        Same("Aim", Gui.ActiveName, "importing doesn't switch");
        Same(2.0, SavedSensitivity("Aim (2)"), "imported settings are kept");
        Gui.Undo();
        Same(count, Gui.ProfileNames.Count, "import can be undone");

        Gui.Export(Gui.ProfileNames, "all.json");
        Same(count, DriverConfig.Convert(File.ReadAllText("all.json")).Item1.profiles.Count, "export all writes every profile");

        File.WriteAllText("bad.json", "hello");
        Answer(() => Check(!Gui.Import("bad.json"), "a file of another kind is refused"), DialogResult.Cancel);
        Same(count, Gui.ProfileNames.Count, "and changes nothing");
    }

    private static void LookupTable()
    {
        var cfg = DriverConfig.FromProfile(new Profile { name = "Table" });
        var json = Newtonsoft.Json.Linq.JObject.Parse(cfg.ToJSON());
        foreach (var key in new[] { "Whole or horizontal accel parameters", "Vertical accel parameters" })
        {
            json["profiles"][0][key]["mode"] = "lut";
            json["profiles"][0][key]["data"] = new Newtonsoft.Json.Linq.JArray(1, 1, 10, 2, 50, 3);
        }
        File.WriteAllText("table.json", json.ToString());
        Gui.Import("table.json");
        Gui.Duplicate("Table");
        Same(6, Saved().profiles.First(p => p.name == "Table copy").argsX.length, "a copied lookup table keeps its length");
        Gui.SwitchProfile("Table");
        Check(!Gui.IsDirty, "a lookup table isn't unapplied right after loading");
        Shoot(app, "07-lookup-table");
        Gui.Apply();
        Same(6, Saved().profiles[0].argsX.length, "applying a lookup table keeps its points");
        foreach (var bad in new[] { "1,NaN;2,2", "1,1;NaN,2", "1,1;Infinity,2", "1,1;2,Infinity" })
        {
            Get<RichTextBox>("XLutPointsBox").Text = bad;
            Answer(() => Check(!Gui.Apply(), $"the table {bad} is refused"), DialogResult.Cancel);
        }
        Gui.Undo();
        Check(Get<RichTextBox>("XLutPointsBox").Text.StartsWith("1,1;10,2"), "discarding a bad table brings the saved one back");

        Get<RichTextBox>("XLutPointsBox").Text = "1,1;5,9";
        Gui.Apply();
        Gui.SwitchProfile("Table copy");
        Gui.Apply();
        Same(2f, Saved().profiles[0].argsX.data[3], "switching between tables doesn't mix them up");
        Gui.SwitchProfile("Aim");
        Answer(() => Gui.Delete("Table"), DialogResult.OK);
        Answer(() => Gui.Delete("Table copy"), DialogResult.OK);
    }

    private static void FieldMenu()
    {
        var field = Gui.ApplyOptions.Sensitivity.Field;
        SetSensitivity(8);
        field.SetToDefault();
        Same(2.0, field.Data, "revert goes back to the applied value");
        field.Reset();
        Same(1.0, field.Data, "reset goes back to Raw Accel's default");
        Gui.Undo();
    }

    private static void Rules()
    {
        Call("SelectPage", 2);
        Get<ComboBox>("RuleApp").Text = "Some Game.exe";
        Get<ComboBox>("RuleProfile").SelectedItem = "default";
        Get<FlatButton>("AddRuleButton").PerformClick();
        Check(ProfileRules.Load().Rules.Any(r => r.Process == "some game.exe" && r.Profile == "default"), "a rule is saved");
        Wait(400);
        Shoot(app, "08-rules");

        var list = Get<ThemedList>("RulesList");
        list.Items[list.Items.Count - 1].Selected = true;
        Wait();
        var count = list.Items.Count;
        Get<FlatButton>("RemoveRuleButton").PerformClick();
        Same(count - 1, ProfileRules.Load().Rules.Count, "a rule is deleted");

        Gui.Undo();
        Same(count, ProfileRules.Load().Rules.Count, "deleting a rule can be undone");
        Gui.Organize("pin", l => l.Find("Aim").Pinned = !l.Find("Aim").Pinned);
        Get<ComboBox>("RuleApp").Text = "later.exe";
        Get<FlatButton>("AddRuleButton").PerformClick();
        Gui.Undo();
        Check(ProfileRules.Load().Rules.All(r => r.Process != "later.exe"), "adding a rule can be undone");
        Same("pin", UndoName(), "without undoing the change before it");
        Gui.Undo();
        Gui.Rules.Rules.RemoveAt(Gui.Rules.Rules.Count - 1);

        // The test program itself is the running game.
        var self = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
        Gui.Rules.Rules.Add(new ProfileRule { Process = self + ".exe", Profile = "default" });
        Gui.TurnOff();
        Call("CheckRules");
        Same(DriverStatus.Off, Gui.Status, "a rule doesn't turn acceleration on");
        Same("Aim", Gui.ActiveName, "or switch while it is off");
        Gui.TurnOn();
        Call("CheckRules");
        Same("default", Gui.ActiveName, "a running app switches the profile");
        Gui.Rules.Rules.Clear();
        Call("CheckRules");
        Same("Aim", Gui.ActiveName, "and it switches back afterwards");
    }

    private static void History()
    {
        Call("SelectPage", 3);
        Wait(200);
        Shoot(app, "09-history");
        var list = Get<ThemedList>("HistoryList");
        Check(list.Items.Count > 5, "applied versions are listed");
        Check(list.Items.Cast<ListViewItem>().All(i => i.SubItems[2].Text != "Can't be read"), "every version can be read");

        var older = Get<List<HistoryEntry>>("History").Last();
        Gui.RestoreFromHistory(older);
        Same(older.Profile, Gui.ActiveName, "restore goes back to that version");
        Gui.Undo();
        Same("Aim", Gui.ActiveName, "and can be undone");
    }

    private static void OnOff()
    {
        Call("SelectPage", 0);
        var saved = File.ReadAllText("settings.json");
        Gui.TurnOff();
        Same(DriverStatus.Off, Gui.Status, "turn off");
        Same(saved, File.ReadAllText("settings.json"), "turning off keeps the settings");
        Wait(1300);
        Same("Turn on", Get<FlatButton>("PowerButton").Text, "the button offers to turn on");
        Gui.Duplicate("Aim");
        Same(DriverStatus.Off, Gui.Status, "changing another profile doesn't turn it on");
        Shoot(app, "10-off");
        Gui.Undo();
        Same(DriverStatus.Off, Gui.Status, "undo doesn't turn it on either");
        Gui.TurnOn();
        Same("Aim", DriverProfile(), "turn on sends the profile again");

        Gui.DriverRefused("test");
        Same(DriverStatus.Different, Gui.Status, "a refused change isn't shown as applied");
        Wait(1300);
        Same("Turn on", Get<FlatButton>("PowerButton").Text, "and can be sent again");
        Gui.TurnOn();
        Same(DriverStatus.Applied, Gui.Status, "sending it again");

        for (int i = 0; i < 10; i++) Gui.SwitchProfile(i % 2 == 0 ? "default" : "Aim");
        Same("Aim", DriverProfile(), "after rapid switching the driver runs the last one");
    }

    private static void MouseSettings()
    {
        Wait(1300);
        var opened = false;
        var timer = new Timer { Interval = 100 };
        timer.Tick += (s, e) =>
        {
            var form = Application.OpenForms.OfType<DeviceMenuForm>().FirstOrDefault();
            if (form == null) return;
            timer.Stop();
            opened = true;
            var list = Controls(form).OfType<ListBox>().First();
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            Check(list.ForeColor != list.BackColor && list.ForeColor == Theme.CurrentScheme.OnField, "the mouse list is readable");
            Wait(100);
            Shoot(form, "15-mouse-settings");
            form.DialogResult = DialogResult.OK;
        };
        timer.Start();
        Gui.DeviceMenuItem.PerformClick();
        Check(opened, "mouse settings open");
        Same("Aim", Gui.ActiveName, "saving mouse settings keeps the profile in use");
        Wait(1300);
    }

    private static void Search()
    {
        Key(Keys.Control | Keys.F);
        Wait(150);
        var search = Application.OpenForms.OfType<SearchBox>().Single();
        search.Query.Text = "sens";
        Wait(100);
        Shoot(app, "11-search");
        Check(search.Results.Items.OfType<SearchItem>().Any(i => i.Kind == "Setting" && i.Title.Contains("Sens")), "settings are found");
        search.Query.Text = "default";
        search.RunSelected();
        Wait(150);
        Same("default", Gui.ActiveName, "choosing a profile switches to it");
        Gui.SwitchProfile("Aim");

        Key(Keys.Control | Keys.D2);
        Wait(100);
        Shoot(app, "12-angle");
        Key(Keys.Control | Keys.D5);
        Wait(100);
        Shoot(app, "13-preferences");
        Key(Keys.Control | Keys.D1);
        Wait(100);

        // Each curve setting on the list has to lead somewhere.
        foreach (var item in ((IEnumerable<SearchItem>)Call("SearchItems")).Where(i => i.Kind == "Setting")) item.Run();
        Call("SelectPage", 0);
        Gui.Undo();
    }

    private static void Themes()
    {
        var menu = Get<ToolStripMenuItem>("ThemeMenuItem").DropDownItems.OfType<ToolStripMenuItem>().ToList();
        foreach (var item in menu)
        {
            Call("ApplyThemeItem", item);
            Wait(80);
            Same(item.Text, Theme.CurrentScheme.Name, "theme applied");
            Shoot(app, "theme-" + item.Text.Replace(" ", "-").ToLowerInvariant());
        }
        Call("ApplyThemeItem", menu.First(i => i.Text == "Charcoal"));
        Same("Charcoal", Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(".config")).Properties().Select(p => p.Value.ToString()).FirstOrDefault(v => v == "Charcoal"), "the theme is saved");
    }

    private static void Sizes()
    {
        var before = Gui.MakeSettingsFromFields();
        foreach (var size in new[] { new Size(780, 540), new Size(1000, 640), new Size(1100, 700), new Size(1360, 860), new Size(1900, 1000) })
        {
            app.Location = Point.Empty;
            app.Size = size;
            for (int page = 0; page < 5; page++)
            {
                Call("SelectPage", page);
                Wait(60);
                Layout(app, $"{size.Width}x{size.Height} page {page}");
                Shoot(app, $"size-{size.Width}-page-{page}");
            }
        }
        Call("SelectPage", 0);
        Same(Newtonsoft.Json.JsonConvert.SerializeObject(before), Newtonsoft.Json.JsonConvert.SerializeObject(Gui.MakeSettingsFromFields()), "resizing and changing pages doesn't change settings");
        app.Size = new Size(1360, 860);
        Wait();
    }

    /// <summary>The bars and buttons must fit in their parents without covering each other.</summary>
    private static void Layout(Control root, string where)
    {
        foreach (var name in new[] { "TopBar", "Header", "ChartTabs" })
        {
            var bar = Get<Control>(name);
            if (!bar.Visible) continue;
            var parts = bar.Controls.Cast<Control>().Where(c => c.Visible).ToList();
            foreach (var c in parts) Check(bar.ClientRectangle.Contains(c.Bounds), $"{where}: \"{c.Text}\" fits in {name}");
            for (int i = 0; i < parts.Count; i++)
                for (int j = i + 1; j < parts.Count; j++)
                    Check(!parts[i].Bounds.IntersectsWith(parts[j].Bounds), $"{where}: \"{parts[i].Text}\" and \"{parts[j].Text}\" don't overlap in {name}");
        }

        var areas = new[] { "TopBar", "Rail" }.Select(Get<Control>).Where(c => c.Visible).ToList();
        foreach (var page in new[] { "CurvePage", "AnglePage", "RulesPage", "HistoryPage", "OptionsPage", "SettingsHost" }.Select(Get<Control>).Where(c => c.Visible))
        {
            var bounds = app.RectangleToClient(page.RectangleToScreen(page.ClientRectangle));
            Check(app.ClientRectangle.Contains(bounds) && bounds.Width >= 200, $"{where}: the page is inside the window ({bounds})");
            foreach (var area in areas) Check(!bounds.IntersectsWith(area.Bounds), $"{where}: the page isn't under {area.GetType().Name} ({bounds})");
        }
    }

    private static void Restart()
    {
        var names = SavedNames();
        var folder = Gui.Library.Find("Aim").Group;
        app.Location = new Point(40, 30);
        app.Size = new Size(1200, 760);

        SetSensitivity(7);
        Answer(() => app.Close(), DialogResult.Cancel);
        Check(app.Visible, "closing with unapplied changes asks first");
        Answer(() => app.Close(), DialogResult.No);
        app.Dispose();
        Wait(200);

        Start();
        Same(names, string.Join(",", Gui.ProfileNames), "profiles survive a restart");
        Same(folder, Gui.Library.Find("Aim").Group, "folders survive a restart");
        Same("Charcoal", Theme.CurrentScheme.Name, "the theme survives a restart");
        Same(new Size(1200, 760), app.Size, "the window size survives a restart");
        Check(!Gui.IsDirty, "nothing is unapplied after a restart");
        Shoot(app, "14-restarted");
        app.Close();
    }
}
