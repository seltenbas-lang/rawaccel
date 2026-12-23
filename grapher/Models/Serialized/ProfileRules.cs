using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace grapher.Models.Serialized
{
    public class ProfileRule
    {
        public string Process { get; set; }
        public string Profile { get; set; }
    }

    /// <summary>
    /// Switches to a profile while a chosen app is running, and back to the earlier profile when it closes.
    /// </summary>
    public class ProfileRules
    {
        public const string FileName = "rules.json";

        public bool Enabled { get; set; } = true;
        public List<ProfileRule> Rules { get; set; } = new List<ProfileRule>();

        private string matchedProcess;
        private string returnTo;

        public static string Normalize(string process) =>
            Path.GetFileNameWithoutExtension((process ?? "").Trim()).ToLowerInvariant();

        /// <summary>
        /// Called on a timer. Returns the profile to switch to now, or null to leave things as they are.
        /// A rule switches once when its app starts, so a manual switch while the app runs is kept.
        /// </summary>
        public string Next(ICollection<string> running, string active, ICollection<string> profiles)
        {
            var match = Enabled
                ? Rules.FirstOrDefault(r => running.Contains(Normalize(r.Process)) && profiles.Contains(r.Profile))
                : null;

            if (match != null)
            {
                if (Normalize(match.Process) == matchedProcess) return null;
                if (matchedProcess == null) returnTo = active;
                matchedProcess = Normalize(match.Process);
                return match.Profile == active ? null : match.Profile;
            }

            if (matchedProcess == null) return null;

            var back = returnTo;
            matchedProcess = null;
            returnTo = null;
            return back != active && profiles.Contains(back) ? back : null;
        }

        public static ProfileRules Load()
        {
            try
            {
                var rules = JsonConvert.DeserializeObject<ProfileRules>(File.ReadAllText(FileName)) ?? new ProfileRules();
                rules.Rules = (rules.Rules ?? new List<ProfileRule>()).Where(r => r != null).ToList();
                return rules;
            }
            catch (FileNotFoundException)
            {
                return new ProfileRules();
            }
            catch (JsonException)
            {
                SafeFile.Backup(FileName);
                return new ProfileRules();
            }
        }

        public void Save() => SafeFile.Write(FileName, JsonConvert.SerializeObject(this, Formatting.Indented));
    }

    public class HistoryEntry
    {
        public DateTime Time { get; set; }
        public string Profile { get; set; }
        public string Settings { get; set; }
    }

    /// <summary>The last applied settings, newest first, kept in history.json.</summary>
    public static class SettingsHistory
    {
        public const string FileName = "history.json";
        public const int MaxEntries = 50;

        public static List<HistoryEntry> Load()
        {
            try
            {
                return JsonConvert.DeserializeObject<List<HistoryEntry>>(File.ReadAllText(FileName)) ?? new List<HistoryEntry>();
            }
            catch (Exception ex) when (ex is JsonException || ex is FileNotFoundException)
            {
                return new List<HistoryEntry>();
            }
        }

        public static void Record(string settingsJson, string profile)
        {
            try
            {
                var entries = Load();
                if (entries.Count > 0 && entries[0].Settings == settingsJson) return;

                entries.Insert(0, new HistoryEntry { Time = DateTime.Now, Profile = profile, Settings = settingsJson });
                if (entries.Count > MaxEntries) entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);

                SafeFile.Write(FileName, JsonConvert.SerializeObject(entries, Formatting.Indented));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // History is a convenience: failing to write it must not fail applying settings.
            }
        }

        public static void Clear() => File.Delete(FileName);
    }
}
