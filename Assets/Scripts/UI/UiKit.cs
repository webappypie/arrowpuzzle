using System;
using System.Collections;
using System.Collections.Generic;
using ArrowPuzzle.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArrowPuzzle.UI
{
    /// <summary>Semantic colour roles. Every themed graphic registers one so themes can re-skin live.</summary>
    public enum Role
    {
        None, Text, TextMuted, Surface, SurfaceStroke, Primary, PrimaryText, Accent, Danger, Hint, Ink1, Scrim, Background, Success, Shadow
    }

    public enum Weight { Light, Regular, Medium, SemiBold }

    /// <summary>
    /// Small design-system toolkit: typography scale, themed components and motion helpers.
    /// Spacing follows an 8-pt grid at a 1080 × 1920 reference.
    /// </summary>
    public sealed class UiKit
    {
        private readonly Dictionary<Weight, TMP_FontAsset> _fonts = new Dictionary<Weight, TMP_FontAsset>();
        private readonly List<(Graphic g, Role r, float alpha)> _themed = new List<(Graphic, Role, float)>();
        public UiSprites Sprites { get; }
        public ThemePalette Theme { get; private set; }
        public Action OnClick;

        public UiKit(UiSprites sprites, ThemePalette theme)
        {
            Sprites = sprites;
            Theme = theme;
            Load(Weight.Light, "Fonts/Outfit-Light");
            Load(Weight.Regular, "Fonts/Outfit-Regular");
            Load(Weight.Medium, "Fonts/Outfit-Medium");
            Load(Weight.SemiBold, "Fonts/Outfit-SemiBold");
        }

        private void Load(Weight w, string path)
        {
            var font = Resources.Load<Font>(path);
            TMP_FontAsset asset = null;
            if (font != null)
            {
                asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
            }
            if (asset == null) asset = TMP_Settings.defaultFontAsset;
            _fonts[w] = asset;
        }

        public TMP_FontAsset Font(Weight w) => _fonts.TryGetValue(w, out var f) && f != null ? f : _fonts[Weight.Regular];

        // ── Theming ──────────────────────────────────────────────────────────────────
        public Color Resolve(Role r)
        {
            var t = Theme;
            switch (r)
            {
                case Role.Text: return t.Text;
                case Role.TextMuted: return t.TextMuted;
                case Role.Surface: return t.Surface;
                case Role.SurfaceStroke: return t.SurfaceStroke;
                case Role.Primary: return t.ButtonPrimary;
                case Role.PrimaryText: return t.ButtonPrimaryText;
                case Role.Accent: return t.Accent;
                case Role.Danger: return t.Danger;
                case Role.Hint: return t.Hint;
                case Role.Ink1: return t.Inks[1];
                case Role.Scrim: return t.Scrim;
                case Role.Background: return t.Background;
                case Role.Success: return t.Success;
                case Role.Shadow: return t.IsDark ? new Color(0f, 0f, 0f, 2.5f) : new Color(0.08f, 0.1f, 0.16f, 1f);
                default: return Color.white;
            }
        }

        public T Paint<T>(T g, Role r, float alpha = 1f) where T : Graphic
        {
            if (r == Role.None) return g; // explicitly coloured by its owner; never re-themed
            _themed.Add((g, r, alpha));
            var c = Resolve(r);
            c.a *= alpha;
            g.color = c;
            return g;
        }

        public void SetRole(Graphic g, Role r, float alpha = 1f)
        {
            for (int i = 0; i < _themed.Count; i++)
            {
                if (_themed[i].g == g)
                {
                    _themed[i] = (g, r, alpha);
                    break;
                }
            }
            var c = Resolve(r);
            c.a *= alpha;
            g.color = c;
        }

        public void ApplyTheme(ThemePalette theme)
        {
            Theme = theme;
            for (int i = _themed.Count - 1; i >= 0; i--)
            {
                var (g, r, a) = _themed[i];
                if (g == null)
                {
                    _themed.RemoveAt(i);
                    continue;
                }
                var c = Resolve(r);
                c.a *= a;
                g.color = c;
            }
        }

        // ── Primitives ───────────────────────────────────────────────────────────────
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        /// <summary>Anchor + pivot at (ax, ay), positioned at (x, y) with size (w, h).</summary>
        public static RectTransform Place(RectTransform rt, float ax, float ay, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(ax, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public Image Box(string name, Transform parent, Sprite sprite, Role role, float alpha = 1f, float ppuMultiplier = 1f)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
            img.raycastTarget = false;
            Paint(img, role, alpha);
            return img;
        }

        public Image Icon(string name, Transform parent, Sprite sprite, Role role, float size, float alpha = 1f)
        {
            var img = Box(name, parent, sprite, role, alpha);
            img.preserveAspect = true;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        public TextMeshProUGUI Text(string name, Transform parent, string text, float size, Weight weight, Role role,
            TextAlignmentOptions align = TextAlignmentOptions.Center, float tracking = 0f, float alpha = 1f)
        {
            var rt = Rect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = Font(weight);
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.characterSpacing = tracking;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            Paint(tmp, role, alpha);
            return tmp;
        }

        /// <summary>A soft drop shadow placed behind a card (rendered as a feathered 9-slice).</summary>
        public Image Shadow(Transform parentOfCard, RectTransform card, float spread = 28f, float yOffset = -10f, float alpha = 0.10f)
        {
            var img = Box("Shadow", parentOfCard, Sprites.Shadow, Role.Shadow, alpha);
            var rt = img.rectTransform;
            rt.anchorMin = card.anchorMin;
            rt.anchorMax = card.anchorMax;
            rt.pivot = card.pivot;
            rt.anchoredPosition = card.anchoredPosition + new Vector2(0, yOffset);
            rt.sizeDelta = card.sizeDelta + new Vector2(spread * 2, spread * 2);
            rt.SetSiblingIndex(card.GetSiblingIndex());
            return img;
        }

        // ── Buttons ──────────────────────────────────────────────────────────────────
        public Button Button(string name, Transform parent, Sprite bg, Role bgRole, Action onClick, float bgAlpha = 1f)
        {
            var img = Box(name, parent, bg, bgRole, bgAlpha);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                OnClick?.Invoke();
                onClick?.Invoke();
            });
            img.gameObject.AddComponent<PressFx>();
            return btn;
        }

        public Button PrimaryButton(string name, Transform parent, string label, Sprite icon, Action onClick)
        {
            var b = Button(name, parent, Sprites.Pill, Role.Primary, onClick);
            Content(b.transform, label, icon, 46, 46, Role.PrimaryText);
            return b;
        }

        public Button SoftButton(string name, Transform parent, string label, Sprite icon, Action onClick, float fontSize = 40)
        {
            var b = Button(name, parent, Sprites.Pill, Role.Surface, onClick);
            Stroke(b.transform, Sprites.Pill);
            Content(b.transform, label, icon, fontSize, 42, Role.Text);
            return b;
        }

        /// <summary>Icon + label centred as one optical unit via a layout group.</summary>
        private void Content(Transform owner, string label, Sprite icon, float fontSize, float iconSize, Role role)
        {
            var row = Rect("Content", owner);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f);
            row.pivot = new Vector2(0.5f, 0.5f);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.spacing = 18;
            h.childControlWidth = true;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            var fit = row.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            row.sizeDelta = new Vector2(0, 80);
            if (icon != null)
            {
                var ic = Icon("Icon", row, icon, role, iconSize);
                var le = ic.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = iconSize;
                le.preferredHeight = iconSize;
            }
            var lbl = Text("Label", row, label, fontSize, Weight.Medium, role);
            lbl.rectTransform.sizeDelta = new Vector2(10, 80);
        }

        public Button IconButton(string name, Transform parent, Sprite icon, Action onClick, float size = 112, float iconSize = 52)
        {
            var b = Button(name, parent, Sprites.Circle, Role.Surface, onClick);
            b.GetComponent<RectTransform>().sizeDelta = new Vector2(size, size);
            Stroke(b.transform, Sprites.Circle);
            var ic = Icon("Icon", b.transform, icon, Role.Text, iconSize);
            ic.rectTransform.anchoredPosition = Vector2.zero;
            return b;
        }

        /// <summary>Hairline outline drawn as a slightly larger tinted copy behind the surface.</summary>
        public void Stroke(Transform owner, Sprite sprite)
        {
            var img = Box("Hairline", owner, sprite, Role.SurfaceStroke);
            var rt = img.rectTransform;
            Stretch(rt, -2, -2, -2, -2);
            rt.SetAsFirstSibling();
            // Put it behind the owner's own graphic by moving it to the owner's parent.
            var parent = owner.parent;
            rt.SetParent(parent, true);
            rt.SetSiblingIndex(owner.GetSiblingIndex());
            var follow = img.gameObject.AddComponent<FollowRect>();
            follow.Target = (RectTransform)owner;
            follow.Pad = 2.5f;
        }

        // ── Motion ───────────────────────────────────────────────────────────────────
        public static IEnumerator Tween(float duration, Func<float, float> ease, Action<float> step, Action done = null)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                step(ease(Mathf.Clamp01(t / duration)));
                yield return null;
            }
            step(1f);
            done?.Invoke();
        }
    }

    /// <summary>Tactile press response: quick squash on press, soft overshoot on release.</summary>
    public sealed class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private float _target = 1f, _scale = 1f, _vel;

        public void OnPointerDown(PointerEventData e) => _target = 0.95f;
        public void OnPointerUp(PointerEventData e) => _target = 1f;
        public void OnPointerExit(PointerEventData e) => _target = 1f;

        private void Update()
        {
            // Critically-damped-ish spring for a tactile, non-linear feel.
            float k = 520f, d = 26f;
            float a = (_target - _scale) * k - _vel * d;
            _vel += a * Time.unscaledDeltaTime;
            _scale += _vel * Time.unscaledDeltaTime;
            if (Mathf.Abs(_scale - 1f) < 0.0005f && Mathf.Abs(_vel) < 0.0005f && _target >= 1f) _scale = 1f;
            transform.localScale = new Vector3(_scale, _scale, 1f);
        }
    }

    /// <summary>Keeps a decoration rect aligned to a target rect (incl. its press scale).</summary>
    public sealed class FollowRect : MonoBehaviour
    {
        public RectTransform Target;
        public float Pad;
        private RectTransform _rt;

        private void LateUpdate()
        {
            if (Target == null)
            {
                Destroy(gameObject);
                return;
            }
            if (_rt == null) _rt = (RectTransform)transform;
            _rt.anchorMin = Target.anchorMin;
            _rt.anchorMax = Target.anchorMax;
            _rt.pivot = Target.pivot;
            _rt.anchoredPosition = Target.anchoredPosition;
            _rt.sizeDelta = Target.sizeDelta + new Vector2(Pad * 2, Pad * 2);
            _rt.localScale = Target.localScale;
            var img = GetComponent<Graphic>();
            if (img != null) img.enabled = Target.gameObject.activeInHierarchy;
        }
    }
}
