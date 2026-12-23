using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using SkinService.Models;

namespace SkinService.Helpers
{
    /// <summary>
    ///     Loads the mod's own UI strings from <c>localized/*.json</c> (one file per language).
    /// </summary>
    internal sealed class LocalizedHelper
    {
        private static readonly Lazy<LocalizedHelper> Lazy = new(() => new LocalizedHelper());

        public static LocalizedHelper Instance => Lazy.Value;

        public readonly Dictionary<string, Dictionary<string, string>> LanguageDictionary =
            new(StringComparer.OrdinalIgnoreCase);

        public event Action LanguageChange;

        private string _currentLanguage = "en";

        public string CurrentLanguage
        {
            get => _currentLanguage;
            set
            {
                var language = string.IsNullOrWhiteSpace(value) ? "en" : value;

                if (string.Equals(_currentLanguage, language, StringComparison.OrdinalIgnoreCase))
                    return;

                _currentLanguage = language;

                LanguageChange?.Invoke();
            }
        }

        private LocalizedHelper()
        {
            try
            {
                var localizedDirectory =
                    new DirectoryInfo(Path.Combine(SkinServiceModel.ModPath, "localized"));

                if (!localizedDirectory.Exists)
                {
                    SkinServicePlugin.LogSource?.LogWarning(
                        $"Localized folder not found: {localizedDirectory.FullName}");
                    return;
                }

                foreach (var file in localizedDirectory.EnumerateFiles("*.json"))
                {
                    try
                    {
                        var dictionary =
                            JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file.FullName));

                        if (dictionary != null)
                        {
                            LanguageDictionary[Path.GetFileNameWithoutExtension(file.Name)] = dictionary;
                        }
                    }
                    catch (Exception exception)
                    {
                        SkinServicePlugin.LogSource?.LogError(
                            $"Failed to read {file.Name}: {exception.Message}");
                    }
                }
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Failed to load languages: " + exception);
            }
        }

        public string[] Languages
        {
            get
            {
                var languages = new List<string>(LanguageDictionary.Keys);

                if (languages.Count == 0)
                    languages.Add("en");

                return languages.ToArray();
            }
        }

        public string Localized(string key)
        {
            if (string.IsNullOrEmpty(key))
                return string.Empty;

            if ((LanguageDictionary.TryGetValue(_currentLanguage, out var localizedDictionary) ||
                 LanguageDictionary.TryGetValue("en", out localizedDictionary)) &&
                localizedDictionary != null &&
                localizedDictionary.TryGetValue(key, out var localized))
            {
                return localized;
            }

            return key;
        }
    }
}
