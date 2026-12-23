using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.Jobs;
using EFT;
using EFT.Customization;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Common.Http;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace SkinService.Models
{
    internal sealed class Selection
    {
        public SkinModel Body;

        public SkinModel Feet;

        public SkinModel Head;

        public SkinModel Hands;

        public SkinModel Voice;

        public bool IsComplete => Body != null && Feet != null && Head != null && Hands != null;
    }

    internal sealed class SkinServiceModel
    {
        public static readonly string ModPath = Path.Combine(BepInEx.Paths.PluginPath, "kmyuhkyuk-SkinService");

        public static SkinServiceModel Instance { get; private set; }

        public CustomizationSolver Solver;

        public PlayerSkinModel PlayerSkin;

        public PlayerSkinModel ScavPlayerSkin;

        public readonly List<PlayerSkinModel> OtherPlayerSkinList = new();

        public bool IsScav;

        public SkinModel[] BodySkins;

        public SkinModel[] FeetSkins;

        public SkinModel[] HeadSkins;

        public SkinModel[] HandsSkins;

        public SkinModel[] Voices;

        public readonly Dictionary<string, string> CustomNames =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Raised with a short message for the window's status line.</summary>
        public Action<string> StatusChanged;

        private bool _namesLoaded;

        private bool _serverVoicesLoaded;

        private List<ServerVoice> _serverVoiceEntries;

        private bool _catalogBuilt;

        // Same yield priority the game uses for low priority pool loading (JobPriorityHelper.Low
        // on 4.x).
        private static readonly YieldDelegate Yield = JobYieldPriority.Low;

        public PlayerSkinModel CurrentPlayerSkin => IsScav ? ScavPlayerSkin : PlayerSkin;

        public int SkinCount => (BodySkins?.Length ?? 0) + (FeetSkins?.Length ?? 0) + (HeadSkins?.Length ?? 0) +
                                (HandsSkins?.Length ?? 0) + (Voices?.Length ?? 0);

        private SkinServiceModel()
        {
        }

        public static SkinServiceModel Create()
        {
            return Instance ??= new SkinServiceModel();
        }

        public void Status(string message)
        {
            SkinServicePlugin.LogSource?.LogInfo(message);
            StatusChanged?.Invoke(message);
        }

        #region Catalog

        public void SetSolver(CustomizationSolver solver)
        {
            if (solver == null)
                return;

            Solver = solver;
            _catalogBuilt = false;

            BuildCatalog();
        }

        public void EnsureCatalog()
        {
            if (!_catalogBuilt)
                BuildCatalog();
        }

        public void BuildCatalog()
        {
            var solver = Solver;

            if (solver == null)
                return;

            var bodySkins = new List<SkinModel>();
            var feetSkins = new List<SkinModel>();
            var headSkins = new List<SkinModel>();
            var handsSkins = new List<SkinModel>();
            var voices = new List<SkinModel>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddClothing(CustomizationClothing template)
            {
                if (template == null)
                    return;

                var id = template.Id;

                if (!seen.Add(id.ToString()))
                    return;

                var model = new SkinModel(id, template.Name, template.NameLocalizationKey, template.Prefab,
                    template.WatchPrefab, template.BodyPart);

                switch (template.BodyPart)
                {
                    case EBodyModelPart.Body:
                        bodySkins.Add(model);
                        break;
                    case EBodyModelPart.Feet:
                        feetSkins.Add(model);
                        break;
                    case EBodyModelPart.Head:
                        headSkins.Add(model);
                        break;
                    case EBodyModelPart.Hands:
                        handsSkins.Add(model);
                        break;
                }
            }

            try
            {
                // Body / feet / hands (and, depending on the build, heads) live in one dictionary.
                var clothing = solver._customizationClothingTemplates;

                if (clothing != null)
                {
                    foreach (var template in clothing.Values)
                    {
                        AddClothing(template);
                    }
                }
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Failed to read clothing templates: " + exception);
            }

            try
            {
                // Heads have their own dictionary on 4.1+.
                var heads = solver._headTemplates;

                if (heads != null)
                {
                    foreach (var head in heads.Values)
                    {
                        AddClothing(head);
                    }
                }
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Failed to read head templates: " + exception);
            }

            try
            {
                var voiceTemplates = solver._voices;

                if (voiceTemplates != null)
                {
                    foreach (var voice in voiceTemplates.Values)
                    {
                        if (voice == null)
                            continue;

                        var id = voice.Id;

                        if (!seen.Add(id.ToString()))
                            continue;

                        // CustomizationPlayerVoice.Prefab is the phrase name on 5.0; the bundle path
                        // comes from the game's phrase resolver.
                        var voicePath = InGameBundles.TakePhrasePath(voice.Name);

                        if (string.IsNullOrEmpty(voicePath))
                            voicePath = voice.Prefab;

                        var voicePrefab = new ResourceKey
                        {
                            path = voicePath,
                            rcid = voice.Name
                        };

                        voices.Add(new SkinModel(id, voice.Name, voice.NameLocalizationKey, voicePrefab, null,
                            EBodyModelPart.Voice, true));
                    }
                }
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Failed to read voices: " + exception);
            }

            BodySkins = bodySkins.ToArray();
            FeetSkins = feetSkins.ToArray();
            HeadSkins = headSkins.ToArray();
            HandsSkins = handsSkins.ToArray();
            Voices = voices.ToArray();

            _catalogBuilt = true;

            MergeServerVoices();

            SkinServicePlugin.LogSource?.LogInfo(
                $"Customization: body={BodySkins.Length}, feet={FeetSkins.Length}, head={HeadSkins.Length}, " +
                $"hands={HandsSkins.Length}, voices={Voices.Length}");

        }

        public SkinModel[] GetSkins(EBodyModelPart bodyPart)
        {
            return bodyPart switch
            {
                EBodyModelPart.Body => BodySkins,
                EBodyModelPart.Feet => FeetSkins,
                EBodyModelPart.Head => HeadSkins,
                EBodyModelPart.Hands => HandsSkins,
                EBodyModelPart.Voice => Voices,
                _ => null
            };
        }

        public SkinModel GetSkin(EBodyModelPart bodyPart, int index)
        {
            var skins = GetSkins(bodyPart);

            if (skins == null || index < 0 || index >= skins.Length)
                return null;

            return skins[index];
        }

        #endregion

        #region Server data

        /// <summary>
        ///     Fetches the customization-name table from the server once. Safe to call repeatedly;
        ///     a failed request is retried the next time the window is opened.
        /// </summary>
        public void LoadCustomNames()
        {
            if (_namesLoaded)
                return;

            try
            {
                var json = RequestHandler.GetJson("/skin-service/names");

                if (string.IsNullOrWhiteSpace(json))
                    return;

                var names = JsonSerializer.Deserialize<Dictionary<string, string>>(json);

                if (names == null)
                    return;

                foreach (var keyValue in names)
                {
                    CustomNames[keyValue.Key] = keyValue.Value;
                }

                _namesLoaded = true;

                SkinServicePlugin.LogSource?.LogInfo($"Loaded {CustomNames.Count} customization names from server");
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Failed to load customization names: " + exception.Message);
            }
        }

        public bool TryGetCustomName(MongoID id, out string name)
        {
            return CustomNames.TryGetValue(id.ToString(), out name);
        }

        /// <summary>
        ///     Merges voices that exist in the server customization table but were not exposed
        ///     by the client's solver (common for bot-only/modded voices).
        /// </summary>
        public void LoadServerVoices()
        {
            if (_serverVoicesLoaded)
                return;

            try
            {
                var json = RequestHandler.GetJson("/skin-service/voices");

                if (string.IsNullOrWhiteSpace(json))
                    return;

                var serverVoices = JsonSerializer.Deserialize<List<ServerVoice>>(json);

                if (serverVoices == null)
                    return;

                _serverVoiceEntries = serverVoices;
                _serverVoicesLoaded = true;

                MergeServerVoices();
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Failed to load server voices: " + exception.Message);
            }
        }

        private void MergeServerVoices()
        {
            if (_serverVoiceEntries == null || _serverVoiceEntries.Count == 0)
                return;

            var merged = Voices != null ? Voices.ToList() : new List<SkinModel>();
            var ids = new HashSet<string>(merged.Select(x => x.Id.ToString()), StringComparer.OrdinalIgnoreCase);

            var added = 0;

            foreach (var voice in _serverVoiceEntries)
            {
                if (string.IsNullOrWhiteSpace(voice.Id) || string.IsNullOrWhiteSpace(voice.Name))
                    continue;

                if (!ids.Add(voice.Id))
                    continue;

                try
                {
                    var prefab = new ResourceKey
                    {
                        path = InGameBundles.TakePhrasePath(voice.Name),
                        rcid = voice.Name
                    };

                    merged.Add(new SkinModel(new MongoID(voice.Id), voice.Name, null, prefab, null,
                        EBodyModelPart.Voice, true));
                    added++;
                }
                catch (Exception exception)
                {
                    SkinServicePlugin.LogSource?.LogWarning(
                        $"Invalid voice id {voice.Id} ({voice.Name}): {exception.Message}");
                }
            }

            Voices = merged.ToArray();

            if (added > 0)
            {
                SkinServicePlugin.LogSource?.LogInfo($"Voices: {Voices.Length} ({added} added from server)");
            }
        }

        private sealed class ServerVoice
        {
            [System.Text.Json.Serialization.JsonPropertyName("id")]
            public string Id { get; set; }

            [System.Text.Json.Serialization.JsonPropertyName("name")]
            public string Name { get; set; }
        }

        #endregion

        #region Players

        public void SetProfiles(Profile pmcProfile, Profile scavProfile)
        {
            // Keep the existing model when it already points at this profile: it may hold the
            // live Player object.
            if (pmcProfile != null &&
                (PlayerSkin == null || PlayerSkin.Profile.ProfileId != pmcProfile.ProfileId))
                PlayerSkin = new PlayerSkinModel(pmcProfile);

            if (scavProfile != null &&
                (ScavPlayerSkin == null || ScavPlayerSkin.Profile.ProfileId != scavProfile.ProfileId))
                ScavPlayerSkin = new PlayerSkinModel(scavProfile);
        }

        /// <summary>
        ///     Rebuilds the player lists from the live <see cref="GameWorld" />. Called when the
        ///     window opens and once per second while it is visible, so players that spawned while
        ///     the window was closed still show up.
        /// </summary>
        public void RefreshFromGameWorld()
        {
            var gameWorld = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;

            if (gameWorld == null)
            {
                ClearOtherPlayers();
                return;
            }

            var mainPlayer = gameWorld.MainPlayer;

            if (mainPlayer != null)
                SetLocalPlayer(mainPlayer);

            var players = gameWorld.AllAlivePlayersList;

            if (players == null)
                return;

            foreach (var player in players)
            {
                if (player == null || player == mainPlayer)
                    continue;

                AddOtherPlayer(player);
            }
        }

        public void SetLocalPlayer(Player player)
        {
            if (player == null)
                return;

            IsScav = player.Side == EPlayerSide.Savage;

            var playerSkin = CurrentPlayerSkin;

            // Fall back to the player's own profile if the session profile was not available
            // (e.g. the scav profile had not been loaded when the application finished loading).
            if (playerSkin == null)
            {
                playerSkin = new PlayerSkinModel(player);

                if (IsScav)
                    ScavPlayerSkin = playerSkin;
                else
                    PlayerSkin = playerSkin;
            }

            playerSkin.Player = player;
        }

        public void AddOtherPlayer(Player player)
        {
            if (player == null)
                return;

            if (OtherPlayerSkinList.Any(x => x.Player == player))
                return;

            OtherPlayerSkinList.Add(new PlayerSkinModel(player));
        }

        public void ClearOtherPlayers()
        {
            if (OtherPlayerSkinList.Count == 0)
                return;

            OtherPlayerSkinList.Clear();
        }

        public bool TryGetCurrentSkin(EBodyModelPart bodyPart, out MongoID id)
        {
            id = default;

            var customization = CurrentPlayerSkin?.Customization;

            return customization != null && customization.TryGetValue(bodyPart, out id);
        }

        public PlayerSkinModel GetOtherPlayer(int index)
        {
            return index >= 0 && index < OtherPlayerSkinList.Count ? OtherPlayerSkinList[index] : null;
        }

        #endregion

        #region Apply

        public void ApplyToSelf(Selection selection, bool isScav)
        {
            ApplyToSelfAsync(selection, isScav);
        }

        private async void ApplyToSelfAsync(Selection selection, bool isScav)
        {
            try
            {
                if (!selection.IsComplete)
                {
                    Status("Select a body, feet, head and hands skin first.");
                    return;
                }

                RequestSkin(selection, isScav);
                RequestVoice(selection.Voice, isScav);

                var playerSkin = isScav ? ScavPlayerSkin : PlayerSkin;

                if (playerSkin == null)
                {
                    Status("Profile is not available yet.");
                    return;
                }

                ApplyCustomization(playerSkin, selection);

                await RefreshVisualsAsync(playerSkin, selection);

                Status(isScav ? "Applied to scav." : "Applied to PMC.");
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("ApplyToSelf failed: " + exception);
                Status("Failed to apply skin, see the log.");
            }
        }

        public void ApplyToOtherPlayer(int index, Selection selection)
        {
            var target = GetOtherPlayer(index);

            if (target == null)
            {
                Status("No other player selected.");
                return;
            }

            ApplyToOtherAsync(target, selection, false);
        }

        public void ApplyToAllOtherPlayers(Selection selection)
        {
            var targets = OtherPlayerSkinList.ToArray();

            if (targets.Length == 0)
            {
                Status("No other players in the raid.");
                return;
            }

            ApplyToOtherAsync(targets[0], selection, true);
        }

        private async void ApplyToOtherAsync(PlayerSkinModel firstTarget, Selection selection, bool all)
        {
            try
            {
                if (!selection.IsComplete)
                {
                    Status("Select a body, feet, head and hands skin first.");
                    return;
                }

                var targets = all
                    ? OtherPlayerSkinList.ToArray()
                    : new[] { firstTarget };

                foreach (var target in targets)
                {
                    if (target?.Profile == null)
                        continue;

                    ApplyCustomization(target, selection);
                    await RefreshVisualsAsync(target, selection);
                }

                Status(all
                    ? $"Applied to {targets.Length} player(s)."
                    : $"Applied to {firstTarget.Nickname}.");
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("ApplyToOtherPlayer failed: " + exception);
                Status("Failed to apply skin, see the log.");
            }
        }

        private static void ApplyCustomization(PlayerSkinModel playerSkin, Selection selection)
        {
            var customization = playerSkin?.Customization;

            if (customization == null)
                return;

            customization[EBodyModelPart.Body] = selection.Body.Id;
            customization[EBodyModelPart.Feet] = selection.Feet.Id;
            customization[EBodyModelPart.Head] = selection.Head.Id;
            customization[EBodyModelPart.Hands] = selection.Hands.Id;

            if (selection.Voice != null)
                customization[EBodyModelPart.Voice] = selection.Voice.Id;
        }

        private async Task RefreshVisualsAsync(PlayerSkinModel playerSkin, Selection selection)
        {
            var player = playerSkin?.Player;

            if (player == null)
                return;

            var playerBody = player.PlayerBody;

            if (playerBody == null)
                return;

            if (playerSkin.Equipment == null)
            {
                // Nothing to rebuild the visual from (profile without inventory); the new
                // customization is already stored in the profile.
                ApplyVoice(playerSkin, selection.Voice);
                return;
            }

            var resources = new List<ResourceKey>
            {
                selection.Body.Prefab,
                selection.Feet.Prefab,
                selection.Head.Prefab,
                selection.Hands.Prefab
            };

            if (selection.Hands.WatchPrefab != null && !string.IsNullOrEmpty(selection.Hands.WatchPrefab.path))
                resources.Add(selection.Hands.WatchPrefab);

            if (selection.Voice?.Prefab != null && !string.IsNullOrEmpty(selection.Voice.Prefab.path))
                resources.Add(selection.Voice.Prefab);

            await LoadBundlesAsync(resources);

            var side = playerSkin.Side;

            await playerBody.Init(playerSkin.Customization, playerSkin.Equipment, playerSkin.ItemInHands,
                LayerMask.NameToLayer("Player"), side, playerSkin.Profile.Id).AsManaged();

            playerBody.UpdatePlayerRenders(playerSkin.PointOfView, side);

            ApplyVoice(playerSkin, selection.Voice);
        }

        private static void ApplyVoice(PlayerSkinModel playerSkin, SkinModel voice)
        {
            var player = playerSkin?.Player;

            if (player == null || voice == null)
                return;

            if (player.Speaker == null)
                return;

            player.Speaker.Init(playerSkin.Side, playerSkin.PlayerId, voice.Name);
        }

        private static Task LoadBundlesAsync(List<ResourceKey> resources)
        {
            var gameWorld = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
            var objectsFactory = gameWorld?.ObjectsFactory;

            if (objectsFactory == null)
                return Task.CompletedTask;

            var resourceKeys = resources
                .Where(x => x != null && !string.IsNullOrEmpty(x.path))
                .ToList()
                .ToIl2CppList();

            if (resourceKeys.Count == 0)
                return Task.CompletedTask;

            var task = objectsFactory.LoadBundlesAndCreatePools(ObjectsFactory.PoolsCategory.Raid,
                ObjectsFactory.AssemblyType.Local, resourceKeys, Yield, null, null);

            return task.AsManaged();
        }

        private static void RequestSkin(Selection selection, bool isScav)
        {
            try
            {
                var json = JsonSerializer.Serialize(new SkinRequest
                {
                    bodyId = selection.Body.Id.ToString(),
                    feetId = selection.Feet.Id.ToString(),
                    headId = selection.Head.Id.ToString(),
                    handsId = selection.Hands.Id.ToString()
                });

                RequestHandler.PutJson(isScav ? "/skin-service/scav/change" : "/skin-service/pmc/change", json);
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Skin request failed: " + exception.Message);
            }
        }

        private static void RequestVoice(SkinModel voice, bool isScav)
        {
            if (voice == null)
                return;

            try
            {
                var json = JsonSerializer.Serialize(new VoiceRequest
                {
                    voiceId = voice.Id.ToString()
                });

                RequestHandler.PutJson(
                    isScav ? "/skin-service/scav/voice/change" : "/skin-service/pmc/voice/change", json);
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Voice request failed: " + exception.Message);
            }
        }

        private sealed class SkinRequest
        {
            public string bodyId { get; set; }

            public string feetId { get; set; }

            public string headId { get; set; }

            public string handsId { get; set; }
        }

        private sealed class VoiceRequest
        {
            public string voiceId { get; set; }
        }

        #endregion
    }
}
