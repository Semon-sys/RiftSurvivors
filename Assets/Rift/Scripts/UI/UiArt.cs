using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Loads the generated pixel-art UI textures from Resources/Art/UI and turns them into
    /// sprites. Nine-slice pieces carry their border in source pixels so uGUI can stretch
    /// them without smearing the chunky frame; icons load as plain full-rect sprites.
    /// Missing art falls back to the shared white square so the UI never renders empty.
    /// </summary>
    public static class UiArt
    {
        /// <summary>Resources folder the generated art lives in (see Tools/AssetGen/generate_ui_art.py).</summary>
        public const string Root = "Art/UI/";

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> FallbackCache = new Dictionary<string, Sprite>();

        /// <summary>9-slice borders in source pixels: (left, bottom, right, top).</summary>
        static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "panel_dark", new Vector4(18, 18, 18, 18) },
            { "panel_wood", new Vector4(18, 18, 18, 18) },
            { "panel_well", new Vector4(18, 18, 18, 18) },
            { "panel_slot", new Vector4(8, 8, 8, 8) },
            { "button_gold", new Vector4(12, 12, 12, 12) },
            { "button_gold_hover", new Vector4(12, 12, 12, 12) },
            { "button_gold_pressed", new Vector4(12, 12, 12, 12) },
            { "button_cyan", new Vector4(12, 12, 12, 12) },
            { "button_cyan_hover", new Vector4(12, 12, 12, 12) },
            { "button_danger", new Vector4(12, 12, 12, 12) },
            { "button_disabled", new Vector4(12, 12, 12, 12) },
            { "banner", new Vector4(32, 14, 32, 14) },
            { "minimap_frame", new Vector4(12, 12, 12, 12) },
            { "card_common", new Vector4(22, 22, 22, 22) },
            { "card_uncommon", new Vector4(22, 22, 22, 22) },
            { "card_rare", new Vector4(22, 22, 22, 22) },
            { "card_epic", new Vector4(22, 22, 22, 22) },
            { "card_legendary", new Vector4(22, 22, 22, 22) }
        };

        /// <summary>Loads (and caches) one UI sprite by file name, for example "panel_dark".</summary>
        public static Sprite Load(string name)
        {
            if (string.IsNullOrEmpty(name)) return UiFactory.Square();
            if (Cache.TryGetValue(name, out Sprite cached) && cached != null) return cached;

            Sprite sprite = null;
            Texture2D texture = Resources.Load<Texture2D>(Root + name);
            if (texture != null)
            {
                // Keep the art crisp regardless of the importer settings on disk.
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.anisoLevel = 0;

                Vector4 border = Borders.TryGetValue(name, out Vector4 b) ? b : Vector4.zero;
                sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
                sprite.name = name;
            }

            if (sprite == null) return UiFactory.Square();
            Cache[name] = sprite;
            return sprite;
        }

        /// <summary>True when the generated texture exists for this name.</summary>
        public static bool Exists(string name) => Resources.Load<Texture2D>(Root + name) != null;

        /// <summary>Slice border for a named texture; zero for icons and unknown names.</summary>
        public static Vector4 BorderOf(string name) =>
            Borders.TryGetValue(name, out Vector4 border) ? border : Vector4.zero;

        /// <summary>
        /// Icon shorthand. Unknown ids get a deterministic styled badge (accent derived from the
        /// name) instead of a bare white square, so future items never look broken.
        /// </summary>
        public static Sprite Icon(string name)
        {
            Sprite sprite = Load(name);
            if (sprite != UiFactory.Square()) return sprite;

            name = string.IsNullOrEmpty(name) ? "icon" : name;
            if (FallbackCache.TryGetValue(name, out Sprite cached) && cached != null) return cached;

            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0
            };

            Color accent = Color.HSVToRGB(Mathf.Abs(name.GetHashCode() % 360) / 360f, 0.62f, 0.9f);
            Color ink = new Color(0.035f, 0.028f, 0.055f, 1f);
            Color face = new Color(0.09f, 0.10f, 0.16f, 1f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                    Color color = edge < 2 ? ink : edge < 4 ? accent : face;
                    int dx = Mathf.Abs(x - size / 2);
                    int dy = Mathf.Abs(y - size / 2);
                    if (dx + dy < 7) color = accent;
                    else if (dx + dy < 9) color = ink;
                    pixels[y * size + x] = color;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false);
            Sprite badge = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0u, SpriteMeshType.FullRect);
            badge.name = "fallback_" + name;
            FallbackCache[name] = badge;
            return badge;
        }

        /// <summary>Rarity card frame, for example "card_rare".</summary>
        public static Sprite Card(RiftSurvivors.Content.RarityTier tier) =>
            Load("card_" + tier.ToString().ToLowerInvariant());

        /// <summary>Drops the caches (domain reload / tests that swap Resources).</summary>
        public static void ClearCache()
        {
            Cache.Clear();
            FallbackCache.Clear();
        }
    }
}
