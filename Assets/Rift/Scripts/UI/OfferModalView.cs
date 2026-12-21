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
    /// Level-up offer row: three cards styled by <see cref="RarityTier"/> with a type badge,
    /// rarity label and the refresh / banish / skip hints. Clicks are ignored for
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
        readonly Text[] _cardKey = new Text[3];
        readonly Text[] _cardName = new Text[3];
        readonly Text[] _cardDesc = new Text[3];
        readonly Text[] _cardBadge = new Text[3];
        readonly Text[] _cardRarity = new Text[3];
        readonly Image[] _cardBadgeBg = new Image[3];
        readonly Image[] _cardBar = new Image[3];
        readonly Color[] _cardRarityColor = new Color[3];
        readonly Color[] _cardBaseColor = new Color[3];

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
            _root.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

            Text title = MakeTextAt(_root.transform, "OfferTitle", Spaced("LEVEL UP") + "  //  CHOOSE AUGMENT",
                46, Palette.Cyan, TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f),
                new Vector2(0, 320), new Vector2(1400, 60));
            AddGlow(title, Palette.Cyan);

            _hint = MakeTextAt(_root.transform, "OfferHint", "", 24, Palette.A(Color.white, 0.6f),
                TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, 270), new Vector2(1100, 30));

            RectTransform cardsRoot = MakeRect("Cards", _root.transform);
            Stretch(cardsRoot);
            _cardsGroup = cardsRoot.gameObject.AddComponent<CanvasGroup>();

            for (int i = 0; i < 3; i++)
            {
                var card = MakeRect("Card" + i, cardsRoot);
                Anchor(card, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 460, -10), new Vector2(400, 430));
                _cards[i] = card.gameObject;

                _cardBg[i] = card.gameObject.AddComponent<Image>();
                _cardBg[i].sprite = Square();
                _cardBaseColor[i] = new Color(0.02f, 0.03f, 0.08f, 0.97f);
                _cardBg[i].color = _cardBaseColor[i];

                _cardOutline[i] = card.gameObject.AddComponent<Outline>();
                _cardOutline[i].effectDistance = new Vector2(2, -2);

                _cardKey[i] = MakeTextAt(card, "Key", "[1]", 28, Color.white, TextAnchor.MiddleCenter,
                    font, new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(120, 36));

                RectTransform badge = MakeRect("Badge", card);
                Anchor(badge, new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(230, 30));
                _cardBadgeBg[i] = badge.gameObject.AddComponent<Image>();
                _cardBadgeBg[i].sprite = Square();
                _cardBadgeBg[i].raycastTarget = false;

                _cardBadge[i] = MakeText(badge, "BadgeText", "", 18, Color.white, TextAnchor.MiddleCenter, font);
                Stretch((RectTransform)_cardBadge[i].transform);

                _cardName[i] = MakeTextAt(card, "Name", "", 30, Color.white, TextAnchor.MiddleCenter,
                    font, new Vector2(0.5f, 0.5f), new Vector2(0, 52), new Vector2(370, 64));
                _cardName[i].horizontalOverflow = HorizontalWrapMode.Wrap;

                _cardDesc[i] = MakeTextAt(card, "Desc", "", 21, Palette.A(Color.white, 0.85f),
                    TextAnchor.UpperCenter, font, new Vector2(0.5f, 0.5f), new Vector2(0, -66),
                    new Vector2(350, 150));
                _cardDesc[i].horizontalOverflow = HorizontalWrapMode.Wrap;

                _cardRarity[i] = MakeTextAt(card, "Rarity", "", 18, Color.white, TextAnchor.MiddleCenter,
                    font, new Vector2(0.5f, 0), new Vector2(0, 58), new Vector2(360, 24));

                RectTransform bar = MakeRect("Bar", card);
                Anchor(bar, new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(360, 4));
                _cardBar[i] = bar.gameObject.AddComponent<Image>();
                _cardBar[i].sprite = Square();
                _cardBar[i].raycastTarget = false;

                int index = i;
                MakeClickable(_cardBg[i], () => OnCardClicked(index));
                AddCardHover(index);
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
                Anchor(button, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 330, -320), new Vector2(300, 54));

                _actionBg[i] = button.gameObject.AddComponent<Image>();
                _actionBg[i].sprite = Square();

                _actionLabel[i] = MakeTextAt(button, "Label", labels[i], 24, Color.white,
                    TextAnchor.MiddleCenter, font, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 54));

                int index = i;
                MakeClickable(_actionBg[i], () => OnActionClicked(index));
                SetActionEnabled(index, true);
            }
        }

        void SetActionEnabled(int index, bool enabled)
        {
            _actionEnabled[index] = enabled;
            if (_actionBg[index] == null) return;
            _actionBg[index].color = enabled
                ? new Color(0.06f, 0.10f, 0.18f, 0.96f)
                : new Color(0.03f, 0.03f, 0.05f, 0.55f);
            _actionLabel[index].color = enabled ? Palette.Cyan : Palette.A(Color.white, 0.3f);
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

        void AddCardHover(int index)
        {
            EventTrigger trigger = _cards[index].AddComponent<EventTrigger>();

            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                _cardBg[index].color = new Color(0.07f, 0.09f, 0.16f, 0.98f);
                _cardOutline[index].effectColor = Brighten(_cardRarityColor[index]);
            });
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                _cardBg[index].color = _cardBaseColor[index];
                _cardOutline[index].effectColor = _cardRarityColor[index];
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

                _cardOutline[i].effectColor = rarity;
                _cardBg[i].color = _cardBaseColor[i];
                _cardKey[i].text = "[" + (i + 1) + "]";
                _cardKey[i].color = rarity;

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
