# SkinService

Change your own and other players' skins and voices in SPT.

Updated for **SPT 5.0.0 (SPTushonka 5.0 / IL2CPP / EFT 1.3.5.1)**.

## Version

- **SPT:** 5.0.0
- **Client:** BepInEx 6 (BepInXDX) / IL2CPP, .NET 10
- **Server:** SPT 5.0 C# server, .NET 10
- **Mod version:** 2.0.0

## Installation

Copy the contents of `Release/` (or the `SkinService.zip`) into the game folder:

```
BepInEx/plugins/kmyuhkyuk-SkinService        (client plugin + localized strings)
SPT_Runtime/user/mods/kmyuhkyuk-SkinService  (server mod)
```

Nothing else is required. The client plugin no longer needs KmyTarkovApi: the
configuration editor shipped with SPT 5.0 shows its settings, and the window itself is
built from code (no AssetBundle).

The default shortcut is **F9**; change it in `BepInEx/config/com.kmyuhkyuk.SkinService.cfg`.

## Usage

- Press **F9** to open the window.
- Pick a body, feet, head, hands and voice. Each row opens a scrollable list with every
  customization item the server knows, including clothing added by other server mods.
- **Apply to PMC** / **Apply to Scav** saves the choice to your profile and re-skins your
  player immediately (in the hideout and in a raid).
- **Other Player** lists everyone else in the raid. **Apply to Selected Player** or
  **Apply to All Other Players** re-skins them client-side.
- The window can be dragged by its title bar. The position, sorting order and language
  are config entries.

## Building

Requirements:

- .NET 10 SDK (`dotnet` on PATH)
- Internet access for the NuGet restore (SP-Tushonka feed, see `nuget.config`)

No game install is needed to compile: both projects reference the published packages.

```bat
build_release.bat
```

It builds:

1. `SkinService/SkinService.csproj` - client plugin (`net10.0`, BepInEx 6 / IL2CPP)
2. `Build/SkinService_ServerMod_CSharp/SkinService_ServerMod.csproj` - server mod (`net10.0`, SPT 5.0)

and writes `Release/` plus `SkinService.zip`.

Package versions are pinned in the two `.csproj` files:

| Package | Version |
|---|---|
| `BepInEx.Unity.IL2CPP` | `6.0.0-be.94` |
| `EscapeFromTushonka.GameLibs` | `1.3.5.1-48982.8` |
| `SPTushonka.Modules` | `5.0.0` |
| `SPTushonka.Common` / `SPTushonka.DI` / `SPTushonka.Server.Core` | `5.0.0` |

## What changed in the 5.0 port

See [PORT_NOTES.md](PORT_NOTES.md) for the full mapping. The short version:

- The client is now an IL2CPP BepInEx 6 plugin (`BasePlugin`, `SPTushonka.Reflection.Patching.ModulePatch`).
- The KmyTarkovApi/KmyTarkovConfiguration dependency is gone; settings use BepInEx config.
- The customization catalog is read directly from `CustomizationSolver` (`ClothingTemplates`,
  `_headTemplates`, `_voices`), with a fallback hook on `PlayerBody.SetCustomizationSkins`.
- The window is generated at runtime with uGUI/TextMeshPro, so the Unity 2022.3 UI bundle is
  no longer used (and does not need to be rebuilt for Unity 6).
- Server requests use `SPTushonka.Common.Http.RequestHandler`.
- The server mod targets SPT 5.0 packages and `~5.0.0`.

## Repository layout

```
SkinService/                     client plugin (BepInEx 6 / IL2CPP)
Build/SkinService_ServerMod_CSharp/  server mod (SPT 5.0)
Build/localized/                 client UI strings
bundles/skinservice.bundle       legacy 4.1 UI bundle (unused since 2.0.0)
build_release.bat                builds both projects and assembles Release/
nuget.config                     SP-Tushonka + nuget.org feeds
```

## Credits

Original mod by [kmyuhkyuk](https://github.com/kmyuhkyuk/SkinService). GNU GPLv3.
