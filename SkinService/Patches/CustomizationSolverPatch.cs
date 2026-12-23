using System;
using System.Reflection;
using EFT;
using EFT.Customization;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using SkinService.Models;
using SPTushonka.Reflection.Patching;

namespace SkinService.Patches
{
    /// <summary>
    ///     Captures the live <see cref="CustomizationSolver" /> so the window can list every
    ///     customization item the server has (including items added by other mods).
    /// </summary>
    public sealed class CustomizationSolverPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Constructor(typeof(CustomizationSolver),
                new[] { typeof(Dictionary<MongoID, BaseCustomizationItem>) });
        }

        [PatchPostfix]
        public static void Postfix(CustomizationSolver __instance)
        {
            try
            {
                SkinServiceModel.Instance?.SetSolver(__instance);
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("CustomizationSolver patch failed: " + exception);
            }
        }
    }
}
