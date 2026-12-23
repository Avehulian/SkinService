using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Configuration;
using SkinService.Helpers;
using UnityEngine;

namespace SkinService.Models
{
    internal sealed class SettingsModel
    {
        private const string MainSettings = "Main Settings";

        public static SettingsModel Instance { get; private set; }

        public readonly ConfigEntry<KeyboardShortcut> KeySkinServiceShortcut;

        public readonly ConfigEntry<Vector2> KeyDefaultPosition;

        public readonly ConfigEntry<string> KeyLanguage;

        public readonly ConfigEntry<int> KeySortingOrder;

        public readonly ConfigEntry<int> KeyLastBodyIndex;

        public readonly ConfigEntry<int> KeyLastFeetIndex;

        public readonly ConfigEntry<int> KeyLastHeadIndex;

        public readonly ConfigEntry<int> KeyLastHandsIndex;

        public readonly ConfigEntry<int> KeyLastVoiceIndex;

        public readonly ConfigEntry<int> KeyLastOtherPlayerIndex;

        private SettingsModel(ConfigFile configFile)
        {
            KeySkinServiceShortcut = configFile.Bind(MainSettings, "Skin Service Shortcut",
                new KeyboardShortcut(KeyCode.F9),
                "Key that opens the Skin Service window.");

            KeyDefaultPosition = configFile.Bind(MainSettings, "Default Position",
                new Vector2(0f, 0f),
                "Where the window opens, in canvas units from the centre of the screen.");

            KeySortingOrder = configFile.Bind(MainSettings, "Sorting Order", 29997,
                "Canvas sorting order of the window.");

            KeyLastBodyIndex = configFile.Bind(MainSettings, "Last Body Index", -1);
            KeyLastFeetIndex = configFile.Bind(MainSettings, "Last Feet Index", -1);
            KeyLastHeadIndex = configFile.Bind(MainSettings, "Last Head Index", -1);
            KeyLastHandsIndex = configFile.Bind(MainSettings, "Last Hands Index", -1);
            KeyLastVoiceIndex = configFile.Bind(MainSettings, "Last Voice Index", -1);
            KeyLastOtherPlayerIndex = configFile.Bind(MainSettings, "Last Other Player Index", -1);

            var localizedHelper = LocalizedHelper.Instance;

            KeyLanguage = configFile.Bind(MainSettings, "Language", "en",
                new ConfigDescription(
                    "Language of the window. Falls back to English when a string is missing.",
                    new AcceptableValueList<string>(localizedHelper.Languages)));

            localizedHelper.CurrentLanguage = KeyLanguage.Value;

            KeyLanguage.SettingChanged += (value, value2) =>
            {
                localizedHelper.CurrentLanguage = KeyLanguage.Value;
            };

        }

        public static SettingsModel Create(ConfigFile configFile)
        {
            return Instance ??= new SettingsModel(configFile);
        }
    }
}
