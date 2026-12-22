using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Layout-driven builders shared by every screen: regions, layout groups, panels, labels,
    /// icon slots, progress bars, keycaps, buttons and header ribbons. New features compose
    /// these instead of hard-coding positions, so screens grow with their content.
    /// </summary>
    public static class UiPrimitives
    {
        // ---------------------------------------------------------------- regions

        /// <summary>Full-stretch region under a parent.</summary>
        public static RectTransform Region(string name, Transform parent)
        {
            RectTransform rt = MakeRect(name, parent);
            Stretch(rt);
            return rt;
        }

        /// <summary>Region pinned to an anchor rectangle with explicit offsets.</summary>
        public static RectTransform Region(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform rt = MakeRect(name, parent);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        // ----------------------------------------------------------- layout groups

        public static VerticalLayoutGroup Column(Transform parent, string name, RectOffset padding = null,
            float spacing = UiTheme.S2, TextAnchor align = TextAnchor.UpperCenter)
        {
            RectTransform rt = MakeRect(name, parent);
            var group = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            group.padding = padding ?? new RectOffset(0, 0, 0, 0);
            group.spacing = spacing;
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            return group;
        }

        public static HorizontalLayoutGroup Row(Transform parent, string name, RectOffset padding = null,
            float spacing = UiTheme.S2, TextAnchor align = TextAnchor.MiddleLeft)
        {
            RectTransform rt = MakeRect(name, parent);
            var group = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.padding = padding ?? new RectOffset(0, 0, 0, 0);
            group.spacing = spacing;
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            return group;
        }

        public static GridLayoutGroup Grid(Transform parent, string name, Vector2 cellSize, Vector2 spacing,
            int columns, RectOffset padding = null)
        {
            RectTransform rt = MakeRect(name, parent);
            var group = rt.gameObject.AddComponent<GridLayoutGroup>();
            group.cellSize = cellSize;
            group.spacing = spacing;
            group.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            group.constraintCount = Mathf.Max(1, columns);
            group.padding = padding ?? new RectOffset(0, 0, 0, 0);
            group.childAlignment = TextAnchor.UpperCenter;
            return group;
        }

        /// <summary>Sizes a layout child. Pass -1 to leave a dimension unconstrained.</summary>
        public static LayoutElement Size(Component target, float preferredWidth = -1f, float preferredHeight = -1f,
            float flexibleWidth = -1f)
        {
            if (target == null) return null;
            LayoutElement element = target.gameObject.GetComponent<LayoutElement>();
            if (element == null) element = target.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = preferredWidth;
            element.preferredHeight = preferredHeight;
            element.flexibleWidth = flexibleWidth;
            return element;
        }

        // ----------------------------------------------------------------- pieces

        public static Image Panel(Transform parent, string name, bool wood = false, Color? tint = null)
        {
            Image image = MakeSliced(parent, name, wood ? "panel_wood" : "panel_dark", tint ?? Color.white);
            return image;
        }

        public static Text Label(Transform parent, string name, string content, int size, Color color,
            Font font, TextAnchor align = TextAnchor.MiddleLeft)
        {
            Text text = MakeText(parent, name, content, size, color, align, font);
            text.fontStyle = FontStyle.Bold;
            UiTheme.ApplyDepth(text, false);
            return text;
        }

        public static Text Heading(Transform parent, string name, string content, int size, Color color, Font font,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            Text text = MakeText(parent, name, content, size, color, align, font);
            text.fontStyle = FontStyle.Bold;
            UiTheme.ApplyDepth(text);
            return text;
        }

        /// <summary>Inset icon slot with an optional level badge. Returns the frame image.</summary>
        public static Image IconSlot(Transform parent, string icon, Color tint, Font font, int level = 0,
            float size = 46f)
        {
            Image frame = MakeSliced(parent, "Slot", "panel_slot", Color.white);
            Size(frame, size, size);
            MakeIcon(frame.transform, "Icon", icon, tint, new Vector2(0.5f, 0.5f), new Vector2(0, 2),
                new Vector2(size * 0.64f, size * 0.64f));

            if (level > 0 && font != null)
            {
                Text badge = MakeText(frame.transform, "Level", level.ToString(), 13, Color.white,
                    TextAnchor.LowerRight, font);
                RectTransform rt = (RectTransform)badge.transform;
                Stretch(rt);
                rt.offsetMin = new Vector2(2, 2);
                rt.offsetMax = new Vector2(-4, -2);
                badge.fontStyle = FontStyle.Bold;
                UiTheme.ApplyDepth(badge, false);
            }
            return frame;
        }

        /// <summary>Framed progress bar; returns the horizontal fill image.</summary>
        public static Image ProgressBar(Transform parent, string name, string art, float height, Color background)
        {
            RectTransform root = MakeRect(name, parent);
            Size(root, -1, height);

            var back = root.gameObject.AddComponent<Image>();
            back.sprite = Square();
            back.color = background;
            back.raycastTarget = false;

            RectTransform fillRt = MakeRect("Fill", root);
            Stretch(fillRt);
            fillRt.offsetMin = new Vector2(2, 2);
            fillRt.offsetMax = new Vector2(-2, -2);

            var fill = fillRt.gameObject.AddComponent<Image>();
            fill.sprite = UiArt.Load(art);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
            fill.raycastTarget = false;
            return fill;
        }

        /// <summary>Small keycap badge, for example [E] or [TAB].</summary>
        public static RectTransform Keycap(Transform parent, string key, Font font)
        {
            RectTransform rt = MakeRect("Keycap", parent);
            var bg = rt.gameObject.AddComponent<Image>();
            ApplyArt(bg, "panel_dark", Color.white);
            bg.raycastTarget = false;

            Text label = MakeText(rt, "Key", key, 14, UiTheme.Parchment, TextAnchor.MiddleCenter, font);
            Stretch((RectTransform)label.transform);
            label.fontStyle = FontStyle.Bold;
            return rt;
        }

        /// <summary>Chunky clickable button with hover / pressed art. Returns the background image.</summary>
        public static Image Button(Transform parent, string name, string label, Font font, Vector2 size,
            System.Action onClick, bool primary = false, bool enabled = true, bool danger = false)
        {
            RectTransform rt = MakeRect(name, parent);
            rt.sizeDelta = size;

            string normal = danger ? "button_danger" : primary ? "button_gold" : "button_cyan";
            string hover = danger ? "button_danger" : primary ? "button_gold_hover" : "button_cyan_hover";

            var bg = rt.gameObject.AddComponent<Image>();
            ApplyArt(bg, enabled ? normal : "button_disabled", Color.white);
            if (!enabled) bg.color = new Color(0.7f, 0.7f, 0.75f, 0.75f);

            // Molten-gold CTAs carry ink text; secondary and danger buttons keep bright text.
            Color labelColor = !enabled ? UiTheme.TextDisabled
                : primary && !danger ? UiTheme.Ink
                : UiTheme.Text;
            Text text = MakeText(rt, "Label", label, primary && !danger ? 30 : 24, labelColor,
                TextAnchor.MiddleCenter, font);
            Stretch((RectTransform)text.transform);
            text.fontStyle = FontStyle.Bold;
            UiTheme.ApplyDepth(text, !(primary && !danger));

            if (enabled && onClick != null)
            {
                var relay = rt.gameObject.AddComponent<UiClickRelay>();
                relay.OnClick = onClick;
                var interactive = UiInteractive.Attach(rt, bg, font);
                interactive.NormalArt = normal;
                interactive.HoverArt = hover;
                interactive.PressedArt = primary && !danger ? "button_gold_pressed" : null;
            }
            return bg;
        }

        /// <summary>Ribboned screen header with a glowing title. Returns the title text.</summary>
        public static Text HeaderRibbon(Transform parent, string title, Font font, Color glow, float y = 424f,
            float width = 720f)
        {
            Image ribbon = MakeSliced(parent, title + "Ribbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(width, 104));

            Text heading = MakeHeadingAt(parent, title + "Title", title, UiTheme.H1, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, y + 4),
                new Vector2(width + 480, 80));
            UiTheme.ApplyGlow(heading, glow);
            return heading;
        }
    }
}
