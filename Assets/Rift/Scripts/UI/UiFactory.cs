using System.Collections.Generic;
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

        // ------------------------------------------------------------ pointer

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
    }
}
