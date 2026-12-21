using System.Collections.Generic;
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
    /// Level-up offer row: three large rarity-framed cards with a big type icon, type badge,
    /// rarity label and the refresh / banish / skip buttons. Clicks are ignored for
    /// <see cref="InputGrace"/> seconds after the row appears so a held key cannot
    /// immediately pick a card.
    /// </summary>
    public sealed class OfferModalView
    {
        /// <summary>Seconds after Show() during which card clicks are ignored.</summary>
        public const float InputGrace = 0.25f;

        readonly GameObject[] _cards = new GameObject[3];
        readonly Image[] _cardBg = new Image[3];
        readonly Outline[] _cardOutline = new Outline[3];
        readonly Image[] _cardIcon = new Image[3];
        readonly Text[] _cardKey = new Text[3];
        readonly Text[] _cardName = new Text[3];
        readonly Text[] _cardDesc = new Text[3];
        readonly Text[] _cardBadge = new Text[3];
        readonly Text[] _cardRarity = new Text[3];
        readonly Image[] _cardBadgeBg = new Image[3];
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

        public void Build(Transform parent, Font font)
        {
            _root = MakeRect("OfferRoot", parent).gameObject;
            Stretch((RectTransform)_root.transform);
            MakeBackdrop(_root.transform, new Color(0.008f, 0.006f, 0.02f, 0.9f), true);

            Image ribbon = MakeSliced(_root.transform, "OfferRibbon", "banner", Color.white);
            Anchor(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 392), new Vector2(900, 120));

            Text title = MakeHeadingAt(_root.transform, "OfferTitle", "LEVEL UP!", 52, Palette.Cyan,
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 396), new Vector2(1400, 66));
            AddGlow(title, Palette.Cyan);

            _hint = MakeTextAt(_root.transform, "OfferHint", "", 22, Palette.A(Color.white, 0.72f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 300), new Vector2(1100, 30));

            RectTransform cardsRoot = MakeRect("Cards", _root.transform);
            Stretch(cardsRoot);
            _cardsGroup = cardsRoot.gameObject.AddComponent<CanvasGroup>();

            for (int i = 0; i < 3; i++)
            {
                var card = MakeRect("Card" + i, cardsRoot);
                Anchor(card, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 480, -30), new Vector2(440, 520));
                _cards[i] = card.gameObject;

                _cardBg[i] = card.gameObject.AddComponent<Image>();
                ApplyArt(_cardBg[i], "card_common", Color.white);

                _cardOutline[i] = card.gameObject.AddComponent<Outline>();
                _cardOutline[i].effectDistance = new Vector2(2, -2);

                _cardKey[i] = MakeHeadingAt(card, "Key", "[1]", 30, Color.white, TextAnchor.MiddleCenter,
                    font, new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(120, 34));

                RectTransform badge = MakeRect("Badge", card);
                Anchor(badge, new Vector2(0.5f, 1), new Vector2(0, -74), new Vector2(300, 32));
                _cardBadgeBg[i] = badge.gameObject.AddComponent<Image>();
                _cardBadgeBg[i].sprite = Square();
                _cardBadgeBg[i].raycastTarget = false;

                _cardBadge[i] = MakeText(badge, "BadgeText", "", 17, Color.white, TextAnchor.MiddleCenter, font);
                Stretch((RectTransform)_cardBadge[i].transform);
                _cardBadge[i].fontStyle = FontStyle.Bold;

                _cardIcon[i] = MakeIcon(card, "Icon", "icon_weapon", Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0, 132), new Vector2(96, 96));

                _cardName[i] = MakeHeadingAt(card, "Name", "", 32, Color.white, TextAnchor.MiddleCenter,
                    font, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(410, 64));
                _cardName[i].horizontalOverflow = HorizontalWrapMode.Wrap;

                _cardDesc[i] = MakeTextAt(card, "Desc", "", 21, Palette.A(Color.white, 0.88f),
                    TextAnchor.UpperCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -76),
                    new Vector2(390, 200));
                _cardDesc[i].horizontalOverflow = HorizontalWrapMode.Wrap;

                _cardRarity[i] = MakeTextAt(card, "Rarity", "", 20, Color.white, TextAnchor.MiddleCenter,
                    font, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(400, 26));
                _cardRarity[i].fontStyle = FontStyle.Bold;

                RectTransform bar = MakeRect("Bar", card);
                Anchor(bar, new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(380, 6));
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
                Anchor(button, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 350, -382), new Vector2(320, 60));

                _actionBg[i] = button.gameObject.AddComponent<Image>();
                ApplyArt(_actionBg[i], "button_cyan", Color.white);

                _actionLabel[i] = MakeHeadingAt(button, "Label", labels[i], 22, Color.white,
                    TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320, 60));

                int index = i;
                MakeClickable(_actionBg[i], () => OnActionClicked(index));
                AddArtStates(button, _actionBg[i], "button_cyan", "button_cyan_hover");
                SetActionEnabled(index, true);
            }
        }

        void SetActionEnabled(int index, bool enabled)
        {
            _actionEnabled[index] = enabled;
            if (_actionBg[index] == null) return;
            ApplyArt(_actionBg[index], enabled ? "button_cyan" : "button_disabled",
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
                card.localScale = Vector3.one * 1.05f;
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
                _cardIcon[i].color = rarity;

                _cardBadge[i].text = TypeLabel(offer.Type);
                _cardBadge[i].color = rarity;
                _cardBadgeBg[i].color = Palette.A(rarity, 0.18f);

                _cardName[i].text = offer.Name;
                _cardName[i].color = rarity;
                _cardDesc[i].text = offer.Description;
                _cardRarity[i].text = tier.ToString().ToUpperInvariant();
                _cardRarity[i].color = Palette.A(rarity, 0.9f);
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
            OfferType.Stat => "icon_powerup",
            _ => "icon_powerup"
        };

        static string BuildHint(bool canReroll, bool canBanish)
        {
            string hint = "[1-3] PICK";
            hint += canReroll ? "    [R] REFRESH" : "    [R] ------";
            hint += canBanish ? "    [B] BANISH" : "    [B] ------";
            hint += "    [X] SKIP";
            return hint;
        }

        static string TypeLabel(OfferType type) => type switch
        {
            OfferType.NewWeapon => "NEW WEAPON",
            OfferType.WeaponLevel => "WEAPON UPGRADE",
            OfferType.Item => "ITEM",
            OfferType.Stat => "UPGRADE",
            _ => "BONUS"
        };

        static RarityTier EffectiveTier(Offer offer)
        {
            if (offer.Tier != RarityTier.Common) return offer.Tier;
            return RarityTiers.FromUpgradeRarity(offer.Rarity);
        }

        /// <summary>Rarity palette: Common gray, Uncommon green, Rare blue, Epic purple, Legendary gold.</summary>
        public static Color ColorOf(RarityTier tier) => tier switch
        {
            RarityTier.Uncommon => new Color(0.30f, 0.85f, 0.35f),
            RarityTier.Rare => new Color(0.25f, 0.62f, 1.00f),
            RarityTier.Epic => new Color(0.70f, 0.36f, 1.00f),
            RarityTier.Legendary => new Color(1.00f, 0.78f, 0.20f),
            _ => new Color(0.72f, 0.74f, 0.78f)
        };
    }
}
