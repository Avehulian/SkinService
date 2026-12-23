# SkinService — SPT 5.0 port notes

Ported from **SPT 4.1.6 (BepInEx 5 / Mono)** to **SPT 5.0.0 (BepInXDX 6 / IL2CPP / .NET 10)**.
Client build: `1.3.5.1-48982`. Server: SPTushonka 5.0.0.

## Reference setup

Nothing from the game folder is committed. Both projects build against NuGet packages:

| Purpose | Package | Version |
|---|---|---|
| BepInEx 6 + Il2CppInterop | `BepInEx.Unity.IL2CPP` | `6.0.0-be.94` |
| Game interop assemblies | `EscapeFromTushonka.GameLibs` | `1.3.5.1-48982.8` |
| SPT client modules (`ModulePatch`, IL2CPP helpers) | `SPTushonka.Modules` | `5.0.0` |
| SPT server | `SPTushonka.Common`, `SPTushonka.DI`, `SPTushonka.Server.Core` | `5.0.0` |

`nuget.config` adds the SP-Tushonka feed and the source mapping the wiki recommends, so
`BepInEx.*` / `Il2CppInterop.*` / `EscapeFromTushonka.*` / `SPTushonka.*` come from
`nuget.sp-tushonka.com` and everything else from nuget.org.

When the client updates, bump `EscapeFromTushonka.GameLibs` (and `BepInEx.Unity.IL2CPP` if
BepInXDX did), rebuild, and check that every patch still applies.

## Client: what replaced what

| 4.1 (Mono) | 5.0 (IL2CPP) |
|---|---|
| `BaseUnityPlugin`, `Awake`, `Update` | `BepInEx.Unity.IL2CPP.BasePlugin`, `Load`, a `MonoBehaviour` added with `AddComponent<T>()` |
| `BepInEx.Logging.Logger.CreateLogSource` | `BasePlugin.Log` |
| `RefHelper.HookRef` + manual hooks | `SPTushonka.Reflection.Patching.ModulePatch` with `[PatchPostfix]` |
| `RefHelper.FieldRef` / `PropertyRef` | direct member access (every interop member is public) |
| `RefHelper.ObjectMethodDelegate` | direct calls (`BaseSpeaker.Init`, `PlayerBody.Init`, …) |
| `KmyTarkovApi.Helpers.PoolManagerClassHelper` | `GameWorld.ObjectsFactory.LoadBundlesAndCreatePools(..., JobYieldPriority.Low, ...)` |
| `SPT.Common.Http.RequestHandler` (reflection) | `SPTushonka.Common.Http.RequestHandler.PutJson/GetJson` |
| `KmyTarkovUtils.CustomLocalized` | `Helpers/LocalizedHelper` (plain dictionary) |
| `KmyTarkovConfiguration` settings page | plain BepInEx `Config.Bind` (SPT ships ConfigurationManager) |
| Newtonsoft.Json | `System.Text.Json` |
| UI prefab from `bundles/skinservice.bundle` | window built from code in `Views/UiFactory` + `Views/SkinServiceView` |
| `Resources.UnloadUnusedAssets`-safe bundle assets | not used anymore |

### Customization data

- `EFT.CustomizationSolver` still exposes `ClothingTemplates`
  (`Il2CppReferenceArray<CustomizationClothing>`), and its private dictionaries are visible as
  properties: `_customizationClothingTemplates` (`Dictionary<MongoID, CustomizationClothing>`),
  `_headTemplates` (`Dictionary<MongoID, CustomizationHead>`) and `_voices`
  (`Dictionary<MongoID, CustomizationPlayerVoice>`).
- Heads are `CustomizationHead : CustomizationClothing`, so they land in the same switch.
- `CustomizationPlayerVoice.Prefab` is a **string** on 5.0 (the phrase name). The bundle path
  comes from `EFT.InGameBundles.TakePhrasePath(name)` and is wrapped in a `ResourceKey`
  (`path` + `rcid`).
- `CustomizationClothing.Prefab` / `WatchPrefab` are still `ResourceKey` objects.
- Display names: `BaseCustomizationItem.NameLocalizationKey` → `LocalizationExtensions.Localized(key, null)`,
  then the server's `/skin-service/names` table, then the template name, then the bundle name.

### Profile and voices

- `IEftSession : IProfileSession` still gives `Profile` / `ProfileOfPet`; the session is read
  from `TarkovApplication.Session` (`ClientApplication<IEftSession>`).
- The voice is stored in `Profile.Customization[EBodyModelPart.Voice]` (a `MongoID`), same as 4.1.
- `BaseSpeaker.Init(EPlayerSide, int, string, bool)` is unchanged.
- `Profile.Customization` is `EFT.BodyCustomization : Dictionary<EBodyModelPart, MongoID>`.
- `Player._itemInHands` is `BindableState<Item>`, which fits the 8-parameter
  `PlayerBody.Init(BodyCustomization, InventoryEquipment, BindableState<Item>, int, EPlayerSide,
  string, Dictionary<EquipmentSlot, Transform>, bool)` that 4.1 already used.

### Patches

