using System;
using System.Reflection;
using EFT;
using HarmonyLib;
using SkinService.Models;
using SPTushonka.Reflection.Patching;

namespace SkinService.Patches
{
    /// <summary>Drops the "other players" list when the raid ends.</summary>
    public sealed class GameWorldDisposePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GameWorld), nameof(GameWorld.Dispose), Type.EmptyTypes);
        }

        [PatchPostfix]
        public static void Postfix()
        {
            try
            {
                SkinServiceModel.Instance?.ClearOtherPlayers();
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("GameWorld.Dispose patch failed: " + exception);
            }
        }
    }
}
