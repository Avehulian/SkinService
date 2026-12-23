using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using SkinService.Helpers;
using SkinService.Models;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SkinService.Views
{
    /// <summary>
    ///     The Skin Service window. Everything is created from code (no AssetBundle), so the mod
    ///     does not depend on a bundle that has to be rebuilt for every Unity version.
    /// </summary>
    public sealed class SkinServiceView : MonoBehaviour
    {
        private const float WindowWidth = 520f;

        private const float WindowHeight = 664f;

        private const float RowHeight = 32f;

        private const float RowSpacing = 6f;

        private const float LabelWidth = 120f;

        private const float ContentWidth = WindowWidth - 24f;

        private const float FirstRowY = 52f;

        private const float PickerItemHeight = 30f;

        private const float TitleHeight = 40f;

        private sealed class RowControl
        {
            public Button ValueButton;

            public int Index;
        }

        private sealed class PickerEntry
        {
            public string Label;

            public int Index;
        }

        private readonly Dictionary<EBodyModelPart, RowControl> _rows = new();

        private RowControl _otherPlayerRow;

        private GameObject _canvasObject;

        private RectTransform _windowRect;

        private GameObject _window;

        private GameObject _picker;

        private RectTransform _pickerContent;

        private TextMeshProUGUI _pickerTitle;

        private TextMeshProUGUI _statusLabel;

        private TextMeshProUGUI _titleLabel;

        private readonly List<PickerEntry> _pickerAllEntries = new();

        private ScrollRect _pickerScroll;

        private Action<int> _pickerCallback;

        private string _pickerFilter = string.Empty;

        private string _pickerTitleBase = string.Empty;

        private int _pickerSelectedIndex = -1;

        private bool _visible;

        private bool _dragging;

        private Vector2 _dragOffset;

        private float _nextPlayerRefresh;

        private CursorLockMode _savedLockMode;

        private bool _savedCursorVisible;

        private bool _cursorSaved;

        private bool _savedIgnoreInput;

        private bool _inputBlocked;

        private bool _built;

        public SkinServiceView(IntPtr pointer) : base(pointer)
        {
        }

        public bool IsVisible => _visible;

        private static SkinServiceModel Model => SkinServiceModel.Instance;

        private static SettingsModel Settings => SettingsModel.Instance;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }

        private bool EnsureBuilt()
        {
            if (_built)
                return true;

            try
            {
                Build();

                return _built;
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Failed to build the Skin Service window: " + exception);

                return false;
            }
        }

        /// <summary>
        ///     Re-asserts the cursor after the game had a chance to lock it again this frame.
        /// </summary>
        public void LateUpdate()
        {
            if (!_visible)
                return;

            KeepCursorVisible();
        }

        #region Update

        public void Update()
        {
            try
            {
                var settings = Settings;

                if (settings == null)
                    return;

                if (settings.KeySkinServiceShortcut.Value.IsDown())
                {
                    Toggle();
                }

                if (!_visible)
                    return;

                KeepCursorVisible();
                HandleDrag();

                if (_picker != null && _picker.activeSelf)
                    HandlePickerInput();

                if (Time.unscaledTime >= _nextPlayerRefresh)
                {
                    _nextPlayerRefresh = Time.unscaledTime + 1f;

                    Model?.RefreshFromGameWorld();

                    if (Model != null && Model.Solver == null && Model.SkinCount == 0)
                        Model.EnsureCatalog();
                }
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogError("Skin Service update failed: " + exception);
            }
        }

        private void HandleDrag()
        {
            if (Input.GetMouseButtonDown(0))
            {
                var localPoint = Vector2.zero;

                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_windowRect, Input.mousePosition, null,
                        out localPoint) &&
                    localPoint.y >= _windowRect.rect.yMax - TitleHeight)
                {
                    _dragging = true;
                    _dragOffset = _windowRect.anchoredPosition - localPoint;
                }
            }

            if (_dragging && Input.GetMouseButton(0))
            {
                var localPoint = Vector2.zero;

                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_windowRect, Input.mousePosition, null,
                        out localPoint))
                {
                    _windowRect.anchoredPosition = ClampToScreen(localPoint + _dragOffset);
                }
            }

            if (Input.GetMouseButtonUp(0))
                _dragging = false;
        }

        #endregion

        #region Public API

        public void Toggle()
        {
            if (!EnsureBuilt())
                return;

            if (_visible)
                Hide();
            else
                Show();
        }

        public void Show()
        {
            if (!_built || _visible)
                return;

            _visible = true;

            if (_titleLabel != null)
                _titleLabel.text = LocalizedHelper.Instance.Localized("SkinService");

            SaveCursorState();
            KeepCursorVisible();
            BlockPlayerInput();

            _windowRect.anchoredPosition = ClampToScreen(Settings.KeyDefaultPosition.Value);

            Model?.EnsureCatalog();
            Model?.LoadCustomNames();
            Model?.LoadServerVoices();
            Model?.RefreshFromGameWorld();

            SyncSelectionFromProfile();

            _nextPlayerRefresh = Time.unscaledTime + 1f;

            _window.SetActive(true);
            _picker.SetActive(false);

            UpdateStatus(string.Empty);
        }

        public void Hide()
        {
            if (!_built || !_visible)
                return;

            _visible = false;

            SaveSelection();

            _window.SetActive(false);
            _picker.SetActive(false);

            RestoreCursorState();
            RestorePlayerInput();
        }

        public void UpdateStatus(string message)
        {
            if (_statusLabel != null)
                _statusLabel.text = message ?? string.Empty;
        }

        #endregion

        #region Build

        private void Build()
        {
            if (_built)
                return;

            var canvasObject = new GameObject("SkinServicePublic");
            DontDestroyOnLoad(canvasObject);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = Settings != null ? Settings.KeySortingOrder.Value : 29997;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObject.AddComponent<GraphicRaycaster>();

            EnsureEventSystem(canvasObject.transform);

            _canvasObject = canvasObject;

            BuildWindow(canvasObject.transform);
            BuildPicker(canvasObject.transform);

            _window.SetActive(false);
            _picker.SetActive(false);

            _built = true;

            var model = Model;

            if (model != null)
                model.StatusChanged += UpdateStatus;

            SkinServicePlugin.LogSource?.LogInfo("Skin Service window built");
        }

        private static void EnsureEventSystem(Transform parent)
        {
            if (EventSystem.current != null)
                return;

            var eventSystemObject = new GameObject("SkinServiceEventSystem");
            eventSystemObject.transform.SetParent(parent, false);

            eventSystemObject.AddComponent<EventSystem>();
            eventSystemObject.AddComponent<StandaloneInputModule>();

            DontDestroyOnLoad(eventSystemObject);
        }

        private void BuildWindow(Transform parent)
        {
            _window = UiFactory.Panel("SkinServiceWindow", parent, UiFactory.WindowColor);

            _windowRect = _window.GetComponent<RectTransform>();
            _windowRect.anchorMin = new Vector2(0.5f, 0.5f);
            _windowRect.anchorMax = new Vector2(0.5f, 0.5f);
            _windowRect.pivot = new Vector2(0.5f, 0.5f);
            _windowRect.sizeDelta = new Vector2(WindowWidth, WindowHeight);
            _windowRect.anchoredPosition = Vector2.zero;

            _titleLabel = UiFactory.Text("Title", _window.transform,
                LocalizedHelper.Instance.Localized("SkinService"), 22f, TextAlignmentOptions.MidlineLeft);
            UiFactory.Place(_titleLabel.gameObject, 14f, 8f, 380f, 32f);

            var close = UiFactory.Button("Close", _window.transform, "X", Hide);
            UiFactory.Place(close.gameObject, WindowWidth - 46f, 8f, 32f, 32f);

            BuildRows();

            BuildActions();

            _statusLabel = UiFactory.Text("Status", _window.transform, string.Empty, 14f,
                TextAlignmentOptions.MidlineLeft);
            UiFactory.Place(_statusLabel.gameObject, 14f, WindowHeight - 34f, ContentWidth, 24f);
        }

        private void BuildRows()
        {
            var parts = new[]
            {
                EBodyModelPart.Body, EBodyModelPart.Feet, EBodyModelPart.Head, EBodyModelPart.Hands,
                EBodyModelPart.Voice
            };

            var y = FirstRowY;

            foreach (var part in parts)
            {
                var bodyPart = part;
                var row = BuildRow(_window.transform, part.ToString(), y, () => OpenPicker(bodyPart));

                _rows[part] = row;

                y += RowHeight + RowSpacing;
            }

            _otherPlayerRow = BuildRow(_window.transform, "Other Player", y, OpenOtherPlayerPicker);
        }

        private RowControl BuildRow(Transform parent, string labelText, float y, Action onClick)
        {
            var label = UiFactory.Text(labelText + " Label", parent, labelText, 16f,
                TextAlignmentOptions.MidlineLeft);
            UiFactory.Place(label.gameObject, 14f, y + 4f, LabelWidth, RowHeight - 8f);

            var button = UiFactory.Button(labelText + " Value", parent, "-", onClick);
            UiFactory.Place(button.gameObject, 14f + LabelWidth, y, ContentWidth - LabelWidth - 14f, RowHeight);

            return new RowControl { ValueButton = button, Index = -1 };
        }

        private void BuildActions()
        {
            var y = WindowHeight - 112f;

            var applyPmc = UiFactory.Button("Apply PMC", _window.transform, "Apply to PMC",
                () => ApplyToSelf(false));
            UiFactory.Place(applyPmc.gameObject, 14f, y, 240f, 32f);

            var applyScav = UiFactory.Button("Apply Scav", _window.transform, "Apply to Scav",
                () => ApplyToSelf(true));
            UiFactory.Place(applyScav.gameObject, 14f + 248f, y, 240f, 32f);

            y += 40f;

            var applyOther = UiFactory.Button("Apply Other", _window.transform, "Apply to Selected Player",
                () => ApplyToOther(false));
            UiFactory.Place(applyOther.gameObject, 14f, y, ContentWidth - 14f, 32f);

            y += 40f;

            var applyAll = UiFactory.Button("Apply All", _window.transform, "Apply to All Other Players",
                () => ApplyToOther(true));
            UiFactory.Place(applyAll.gameObject, 14f, y, ContentWidth - 14f, 32f);
        }

        private void BuildPicker(Transform parent)
        {
            _picker = UiFactory.Panel("SkinServicePicker", parent, UiFactory.PanelColor);

            var rect = _picker.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(WindowWidth, WindowHeight);
            rect.anchoredPosition = Vector2.zero;

            _pickerTitle = UiFactory.Text("Picker Title", _picker.transform, string.Empty, 20f,
                TextAlignmentOptions.MidlineLeft);
            UiFactory.Place(_pickerTitle.gameObject, 14f, 8f, 380f, 32f);

            var close = UiFactory.Button("Picker Close", _picker.transform, "X", ClosePicker);
            UiFactory.Place(close.gameObject, WindowWidth - 46f, 8f, 32f, 32f);

            var scrollObject = UiFactory.Create("Scroll", _picker.transform);
            UiFactory.Place(scrollObject, 8f, 48f, WindowWidth - 16f, WindowHeight - 100f);

            var scroll = scrollObject.AddComponent<ScrollRect>();

            var viewport = UiFactory.Panel("Viewport", scrollObject.transform, new Color(0.02f, 0.02f, 0.02f, 1f));
            UiFactory.Stretch(viewport, 0f, 0f, 0f, 0f);
            viewport.AddComponent<RectMask2D>();

            var content = UiFactory.Create("Content", viewport.transform);
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 0f);

            scroll.content = contentRect;
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.inertia = true;

            _pickerScroll = scroll;
            _pickerContent = contentRect;
        }

        #endregion

        #region Picker

        private void OpenPicker(EBodyModelPart bodyPart)
        {
            var model = Model;

            if (model == null)
                return;

            model.EnsureCatalog();

            var skins = model.GetSkins(bodyPart);

            if (skins == null || skins.Length == 0)
            {
                UpdateStatus("No customization items found for " + bodyPart + ".");
                return;
            }

            var row = _rows[bodyPart];
            var currentIndex = -1;

            if (model.TryGetCurrentSkin(bodyPart, out var currentId))
                currentIndex = FindIndex(skins, currentId);

            var entries = new List<PickerEntry>(skins.Length);

            for (var i = 0; i < skins.Length; i++)
            {
                entries.Add(new PickerEntry { Label = skins[i].LocalizationName, Index = i });
            }

            entries = entries.OrderBy(x => x.Label, StringComparer.OrdinalIgnoreCase).ToList();

            var selected = currentIndex >= 0 ? FindEntryIndex(entries, currentIndex) : -1;

            if (selected < 0 && row.Index >= 0)
                selected = FindEntryIndex(entries, row.Index);

            OpenPickerList(bodyPart.ToString(), skins.Length, entries, skinIndex =>
            {
                row.Index = skinIndex;
                UiFactory.SetButtonText(row.ValueButton, skins[skinIndex].LocalizationName);
            }, selected);
        }

        private static int FindEntryIndex(List<PickerEntry> entries, int skinIndex)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Index == skinIndex)
                    return i;
            }

            return -1;
        }

        private void OpenOtherPlayerPicker()
        {
            var model = Model;

            if (model == null)
                return;

            model.RefreshFromGameWorld();

            var players = model.OtherPlayerSkinList;

            if (players.Count == 0)
            {
                UpdateStatus("No other players in the raid.");
                return;
            }

            var entries = new List<PickerEntry>(players.Count);

            for (var i = 0; i < players.Count; i++)
            {
                entries.Add(new PickerEntry { Label = players[i].Nickname, Index = i });
            }

            OpenPickerList("Other Player", players.Count, entries, playerIndex =>
            {
                _otherPlayerRow.Index = playerIndex;
                UiFactory.SetButtonText(_otherPlayerRow.ValueButton, players[playerIndex].Nickname);
            }, _otherPlayerRow.Index);
        }

        private void OpenPickerList(string title, int total, List<PickerEntry> entries, Action<int> onSelect,
            int selectedIndex)
        {
            _pickerTitleBase = title + " (" + total + ")";
            _pickerAllEntries.Clear();
            _pickerAllEntries.AddRange(entries);
            _pickerCallback = onSelect;
            _pickerSelectedIndex = selectedIndex;
            _pickerFilter = string.Empty;

            RebuildPickerList();

            _picker.SetActive(true);
            _picker.transform.SetAsLastSibling();
        }

        /// <summary>
        ///     Type-to-filter while the list is open. Backspace removes a character, Escape closes.
        /// </summary>
        private void HandlePickerInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ClosePicker();
                return;
            }

            var input = Input.inputString;

            if (string.IsNullOrEmpty(input))
                return;

            var changed = false;

            foreach (var character in input)
            {
                if (character == '\b')
                {
                    if (_pickerFilter.Length > 0)
                    {
                        _pickerFilter = _pickerFilter.Substring(0, _pickerFilter.Length - 1);
                        changed = true;
                    }
                }
                else if (!char.IsControl(character))
                {
                    _pickerFilter += character;
                    changed = true;
                }
            }

            if (changed)
                RebuildPickerList();
        }

        private void RebuildPickerList()
        {
            foreach (Transform child in _pickerContent)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }

            var filter = _pickerFilter;
            var shown = 0;
            var position = 0f;

            const int maxRows = 400;

            for (var i = 0; i < _pickerAllEntries.Count && shown < maxRows; i++)
            {
                var entry = _pickerAllEntries[i];
                var label = string.IsNullOrEmpty(entry.Label) ? "(unnamed)" : entry.Label;

                if (filter.Length > 0 && label.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                var itemIndex = entry.Index;

                var button = UiFactory.Button("Item " + shown, _pickerContent, label, () =>
                {
                    _pickerCallback?.Invoke(itemIndex);
                    ClosePicker();
                });

                UiFactory.PlaceTopStretchX(button.gameObject, position, PickerItemHeight - 2f);

                if (itemIndex == _pickerSelectedIndex)
                {
                    var colors = button.colors;
                    colors.normalColor = UiFactory.ButtonHighlightColor;
                    button.colors = colors;
                }

                shown++;
                position += PickerItemHeight;
            }

            _pickerContent.sizeDelta = new Vector2(0f, position);

            _pickerTitle.text = filter.Length > 0
                ? _pickerTitleBase + "  [" + shown + " matches, filter: " + filter + "]"
                : _pickerTitleBase + "  [" + shown + "]";

            if (_pickerScroll != null)
                _pickerScroll.verticalNormalizedPosition = 1f;
        }

        private void ClosePicker()
        {
            _pickerCallback = null;
            _pickerFilter = string.Empty;
            _picker.SetActive(false);
        }

        #endregion

        #region Apply

        private Selection GetSelection()
        {
            var model = Model;

            if (model == null)
                return null;

            return new Selection
            {
                Body = model.GetSkin(EBodyModelPart.Body, GetIndex(EBodyModelPart.Body)),
                Feet = model.GetSkin(EBodyModelPart.Feet, GetIndex(EBodyModelPart.Feet)),
                Head = model.GetSkin(EBodyModelPart.Head, GetIndex(EBodyModelPart.Head)),
                Hands = model.GetSkin(EBodyModelPart.Hands, GetIndex(EBodyModelPart.Hands)),
                Voice = model.GetSkin(EBodyModelPart.Voice, GetIndex(EBodyModelPart.Voice))
            };
        }

        private int GetIndex(EBodyModelPart bodyPart)
        {
            return _rows.TryGetValue(bodyPart, out var row) ? row.Index : -1;
        }

        private void ApplyToSelf(bool isScav)
        {
            var selection = GetSelection();

            if (selection == null)
                return;

            Model?.ApplyToSelf(selection, isScav);
        }

        private void ApplyToOther(bool all)
        {
            var selection = GetSelection();

            if (selection == null)
                return;

            if (all)
                Model?.ApplyToAllOtherPlayers(selection);
            else
                Model?.ApplyToOtherPlayer(_otherPlayerRow.Index, selection);
        }

        #endregion

        #region Selection sync

        private void SyncSelectionFromProfile()
        {
            var model = Model;

            if (model == null)
                return;

            model.EnsureCatalog();

            foreach (var pair in _rows)
            {
                var bodyPart = pair.Key;
                var row = pair.Value;
                var skins = model.GetSkins(bodyPart);

                if (skins == null || skins.Length == 0)
                {
                    UiFactory.SetButtonText(row.ValueButton, "-");
                    row.Index = -1;
                    continue;
                }

                var index = -1;

                if (model.TryGetCurrentSkin(bodyPart, out var currentId))
                    index = FindIndex(skins, currentId);

                if (index < 0)
                    index = GetSavedIndex(bodyPart);

                if (index < 0 || index >= skins.Length)
                    index = 0;

                row.Index = index;
                UiFactory.SetButtonText(row.ValueButton, skins[index].LocalizationName);
            }

            if (model.OtherPlayerSkinList.Count > 0)
            {
                var index = Settings.KeyLastOtherPlayerIndex.Value;

                if (index < 0 || index >= model.OtherPlayerSkinList.Count)
                    index = 0;

                _otherPlayerRow.Index = index;
                UiFactory.SetButtonText(_otherPlayerRow.ValueButton, model.OtherPlayerSkinList[index].Nickname);
            }
            else
            {
                _otherPlayerRow.Index = -1;
                UiFactory.SetButtonText(_otherPlayerRow.ValueButton, "-");
            }
        }

        private static int FindIndex(SkinModel[] skins, MongoID id)
        {
            for (var i = 0; i < skins.Length; i++)
            {
                if (skins[i].Id == id)
                    return i;
            }

            return -1;
        }

        private static int GetSavedIndex(EBodyModelPart bodyPart)
        {
            var settings = Settings;

            if (settings == null)
                return -1;

            return bodyPart switch
            {
                EBodyModelPart.Body => settings.KeyLastBodyIndex.Value,
                EBodyModelPart.Feet => settings.KeyLastFeetIndex.Value,
                EBodyModelPart.Head => settings.KeyLastHeadIndex.Value,
                EBodyModelPart.Hands => settings.KeyLastHandsIndex.Value,
                EBodyModelPart.Voice => settings.KeyLastVoiceIndex.Value,
                _ => -1
            };
        }

        private void SaveSelection()
        {
            var settings = Settings;

            if (settings == null)
                return;

            settings.KeyLastBodyIndex.Value = GetIndex(EBodyModelPart.Body);
            settings.KeyLastFeetIndex.Value = GetIndex(EBodyModelPart.Feet);
            settings.KeyLastHeadIndex.Value = GetIndex(EBodyModelPart.Head);
            settings.KeyLastHandsIndex.Value = GetIndex(EBodyModelPart.Hands);
            settings.KeyLastVoiceIndex.Value = GetIndex(EBodyModelPart.Voice);
            settings.KeyLastOtherPlayerIndex.Value = _otherPlayerRow.Index;
        }

        #endregion

        #region Cursor and helpers

        /// <summary>
        ///     Stops the raid input map while the window is open, so clicking a button does not
        ///     fire the weapon.
        /// </summary>
        private void BlockPlayerInput()
        {
            try
            {
                _savedIgnoreInput = GamePlayerOwner.IgnoreInput;
                GamePlayerOwner.SetIgnoreInput(true);
                _inputBlocked = true;
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogWarning("Could not block player input: " + exception.Message);
                _inputBlocked = false;
            }
        }

        private void RestorePlayerInput()
        {
            if (!_inputBlocked)
                return;

            try
            {
                GamePlayerOwner.SetIgnoreInput(_savedIgnoreInput);
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogWarning("Could not restore player input: " + exception.Message);
            }

            _inputBlocked = false;
        }

        private void SaveCursorState()
        {
            if (_cursorSaved)
                return;

            _savedLockMode = Cursor.lockState;
            _savedCursorVisible = Cursor.visible;
            _cursorSaved = true;
        }

        private void KeepCursorVisible()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        private void RestoreCursorState()
        {
            if (!_cursorSaved)
                return;

            Cursor.visible = _savedCursorVisible;
            Cursor.lockState = _savedLockMode;
            _cursorSaved = false;
        }

        private Vector2 ClampToScreen(Vector2 position)
        {
            var canvas = _canvasObject != null ? _canvasObject.GetComponent<Canvas>() : null;
            var scaleFactor = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;

            var maxX = Mathf.Max(0f, Screen.width / scaleFactor * 0.5f - WindowWidth * 0.5f);
            var maxY = Mathf.Max(0f, Screen.height / scaleFactor * 0.5f - WindowHeight * 0.5f);

            position.x = Mathf.Clamp(position.x, -maxX, maxX);
            position.y = Mathf.Clamp(position.y, -maxY, maxY);

            return position;
        }

        #endregion
    }
}
