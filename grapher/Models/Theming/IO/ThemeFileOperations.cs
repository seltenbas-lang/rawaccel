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
            return files.Select(XDocument.Load)
                .Select(ColorSchemeManager.FromXml);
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