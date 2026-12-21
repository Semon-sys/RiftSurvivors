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

        /// <summary>9-slice borders in source pixels: (left, bottom, right, top).</summary>
        static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "panel_dark", new Vector4(18, 18, 18, 18) },
            { "panel_wood", new Vector4(18, 18, 18, 18) },
            { "panel_slot", new Vector4(8, 8, 8, 8) },
            { "button_gold", new Vector4(12, 12, 12, 12) },
            { "button_gold_hover", new Vector4(12, 12, 12, 12) },
            { "button_gold_pressed", new Vector4(12, 12, 12, 12) },
            { "button_cyan", new Vector4(12, 12, 12, 12) },
            { "button_cyan_hover", new Vector4(12, 12, 12, 12) },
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

            if (sprite == null) sprite = UiFactory.Square();
            Cache[name] = sprite;
            return sprite;
        }

        /// <summary>True when the generated texture exists for this name.</summary>
        public static bool Exists(string name) => Resources.Load<Texture2D>(Root + name) != null;

        /// <summary>Slice border for a named texture; zero for icons and unknown names.</summary>
        public static Vector4 BorderOf(string name) =>
            Borders.TryGetValue(name, out Vector4 border) ? border : Vector4.zero;

        /// <summary>Icon shorthand; icons are plain 32x32 sprites with no slice border.</summary>
        public static Sprite Icon(string name) => Load(name);

        /// <summary>Rarity card frame, for example "card_rare".</summary>
        public static Sprite Card(RiftSurvivors.Content.RarityTier tier) =>
            Load("card_" + tier.ToString().ToLowerInvariant());

        /// <summary>Drops the cache (domain reload / tests that swap Resources).</summary>
        public static void ClearCache() => Cache.Clear();
    }
}
