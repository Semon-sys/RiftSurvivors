using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>
    /// Owns the two summoner spell slots (F and V): per-slot cooldowns, cast validation
    /// and a world-effect event the director applies. Only visual/audio feedback happens here.
    /// </summary>
    public sealed class SummonerRunner : MonoBehaviour
    {
        public const int SlotCount = 2;

        readonly float[] _remaining = new float[SlotCount];

        public SummonerSpellId Spell1 { get; set; } = SummonerSpellId.Blink;

        public SummonerSpellId Spell2 { get; set; } = SummonerSpellId.Bulwark;

        /// <summary>Raised on a successful cast: the spell id and the cast origin (player position).</summary>
        public event System.Action<SummonerSpellId, Vector3> SpellCast;

        /// <summary>When true (default) Update advances cooldowns; set false if the director drives Tick.</summary>
        public bool SelfTick { get; set; } = true;

        /// <summary>Flat aim direction, taken from the player model when a run is live.</summary>
        public Vector3 AimDirection
        {
            get
            {
                PlayerController player = GameDirector.I != null ? GameDirector.I.Player : null;
                Vector3 forward = player != null && player.Model != null ? player.Model.forward : transform.forward;
                forward.y = 0f;
                return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            }
        }

        public SummonerSpellId SpellAt(int index)
        {
            if (index == 0) return Spell1;
            if (index == 1) return Spell2;
            return SummonerSpellId.Blink;
        }

        /// <summary>Seconds left before the slot is castable again (0 = ready).</summary>
        public float CooldownOf(int index) =>
            index >= 0 && index < SlotCount ? _remaining[index] : 0f;

        public float TotalCooldownOf(int index)
        {
            SummonerSpellDefinition def = SummonerSpellDatabase.Get(SpellAt(index));
            return def != null ? def.Cooldown : 0f;
        }

        /// <summary>0 = ready, 1 = just cast; handy for radial cooldown UI.</summary>
        public float CooldownFraction(int index)
        {
            float total = TotalCooldownOf(index);
            return total > 0f ? Mathf.Clamp01(CooldownOf(index) / total) : 0f;
        }

        public bool IsReady(int index) => CooldownOf(index) <= 0f;

        /// <summary>Slot F is index 0, slot V is index 1. Returns false while on cooldown.</summary>
        public bool TryCast(int index)
        {
            if (index < 0 || index >= SlotCount) return false;
            if (_remaining[index] > 0f) return false;
            SummonerSpellDefinition def = SummonerSpellDatabase.Get(SpellAt(index));
            if (def == null) return false;

            _remaining[index] = def.Cooldown;
            Vector3 origin = transform.position;
            SpellCast?.Invoke(def.Id, origin);
            PlayFeedback(def, origin);
            return true;
        }

        /// <summary>Advances both slot cooldowns. Called by Update, or manually from tests.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < SlotCount; i++)
                if (_remaining[i] > 0f) _remaining[i] = Mathf.Max(0f, _remaining[i] - dt);
        }

        void Update()
        {
            if (SelfTick) Tick(Time.deltaTime);
        }

        void PlayFeedback(SummonerSpellDefinition def, Vector3 origin)
        {
            GameDirector director = GameDirector.I;
            if (director != null) director.PlayAudio(AudioCue(def.Id), 0.5f);

            // EditMode tests run TryCast without a scene; never spawn primitives there.
            if (!Application.isPlaying) return;

            switch (def.Id)
            {
                case SummonerSpellId.Blink:
                    CombatFx.SpawnImpact(origin, Palette.Cyan, 1.2f);
                    CombatFx.SpawnImpact(origin + AimDirection * def.Magnitude, Palette.Cyan, 1.2f);
                    break;
                case SummonerSpellId.Phantom:
                    CombatFx.SpawnNova(origin, 2.2f, Palette.Violet);
                    break;
                case SummonerSpellId.Smite:
                {
                    Enemy target = director != null ? director.FindNearestEnemy(origin, 30f) : null;
                    Vector3 point = target != null
                        ? target.transform.position + Vector3.up * target.Radius
                        : origin + AimDirection * 3f;
                    CombatFx.SpawnImpact(point, Palette.Amber, 1.6f);
                    break;
                }
                case SummonerSpellId.Scorch:
                    CombatFx.SpawnNova(origin, 4f, Palette.Red);
                    break;
                case SummonerSpellId.Bulwark:
                    CombatFx.SpawnNova(origin, 2.4f, Palette.Lime);
                    break;
                case SummonerSpellId.Enfeeble:
                    CombatFx.SpawnNova(origin, 4.5f, Palette.Magenta);
                    break;
            }
        }

        static string AudioCue(SummonerSpellId id) => id switch
        {
            SummonerSpellId.Blink => "dash",
            SummonerSpellId.Phantom => "dash",
            SummonerSpellId.Smite => "explode",
            SummonerSpellId.Scorch => "explode",
            SummonerSpellId.Bulwark => "levelup",
            SummonerSpellId.Enfeeble => "hit",
            _ => "hit"
        };
    }
}
