using System.Collections.Generic;
using System.Text.RegularExpressions;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static RiftSurvivors.UI.UiFactory;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Level-up offer row: three vertical rarity cards with a rarity ribbon, a 64px icon on a
    /// recessed pedestal, the bold name, a giant stat delta and at most two short lines, plus
    /// the refresh / banish / skip pills. Clicks are ignored for <see cref="InputGrace"/>
    /// seconds after the row appears so a held key cannot immediately pick a card.
    /// </summary>
    public sealed class OfferModalView
    {
        /// <summary>Seconds after Show() during which card clicks are ignored.</summary>
        public const float InputGrace = 0.25f;

        const float CardWidth = 400f;
        const float CardHeight = 470f;

        readonly GameObject[] _cards = new GameObject[3];
        readonly Image[] _cardBg = new Image[3];
        readonly Outline[] _cardOutline = new Outline[3];
        readonly Image[] _cardIcon = new Image[3];
        readonly Text[] _cardKey = new Text[3];
        readonly Text[] _cardName = new Text[3];
        readonly Text[] _cardDelta = new Text[3];
        readonly Text[] _cardDesc = new Text[3];
        readonly Text[] _cardRarity = new Text[3];
        readonly Image[] _cardBar = new Image[3];
        readonly Color[] _cardRarityColor = new Color[3];

        readonly Image[] _actionBg = new Image[3];
        readonly Text[] _actionLabel = new Text[3];
        readonly bool[] _actionEnabled = new bool[3];

        GameObject _root;
        Text _hint;
        CanvasGroup _cardsGroup;
        float _shownAt = -999f;

        /// <summary>Raised with the card index once the input grace has passed.</summary>
        public System.Action<int> Clicked;
        /// <summary>Raised by the Refresh button / R key once the input grace has passed.</summary>
        public System.Action RefreshRequested;
        /// <summary>Raised by the Banish button / B key once the input grace has passed.</summary>
        public System.Action BanishRequested;
        /// <summary>Raised by the Skip button / X key once the input grace has passed.</summary>
        public System.Action SkipRequested;

        /// <summary>True while card clicks are still ignored after the row appeared.</summary>
        public bool InGrace => Time.unscaledTime - _shownAt < InputGrace;

        /// <summary>The modal's root, for the screen stack.</summary>
        public GameObject Root => _root;

        public void Build(Transform parent, Font font)
        {
            _root = MakeRect("OfferRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            MakeBackdrop(_root.transform, new Color(0.008f, 0.006f, 0.02f, 0.9f), true);

            Image ribbon = MakeSliced(_root.transform, "OfferRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 392), new Vector2(900, 120));

            Text title = MakeHeadingAt(_root.transform, "OfferTitle", "LEVEL UP!", 56, Color.white,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 396), new Vector2(1400, 70));
            AddGlow(title, Palette.Amber);

            _hint = MakeTextAt(_root.transform, "OfferHint", "", 20, Palette.A(Color.white, 0.78f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 300), new Vector2(1100, 30));

            RectTransform cardsRoot = MakeRect("Cards", _root.transform);
            Stretch(cardsRoot);
            _cardsGroup = cardsRoot.gameObject.AddComponent<CanvasGroup>();

            for (int i = 0; i < 3; i++)
            {
                var card = MakeRect("Card" + i, cardsRoot);
                // 28px gap between the three vertical cards.
                Anchor(card, new Vector2(0.5f, 0.5f),
                    new Vector2((i - 1) * (CardWidth + UiTheme.OfferCardGap), -26),
                    new Vector2(CardWidth, CardHeight));
                _cards[i] = card.gameObject;

                _cardBg[i] = card.gameObject.AddComponent<Image>();
                ApplyArt(_cardBg[i], "card_common", Color.white);

                _cardOutline[i] = card.gameObject.AddComponent<Outline>();
                _cardOutline[i].effectDistance = new Vector2(2, -2);

                // Rarity ribbon across the top of the card.
                Image ribbonBg = MakeSliced(card, "RarityRibbon", "banner", Color.white);
                Anchor(ribbonBg.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(330, 40));
                _cardRarity[i] = MakeHeadingAt(ribbonBg.transform, "RarityText", "", 20, Color.white,
                    TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(310, 32));

                _cardKey[i] = MakeHeadingAt(card, "Key", "[1]", 22, Color.white, TextAnchor.MiddleCenter,
                    font, new Vector2(1, 1), new Vector2(-24, -76), new Vector2(70, 28));

                // 64x64 icon on a recessed pedestal.
                Image pedestal = MakeSliced(card, "Pedestal", "panel_well", Color.white);
                Anchor(pedestal.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 124), new Vector2(124, 124));
                _cardIcon[i] = MakeIcon(pedestal.transform, "Icon", "icon_weapon", Color.white,
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64));

                _cardName[i] = MakeHeadingAt(card, "Name", "", 30, Color.white, TextAnchor.MiddleCenter,
                    font, new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(370, 60));
                _cardName[i].horizontalOverflow = HorizontalWrapMode.Wrap;

                // Giant stat delta: bigger and brighter than every label on the card.
                _cardDelta[i] = MakeHeadingAt(card, "Delta", "", UiTheme.Delta, Color.white,
                    TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -54), new Vector2(380, 62));

                _cardDesc[i] = MakeTextAt(card, "Desc", "", 18, Palette.A(Color.white, 0.82f),
                    TextAnchor.UpperCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -112),
                    new Vector2(350, 58));
                _cardDesc[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _cardDesc[i].verticalOverflow = VerticalWrapMode.Truncate;

                RectTransform bar = MakeRect("Bar", card);
                Anchor(bar, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(340, 6));
                _cardBar[i] = bar.gameObject.AddComponent<Image>();
                _cardBar[i].sprite = Square();
                _cardBar[i].raycastTarget = false;

                int index = i;
                MakeClickable(_cardBg[i], () => OnCardClicked(index));
                AddCardHover(index, card);
            }

            BuildActions(font);

            _root.SetActive(false);
        }

        void BuildActions(Font font)
        {
            string[] labels = { "REFRESH  [R]", "BANISH  [B]", "SKIP  [X]" };
            for (int i = 0; i < 3; i++)
            {
                RectTransform button = MakeRect("Action" + i, _root.transform);
                Anchor(button, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 310, -344), new Vector2(280, 56));

                _actionBg[i] = button.gameObject.AddComponent<Image>();
                ApplyArt(_actionBg[i], i == 1 ? "button_danger" : "button_cyan", Color.white);

                _actionLabel[i] = MakeHeadingAt(button, "Label", labels[i], 20, Color.white,
                    TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(280, 56));

                int index = i;
                MakeClickable(_actionBg[i], () => OnActionClicked(index));
                AddArtStates(button, _actionBg[i], i == 1 ? "button_danger" : "button_cyan",
                    i == 1 ? "button_danger" : "button_cyan_hover");
                SetActionEnabled(index, true);
            }
        }

        void SetActionEnabled(int index, bool enabled)
        {
            _actionEnabled[index] = enabled;
            if (_actionBg[index] == null) return;
            ApplyArt(_actionBg[index], enabled ? (index == 1 ? "button_danger" : "button_cyan") : "button_disabled",
                enabled ? Color.white : new Color(0.7f, 0.7f, 0.75f, 0.75f));
            _actionLabel[index].color = enabled ? Color.white : Palette.A(Color.white, 0.35f);
        }

        void OnActionClicked(int index)
        {
            if (InGrace || !_actionEnabled[index]) return;
            switch (index)
            {
                case 0: RefreshRequested?.Invoke(); break;
                case 1: BanishRequested?.Invoke(); break;
                case 2: SkipRequested?.Invoke(); break;
            }
        }

        void AddCardHover(int index, RectTransform card)
        {
            EventTrigger trigger = _cards[index].AddComponent<EventTrigger>();

            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                card.localScale = Vector3.one * 1.04f;
                _cardOutline[index].effectColor = Brighten(_cardRarityColor[index]);
                _cardOutline[index].effectDistance = new Vector2(4, -4);
            });
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                card.localScale = Vector3.one;
                _cardOutline[index].effectColor = _cardRarityColor[index];
                _cardOutline[index].effectDistance = new Vector2(2, -2);
            });
            trigger.triggers.Add(exit);
        }

        void OnCardClicked(int index)
        {
            if (InGrace) return;
            Clicked?.Invoke(index);
        }

        public void Show(IReadOnlyList<Offer> offers, bool canReroll, bool canBanish)
        {
            _root.SetActive(true);
            _shownAt = Time.unscaledTime;
            _hint.text = BuildHint(canReroll, canBanish);
            SetActionEnabled(0, canReroll);
            SetActionEnabled(1, canBanish);
            SetActionEnabled(2, true);

            for (int i = 0; i < 3; i++)
            {
                bool has = offers != null && i < offers.Count;
                _cards[i].SetActive(has);
                if (!has) continue;

                Offer offer = offers[i];
                RarityTier tier = EffectiveTier(offer);
                Color rarity = ColorOf(tier);
                _cardRarityColor[i] = rarity;

                ApplyArt(_cardBg[i], "card_" + tier.ToString().ToLowerInvariant(), Color.white);
                _cardOutline[i].effectColor = rarity;
                _cardKey[i].text = "[" + (i + 1) + "]";
                _cardKey[i].color = rarity;

                _cardIcon[i].sprite = UiArt.Icon(IconFor(offer));
                _cardIcon[i].color = Color.white;

                _cardName[i].text = offer.Name;
                _cardName[i].color = Color.white;

                _cardDelta[i].text = DeltaFor(offer);
                _cardDelta[i].color = Brighten(rarity);
                _cardDelta[i].fontStyle = FontStyle.Bold;

                _cardDesc[i].text = TwoShortLines(offer.Description);
                _cardDesc[i].color = Palette.A(UiTheme.Text, 0.85f);

                _cardRarity[i].text = tier.ToString().ToUpperInvariant();
                _cardRarity[i].color = rarity;
                _cardBar[i].color = rarity;
            }
        }

        public void Hide() => _root.SetActive(false);

        /// <summary>Fades the cards in during the input grace and handles the R / B / X hotkeys; called from the Hud facade.</summary>
        public void Tick()
        {
            if (_root == null || !_root.activeSelf || _cardsGroup == null) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _shownAt) / InputGrace);
            _cardsGroup.alpha = Mathf.Lerp(0.55f, 1f, t);

            if (InGrace) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame) OnActionClicked(0);
            else if (kb.bKey.wasPressedThisFrame) OnActionClicked(1);
            else if (kb.xKey.wasPressedThisFrame) OnActionClicked(2);
        }

        static string IconFor(Offer offer) => offer.Type switch
        {
            OfferType.NewWeapon => "icon_weapon",
            OfferType.WeaponLevel => "icon_weapon",
            OfferType.Item => "icon_chest",
            OfferType.Tome => "icon_tome",
            OfferType.TomeLevel => "icon_tome",
            OfferType.Stat => "icon_powerup",
            _ => "icon_powerup"
        };

        // --------------------------------------------------- card copy helpers

        static readonly Regex DeltaPattern = new Regex(@"([+-]\s?\d+(?:\.\d+)?\s?%?)", RegexOptions.Compiled);

        /// <summary>Turns an offer description into a giant readable delta such as "+25% DMG".</summary>
        static string DeltaFor(Offer offer)
        {
            string desc = offer.Description ?? "";
            Match match = DeltaPattern.Match(desc);
            if (match.Success)
            {
                string value = match.Groups[1].Value.Replace(" ", "");
                string tag = ShortTag(desc);
                return tag.Length > 0 ? value + " " + tag : value;
            }

            return offer.Type switch
            {
                OfferType.NewWeapon => "NEW!",
                OfferType.WeaponLevel => "LV +1",
                OfferType.Tome => "TOME",
                OfferType.TomeLevel => "LV +1",
                OfferType.Item => "+1 ITEM",
                _ => "BONUS"
            };
        }

        static string ShortTag(string text)
        {
            string lower = (text ?? "").ToLowerInvariant();
            if (lower.Contains("damage")) return "DMG";
            if (lower.Contains("fire")) return "FIRE";
            if (lower.Contains("speed")) return "SPD";
            if (lower.Contains("crit")) return "CRIT";
            if (lower.Contains("health") || lower.Contains(" hp") || lower.StartsWith("hp")) return "HP";
            if (lower.Contains("armor")) return "ARMOR";
            if (lower.Contains("luck")) return "LUCK";
            if (lower.Contains("silver")) return "SILVER";
            if (lower.Contains("gold")) return "GOLD";
            if (lower.Contains("heal") || lower.Contains("restore")) return "HEAL";
            if (lower.Contains("range")) return "RANGE";
            if (lower.Contains("area")) return "AREA";
            if (lower.Contains("pickup")) return "PICKUP";
            return "";
        }

        /// <summary>Clamps copy to at most two short lines so a card can never grow a text wall.</summary>
        static string TwoShortLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            const int lineLength = 36;
            string[] words = text.Split(' ');
            var sb = new System.Text.StringBuilder();
            int line = 0;
            int column = 0;
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (column > 0 && column + 1 + word.Length > lineLength)
                {
                    line++;
                    if (line >= 2) { sb.Append("…"); break; }
                    sb.Append('\n');
                    column = 0;
                }
                else if (column > 0)
                {
                    sb.Append(' ');
                    column++;
                }
                sb.Append(word);
                column += word.Length;
            }
            return sb.ToString();
        }

        static string BuildHint(bool canReroll, bool canBanish)
        {
            string hint = "[1-3] PICK";
            hint += canReroll ? "    [R] REFRESH" : "    [R] ------";
            hint += canBanish ? "    [B] BANISH" : "    [B] ------";
            hint += "    [X] SKIP";
            return hint;
        }

        static RarityTier EffectiveTier(Offer offer)
        {
            if (offer.Tier != RarityTier.Common) return offer.Tier;
            return RarityTiers.FromUpgradeRarity(offer.Rarity);
        }

        /// <summary>Rarity palette: Common gray, Uncommon green, Rare blue, Epic purple, Legendary gold.</summary>
        public static Color ColorOf(RarityTier tier) => UiTheme.Rarity(tier);
    }
}
