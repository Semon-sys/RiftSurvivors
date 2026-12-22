using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RiftSurvivors.Content;
using RiftSurvivors.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RiftSurvivors.Tests.EditMode
{
    /// <summary>
    /// UI rework and scalability guarantees: sprite loading and fallbacks, the modal stack,
    /// pooled scroll grids at large content counts, dirty-check gating and the zero-LoL rule.
    /// </summary>
    public sealed class UiReworkAndScalabilityTests
    {
        GameObject _canvas;

        [TearDown]
        public void TearDown()
        {
            if (_canvas != null) Object.DestroyImmediate(_canvas);
            _canvas = null;
            UiArt.ClearCache();
            UiTooltip.HideAll();
        }

        GameObject MakeCanvas()
        {
            var go = new GameObject("UiTestCanvas", typeof(Canvas), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            return go;
        }

        // ------------------------------------------------------------ sprites

        [Test]
        public void AllUiSpritesLoadWithPointFiltering()
        {
            string[] sliced =
            {
                "panel_dark", "panel_wood", "panel_slot",
                "button_gold", "button_gold_hover", "button_gold_pressed",
                "button_cyan", "button_cyan_hover", "button_disabled",
                "banner", "minimap_frame",
                "card_common", "card_uncommon", "card_rare", "card_epic", "card_legendary"
            };

            foreach (string name in sliced)
            {
                Assert.IsTrue(UiArt.Exists(name), "generated texture missing: " + name);
                Sprite sprite = UiArt.Load(name);
                Assert.IsNotNull(sprite, name);
                Assert.AreEqual(FilterMode.Point, sprite.texture.filterMode, name + " must use Point filtering");
            }

            foreach (RarityTier tier in new[]
                     {
                         RarityTier.Common, RarityTier.Uncommon, RarityTier.Rare, RarityTier.Epic, RarityTier.Legendary
                     })
            {
                Assert.IsNotNull(UiArt.Card(tier), "rarity card missing: " + tier);
            }

            string[] icons =
            {
                "icon_weapon", "icon_tome", "icon_gold", "icon_silver", "icon_chest", "icon_shrine",
                "icon_boss", "icon_heart", "icon_speed", "icon_refresh", "icon_banish", "icon_skip",
                "icon_shop", "icon_portal", "icon_pot", "icon_clock", "icon_lock", "icon_check",
                "icon_arrow_l", "icon_arrow_r", "icon_dice", "icon_powerup"
            };
            foreach (string icon in icons) Assert.IsNotNull(UiArt.Icon(icon), "icon missing: " + icon);

            // An id that will only exist in the future must still resolve, never a white square.
            Sprite fallback = UiArt.Icon("future_item_that_does_not_exist");
            Assert.IsNotNull(fallback, "unknown icons must fall back to a styled badge");
            Assert.AreNotSame(UiFactory.Square(), fallback, "the fallback must not be the bare white square");
            Assert.AreEqual(FilterMode.Point, fallback.texture.filterMode);
            Assert.IsNotNull(fallback.texture, "fallback badge needs a real texture");
        }

        // ------------------------------------------------------------- stack

        [Test]
        public void UiScreenStackCleansUpModalsAndCursor()
        {
            var stack = new UiScreenStack();
            var offer = new GameObject("Offer");
            var pause = new GameObject("Pause");
            try
            {
                stack.Register("offer", offer);
                stack.Register("pause", pause);
                Assert.IsFalse(offer.activeSelf, "registered screens start hidden");

                stack.Open("offer");
                Assert.IsTrue(offer.activeSelf);
                Assert.IsTrue(stack.AnyOpen);

                stack.Open("pause");
                Assert.AreEqual("pause", stack.Top);

                stack.Close("pause");
                Assert.IsFalse(pause.activeSelf);
                Assert.AreEqual("offer", stack.Top);

                stack.ResetAll();
                Assert.IsFalse(stack.AnyOpen, "reset leaves nothing open");
                Assert.IsFalse(offer.activeSelf, "reset hides every modal");

                stack.CloseTop(); // must be a no-op
                Assert.IsFalse(stack.AnyOpen);
            }
            finally
            {
                Object.DestroyImmediate(offer);
                Object.DestroyImmediate(pause);
            }
        }

        // ------------------------------------------------------------- grids

        [Test]
        public void ScrollGridsScaleToLargeContentCounts()
        {
            _canvas = MakeCanvas();
            var grid = new UiScrollGrid(_canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Vector2(200, 40), new Vector2(4, 4), 3);

            foreach (int count in new[] { 60, 50, 24, 200 })
            {
                grid.EnsureCount(count, i =>
                {
                    RectTransform cell = UiFactory.MakeRect("Cell" + i, grid.Content);
                    cell.gameObject.AddComponent<Image>();
                    return cell;
                });

                Assert.GreaterOrEqual(grid.CellCount, count, "cell pool grows to the data");

                int active = 0;
                for (int i = 0; i < grid.Content.childCount; i++)
                {
                    if (grid.Content.GetChild(i).gameObject.activeSelf) active++;
                }
                Assert.AreEqual(count, active, "exactly the data count is visible at " + count);
            }
        }

        // -------------------------------------------------------------- dirty

        [Test]
        public void HudDirtyCheckAvoidsRedundantWork()
        {
            var value = new DirtyInt();
            Assert.IsTrue(value.Changed(5), "the first value always applies");
            Assert.IsFalse(value.Changed(5), "an identical value is skipped");
            Assert.IsTrue(value.Changed(6), "a changed value applies immediately");

            var speed = new DirtyFloat();
            Assert.IsTrue(speed.Changed(1.5f));
            Assert.IsFalse(speed.Changed(1.5f + 1e-6f));
            Assert.IsTrue(speed.Changed(2f));

            var text = new DirtyString();
            Assert.IsTrue(text.Changed("KILLS 007"));
            Assert.IsFalse(text.Changed("KILLS 007"));
            Assert.IsTrue(text.Changed("KILLS 008"));
        }

        // ---------------------------------------------------------------- LoL

        [Test]
        public void ZeroLoLStringsOrTypesInUi()
        {
            string uiRoot = Path.Combine(Application.dataPath, "Rift", "Scripts", "UI");
            string[] files = Directory.GetFiles(uiRoot, "*.cs", SearchOption.AllDirectories);
            Assert.IsNotEmpty(files, "UI scripts should exist at " + uiRoot);

            string[] bannedTypes =
            {
                "AbilityBarView", "ForgeShopView", "DrakeDirector", "JungleCamp", "RiftPit",
                "StealthBrush", "SummonerSpellId"
            };
            string[] bannedLabels = { "HASTE", "FORGE", "KEYSTONE", "SUMMONER", "DRAKE", "RIFT PIT" };

            foreach (string file in files)
            {
                string source = File.ReadAllText(file);
                string name = Path.GetFileName(file);

                foreach (string type in bannedTypes)
                    Assert.IsFalse(source.Contains(type), name + " still references the LoL type " + type);

                // UiFactory owns the scrubber table, the one place the words may appear.
                if (name == "UiFactory.cs") continue;

                foreach (string label in bannedLabels)
                {
                    Match match = Regex.Match(source, "\"[^\"\\n]*\\b" + Regex.Escape(label) + "\\b[^\"\\n]*\"");
                    Assert.IsFalse(match.Success,
                        name + " shows the LoL label " + label + " in a UI string: " + match.Value);
                }
            }
        }
    }
}
