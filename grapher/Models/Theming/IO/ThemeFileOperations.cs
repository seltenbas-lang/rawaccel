using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace grapher.Models.Theming.IO
{
    public class ThemeFileOperations
    {
        public string ThemePath { get; set; }

        public IEnumerable<ColorScheme> LoadThemes()
        {
            ThemePath = Path.Combine(Environment.CurrentDirectory, "themes");

            Directory.CreateDirectory(ThemePath);
            CreateMissingDefaultThemes();

            var files = Directory.GetFiles(ThemePath, "*.xml");
            var schemes = new List<ColorScheme>();
            foreach (var file in files)
            {
                try
                {
                    var scheme = ColorSchemeManager.FromXml(XDocument.Load(file));
                    if (!string.IsNullOrWhiteSpace(scheme.Name)) schemes.Add(scheme);
                }
                catch (Exception e) when (e is XmlException || e is InvalidOperationException || e is IOException || e is UnauthorizedAccessException)
                {
                    // One unreadable theme must not keep the app from opening. It is left out of the menu.
                }
            }
            return schemes;
        }

        /// <summary>
        /// Writes each preset theme that has no file yet. Existing files are left alone, so edits
        /// people made to a preset survive, and presets added in a new version still show up.
        /// </summary>
        private void CreateMissingDefaultThemes()
        {
            foreach (var scheme in ColorScheme.BuiltIn)
            {
                var filename = scheme.Name.Replace(" ", "");

                if (!File.Exists(Path.Combine(ThemePath, $"{filename}.xml")))
                {
                    SaveScheme(scheme, filename);
                }
            }
        }

        public bool SaveScheme(ColorScheme scheme, string filename)
        {
            var xml = ColorSchemeManager.ToXml(scheme);

            var xmlDoc = new XmlDocument
            {
                PreserveWhitespace = true
            };

            using (var reader = xml.CreateReader())
            {
                xmlDoc.Load(reader);
            }

            var fullPath = Path.Combine(ThemePath, $"{filename}.xml");

            xmlDoc.Save(fullPath);

            return true;
        }
    }
}