using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Single source of truth for every UI value: colour roles, rarity palette, type scale,
    /// spacing, motion timings and depth presets. Views read tokens from here instead of
    /// carrying their own magic numbers, so a future restyle changes one file.
    ///
    /// Visual direction: "Sunlit Arcade Dungeon" - warm obsidian-plum panels with chunky ink
    /// outlines, molten-gold CTAs and rarity-coloured card frames. Exact hex values are kept
    /// as Color32 literals so the palette can be audited against the spec line by line.
    /// </summary>
    public static class UiTheme
    {
        // ------------------------------------------------------------- colour roles

        /// <summary>3px outer border and all text outlines: #09070D.</summary>
        public static readonly Color Ink = Hex(0x09, 0x07, 0x0D);
        /// <summary>Warm obsidian-plum panel fill: #1B1624 at 94% for modals.</summary>
        public static readonly Color PanelFace = Hex(0x1B, 0x16, 0x24, 240);
        /// <summary>Same plum at 82% for always-on HUD slabs.</summary>
        public static readonly Color PanelFaceHud = Hex(0x1B, 0x16, 0x24, 209);
        /// <summary>Darker inset well for slots, pedestals and scroll viewports: #110D18.</summary>
        public static readonly Color PanelWell = Hex(0x11, 0x0D, 0x18);
        /// <summary>2px inner bevel, top / left: knight steel #96A0B2.</summary>
        public static readonly Color BevelLight = Hex(0x96, 0xA0, 0xB2);
        /// <summary>2px inner bevel, bottom / right (and the outer border): #09070D.</summary>
        public static readonly Color BevelDark = Hex(0x09, 0x07, 0x0D);
        /// <summary>Bevel highlight on gold / hover surfaces: #FFEAAA.</summary>
        public static readonly Color BevelGold = Hex(0xFF, 0xEA, 0xAA);

        /// <summary>Primary CTA fill (PLAY): warm knight gold #E8B24A.</summary>
        public static readonly Color CtaFace = Hex(0xE8, 0xB2, 0x4A);
        public static readonly Color CtaTop = Hex(0xFF, 0xEA, 0xAA);
        public static readonly Color CtaBottom = Hex(0x8C, 0x56, 0x0C);
        /// <summary>Secondary button face: dark steel #2A2F42.</summary>
        public static readonly Color SecondaryFace = Hex(0x2A, 0x2F, 0x42);
        /// <summary>Secondary hover face: #3A425C.</summary>
        public static readonly Color SecondaryHoverFace = Hex(0x3A, 0x42, 0x5C);
        /// <summary>Secondary hover border: royal cape blue #5684E2.</summary>
        public static readonly Color SecondaryHoverBorder = Hex(0x56, 0x84, 0xE2);

        /// <summary>Antique bronze / gold trim.</summary>
        public static readonly Color Bronze = Hex(0xB8, 0x88, 0x3E);
        /// <summary>Arcade parchment for light labels.</summary>
        public static readonly Color Parchment = Hex(0xF4, 0xF1, 0xEA);
        /// <summary>Primary accent: knight gold.</summary>
        public static readonly Color Primary = Hex(0xE8, 0xB2, 0x4A);
        /// <summary>Reward / gold accent.</summary>
        public static readonly Color Accent = Hex(0xFF, 0xD0, 0x36);
        /// <summary>Royal cape blue, used for secondary hover and XP.</summary>
        public static readonly Color Cyan = Hex(0x56, 0x84, 0xE2);
        /// <summary>Positive change.</summary>
        public static readonly Color Positive = Hex(0x38, 0xE5, 0x6B);
        /// <summary>Destructive / danger: plume crimson #C93A46.</summary>
        public static readonly Color Danger = Hex(0xC9, 0x3A, 0x46);
        /// <summary>Danger top bevel: #FF7A85.</summary>
        public static readonly Color DangerLight = Hex(0xFF, 0x7A, 0x85);
        /// <summary>Arcane / rare accent.</summary>
        public static readonly Color Arcane = Hex(0xC8, 0x5C, 0xFF);

        public static readonly Color Text = Hex(0xF4, 0xF1, 0xEA);
        public static readonly Color TextDim = Hex(0xB9, 0xAF, 0xC8);
        public static readonly Color TextDisabled = Hex(0x6F, 0x66, 0x7E);

        /// <summary>Stage clock warning colour under one minute: #FF4D5E.</summary>
        public static readonly Color ClockWarning = Hex(0xFF, 0x4D, 0x5E);
        /// <summary>Speedometer: walking / normal.</summary>
        public static readonly Color SpeedBase = Hex(0xF4, 0xF1, 0xEA);
        /// <summary>Speedometer: 1.2x - 1.75x.</summary>
        public static readonly Color SpeedFast = Hex(0x56, 0x84, 0xE2);
        /// <summary>Speedometer: above 1.75x.</summary>
        public static readonly Color SpeedMax = Hex(0xFF, 0xD0, 0x36);

        /// <summary>Five-tier rarity palette, shared by cards, badges and icons.</summary>
        public static Color Rarity(RarityTier tier) => tier switch
        {
            RarityTier.Uncommon => Hex(0x38, 0xE5, 0x6B),
            RarityTier.Rare => Hex(0x3A, 0xA6, 0xFF),
            RarityTier.Epic => Hex(0xC8, 0x5C, 0xFF),
            RarityTier.Legendary => Hex(0xFF, 0xD0, 0x36),
            _ => Hex(0xD8, 0xDE, 0xE9)
        };

        /// <summary>Deep companion tone behind each rarity frame.</summary>
        public static Color RarityDeep(RarityTier tier) => tier switch
        {
            RarityTier.Uncommon => Hex(0x17, 0x6B, 0x33),
            RarityTier.Rare => Hex(0x15, 0x4D, 0x8C),
            RarityTier.Epic => Hex(0x5E, 0x1D, 0x85),
            RarityTier.Legendary => Hex(0x8F, 0x56, 0x00),
            _ => Hex(0x4C, 0x56, 0x6A)
        };

        /// <summary>Exact Color32 from 0-255 channels (alpha defaults to opaque).</summary>
        public static Color Hex(int r, int g, int b, int a = 255) =>
            new Color32((byte)r, (byte)g, (byte)b, (byte)a);

        // --------------------------------------------------------------- type scale

        public const int H1 = 46;
        public const int H2 = 34;
        public const int H3 = 26;
        public const int BodySize = 20;
        public const int Caption = 16;
        /// <summary>Numbers are one step larger and brighter than their labels.</summary>
        public const int Num = 30;
        /// <summary>Giant offer-card stat delta.</summary>
        public const int Delta = 54;

        // ------------------------------------------------------------ spacing scale

        public const float S1 = 4f;
        public const float S2 = 8f;
        public const float S3 = 12f;
        public const float S4 = 16f;
        public const float S5 = 24f;
        public const float S6 = 32f;
        /// <summary>Gap between the three offer cards.</summary>
        public const float OfferCardGap = 28f;

        // ------------------------------------------------------------------- motion

        public const float HoverScale = 1.05f;
        public const float PressScale = 0.97f;
        /// <summary>Approximate time constant of the hover scale lerp.</summary>
        public const float HoverSeconds = 0.08f;

        // -------------------------------------------------------------- depth presets

        /// <summary>
        /// Bold arcade text: #09070D outline at (2, -2) plus a tight (0, -2) drop shadow.
        /// Applied to every header, number, button label and stat delta.
        /// </summary>
        public static void ApplyDepth(Text text, bool shadow = true)
        {
            if (text == null) return;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(2f, -2f);
            if (!shadow) return;
            var drop = text.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.7f);
            drop.effectDistance = new Vector2(0f, -2f);
        }

        /// <summary>Neon glow preset used by titles: ink core, accent halo.</summary>
        public static void ApplyGlow(Text text, Color color)
        {
            if (text == null) return;
            var inner = text.gameObject.AddComponent<Outline>();
            inner.effectColor = Ink;
            inner.effectDistance = new Vector2(2f, -2f);
            var outer = text.gameObject.AddComponent<Outline>();
            outer.effectColor = Palette.A(color, 0.55f);
            outer.effectDistance = new Vector2(4f, -4f);
        }
    }
}
