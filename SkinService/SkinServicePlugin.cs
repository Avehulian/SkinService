using System;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SkinService.Models;
using SkinService.Patches;
using SkinService.Views;
using SPTushonka.Reflection.Patching;

namespace SkinService
{
    [BepInEx.BepInPlugin(Guid, "SkinService", Version)]
    [BepInEx.BepInDependency("com.sptushonka.core")]
    public sealed class SkinServicePlugin : BasePlugin
    {
        public const string Guid = "com.kmyuhkyuk.SkinService";

        public const string Version = "2.0.0";

        internal static ManualLogSource LogSource;

        internal static SkinServicePlugin Instance;

        public override void Load()
        {
            Instance = this;
            LogSource = Log;

            LogSource.LogInfo($"SkinService {Version} loading (SPT 5.0 / IL2CPP)");

            SettingsModel.Create(Config);
            SkinServiceModel.Create();

            // Owns the window and the shortcut check.
            AddComponent<SkinServiceView>();

            TryEnable(new CustomizationSolverPatch());
            TryEnable(new CustomizationSolverFallbackPatch());
            TryEnable(new ApplicationLoadedPatch());
            TryEnable(new PlayerInitPatch());
            TryEnable(new GameWorldDisposePatch());

            LogSource.LogInfo($"SkinService {Version} loaded");
        }

        private static void TryEnable(ModulePatch patch)
        {
            try
            {
                patch.Enable();
            }
            catch (Exception exception)
            {
                LogSource.LogError($"Failed to enable {patch.GetType().Name}: {exception}");
            }
        }
    }
}
