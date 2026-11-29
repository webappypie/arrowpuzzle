using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle.UI
{
    /// <summary>
    /// Programmatic UI factory for crisp 9-sliced cards, pill buttons, and TMP typography.
    /// </summary>
    public static class UiBuilder
    {
        private static TMP_FontAsset _fallbackFont;

        public static TMP_FontAsset GetDefaultFont()
        {
            if (_fallbackFont != null) return _fallbackFont;

            var settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings != null && TMP_Settings.defaultFontAsset != null)
            {
                _fallbackFont = TMP_Settings.defaultFontAsset;
                return _fallbackFont;
            }

            var osFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (osFont == null)
            {
                osFont = Font.CreateDynamicFontFromOSFont("Arial", 48);
            }
            if (osFont != null)
            {
                _fallbackFont = TMP_FontAsset.CreateFontAsset(osFont);
            }

            return _fallbackFont;
        }
        public static RectTransform CreatePanel(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image CreateRoundedBox(string name, Transform parent, Sprite nineSlice, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = nineSlice;
            img.type = Image.Type.Sliced;
            img.color = color;
            return img;
        }

        public static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            string text,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (tmp.font == null)
            {
                tmp.font = GetDefaultFont();
            }
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button CreatePillButton(
            string name,
            Transform parent,
            Sprite nineSlice,
            Color bgColor,
            Color textColor,
            string label,
            float fontSize,
            Action onClick,
            out TextMeshProUGUI labelComponent)
        {
            var img = CreateRoundedBox(name, parent, nineSlice, bgColor);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.95f, 0.95f, 0.95f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            btn.colors = colors;

            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            labelComponent = CreateText("Label", img.transform, label, fontSize, FontStyles.Bold, textColor);
            var labelRt = labelComponent.rectTransform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(12f, 4f);
            labelRt.offsetMax = new Vector2(-12f, -4f);

            return btn;
        }
    }
}
