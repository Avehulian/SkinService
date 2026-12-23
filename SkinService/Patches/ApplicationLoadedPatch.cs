using System;
using System.Reflection;
using EFT;
using HarmonyLib;
using SkinService.Models;
using SPTushonka.Reflection.Patching;

namespace SkinService.Patches
{
    /// <summary>
    ///     Reads the PMC and scav profiles from the session once the application finished loading,
    ///     so the window can show the current skin outside of a raid (main menu, hideout).
    /// </summary>
    public sealed class ApplicationLoadedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TarkovApplication), "OnApplicationLoaded");
        }

        [PatchPostfix]
        public static void Postfix(TarkovApplication __instance)
        {
            try
            {
                var session = __instance.Session;

                if (session == null)
                    return;

                SkinServiceModel.Instance?.SetProfiles(session.Profile, session.ProfileOfPet);
            }
            catch (Exception exception)
            {
                // Never let a profile error break the game's application-loaded coroutine.
                SkinServicePlugin.LogSource?.LogError("OnApplicationLoaded patch failed: " + exception);
            }
        }
    }
}
