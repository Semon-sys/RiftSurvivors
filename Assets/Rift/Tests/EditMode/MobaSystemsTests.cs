using System.Collections.Generic;
using NUnit.Framework;
using RiftSurvivors.Content;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Gameplay.Abilities;
using RiftSurvivors.Visuals;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// MOBA-layer EditMode coverage: status effect bookkeeping, ability formulas and the
    /// ability/summoner runners, keystone proc maths and the champion kit database.
    /// Everything here runs without a scene; runners are plain GameObjects cleaned up in finally.
    /// </summary>
    public class MobaSystemsTests
    {
        const float Eps = 0.0001f;

        // ------------------------------------------------------------ StatusEffects

        [Test]
        public void BleedStacksAddAndRefreshDurationNeverShorteningIt()
        {
            var status = new StatusEffects();
            status.ApplyBleed(2, 1f);
            Assert.AreEqual(2, status.BleedStacks);

            status.Tick(0.75f);
            status.ApplyBleed(3, 2f); // adds stacks and refreshes to the longer duration
            Assert.AreEqual(5, status.BleedStacks, "stacks add on reapply");

            status.Tick(1f); // 1.75s consumed of the 2s refreshed duration
            Assert.AreEqual(5, status.BleedStacks, "the refreshed duration keeps the stacks alive");

            status.ApplyBleed(1, 0.25f); // a shorter reapply must not cut the ~1s remaining
            status.Tick(0.25f);
            Assert.AreEqual(6, status.BleedStacks, "the shorter reapply adds a stack but never shortens the timer");

            status.Tick(0.76f);
            Assert.AreEqual(0, status.BleedStacks, "bleed expires with its timer");
        }

        [Test]
        public void ConsumeBleedTicksDealsStacksTimesHalfEveryHalfSecond()
        {
            var status = new StatusEffects();
            status.ApplyBleed(4, 2f);

            Assert.AreEqual(0, status.ConsumeBleedTicks(0.25f, out float none));
            Assert.AreEqual(0f, none, Eps, "half a tick deals nothing yet");

            Assert.AreEqual(1, status.ConsumeBleedTicks(0.25f, out float first)); // 0.5s total
            Assert.AreEqual(4 * StatusEffects.BleedDamagePerStack, first, Eps);

            Assert.AreEqual(2, status.ConsumeBleedTicks(1f, out float burst)); // two more ticks
            Assert.AreEqual(2 * 4 * StatusEffects.BleedDamagePerStack, burst, Eps);

            Assert.AreEqual(1, status.ConsumeBleedTicks(0.5f, out float again), "the leftover clock keeps ticking");
            Assert.AreEqual(4 * StatusEffects.BleedDamagePerStack, again, Eps);
        }

        [Test]
        public void BleedStopsAtExpiry()
        {
            var status = new StatusEffects();
            status.ApplyBleed(3, 0.5f);

            // Damage clocks are consumed before Tick so the final tick at expiry still lands.
            Assert.AreEqual(1, status.ConsumeBleedTicks(0.5f, out float finalTick));
            Assert.AreEqual(1.5f, finalTick, Eps);

            status.Tick(0.5f);
            Assert.AreEqual(0, status.BleedStacks);

            Assert.AreEqual(0, status.ConsumeBleedTicks(1f, out float after));
            Assert.AreEqual(0f, after, Eps, "no damage once bleed has expired");
        }

        [Test]
        public void ScorchReapplyKeepsTheStrongerTickAndLongerDuration()
        {
            var status = new StatusEffects();
            status.ApplyScorch(2f, 1f);
            Assert.AreEqual(1f, status.ScorchTimer, Eps);

            status.ApplyScorch(1f, 3f); // weaker tick, longer duration
            Assert.AreEqual(3f, status.ScorchTimer, Eps, "the longer duration wins");
            Assert.AreEqual(1, status.ConsumeScorchTicks(0.5f, out float weak));
            Assert.AreEqual(2f, weak, Eps, "the stronger tick damage is kept");

            status.ApplyScorch(5f, 0.5f); // stronger tick, shorter duration
            Assert.AreEqual(3f, status.ScorchTimer, Eps, "a shorter reapply never cuts the timer");
            Assert.AreEqual(1, status.ConsumeScorchTicks(0.5f, out float strong));
            Assert.AreEqual(5f, strong, Eps, "a stronger reapply replaces the tick damage");
        }

        [Test]
        public void ScorchDealsDamageOnTicksUntilExpiry()
        {
            var status = new StatusEffects();
            status.ApplyScorch(1.5f, 1f);

            Assert.AreEqual(2, status.ConsumeScorchTicks(1f, out float twoTicks));
            Assert.AreEqual(3f, twoTicks, Eps);

            status.Tick(1f);
            Assert.AreEqual(0f, status.ScorchTimer, Eps);
            Assert.AreEqual(0, status.ConsumeScorchTicks(1f, out float after));
            Assert.AreEqual(0f, after, Eps);
        }

        [Test]
        public void RootAirborneSlowAndEnfeebleDecayWithTick()
        {
            var status = new StatusEffects();
            status.ApplyRoot(2f);
            status.ApplyAirborne(1.5f);
            status.ApplySlow(0.5f, 1f);
            status.ApplyEnfeeble(1f);

            status.Tick(0.5f);
            Assert.AreEqual(1.5f, status.RootTimer, Eps);
            Assert.AreEqual(1f, status.AirborneTimer, Eps);
            Assert.AreEqual(0.5f, status.EnfeebledTimer, Eps);

            status.Tick(1f);
            Assert.AreEqual(0.5f, status.RootTimer, Eps);
            Assert.AreEqual(0f, status.AirborneTimer, Eps);
            Assert.AreEqual(0f, status.EnfeebledTimer, Eps);

            status.Tick(1f);
            Assert.AreEqual(0f, status.RootTimer, Eps);
        }

        [Test]
        public void SlowMultiplierReflectsSlowFactorAndStrongestSlowWins()
        {
            var status = new StatusEffects();
            Assert.AreEqual(1f, status.SlowMultiplier, Eps);

            status.ApplySlow(0.5f, 1f);
            Assert.AreEqual(0.5f, status.SlowMultiplier, Eps);

            status.ApplySlow(0.8f, 2f); // weaker slow, longer duration
            Assert.AreEqual(0.5f, status.SlowMultiplier, Eps, "the strongest factor wins while a slow is active");

            status.Tick(2f);
            Assert.AreEqual(1f, status.SlowMultiplier, Eps, "the multiplier resets when the slow expires");
        }

        [Test]
        public void EnfeebleDropsOutgoingDamageToThreeQuartersUntilItExpires()
        {
            var status = new StatusEffects();
            Assert.AreEqual(1f, status.OutgoingDamageMultiplier, Eps);

            status.ApplyEnfeeble(1f);
            Assert.AreEqual(StatusEffects.EnfeebleDamageMultiplier, status.OutgoingDamageMultiplier, Eps);
            Assert.AreEqual(0.75f, status.OutgoingDamageMultiplier, Eps);

            status.Tick(0.5f);
            Assert.AreEqual(0.75f, status.OutgoingDamageMultiplier, Eps);

            status.Tick(0.5f);
            Assert.AreEqual(1f, status.OutgoingDamageMultiplier, Eps, "damage returns to normal at expiry");
        }

        [Test]
        public void LumenMarkConsumesExactlyOnce()
        {
            var status = new StatusEffects();
            status.ApplyLumenMark(1f);
            Assert.IsTrue(status.LumenMarked);

            Assert.IsTrue(status.ConsumeLumenMark());
            Assert.IsFalse(status.ConsumeLumenMark(), "the mark is gone after one consume");
            Assert.IsFalse(status.LumenMarked);

            status.ApplyLumenMark(0.5f);
            status.Tick(0.5f);
            Assert.IsFalse(status.ConsumeLumenMark(), "an expired mark cannot be consumed");
        }

        // ---------------------------------------------------------------- AbilityMath

        [Test]
        public void EffectiveCooldownRespectsHasteAndClampsNegative()
        {
            Assert.AreEqual(10f, AbilityMath.EffectiveCooldown(10f, 0f), Eps);
            Assert.AreEqual(5f, AbilityMath.EffectiveCooldown(10f, 100f), Eps);
            Assert.AreEqual(2.5f, AbilityMath.EffectiveCooldown(10f, 300f), Eps);
            Assert.AreEqual(10f, AbilityMath.EffectiveCooldown(10f, -50f), Eps, "negative haste is ignored");
            Assert.AreEqual(0f, AbilityMath.EffectiveCooldown(0f, 100f), Eps);
        }

        [Test]
        public void UltimateRankUnlocksAtSixElevenSixteen()
        {
            Assert.AreEqual(0, AbilityMath.UltimateRank(1));
            Assert.AreEqual(0, AbilityMath.UltimateRank(5));
            Assert.AreEqual(1, AbilityMath.UltimateRank(6));
            Assert.AreEqual(1, AbilityMath.UltimateRank(10));
            Assert.AreEqual(2, AbilityMath.UltimateRank(11));
            Assert.AreEqual(3, AbilityMath.UltimateRank(16));
            Assert.AreEqual(3, AbilityMath.UltimateRank(20));
        }

        [Test]
        public void DamageAtRankGrowsLinearlyWithRank()
        {
            float rank1 = AbilityMath.DamageAtRank(10f, 1);
            float rank2 = AbilityMath.DamageAtRank(10f, 2);
            float rank3 = AbilityMath.DamageAtRank(10f, 3);

            Assert.AreEqual(10f, rank1, Eps);
            Assert.AreEqual(13.5f, rank2, Eps);
            Assert.AreEqual(17f, rank3, Eps);
            Assert.Greater(rank2, rank1);
            Assert.Greater(rank3, rank2);
            Assert.AreEqual(rank1, AbilityMath.DamageAtRank(10f, 0), Eps, "rank 0 is treated as rank 1");
            Assert.AreEqual(20f, AbilityMath.DamageAtRank(10f, 2, 1f), Eps, "per-rank growth is configurable");
        }

        // --------------------------------------------------------------- AbilityRunner

        [Test]
        public void SetLevelGatesTheUltimate()
        {
            var go = new GameObject("AbilityRunnerLevelGate");
            try
            {
                AbilityRunner runner = go.AddComponent<AbilityRunner>();
                runner.SetKit(ChampionKitId.IronExecutioner);

                runner.SetLevel(1);
                Assert.IsTrue(runner.IsUnlocked(AbilitySlot.Primary));
                Assert.IsTrue(runner.IsUnlocked(AbilitySlot.Secondary));
                Assert.IsFalse(runner.IsUnlocked(AbilitySlot.Ultimate), "the ultimate is locked below level 6");
                Assert.IsFalse(runner.TryCast(AbilitySlot.Ultimate), "a locked ultimate cannot cast");

                runner.SetLevel(5);
                Assert.IsFalse(runner.IsUnlocked(AbilitySlot.Ultimate));

                runner.SetLevel(6);
                Assert.IsTrue(runner.IsUnlocked(AbilitySlot.Ultimate), "level 6 unlocks the ultimate");
                Assert.IsTrue(runner.TryCast(AbilitySlot.Ultimate));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CooldownOfRespectsAbilityHaste()
        {
            var go = new GameObject("AbilityRunnerHaste");
            try
            {
                AbilityRunner runner = go.AddComponent<AbilityRunner>();
                runner.SetKit(ChampionKitId.PrismArcanist);
                runner.SetLevel(1);

                float baseCooldown = runner.AbilityOf(AbilitySlot.Primary).BaseCooldown;
                runner.AbilityHaste = 0f;
                Assert.IsTrue(runner.TryCast(AbilitySlot.Primary));
                Assert.AreEqual(baseCooldown, runner.CooldownOf(AbilitySlot.Primary), Eps);

                runner.ResetCooldowns();
                runner.AbilityHaste = 100f;
                Assert.IsTrue(runner.TryCast(AbilitySlot.Primary));
                Assert.AreEqual(baseCooldown * 0.5f, runner.CooldownOf(AbilitySlot.Primary), Eps,
                    "100 haste halves the cooldown");
                Assert.AreEqual(runner.CooldownOf(AbilitySlot.Primary),
                    runner.TotalCooldownOf(AbilitySlot.Primary), Eps);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CastPutsTheSlotOnCooldownAndTickRestoresIt()
        {
            var go = new GameObject("AbilityRunnerCooldown");
            try
            {
                AbilityRunner runner = go.AddComponent<AbilityRunner>();
                runner.SetKit(ChampionKitId.BountyGunner);
                runner.SetLevel(1);

                int casts = 0;
                runner.AbilityCast += (slot, ability, origin) => casts++;

                Assert.IsTrue(runner.TryCast(AbilitySlot.Primary));
                Assert.AreEqual(1, casts);
                float remaining = runner.CooldownOf(AbilitySlot.Primary);
                Assert.Greater(remaining, 0f, "a cast starts the slot cooldown");
                Assert.AreEqual(1f, runner.CooldownFraction(AbilitySlot.Primary), Eps);

                Assert.IsFalse(runner.TryCast(AbilitySlot.Primary), "a cooling slot cannot recast");
                Assert.AreEqual(1, casts, "the failed cast raised no event");

                runner.Tick(remaining * 0.5f);
                Assert.AreEqual(remaining * 0.5f, runner.CooldownOf(AbilitySlot.Primary), 0.001f);
                Assert.AreEqual(0.5f, runner.CooldownFraction(AbilitySlot.Primary), 0.001f);

                runner.Tick(remaining);
                Assert.AreEqual(0f, runner.CooldownOf(AbilitySlot.Primary), Eps);
                Assert.IsTrue(runner.TryCast(AbilitySlot.Primary), "the slot casts again once cooled");
                Assert.AreEqual(2, casts);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // --------------------------------------------------------------- SummonerRunner

        [Test]
        public void BlinkDestinationClampsToTheArenaRadius()
        {
            Vector3 origin = Vector3.zero;
            Vector3 direction = Vector3.right;

            Vector3 inside = SummonerRunner.BlinkDestination(origin, direction, 7f, 20f);
            Assert.AreEqual(7f, inside.x, Eps, "a short blink is not clamped");
            Assert.AreEqual(0f, inside.z, Eps);

            float maxRadius = 20f - SummonerRunner.ArenaEdgeMargin;
            Vector3 clamped = SummonerRunner.BlinkDestination(origin, direction, 100f, 20f);
            Assert.AreEqual(maxRadius, clamped.x, 0.001f);
            Assert.AreEqual(0f, clamped.z, 0.001f);
            Assert.LessOrEqual(new Vector2(clamped.x, clamped.z).magnitude, maxRadius + Eps);

            Vector3 unbounded = SummonerRunner.BlinkDestination(origin, direction, 100f, 0f);
            Assert.AreEqual(100f, unbounded.x, 0.001f, "arena radius 0 means no clamp");
        }

        [Test]
        public void BlinkDestinationKeepsXzDirectionAndFollowsTerrainDelta()
        {
            var origin = new Vector3(2f, 1.5f, -3f);
            var direction = new Vector3(3f, 9f, 4f); // the Y component must be dropped

            Vector3 target = SummonerRunner.BlinkDestination(origin, direction, 5f, 0f);
            Vector3 expectedFlat = origin + new Vector3(3f, 0f, 4f).normalized * 5f;

            Assert.AreEqual(expectedFlat.x, target.x, Eps, "the XZ direction is kept");
            Assert.AreEqual(expectedFlat.z, target.z, Eps);
            Assert.AreEqual(
                origin.y + TerrainField.SampleHeight(target.x, target.z)
                         - TerrainField.SampleHeight(origin.x, origin.z),
                target.y, Eps, "Y follows the terrain delta between origin and target");

            Vector3 fallback = SummonerRunner.BlinkDestination(origin, Vector3.zero, 5f, 0f);
            Assert.AreEqual(origin.x, fallback.x, Eps);
            Assert.AreEqual(origin.z + 5f, fallback.z, Eps, "a zero aim falls back to forward");
        }

        [Test]
        public void SummonerCooldownRoundTripsAfterTryCast()
        {
            var go = new GameObject("SummonerRunnerCooldown");
            try
            {
                SummonerRunner runner = go.AddComponent<SummonerRunner>();
                runner.SelfTick = false;
                runner.Spell1 = SummonerSpellId.Blink;
                float blinkCooldown = SummonerSpellDatabase.Get(SummonerSpellId.Blink).Cooldown;

                Assert.IsTrue(runner.IsReady(0));
                Assert.AreEqual(0f, runner.CooldownOf(0), Eps);

                Assert.IsTrue(runner.TryCast(0));
                Assert.AreEqual(blinkCooldown, runner.CooldownOf(0), Eps);
                Assert.IsFalse(runner.IsReady(0), "a cast slot is not ready");
                Assert.IsFalse(runner.TryCast(0), "a cooling slot cannot recast");
                Assert.AreEqual(1f, runner.CooldownFraction(0), Eps);

                runner.Tick(12f);
                Assert.AreEqual(blinkCooldown - 12f, runner.CooldownOf(0), Eps);
                Assert.AreEqual((blinkCooldown - 12f) / blinkCooldown, runner.CooldownFraction(0), Eps);

                runner.Tick(8f);
                Assert.AreEqual(0f, runner.CooldownOf(0), Eps);
                Assert.IsTrue(runner.IsReady(0));
                Assert.IsTrue(runner.TryCast(0), "the slot casts again once the cooldown ends");

                Assert.IsFalse(runner.TryCast(2), "an invalid slot index cannot cast");
                Assert.AreEqual(0f, runner.CooldownOf(-1), Eps);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ---------------------------------------------------------------- KeystoneMath

        [Test]
        public void SoulHarvestMultiplierCapsAtTenStacks()
        {
            Assert.AreEqual(1f, KeystoneMath.SoulDamageMultiplier(0), Eps);
            Assert.AreEqual(1f + 5 * KeystoneMath.SoulDamagePerStack, KeystoneMath.SoulDamageMultiplier(5), Eps);
            Assert.AreEqual(1.4f, KeystoneMath.SoulDamageMultiplier(10), Eps);
            Assert.AreEqual(1.4f, KeystoneMath.SoulDamageMultiplier(99), Eps, "stacks are capped at ten");
            Assert.AreEqual(1f, KeystoneMath.SoulDamageMultiplier(-4), Eps);

            Assert.AreEqual(1, KeystoneMath.SoulStacksAfterKill(0));
            Assert.AreEqual(10, KeystoneMath.SoulStacksAfterKill(9));
            Assert.AreEqual(10, KeystoneMath.SoulStacksAfterKill(10), "no stacks past the cap");
        }

        [Test]
        public void TempoSurgeNeedsFiveHitsForABurst()
        {
            Assert.IsFalse(KeystoneMath.TempoBurstReady(0));
            Assert.IsFalse(KeystoneMath.TempoBurstReady(4));
            Assert.IsTrue(KeystoneMath.TempoBurstReady(5));
            Assert.IsTrue(KeystoneMath.TempoBurstReady(6));

            Assert.AreEqual(1f, KeystoneMath.TempoAttackSpeedMultiplier(false), Eps);
            Assert.AreEqual(1f + KeystoneMath.TempoAttackSpeedBonus,
                KeystoneMath.TempoAttackSpeedMultiplier(true), Eps);
            Assert.AreEqual(1.3f, KeystoneMath.TempoAttackSpeedMultiplier(true), Eps);
        }

        [Test]
        public void StormRollIsDeterministicWithASeededRandom()
        {
            var first = new System.Random(1234);
            var second = new System.Random(1234);
            for (int i = 0; i < 20; i++)
            {
                double roll = first.NextDouble();
                Assert.AreEqual(roll, second.NextDouble(), "the same seed replays the same rolls");

                float rollValue = (float)roll;
                Assert.AreEqual(rollValue < KeystoneMath.StormChance,
                    KeystoneMath.StormProcs(rollValue, KeystoneMath.StormChance));
            }

            Assert.IsTrue(KeystoneMath.StormProcs(0f, 0.25f));
            Assert.IsTrue(KeystoneMath.StormProcs(0.2499f, 0.25f));
            Assert.IsFalse(KeystoneMath.StormProcs(0.25f, 0.25f), "the roll must be strictly below the chance");
            Assert.IsFalse(KeystoneMath.StormProcs(-0.01f, 0.25f));
            Assert.IsTrue(KeystoneMath.StormProcs(0.99f, 2f), "chance is clamped to 1");
        }

        [Test]
        public void WindrunnerMultiplierOnlyAppliesWhileActive()
        {
            Assert.AreEqual(1f, KeystoneMath.WindrunnerMoveMultiplier(false), Eps);
            Assert.AreEqual(1f + KeystoneMath.WindrunnerMoveBonus,
                KeystoneMath.WindrunnerMoveMultiplier(true), Eps);
            Assert.AreEqual(1.25f, KeystoneMath.WindrunnerMoveMultiplier(true), Eps);
            Assert.Greater(KeystoneMath.WindrunnerMoveMultiplier(true),
                KeystoneMath.WindrunnerMoveMultiplier(false));
        }

        [Test]
        public void VanguardShredAddsSixPercentPerStackUpToFive()
        {
            Assert.AreEqual(0f, KeystoneMath.VanguardBonusDamage(100f, 0), Eps);
            Assert.AreEqual(6f, KeystoneMath.VanguardBonusDamage(100f, 1), Eps);
            Assert.AreEqual(18f, KeystoneMath.VanguardBonusDamage(100f, 3), Eps);
            Assert.AreEqual(30f, KeystoneMath.VanguardBonusDamage(100f, 5), Eps);
            Assert.AreEqual(30f, KeystoneMath.VanguardBonusDamage(100f, 9), Eps, "stacks are capped at five");
            Assert.AreEqual(0f, KeystoneMath.VanguardBonusDamage(-100f, 5), Eps, "negative damage pays no bonus");

            Assert.AreEqual(1, KeystoneMath.VanguardStacksAfterHit(0));
            Assert.AreEqual(5, KeystoneMath.VanguardStacksAfterHit(4));
            Assert.AreEqual(5, KeystoneMath.VanguardStacksAfterHit(5));
        }

        // ---------------------------------------------------------- ChampionKitDatabase

        [Test]
        public void AllTenCharactersMapToAKit()
        {
            Assert.AreEqual(10, CharacterDatabase.All.Count, "the roster is the ten-character set");

            var used = new HashSet<ChampionKitId>();
            foreach (CharacterDefinition character in CharacterDatabase.All)
            {
                ChampionKitDefinition kit = ChampionKitDatabase.ForCharacter(character.Id);
                Assert.IsNotNull(kit, character.Id + " has no champion kit");
                Assert.IsTrue(System.Enum.IsDefined(typeof(ChampionKitId), kit.Id));
                used.Add(kit.Id);
            }

            Assert.AreEqual(4, used.Count, "the ten characters cover all four kits");
            Assert.AreEqual(ChampionKitId.IronExecutioner,
                ChampionKitDatabase.ForCharacter("not_a_character").Id, "unknown ids fall back to the first kit");
            Assert.AreEqual(ChampionKitId.IronExecutioner, ChampionKitDatabase.ForCharacter(null).Id);
        }

        [Test]
        public void FourDistinctKitsExistAndGetRoundTrips()
        {
            Assert.AreEqual(4, ChampionKitDatabase.All.Count);

            var seen = new HashSet<ChampionKitId>();
            foreach (ChampionKitDefinition kit in ChampionKitDatabase.All)
            {
                Assert.IsTrue(seen.Add(kit.Id), "duplicate kit id " + kit.Id);
                Assert.AreSame(kit, ChampionKitDatabase.Get(kit.Id));
                Assert.IsFalse(string.IsNullOrEmpty(kit.Name));
                Assert.IsFalse(string.IsNullOrEmpty(kit.Passive));
            }

            foreach (ChampionKitId id in (ChampionKitId[])System.Enum.GetValues(typeof(ChampionKitId)))
                Assert.IsTrue(seen.Contains(id), id + " has no kit definition");
            Assert.AreEqual(4, seen.Count);
        }

        [Test]
        public void EveryKitHasThreeAbilitiesWithPositiveNumbers()
        {
            foreach (ChampionKitDefinition kit in ChampionKitDatabase.All)
            {
                foreach (AbilitySlot slot in (AbilitySlot[])System.Enum.GetValues(typeof(AbilitySlot)))
                {
                    AbilityDefinition ability = kit.Ability(slot);
                    Assert.IsNotNull(ability, kit.Name + " is missing " + slot);
                    Assert.Greater(ability.BaseDamage, 0f, ability.Name + " needs positive damage");
                    Assert.Greater(ability.BaseCooldown, 0f, ability.Name + " needs a positive cooldown");
                    Assert.GreaterOrEqual(ability.MaxRank, 1);
                    Assert.GreaterOrEqual(ability.Range, 0f);
                }

                Assert.AreSame(kit.Primary, kit.Ability(AbilitySlot.Primary));
                Assert.AreSame(kit.Secondary, kit.Ability(AbilitySlot.Secondary));
                Assert.AreSame(kit.Ultimate, kit.Ability(AbilitySlot.Ultimate));
                Assert.IsNull(kit.Ability((AbilitySlot)99), "an out-of-range slot has no ability");
            }
        }
    }
}