| Patch | Target | Purpose |
|---|---|---|
| `CustomizationSolverPatch` | `CustomizationSolver..ctor(Dictionary<MongoID, BaseCustomizationItem>)` | capture the live solver and build the skin catalog |
| `CustomizationSolverFallbackPatch` | `PlayerBody.SetCustomizationSkins(BodyCustomization, CustomizationSolver)` | pick the solver up if the constructor patch did not run |
| `ApplicationLoadedPatch` | `TarkovApplication.OnApplicationLoaded(bool)` | read the PMC/scav profiles for the main menu |
| `PlayerInitPatch` | `Player.Init(..., SeasonalRewardController)` | register the local player and every other player/bot |
| `GameWorldDisposePatch` | `GameWorld.Dispose()` | clear the other-player list when the raid ends |

The window also rescans `GameWorld.AllAlivePlayersList` once per second while it is open, so a
patch that never fires (inlining) only delays the list instead of breaking it.

### IL2CPP details that mattered

- **Fields are properties.** `Player._itemInHands`, `Profile.Customization`, `CustomizationSolver._voices`
  etc. are read/written directly; there is no `FieldRef` and no field reflection.
- **`GamePlayerOwner.SetIgnoreInput` and `IgnoreInput` are static.** The window blocks the raid
  input map while it is open and restores the previous value on close.
- **`Diz.Jobs.YieldDelegate`** replaced the old job-priority argument of
  `LoadBundlesAndCreatePools`. `Diz.Jobs.JobYieldPriority.Low` is the equivalent of
  `JobPriorityHelper.Low` from 4.1, so the mod passes that instead of building its own delegate.
- **`Task` results are awaited with `AsManaged()`** (from `SPTushonka.Reflection.Il2Cpp`) on the
  main thread; SPT's core module installs the dispatcher.
- **Collections** from the game are `Il2CppSystem.Collections.Generic.*`; `foreach`/LINQ work, and
  `ToIl2CppList()` converts a managed list before it is passed to `ObjectsFactory`.
- **Every `MonoBehaviour` subclass needs the `IntPtr` constructor** (`SkinServiceView(IntPtr)`).
- **No transpilers.** All patches are postfixes with `__instance` / named parameters.

### UI

The 4.1 UI was an AssetBundle prefab built with Unity 2022.3. On Unity 6 it would have to be
rebuilt, and its `MonoBehaviour` scripts would have to resolve to injected IL2CPP classes.
Instead the window is now generated at runtime:

- `UiFactory` creates the `RectTransform` hierarchy, TMP labels, buttons and a `ScrollRect`
  picker list from code.
- `SkinServiceView` (one persistent `MonoBehaviour`) owns the window, the F9 shortcut, dragging,
  the cursor state, the raid-input block and the once-per-second player rescan.
- Text uses the game's default TMP font (`TMP_Settings.defaultFontAsset`, with a
  `Resources.FindObjectsOfTypeAll<TMP_FontAsset>()` fallback).
- The canvas is `ScreenSpaceOverlay` with a 1920x1080 reference resolution, sorting order from
  config (default 29997).

## Server mod (SPT 5.0)

Still a C# assembly loaded from `SPT_Runtime/user/mods/kmyuhkyuk-SkinService/`. Changes:

- Packages moved to `SPTushonka.*` `5.0.0`, metadata range `~5.0.0`, version `2.0.0`.
- `CustomizationProperties.Prefab` is a `PrefabOrName` union on 5.0 (bundle path **or** name),
  so the fallback display name reads `properties.Prefab?.Value` and unwraps `Prefab` / `string`.
- Everything else (dynamic router, `ProfileHelper.GetPmcProfile/GetScavProfile`,
  `SaveServer.SaveProfileAsync`, `TemplateTable.Customization`, `LocaleService`) kept its shape.

Routes:

| Route | Body | Action |
|---|---|---|
| `PUT /skin-service/pmc/change` | `{bodyId, feetId, headId, handsId}` | write the PMC profile customization and save |
| `PUT /skin-service/scav/change` | same | same for the scav profile |
| `PUT /skin-service/pmc/voice/change` | `{voiceId}` | write `Customization.Voice` and save |
| `PUT /skin-service/scav/voice/change` | `{voiceId}` | same for the scav profile |
| `GET /skin-service/names` | – | `{ "<item id>": "Display name" }` for every customization item |
| `GET /skin-service/voices` | – | every voice item (id, name, displayName, side) |

The name table merges the live template table, the server locale db and the
`db/CustomClothing/*.json` configs of other server mods, so clothing added by WTT-ServerCommonLib
and friends shows a readable name in the window.

## Packaging

`build_release.bat` (or `dotnet build` on each project) produces:

```
Release/
  BepInEx/plugins/kmyuhkyuk-SkinService/
      SkinService.dll
      SkinService.pdb
      localized/{en,zh}.json
  SPT_Runtime/user/mods/kmyuhkyuk-SkinService/
      SkinService.dll
  ReadMe.txt
```

and `SkinService.zip` with the same contents.

## Testing checklist

1. Start the server; its log should list `SkinService 2.0.0` with no errors.
2. Start the game with the BepInEx console open; `SkinService 2.0.0 loaded` should appear and
   no patch should log a failure.
3. Press F9 in the main menu/hideout: the window appears, rows list body/feet/head/hands/voice.
4. Apply to PMC, then check the character screen; re-open the window and confirm the rows show
   the new items.
5. Enter a raid, press F9, pick an "Other Player", apply, and confirm their model changes.
6. Quit the raid and the game; the game should close normally (no IL2CPP thread left behind).
