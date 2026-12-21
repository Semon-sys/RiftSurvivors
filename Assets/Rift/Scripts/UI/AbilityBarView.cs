using System.Text;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Bottom-center ability bar (Q / RMB / R / F / V) with radial cooldown sweeps, key labels,
    /// ability names and an ultimate lock / rank badge. Plain C# view: the Hud facade builds it
    /// once under the HUD root and pushes snapshots through <see cref="Refresh"/>.
    /// It never creates a Canvas or an EventSystem of its own.
    /// </summary>
    public sealed class AbilityBarView
    {
        sealed class Slot
        {
            public Color Accent;
            public Image Frame;
            public Image Glow;
            public Image Icon;
            public Image Sweep;
            public Text Glyph;
            public Text Cooldown;
            public Text Name;
            public Text KeyLabel;
            public GameObject Lock;
            public Text LockLabel;
            public Text Rank;
        }

        const float BoxSize = 64f;
        const float Spacing = 80f;
        const int NameMax = 11;
        const int UltimateRank1Level = 6;
        const int UltimateRank2Level = 11;
        const int UltimateRank3Level = 16;

        readonly RectTransform _root;
        readonly Font _font;
        readonly Slot _primary, _secondary, _ultimate, _spell1, _spell2;
        readonly StringBuilder _badgeText = new StringBuilder(96);
        Text _keystoneBadge;
        bool _ultimateUnlocked;
        bool _ultimateCooling;

        static readonly string KeystoneTag = "<color=#" + ColorUtility.ToHtmlStringRGB(Palette.Violet) + ">";
        static readonly string SmiteTag = "<color=#" + ColorUtility.ToHtmlStringRGB(Palette.Cyan) + ">";

        /// <summary>The bar's rect under the HUD root; hide it with <see cref="SetVisible"/>.</summary>
        public RectTransform Root => _root;

        public AbilityBarView(Transform root, Font font)
        {
            _font = font;
            _root = MakeRect("AbilityBar", root);
            Anchor(_root, new Vector2(0.5f, 0f), new Vector2(0f, 112f), new Vector2(420f, 118f));
            _root.pivot = new Vector2(0.5f, 0f);

            _primary = MakeSlot(0, "Q", Palette.Cyan, false);
            _secondary = MakeSlot(1, "RMB", Palette.Cyan, false);
            _ultimate = MakeSlot(2, "R", Palette.Violet, true);
            _spell1 = MakeSlot(3, "F", Palette.Lime, false);
            _spell2 = MakeSlot(4, "V", Palette.Lime, false);

            // Keystone badge with stack count and Smite charge pips, centered under the F / V boxes.
            _keystoneBadge = MakeTextAt(_root, "KeystoneBadge", "", 12, Palette.A(Color.white, 0.9f),
                TextAnchor.MiddleCenter, _font, new Vector2(0.5f, 0.5f), new Vector2(120f, -66f), new Vector2(320f, 16f));
            _keystoneBadge.gameObject.SetActive(false);
        }

        // --------------------------------------------------------------- build

        Slot MakeSlot(int column, string key, Color accent, bool ultimate)
        {
            var slot = new Slot { Accent = accent };
            float x = (column - 2) * Spacing;

            RectTransform box = MakeRect(key + "Box", _root);
            Anchor(box, new Vector2(0.5f, 0.5f), new Vector2(x, 15f), new Vector2(BoxSize, BoxSize));

            if (ultimate)
            {
                RectTransform glow = MakeRect("Glow", box);
                Anchor(glow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BoxSize + 18f, BoxSize + 18f));
                glow.SetAsFirstSibling();
                slot.Glow = glow.gameObject.AddComponent<Image>();
                slot.Glow.sprite = Square();
                slot.Glow.color = Palette.A(accent, 0.08f);
                slot.Glow.raycastTarget = false;
            }

            RectTransform frame = MakeRect("Frame", box);
            Stretch(frame);
            slot.Frame = frame.gameObject.AddComponent<Image>();
            slot.Frame.sprite = Square();
            slot.Frame.color = accent;
            slot.Frame.raycastTarget = false;

            RectTransform panel = MakeRect("Panel", box);
            Stretch(panel);
            panel.offsetMin = new Vector2(3f, 3f);
            panel.offsetMax = new Vector2(-3f, -3f);
            var panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.sprite = Square();
            panelImage.color = new Color(0.015f, 0.02f, 0.055f, 0.95f);
            panelImage.raycastTarget = false;

            slot.Glyph = MakeText(box, "Glyph", "", 32, Palette.A(accent, 0.28f), TextAnchor.MiddleCenter, _font);
            Stretch((RectTransform)slot.Glyph.transform);
            // The icon replaces the letter glyph; the text stays for callers that still feed it.
            slot.Glyph.gameObject.SetActive(false);

            RectTransform iconRt = MakeRect("Icon", box);
            Anchor(iconRt, new Vector2(0.5f, 0.5f), new Vector2(0, 2f), new Vector2(42f, 42f));
            slot.Icon = iconRt.gameObject.AddComponent<Image>();
            slot.Icon.sprite = UiArt.Icon(IconForKey(key));
            slot.Icon.preserveAspect = true;
            slot.Icon.color = Palette.A(accent, 0.28f);
            slot.Icon.raycastTarget = false;

            RectTransform sweep = MakeRect("Sweep", box);
            Stretch(sweep);
            sweep.offsetMin = new Vector2(3f, 3f);
            sweep.offsetMax = new Vector2(-3f, -3f);
            slot.Sweep = sweep.gameObject.AddComponent<Image>();
            slot.Sweep.sprite = Square();
            slot.Sweep.color = new Color(0f, 0f, 0f, 0.7f);
            slot.Sweep.type = Image.Type.Filled;
            slot.Sweep.fillMethod = Image.FillMethod.Radial360;
            slot.Sweep.fillOrigin = (int)Image.Origin360.Top;
            slot.Sweep.fillClockwise = true;
            slot.Sweep.fillAmount = 0f;
            slot.Sweep.raycastTarget = false;

            slot.Cooldown = MakeText(box, "CooldownText", "", 18, Color.white, TextAnchor.MiddleCenter, _font);
            Stretch((RectTransform)slot.Cooldown.transform);

            if (ultimate)
            {
                BuildLock(box, slot);
                slot.Rank = MakeTextAt(box, "Rank", "", 11, Palette.Amber, TextAnchor.UpperRight, _font,
                    new Vector2(1f, 1f), new Vector2(-14f, -9f), new Vector2(24f, 14f));
            }

            slot.KeyLabel = MakeTextAt(_root, key + "Key", key, 13, Palette.A(accent, 0.95f), TextAnchor.MiddleCenter, _font,
                new Vector2(0.5f, 0.5f), new Vector2(x, -29f), new Vector2(Spacing - 2f, 15f));

            slot.Name = MakeTextAt(_root, key + "Name", "", 11, Palette.A(Color.white, 0.85f), TextAnchor.MiddleCenter,
                _font, new Vector2(0.5f, 0.5f), new Vector2(x, -47f), new Vector2(Spacing - 4f, 16f));

            return slot;
        }

        void BuildLock(RectTransform box, Slot slot)
        {
            RectTransform lockRoot = MakeRect("Lock", box);
            Stretch(lockRoot);
            var background = lockRoot.gameObject.AddComponent<Image>();
            background.sprite = Square();
            background.color = new Color(0.01f, 0.01f, 0.035f, 0.86f);
            background.raycastTarget = false;
            slot.Lock = lockRoot.gameObject;

            Color lockColor = Palette.A(Palette.Amber, 0.92f);
            MakeBlock(lockRoot, "ShackleTop", new Vector2(0f, 9f), new Vector2(18f, 3f), lockColor);
            MakeBlock(lockRoot, "ShackleLeft", new Vector2(-7.5f, 5f), new Vector2(3f, 9f), lockColor);
            MakeBlock(lockRoot, "ShackleRight", new Vector2(7.5f, 5f), new Vector2(3f, 9f), lockColor);
            MakeBlock(lockRoot, "LockBody", new Vector2(0f, -3f), new Vector2(22f, 15f), lockColor);

            slot.LockLabel = MakeText(lockRoot, "LockLabel", "", 10, Palette.A(Color.white, 0.8f),
                TextAnchor.MiddleCenter, _font);
            Anchor((RectTransform)slot.LockLabel.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -22f), new Vector2(BoxSize - 6f, 12f));
        }

        static void MakeBlock(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            RectTransform rt = MakeRect(name, parent);
            Anchor(rt, new Vector2(0.5f, 0.5f), position, size);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Square();
            image.color = color;
            image.raycastTarget = false;
        }

        // ------------------------------------------------------------- refresh

        /// <summary>Pushes a new snapshot into the bar. Safe to call every frame.</summary>
        public void Refresh(AbilityBarData data)
        {
            ApplySlot(_primary, data.Primary, false, 0);
            ApplySlot(_secondary, data.Secondary, false, 0);
            ApplySlot(_ultimate, data.Ultimate, true, RankForLevel(data.Level));
            ApplySpell(_spell1, data.Spell1);
            ApplySpell(_spell2, data.Spell2);
            RefreshKeystoneBadge(data);
        }

        void RefreshKeystoneBadge(AbilityBarData data)
        {
            if (_keystoneBadge == null) return;

            string keystone = (data.Keystone ?? "").Trim();
            int stacks = Mathf.Max(0, data.KeystoneStacks);
            int smite = Mathf.Clamp(data.SmiteCharges, 0, 9);
            bool show = keystone.Length > 0 || stacks > 0 || smite > 0;

            _keystoneBadge.gameObject.SetActive(show);
            if (!show) return;

            _badgeText.Length = 0;
            if (keystone.Length > 0)
                _badgeText.Append(KeystoneTag).Append(keystone.ToUpperInvariant()).Append("</color>");
            if (stacks > 0)
            {
                if (_badgeText.Length > 0) _badgeText.Append("  ");
                _badgeText.Append('x').Append(stacks);
            }
            if (smite > 0)
            {
                if (_badgeText.Length > 0) _badgeText.Append("   ");
                _badgeText.Append(SmiteTag).Append("SMITE ");
                for (int i = 0; i < smite; i++) _badgeText.Append('|');
                _badgeText.Append("</color>");
            }
            _keystoneBadge.text = _badgeText.ToString();
        }

        void ApplySlot(Slot slot, AbilitySlotStatus status, bool ultimate, int rank)
        {
            string name = (status.Name ?? "").Trim();
            if (!string.IsNullOrEmpty(status.Key) && slot.KeyLabel != null) slot.KeyLabel.text = status.Key.Trim();
            slot.Name.text = Shorten(name, NameMax);
            slot.Glyph.text = name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "";

            float total = Mathf.Max(0f, status.Total);
            float remaining = Mathf.Max(0f, status.Remaining);
            bool cooling = total > 0.01f && remaining > 0.01f;

            if (ultimate && !status.Unlocked)
                slot.Sweep.fillAmount = 1f;
            else
                slot.Sweep.fillAmount = cooling ? Mathf.Clamp01(remaining / total) : 0f;

            slot.Cooldown.text = cooling
                ? (remaining >= 10f ? Mathf.CeilToInt(remaining).ToString() : remaining.ToString("0.0"))
                : "";
            slot.Frame.color = cooling ? Palette.A(slot.Accent, 0.45f) : slot.Accent;
            slot.Glyph.color = Palette.A(slot.Accent, cooling ? 0.18f : 0.28f);
            if (slot.Icon != null) slot.Icon.color = new Color(1f, 1f, 1f, cooling ? 0.32f : 1f);

            if (!ultimate) return;

            _ultimateUnlocked = status.Unlocked;
            _ultimateCooling = cooling;
            if (slot.Lock != null) slot.Lock.SetActive(!status.Unlocked);
            if (slot.LockLabel != null) slot.LockLabel.text = rank > 0 ? "LOCKED" : "LV " + UltimateRank1Level;
            if (slot.Rank != null) slot.Rank.text = status.Unlocked && rank > 0 ? "R" + rank : "";
            if (slot.Glow != null)
                slot.Glow.color = Palette.A(slot.Accent, status.Unlocked ? (cooling ? 0.12f : 0.26f) : 0.05f);
        }

        void ApplySpell(Slot slot, string spell)
        {
            string name = (spell ?? "").Trim();
            bool bound = name.Length > 0;
            slot.Name.text = Shorten(name, NameMax);
            slot.Glyph.text = bound ? char.ToUpperInvariant(name[0]).ToString() : "";
            slot.Glyph.color = Palette.A(slot.Accent, bound ? 0.28f : 0.12f);
            if (slot.Icon != null) slot.Icon.color = new Color(1f, 1f, 1f, bound ? 1f : 0.35f);
            slot.Sweep.fillAmount = 0f;
            slot.Cooldown.text = "";
            slot.Frame.color = bound ? slot.Accent : Palette.A(slot.Accent, 0.35f);
        }

        static string IconForKey(string key) => key switch
        {
            "RMB" => "icon_ability_rmb",
            "R" => "icon_ability_r",
            "F" => "icon_summoner_f",
            "V" => "icon_summoner_v",
            _ => "icon_ability_q"
        };

        /// <summary>Optional per-frame pulse for the ultimate glow; safe to call every frame.</summary>
        public void Tick()
        {
            if (_ultimate == null || _ultimate.Glow == null || !_ultimateUnlocked) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f);
            float baseline = _ultimateCooling ? 0.10f : 0.20f;
            _ultimate.Glow.color = Palette.A(_ultimate.Accent, baseline + pulse * 0.10f);
        }

        /// <summary>Shows or hides the whole bar without touching the rest of the HUD.</summary>
        public void SetVisible(bool visible)
        {
            if (_root != null) _root.gameObject.SetActive(visible);
        }

        static int RankForLevel(int level)
        {
            if (level >= UltimateRank3Level) return 3;
            if (level >= UltimateRank2Level) return 2;
            if (level >= UltimateRank1Level) return 1;
            return 0;
        }

        static string Shorten(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return "";
            if (value.Length <= max) return value;
            return max > 2 ? value.Substring(0, max - 2) + ".." : value.Substring(0, max);
        }
    }
}
