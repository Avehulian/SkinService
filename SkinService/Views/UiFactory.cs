using System;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SkinService.Views
{
    /// <summary>
    ///     Small helpers that build the window from code. The window does not use an AssetBundle,
    ///     so nothing has to be rebuilt in the Unity editor when the game updates.
    /// </summary>
    internal static class UiFactory
    {
        internal static readonly Color WindowColor = new Color(0.06f, 0.06f, 0.06f, 0.96f);

        internal static readonly Color PanelColor = new Color(0.10f, 0.10f, 0.10f, 0.98f);

        internal static readonly Color ButtonColor = new Color(0.22f, 0.22f, 0.22f, 1f);

        internal static readonly Color ButtonHighlightColor = new Color(0.40f, 0.35f, 0.22f, 1f);

        internal static readonly Color TextColor = new Color(0.92f, 0.90f, 0.84f, 1f);

        private static TMP_FontAsset _font;

        private static bool _fontWarned;

        internal static TMP_FontAsset Font
        {
            get
            {
                if (_font != null)
                    return _font;

                try
                {
                    _font = TMP_Settings.defaultFontAsset;
                }
                catch
                {
                    // TMP settings are not reachable; fall back to any loaded font asset.
                }

                if (_font == null)
                {
                    try
                    {
                        var fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();

                        if (fonts != null && fonts.Length > 0)
                            _font = fonts[0];
                    }
                    catch (Exception exception)
                    {
                        SkinServicePlugin.LogSource?.LogWarning("Could not find a TMP font: " + exception.Message);
                    }
                }

                if (_font == null && !_fontWarned)
                {
                    _fontWarned = true;
                    SkinServicePlugin.LogSource?.LogError("No TMP font asset found, the window text will be blank");
                }

                return _font;
            }
        }

        internal static GameObject Create(string name, Transform parent)
        {
            GameObject gameObject;

            try
            {
                gameObject = new GameObject(name, new Il2CppSystem.Type[] { Il2CppType.Of<RectTransform>() });
            }
            catch (Exception exception)
            {
                SkinServicePlugin.LogSource?.LogWarning("RectTransform ctor failed, adding it instead: " +
                                                        exception.Message);

                gameObject = new GameObject(name);

                if (gameObject.GetComponent<RectTransform>() == null)
                    gameObject.AddComponent<RectTransform>();
            }

            gameObject.transform.SetParent(parent, false);

            return gameObject;
        }

        internal static RectTransform Place(GameObject gameObject, float x, float y, float width, float height)
        {
            var rectTransform = gameObject.GetComponent<RectTransform>();

            rectTransform.anchorMin = new Vector2(0f, 1f);
            rectTransform.anchorMax = new Vector2(0f, 1f);
            rectTransform.pivot = new Vector2(0f, 1f);
            rectTransform.anchoredPosition = new Vector2(x, -y);
            rectTransform.sizeDelta = new Vector2(width, height);
            rectTransform.localScale = Vector3.one;

            return rectTransform;
        }

        internal static RectTransform PlaceTopStretchX(GameObject gameObject, float y, float height)
        {
            var rectTransform = gameObject.GetComponent<RectTransform>();

            rectTransform.anchorMin = new Vector2(0f, 1f);
            rectTransform.anchorMax = new Vector2(1f, 1f);
            rectTransform.pivot = new Vector2(0.5f, 1f);
            rectTransform.anchoredPosition = new Vector2(0f, -y);
            rectTransform.sizeDelta = new Vector2(0f, height);
            rectTransform.localScale = Vector3.one;

            return rectTransform;
        }

        internal static RectTransform Stretch(GameObject gameObject, float left, float top, float right, float bottom)
        {
            var rectTransform = gameObject.GetComponent<RectTransform>();

            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.offsetMin = new Vector2(left, bottom);
            rectTransform.offsetMax = new Vector2(-right, -top);
            rectTransform.localScale = Vector3.one;

            return rectTransform;
        }

        internal static GameObject Panel(string name, Transform parent, Color color)
        {
            var gameObject = Create(name, parent);
            var image = gameObject.AddComponent<Image>();

            image.color = color;

            return gameObject;
        }

        internal static TextMeshProUGUI Text(string name, Transform parent, string text, float fontSize,
            TextAlignmentOptions alignment)
        {
            var gameObject = Create(name, parent);
            var label = gameObject.AddComponent<TextMeshProUGUI>();

            label.text = text;
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.color = TextColor;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;

            var font = Font;

            if (font != null)
                label.font = font;

            return label;
        }

        internal static Button Button(string name, Transform parent, string labelText, Action onClick)
        {
            var gameObject = Panel(name, parent, Color.white);
            var image = gameObject.GetComponent<Image>();

            var button = gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            var colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = ButtonHighlightColor;
            colors.pressedColor = new Color(0.16f, 0.15f, 0.12f, 1f);
            colors.selectedColor = ButtonColor;
            colors.disabledColor = new Color(0.12f, 0.12f, 0.12f, 0.6f);
            button.colors = colors;

            if (onClick != null)
                button.onClick.AddListener((UnityAction)(Action)onClick);

            var label = Text("Label", gameObject.transform, labelText, 16f, TextAlignmentOptions.Center);
            Stretch(label.gameObject, 4f, 0f, 4f, 0f);

            return button;
        }

        internal static void SetButtonText(Button button, string text)
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>();

            if (label != null)
                label.text = text;
        }
    }
}
