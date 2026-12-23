using System;
using System.Reflection;
using EFT;
using HarmonyLib;
using SkinService.Models;
using SPTushonka.Reflection.Patching;

namespace SkinService.Patches
{
    /// <summary>
    ///     Fallback for <see cref="CustomizationSolverPatch" />: the game hands the solver to
    ///     <see cref="PlayerBody.SetCustomizationSkins" /> whenever a body is built, so the model
    ///     can pick it up there if the constructor patch did not run.
    /// </summary>
    public sealed class CustomizationSolverFallbackPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(PlayerBody), nameof(PlayerBody.SetCustomizationSkins));
        }

        [PatchPostfix]
        public static void Postfix(CustomizationSolver solver)
        {
            try
            {
                var model = SkinServiceModel.Instance;

                if (model != null && model.Solver == null)
                    model.SetSolver(solver);
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("SetCustomizationSkins patch failed: " + exception);
            }
        }
    }
}
