using System;
using System.IO;
using System.Linq;

namespace grapher.Models.Serialized
{
    /// <summary>File writes that can't leave a half-written file behind, and copies kept before risky changes.</summary>
    public static class SafeFile
    {
        public const string BackupFolder = "backups";
        public const int MaxBackups = 20;

        /// <summary>Writes to a temporary file first, so a crash or full disk keeps the old contents.</summary>
        public static void Write(string path, string contents)
        {
            var temp = path + ".tmp";
            File.WriteAllText(temp, contents);

            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        /// <summary>Copies a file into the backups folder. Returns the copy's path, or null if there was nothing to copy.</summary>
        public static string Backup(string path)
        {
            if (!File.Exists(path)) return null;

            Directory.CreateDirectory(BackupFolder);
            var name = Path.GetFileNameWithoutExtension(path).TrimStart('.');
            var copy = Path.Combine(BackupFolder, $"{name}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json");
            File.Copy(path, copy, true);

            // The date in the name makes alphabetical order the same as age.
            foreach (var old in Directory.GetFiles(BackupFolder, name + "-*.json").OrderByDescending(f => f).Skip(MaxBackups))
            {
                File.Delete(old);
            }

            return copy;
        }
    }
}
