using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Reusable scrollable grid / list built on a masked ScrollRect with automatic layout.
    /// Cells are pooled: ten or two hundred quests, unlocks or items reuse the same code path,
    /// the content grows with the data and nothing ever overflows off-screen.
    /// </summary>
    public sealed class UiScrollGrid
    {
        readonly List<RectTransform> _cells = new List<RectTransform>();
        readonly ScrollRect _scroll;
        readonly RectTransform _content;
        readonly GridLayoutGroup _grid;

        public ScrollRect Scroll => _scroll;
        public RectTransform Content => _content;
        public int CellCount => _cells.Count;

        /// <param name="parent">Owner transform; the grid fills the given anchor rectangle.</param>
        /// <param name="cellSize">Cell size in reference pixels.</param>
        /// <param name="columns">Fixed column count; use 1 for a plain vertical list.</param>
        public UiScrollGrid(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin,
            Vector2 offsetMax, Vector2 cellSize, Vector2 spacing, int columns, RectOffset padding = null)
        {
            RectTransform root = MakeRect("ScrollGrid", parent);
            root.anchorMin = anchorMin;
            root.anchorMax = anchorMax;
            root.offsetMin = offsetMin;
            root.offsetMax = offsetMax;

            _scroll = root.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 32f;
            _scroll.inertia = true;
            _scroll.decelerationRate = 0.135f;

            RectTransform viewport = MakeRect("Viewport", root);
            Stretch(viewport);
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.sprite = Square();
            viewportImage.color = new Color(0f, 0f, 0f, 0.16f);
            viewportImage.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            _scroll.viewport = viewport;

            _content = MakeRect("Content", viewport);
            _content.anchorMin = new Vector2(0, 1);
            _content.anchorMax = new Vector2(1, 1);
            _content.pivot = new Vector2(0.5f, 1);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;

            _grid = _content.gameObject.AddComponent<GridLayoutGroup>();
            _grid.cellSize = cellSize;
            _grid.spacing = spacing;
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.constraintCount = Mathf.Max(1, columns);
            _grid.padding = padding ?? new RectOffset(8, 8, 8, 8);
            _grid.childAlignment = TextAnchor.UpperCenter;

            var fitter = _content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll.content = _content;
        }

        /// <summary>
        /// Grows the pooled cells to <paramref name="count"/>, shows the first count and hides
        /// the rest. The factory receives the cell index and must return a child of <see cref="Content"/>.
        /// </summary>
        public void EnsureCount(int count, Func<int, RectTransform> factory)
        {
            if (factory == null) return;
            count = Mathf.Max(0, count);
            while (_cells.Count < count) _cells.Add(factory(_cells.Count));
            for (int i = 0; i < _cells.Count; i++)
            {
                if (_cells[i] != null) _cells[i].gameObject.SetActive(i < count);
            }
        }

        public RectTransform Cell(int index) =>
            index >= 0 && index < _cells.Count ? _cells[index] : null;
    }
}
