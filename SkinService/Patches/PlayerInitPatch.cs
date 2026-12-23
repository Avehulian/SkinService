using System;
using System.Reflection;
using EFT;
using HarmonyLib;
using SkinService.Models;
using SPTushonka.Reflection.Patching;

namespace SkinService.Patches
{
    /// <summary>
    ///     Registers the local player and every other player (players and bots) with the model.
    ///     The window also rescans <see cref="GameWorld.AllAlivePlayersList" /> when it opens, so a
    ///     missing patch run only delays the list instead of breaking it.
    /// </summary>
    public sealed class PlayerInitPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player), nameof(Player.Init));
        }

        [PatchPostfix]
        public static void Postfix(Player __instance)
        {
            try
            {
                var model = SkinServiceModel.Instance;

                if (model == null || __instance == null)
                    return;

                if (__instance.IsYourPlayer)
                    model.SetLocalPlayer(__instance);
                else
                    model.AddOtherPlayer(__instance);
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Player.Init patch failed: " + exception);
            }
        }
    }
}
