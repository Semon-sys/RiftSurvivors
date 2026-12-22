using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Single floating tooltip panel shared by every interactive element. It is created
    /// lazily under the canvas root and its position is clamped inside the canvas bounds,
    /// so a tooltip near a screen edge can never be cut off.
    /// </summary>
    public sealed class UiTooltip : MonoBehaviour
    {
        const float MaxWidth = 420f;

        static UiTooltip _instance;

        RectTransform _root;
        RectTransform _canvasRect;
        Text _label;
        CanvasGroup _group;

        /// <summary>Creates (or returns) the tooltip panel under a canvas root.</summary>
        public static UiTooltip Ensure(Transform canvasRoot, Font font)
        {
            if (_instance != null) return _instance;
            if (canvasRoot == null) return null;

            RectTransform root = MakeRect("UiTooltip", canvasRoot);
            root.SetAsLastSibling();
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0f, 1f);
            root.sizeDelta = new Vector2(MaxWidth, 44f);

            var panel = root.gameObject.AddComponent<Image>();
            ApplyArt(panel, "panel_dark", Color.white);
            panel.raycastTarget = false;

            var tooltip = root.gameObject.AddComponent<UiTooltip>();
            tooltip._root = root;
            tooltip._canvasRect = canvasRoot as RectTransform;
            tooltip._group = root.gameObject.AddComponent<CanvasGroup>();
            tooltip._group.blocksRaycasts = false;
            tooltip._group.interactable = false;

            tooltip._label = MakeText(root, "Label", "", 16, Color.white, TextAnchor.MiddleLeft, font);
            RectTransform labelRt = (RectTransform)tooltip._label.transform;
            Stretch(labelRt);
            labelRt.offsetMin = new Vector2(14, 6);
            labelRt.offsetMax = new Vector2(-14, -6);
            tooltip._label.horizontalOverflow = HorizontalWrapMode.Wrap;
            tooltip._label.verticalOverflow = VerticalWrapMode.Overflow;

            tooltip.Hide();
            _instance = tooltip;
            return tooltip;
        }

        /// <summary>Shows a tooltip for a screen position, creating the panel when needed.</summary>
        public static void ShowText(Transform canvasRoot, Font font, string text, Vector2 screenPosition)
        {
            UiTooltip tooltip = Ensure(canvasRoot, font);
            if (tooltip != null) tooltip.Show(text, screenPosition);
        }

        /// <summary>Hides the shared tooltip (safe when none exists).</summary>
        public static void HideAll()
        {
            if (_instance != null) _instance.Hide();
        }

        void Show(string text, Vector2 screenPosition)
        {
            if (string.IsNullOrEmpty(text) || _root == null) return;

            _root.gameObject.SetActive(true);
            _label.text = text;
            float height = Mathf.Clamp(_label.preferredHeight + 12f, 40f, 140f);
            _root.sizeDelta = new Vector2(MaxWidth, height);

            Vector2 local = screenPosition;
            if (_canvasRect != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _canvasRect, screenPosition, null, out Vector2 converted))
            {
                local = converted;
            }

            Vector2 min = _canvasRect != null ? _canvasRect.rect.min : new Vector2(-960, -540);
            Vector2 max = _canvasRect != null ? _canvasRect.rect.max : new Vector2(960, 540);
            Vector2 size = _root.sizeDelta;
            float x = Mathf.Clamp(local.x + 18f, min.x + 8f, max.x - size.x - 8f);
            float y = Mathf.Clamp(local.y - 12f, min.y + size.y + 8f, max.y - 8f);
            _root.anchoredPosition = new Vector2(x, y);
        }

        void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }
    }
}
