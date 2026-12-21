using System.Collections.Generic;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Top-center event banner: a bold title, a dim subtitle and a colored accent bar.
    /// Plain C# view - the Hud facade owns the Canvas and EventSystem; this class only builds
    /// under the root it is given. Announcements queue and play one at a time, 2.5 seconds each
    /// with a fade in / out. Call <see cref="Tick()"/> once per frame from the Hud.
    /// </summary>
    public sealed class AnnouncerView
    {
        struct Entry
        {
            public string Title;
            public string Subtitle;
            public Color Color;
        }

        /// <summary>Total lifetime of one banner, including fades.</summary>
        public const float BannerSeconds = 2.5f;
        const float FadeInSeconds = 0.15f;
        const float FadeOutSeconds = 0.3f;
        const float HoldSeconds = BannerSeconds - FadeInSeconds - FadeOutSeconds;
        const float SlideDistance = 10f;
        const int MaxQueued = 8;

        readonly Queue<Entry> _queue = new Queue<Entry>();

        RectTransform _root;
        CanvasGroup _group;
        Image _accentBar;
        Image _accentGlow;
        Text _title;
        Text _subtitle;
        Vector2 _restPosition;

        Entry _current;
        float _elapsed;
        bool _playing;
        bool _visible = true;

        /// <summary>The banner's rect under the HUD root; hide it with <see cref="SetVisible"/>.</summary>
        public RectTransform Root => _root;

        /// <summary>True while a banner is on screen (fading in, holding or fading out).</summary>
        public bool IsPlaying => _playing;

        /// <summary>How many announcements are waiting behind the current one.</summary>
        public int PendingCount => _queue.Count;

        /// <summary>Current banner opacity, 0-1; useful for tests and debug overlays.</summary>
        public float CurrentAlpha => _group != null ? _group.alpha : 0f;

        public AnnouncerView(Transform root, Font font)
        {
            if (root == null) return;

            _root = MakeRect("Announcer", root);
            _restPosition = new Vector2(0f, -196f);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 1f);
            _root.pivot = new Vector2(0.5f, 1f);
            _root.anchoredPosition = _restPosition;
            _root.sizeDelta = new Vector2(760f, 104f);

            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            RectTransform panel = MakeRect("Panel", _root);
            Stretch(panel);
            var background = panel.gameObject.AddComponent<Image>();
            ApplyArt(background, "banner", Color.white);
            background.raycastTarget = false;

            _accentGlow = MakeLeftStrip("AccentGlow", _root, 26f, 18f, Palette.A(Color.white, 0.18f));
            _accentBar = MakeLeftStrip("AccentBar", _root, 6f, 22f, Color.white);

            _title = MakeText(_root, "Title", "", 34, Color.white, TextAnchor.MiddleLeft, font);
            _title.fontStyle = FontStyle.Bold;
            AddDepth(_title, new Color(0f, 0f, 0f, 0.9f), false);
            PlaceTopLeft((RectTransform)_title.transform, new Vector2(40f, -14f), new Vector2(680f, 42f));

            _subtitle = MakeText(_root, "Subtitle", "", 16, Palette.A(Color.white, 0.65f), TextAnchor.MiddleLeft, font);
            PlaceTopLeft((RectTransform)_subtitle.transform, new Vector2(41f, -56f), new Vector2(680f, 26f));
        }

        static Image MakeLeftStrip(string name, Transform parent, float width, float verticalMargin, Color color)
        {
            RectTransform rt = MakeRect(name, parent);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(18f, verticalMargin);
            rt.offsetMax = new Vector2(18f + width, -verticalMargin);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Square();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void PlaceTopLeft(RectTransform rt, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        // ------------------------------------------------------------ announce

        /// <summary>Queues a banner. Empty titles are ignored; the queue is capped at 8.</summary>
        public void Announce(string title, string subtitle, Color color)
        {
            if (string.IsNullOrEmpty(title)) return;
            if (_queue.Count >= MaxQueued) _queue.Dequeue();
            _queue.Enqueue(new Entry { Title = title, Subtitle = subtitle ?? "", Color = color });
        }

        /// <summary>Advances the queue with unscaled time; safe to call every frame.</summary>
        public void Tick() => Tick(Time.unscaledDeltaTime);

        /// <summary>Explicit-step version of <see cref="Tick()"/> for tests and scripted playback.</summary>
        public void Tick(float dt)
        {
            if (_root == null || !_visible) return;

            if (!_playing)
            {
                if (_queue.Count == 0) return;
                _current = _queue.Dequeue();
                Present(_current);
                _elapsed = 0f;
                _playing = true;
            }

            _elapsed += Mathf.Max(0f, dt);

            float alpha;
            float lift;
            if (_elapsed < FadeInSeconds)
            {
                float t = Smooth(_elapsed / FadeInSeconds);
                alpha = t;
                lift = (1f - t) * SlideDistance;
            }
            else if (_elapsed < FadeInSeconds + HoldSeconds)
            {
                alpha = 1f;
                lift = 0f;
            }
            else
            {
                float t = Smooth((_elapsed - FadeInSeconds - HoldSeconds) / FadeOutSeconds);
                alpha = 1f - t;
                lift = 0f;
            }

            _group.alpha = Mathf.Clamp01(alpha);
            _root.anchoredPosition = _restPosition + new Vector2(0f, lift);

            if (_elapsed >= BannerSeconds)
            {
                _playing = false;
                _group.alpha = 0f;
                _root.anchoredPosition = _restPosition;
            }
        }

        /// <summary>Shows or hides the banner without touching the rest of the HUD.</summary>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_root != null) _root.gameObject.SetActive(visible);
        }

        /// <summary>Drops the current banner and everything queued (stage changes, run restart).</summary>
        public void Clear()
        {
            _queue.Clear();
            _playing = false;
            _elapsed = 0f;
            if (_group != null) _group.alpha = 0f;
            if (_root != null) _root.anchoredPosition = _restPosition;
        }

        // --------------------------------------------------------------- build

        void Present(Entry entry)
        {
            _title.text = entry.Title ?? "";
            _subtitle.text = entry.Subtitle ?? "";
            _accentBar.color = entry.Color;
            _accentGlow.color = Palette.A(entry.Color, 0.18f);
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
