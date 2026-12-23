using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace grapher.Models.Serialized
{
    public enum ProfileSort { Manual, Name, Recent }

    public class ProfileEntry
    {
        public string Name { get; set; }
        /// <summary>The folder this profile is in, or null.</summary>
        public string Group { get; set; }
        public bool Pinned { get; set; }
        public DateTime LastUsed { get; set; }
    }

    public enum ProfileSection { Pinned, Group, Ungrouped }

    /// <summary>One line of the profile list: a section heading, or a profile when Profile is set.</summary>
    public class ProfileRow
    {
        public ProfileSection Section { get; set; }
        public string Group { get; set; }
        public ProfileEntry Profile { get; set; }
        public int Count { get; set; }
        public bool Collapsed { get; set; }

        public bool IsHeader => Profile == null;
        public string Title => Section == ProfileSection.Pinned ? "Pinned" : Section == ProfileSection.Group ? Group : "Other profiles";
    }

    /// <summary>
    /// How profiles are organized in the app: order, folders, pins and last use. The settings themselves stay in
    /// settings.json, where the first profile is the one in use, so its order can't be used for display.
    /// </summary>
    public class ProfileLibrary
    {
        public const string FileName = "profiles.json";
        public const int MaxNameLength = 60;

        public ProfileSort Sort { get; set; }
        public List<string> Groups { get; set; } = new List<string>();
        public List<string> Collapsed { get; set; } = new List<string>();
        public List<ProfileEntry> Profiles { get; set; } = new List<ProfileEntry>();

        public static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        public ProfileEntry Find(string name) => Profiles.FirstOrDefault(p => p.Name == name);

        #region Persistence

        public static ProfileLibrary Load()
        {
            try
            {
                return Parse(File.ReadAllText(FileName));
            }
            catch (FileNotFoundException)
            {
                return new ProfileLibrary();
            }
            catch (JsonException)
            {
                // Only folders and order are lost; the profiles are in settings.json.
                SafeFile.Backup(FileName);
                return new ProfileLibrary();
            }
        }

        public static ProfileLibrary Parse(string json)
        {
            var library = JsonConvert.DeserializeObject<ProfileLibrary>(json) ?? new ProfileLibrary();
            library.Groups = (library.Groups ?? new List<string>()).Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().ToList();
            library.Collapsed = library.Collapsed ?? new List<string>();
            library.Profiles = (library.Profiles ?? new List<ProfileEntry>()).Where(p => p?.Name != null).ToList();
            return library;
        }

        public string ToJson() => JsonConvert.SerializeObject(this, Formatting.Indented);

        public void Save() => SafeFile.Write(FileName, ToJson());

        #endregion Persistence

        /// <summary>Matches the list to the profiles that exist, keeping what is known about each.</summary>
        public void Sync(IEnumerable<string> names)
        {
            var existing = names.ToList();
            Profiles = Profiles.Where(p => existing.Contains(p.Name)).GroupBy(p => p.Name).Select(g => g.First()).ToList();

            foreach (var name in existing.Where(n => Find(n) == null).ToList())
            {
                Profiles.Add(new ProfileEntry { Name = name });
            }

            foreach (var profile in Profiles.Where(p => p.Group != null && !Groups.Contains(p.Group)))
            {
                profile.Group = null;
            }
        }

        /// <summary>The lines to show, in order. Section headings are left out when there is only one plain list.</summary>
        public List<ProfileRow> Rows()
        {
            var rows = new List<ProfileRow>();

            void Add(ProfileSection section, string group, IEnumerable<ProfileEntry> entries, bool header)
            {
                var sorted = Sorted(entries).ToList();
                var collapsed = header && Collapsed.Contains(CollapseKey(section, group));

                if (header) rows.Add(new ProfileRow { Section = section, Group = group, Count = sorted.Count, Collapsed = collapsed });
                if (collapsed) return;
                rows.AddRange(sorted.Select(p => new ProfileRow { Section = section, Group = group, Profile = p }));
            }

            var anyPinned = Profiles.Any(p => p.Pinned);
            if (anyPinned) Add(ProfileSection.Pinned, null, Profiles.Where(p => p.Pinned), true);

            foreach (var group in Groups)
            {
                Add(ProfileSection.Group, group, Profiles.Where(p => !p.Pinned && p.Group == group), true);
            }

            var rest = Profiles.Where(p => !p.Pinned && p.Group == null).ToList();
            if (rest.Count > 0) Add(ProfileSection.Ungrouped, null, rest, anyPinned || Groups.Count > 0);

            return rows;
        }

        private IEnumerable<ProfileEntry> Sorted(IEnumerable<ProfileEntry> entries)
        {
            switch (Sort)
            {
                case ProfileSort.Name: return entries.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase);
                case ProfileSort.Recent: return entries.OrderByDescending(p => p.LastUsed);
                default: return entries;
            }
        }

        private static string CollapseKey(ProfileSection section, string group) => section + ":" + group;

        public void ToggleCollapsed(ProfileSection section, string group)
        {
            var key = CollapseKey(section, group);
            if (!Collapsed.Remove(key)) Collapsed.Add(key);
        }

        /// <summary>
        /// Puts a profile in a section, in front of another profile or at the end. Moving by hand turns sorting off,
        /// starting from the order on screen.
        /// </summary>
        public void Move(string name, ProfileSection section, string group, string before)
        {
            var moving = Find(name);
            if (moving == null || name == before) return;

            Profiles = Sorted(Profiles).ToList();
            Sort = ProfileSort.Manual;

            Profiles.Remove(moving);
            moving.Pinned = section == ProfileSection.Pinned;
            // A pinned profile remembers its folder for when it is unpinned.
            if (section != ProfileSection.Pinned) moving.Group = section == ProfileSection.Group ? group : null;

            var index = before == null ? -1 : Profiles.FindIndex(p => p.Name == before);
            Profiles.Insert(index < 0 ? Profiles.Count : index, moving);
        }

        public void SetGroup(string name, string group)
        {
            var profile = Find(name);
            if (profile == null) return;
            profile.Group = group;
            profile.Pinned = false;
        }

        public void Rename(string oldName, string newName)
        {
            var profile = Find(oldName);
            if (profile != null) profile.Name = newName;
        }

        /// <summary>Adds an entry right after another one, in the same folder.</summary>
        public void AddAfter(string name, string after)
        {
            var source = Find(after);
            Profiles.Insert(source == null ? Profiles.Count : Profiles.IndexOf(source) + 1,
                new ProfileEntry { Name = name, Group = source?.Group });
        }

        public void RenameGroup(string oldName, string newName)
        {
            var index = Groups.IndexOf(oldName);
            if (index < 0) return;

            Groups[index] = newName;
            foreach (var profile in Profiles.Where(p => p.Group == oldName)) profile.Group = newName;
            if (Collapsed.Remove(CollapseKey(ProfileSection.Group, oldName))) Collapsed.Add(CollapseKey(ProfileSection.Group, newName));
        }

        /// <summary>Removes a folder. Its profiles are kept and move out of it.</summary>
        public void DeleteGroup(string name)
        {
            Groups.Remove(name);
            Collapsed.Remove(CollapseKey(ProfileSection.Group, name));
            foreach (var profile in Profiles.Where(p => p.Group == name)) profile.Group = null;
        }

        /// <summary>What is wrong with a name, or null if it can be used. Upper and lower case count as the same name.</summary>
        public static string NameProblem(string name, IEnumerable<string> taken, string current = null)
        {
            name = name.Trim();
            if (name.Length == 0) return "Enter a name.";
            if (name.Length > MaxNameLength) return $"Use {MaxNameLength} characters or fewer.";
            if (name.Any(char.IsControl)) return "Names can't contain line breaks or tabs.";
            if (taken.Any(t => t != current && SameName(t, name))) return $"\"{name}\" is already used.";
            return null;
        }

        /// <summary>The name itself, or "name (2)", "name (3)"... if it is taken.</summary>
        public static string UniqueName(string name, IEnumerable<string> taken)
        {
            var used = taken.ToList();
            name = string.IsNullOrWhiteSpace(name) ? "Profile" : name.Trim();
            if (name.Length > MaxNameLength - 6) name = name.Substring(0, MaxNameLength - 6).Trim();

            var candidate = name;
            for (int i = 2; used.Any(u => SameName(u, candidate)); i++) candidate = $"{name} ({i})";
            return candidate;
        }
    }
}
