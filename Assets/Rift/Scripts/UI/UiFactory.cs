using System.Collections.Generic;
using System.Text.RegularExpressions;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RiftSurvivors.UI
{
    /// <summary>Shared uGUI builders for the code-only HUD: rects, text, layout, sprites and pointer wiring.</summary>
    public static class UiFactory
    {
        static Sprite _square;

        /// <summary>1x1 white sprite shared by every flat panel, bar and heart.</summary>
        public static Sprite Square()
        {
            if (_square != null) return _square;
            _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            return _square;
        }

        public static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Text MakeText(Transform parent, string name, string content, int size, Color color, TextAnchor anchor, Font font)
        {
            var rt = MakeRect(name, parent);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static void AddGlow(Text text, Color color)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Palette.A(color, 0.8f);
            outline.effectDistance = new Vector2(3, -3);
            var outline2 = text.gameObject.AddComponent<Outline>();
            outline2.effectColor = Palette.A(color, 0.35f);
            outline2.effectDistance = new Vector2(6, -6);
        }

        public static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static void Anchor(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        /// <summary>Anchor + pivot aware placement; Anchor() always uses a centered pivot.</summary>
        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        /// <summary>Top-left pinned placement, the common case for HUD corners.</summary>
        public static void TopLeft(RectTransform rt, float x, float y, float width, float height) =>
            Place(rt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(width, height));

        /// <summary>Full-screen tint. Raycasts stay off unless the caller wants a modal blocker.</summary>
        public static Image MakeBackdrop(Transform parent, Color color, bool blockRaycasts = false)
        {
            RectTransform rt = MakeRect("Backdrop", parent);
            Stretch(rt);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Square();
            image.color = color;
            image.raycastTarget = blockRaycasts;
            return image;
        }

        public static void Highlight(List<Text> options, int index)
        {
            for (int i = 0; i < options.Count; i++)
            {
                bool selected = i == index;
                options[i].color = selected ? Palette.Cyan : Palette.A(Color.white, 0.55f);
                options[i].fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        // ------------------------------------------------------------- layout

        /// <summary>Full-rect panel with a flat background image.</summary>
        public static RectTransform MakePanel(string name, Transform parent, Color color)
        {
            var rt = MakeRect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Square();
            image.color = color;
            return rt;
        }

        /// <summary>Text with an explicit anchor, position and size in one call.</summary>
        public static Text MakeTextAt(Transform parent, string name, string content, int size, Color color,
            TextAnchor align, Font font, Vector2 anchor, Vector2 position, Vector2 rectSize)
        {
            Text text = MakeText(parent, name, content, size, color, align, font);
            Anchor((RectTransform)text.transform, anchor, position, rectSize);
            return text;
        }

        /// <summary>Horizontal filled bar; returns the fill image so callers can drive fillAmount.</summary>
        public static Image MakeBar(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            Color background, Color fill)
        {
            var bg = MakeRect(name, parent);
            Anchor(bg, anchor, position, size);
            var bgImage = bg.gameObject.AddComponent<Image>();
            bgImage.sprite = Square();
            bgImage.color = background;
            bgImage.raycastTarget = false;

            var fillRt = MakeRect("Fill", bg);
            Stretch(fillRt);
            var fillImage = fillRt.gameObject.AddComponent<Image>();
            fillImage.sprite = Square();
            fillImage.color = fill;
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillAmount = 1f;
            fillImage.raycastTarget = false;
            return fillImage;
        }

        // ---------------------------------------------------------- chunky art

        /// <summary>Applies a generated UI texture to an image, slicing it when the texture has a border.</summary>
        public static Image ApplyArt(Image image, string art, Color tint)
        {
            if (image == null) return null;
            Sprite sprite = UiArt.Load(art);
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = tint;
            return image;
        }

        /// <summary>Rect carrying a sliced piece of the generated UI art; not clickable.</summary>
        public static Image MakeSliced(Transform parent, string name, string art, Color tint)
        {
            RectTransform rt = MakeRect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            ApplyArt(image, art, tint);
            image.raycastTarget = false;
            return image;
        }

        /// <summary>32x32 icon image (preserves aspect); not clickable.</summary>
        public static Image MakeIcon(Transform parent, string name, string art, Color tint,
            Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rt = MakeRect(name, parent);
            Anchor(rt, anchor, position, size);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = UiArt.Icon(art);
            image.color = tint;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Adds an Outline and a soft drop Shadow so bold text stays readable on any slab.</summary>
        public static void AddDepth(Text text, Color outline, bool shadow = true)
        {
            var outlineEffect = text.gameObject.AddComponent<Outline>();
            outlineEffect.effectColor = outline;
            outlineEffect.effectDistance = new Vector2(2f, -2f);
            if (!shadow) return;
            var shadowEffect = text.gameObject.AddComponent<Shadow>();
            shadowEffect.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadowEffect.effectDistance = new Vector2(4f, -4f);
        }

        /// <summary>Bold heading with outline + shadow.</summary>
        public static Text MakeHeading(Transform parent, string name, string content, int size, Color color,
            TextAnchor align, Font font)
        {
            Text text = MakeText(parent, name, content, size, color, align, font);
            text.fontStyle = FontStyle.Bold;
            AddDepth(text, new Color(0.02f, 0.01f, 0.05f, 0.95f));
            return text;
        }

        /// <summary>Heading with an explicit anchor, position and size.</summary>
        public static Text MakeHeadingAt(Transform parent, string name, string content, int size, Color color,
            TextAnchor align, Font font, Vector2 anchor, Vector2 position, Vector2 rectSize)
        {
            Text text = MakeHeading(parent, name, content, size, color, align, font);
            Anchor((RectTransform)text.transform, anchor, position, rectSize);
            return text;
        }

        /// <summary>
        /// Hover feedback for clickable rows, cards and buttons: the target pops to
        /// <paramref name="scale"/> and the visual brightens, restoring on pointer exit.
        /// </summary>
        public static void AddHoverPop(RectTransform target, Graphic visual, float scale = 1.04f)
        {
            if (target == null) return;
            Color saved = default;
            Color hovered = default;
            EventTrigger trigger = target.GetComponent<EventTrigger>();
            if (trigger == null) trigger = target.gameObject.AddComponent<EventTrigger>();

            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                target.localScale = Vector3.one * scale;
                if (visual == null) return;
                saved = visual.color;
                hovered = Brighten(saved);
                visual.color = hovered;
            });
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                target.localScale = Vector3.one;
                // Only restore when nothing else (e.g. a selection refresh) recolored it meanwhile.
                if (visual != null && visual.color == hovered) visual.color = saved;
            });
            trigger.triggers.Add(exit);
        }

        /// <summary>
        /// Clickable framed row: sliced background, padded label, click relay and hover pop.
        /// Returns the label so callers can restyle it when their selection changes.
        /// </summary>
        public static Text MakeMenuRow(Transform parent, string name, string content, int size, Font font,
            Vector2 anchor, Vector2 position, Vector2 rectSize, string art, Color tint, Color textColor,
            System.Action onClick, TextAnchor align = TextAnchor.MiddleCenter, float padding = 26f)
        {
            RectTransform row = MakeRect(name, parent);
            Anchor(row, anchor, position, rectSize);

            var background = row.gameObject.AddComponent<Image>();
            ApplyArt(background, art, tint);
            background.raycastTarget = true;

            if (onClick != null)
            {
                var relay = row.gameObject.AddComponent<UiClickRelay>();
                relay.OnClick = onClick;
            }
            AddHoverPop(row, background);

            Text label = MakeText(row, "Label", content, size, textColor, align, font);
            RectTransform labelRect = (RectTransform)label.transform;
            Stretch(labelRect);
            labelRect.offsetMin = new Vector2(padding, 0f);
            labelRect.offsetMax = new Vector2(-padding, 0f);
            return label;
        }

        /// <summary>Framed progress bar backed by a generated bar texture; returns the fill image.</summary>
        public static Image MakeArtBar(Transform parent, string name, string art, Vector2 anchor, Vector2 position,
            Vector2 size, Color background)
        {
            RectTransform root = MakeRect(name, parent);
            Anchor(root, anchor, position, size);

            var back = root.gameObject.AddComponent<Image>();
            back.sprite = Square();
            back.color = background;
            back.raycastTarget = false;

            RectTransform fillRect = MakeRect("Fill", root);
            Stretch(fillRect);
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);

            var fill = fillRect.gameObject.AddComponent<Image>();
            fill.sprite = UiArt.Load(art);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
            fill.raycastTarget = false;
            return fill;
        }

        /// <summary>Framed chip with a leading icon; returns the value label inside it.</summary>
        public static Text MakeChip(Transform parent, string name, string icon, Color accent, Vector2 anchor,
            Vector2 position, Vector2 size, Font font, TextAnchor align = TextAnchor.MiddleLeft)
        {
            Image chip = MakeSliced(parent, name, "panel_dark", Color.white);
            Anchor(chip.rectTransform, anchor, position, size);

            bool hasIcon = !string.IsNullOrEmpty(icon);
            if (hasIcon)
                MakeIcon(chip.transform, "Icon", icon, accent, new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(28, 28));

            Text text = MakeText(chip.transform, "Value", "", 22, Color.white, align, font);
            RectTransform rt = (RectTransform)text.transform;
            Stretch(rt);
            rt.offsetMin = new Vector2(hasIcon ? 46 : 14, 0);
            rt.offsetMax = new Vector2(-12, 0);
            text.fontStyle = FontStyle.Bold;
            AddDepth(text, new Color(0f, 0f, 0f, 0.85f), false);
            return text;
        }

        // ------------------------------------------------------------ pointer

        /// <summary>
        /// Swaps a button's sliced art between normal / hover / pressed states and pops its scale.
        /// Reuses any EventTrigger already on the target, so it combines with hover color helpers.
        /// </summary>
        public static void AddArtStates(RectTransform target, Image background, string normal, string hover,
            string pressed = null)
        {
            if (target == null || background == null) return;
            EventTrigger trigger = target.GetComponent<EventTrigger>();
            if (trigger == null) trigger = target.gameObject.AddComponent<EventTrigger>();

            void Add(EventTriggerType type, System.Action action)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(_ => action());
                trigger.triggers.Add(entry);
            }

            Add(EventTriggerType.PointerEnter, () =>
            {
                ApplyArt(background, hover, background.color);
                target.localScale = Vector3.one * 1.05f;
            });
            Add(EventTriggerType.PointerExit, () =>
            {
                ApplyArt(background, normal, background.color);
                target.localScale = Vector3.one;
            });
            if (!string.IsNullOrEmpty(pressed))
            {
                Add(EventTriggerType.PointerDown, () =>
                {
                    ApplyArt(background, pressed, background.color);
                    target.localScale = Vector3.one * 0.97f;
                });
                Add(EventTriggerType.PointerUp, () =>
                {
                    ApplyArt(background, hover, background.color);
                    target.localScale = Vector3.one * 1.05f;
                });
            }
        }

        /// <summary>Makes a text clickable and adds hover brightening.</summary>
        public static void MakeClickable(Text text, System.Action onClick)
        {
            MakeClickable((Graphic)text, onClick);
            AddHover(text);
        }

        public static void MakeClickable(Graphic graphic, System.Action onClick)
        {
            graphic.raycastTarget = true;
            var relay = graphic.gameObject.AddComponent<UiClickRelay>();
            relay.OnClick = onClick;
        }

        /// <summary>Brightens the text while the pointer is over it and restores its normal color on exit.</summary>
        public static void AddHover(Text text)
        {
            Color normal = text.color;
            Color hovered = text.color;
            var trigger = text.gameObject.AddComponent<EventTrigger>();

            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                normal = text.color;
                hovered = Brighten(normal);
                text.color = hovered;
            });
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                // Only restore when nothing else (e.g. Highlight) recolored the text meanwhile.
                if (text.color == hovered) text.color = normal;
            });
            trigger.triggers.Add(exit);
        }

        public static Color Brighten(Color color) => new Color(
            Mathf.Lerp(color.r, 1f, 0.5f),
            Mathf.Lerp(color.g, 1f, 0.5f),
            Mathf.Lerp(color.b, 1f, 0.5f),
            color.a);

        // ----------------------------------------------------------- language

        static readonly (string Pattern, string Replacement)[] LolTerms =
        {
            (@"\bDRAKES?\b", "WYRM"),
            (@"\bSUMMONERS?\b", "SPELL"),
            (@"\bKEYSTONES?\b", "SIGIL"),
            (@"\bHASTE\b", "FURY"),
            (@"\bJUNGLE\b", "WILDS"),
            (@"\bCAMPS?\b", "DEN"),
            (@"\bBRUSH\b", "SHADOW"),
            (@"\bFORGED?\b", "CRAFTED"),
        };

        /// <summary>
        /// Replaces leftover MOBA vocabulary in text that arrives from gameplay code with
        /// Rift-flavoured words, so no LoL label can reach the screen even from a stale call site.
        /// </summary>
        public static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            for (int i = 0; i < LolTerms.Length; i++)
                text = Regex.Replace(text, LolTerms[i].Pattern, LolTerms[i].Replacement, RegexOptions.IgnoreCase);
            return text;
        }
    }
}
