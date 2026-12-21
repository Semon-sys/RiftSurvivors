"""
RiftSurvivors balance simulation (Chat 6 - Content, Balance & Enemy AI).

Validates the ten-minute spawn/XP/DPS pacing headlessly, before any Unity run.
Mirrors the pure C# logic it guards:
  * WaveDirector  (Assets/Rift/Scripts/Core/WaveDirector.cs)
  * XpSystem      (Assets/Rift/Scripts/Core/XpSystem.cs)
  * StageTimeline (Assets/Rift/Scripts/Core/StageTimeline.cs)
plus first-order models for player DPS, kill rate and gold income. Every
assumption is a named constant so the numbers can be argued with.

Usage:
    python Tools/BalanceSim/sim.py --minutes 10 --seed 1
"""

import argparse
import math
import random

# --------------------------------------------------------------------------- #
# WaveDirector curve (must match Core/WaveDirector.cs)
# --------------------------------------------------------------------------- #
SWARM_UNLOCK, ELITE_UNLOCK, BRUTE_UNLOCK = 75.0, 105.0, 135.0
STAGE_SCALE = 1.0  # stage 1 baseline


def spawn_interval(t):
    if t < 60:
        base = 2.0 + (1.45 - 2.0) * (t / 60)
    elif t < 180:
        base = 1.45 + (0.85 - 1.45) * ((t - 60) / 120)
    elif t < 420:
        base = 0.85 + (0.38 - 0.85) * ((t - 180) / 240)
    elif t < 600:
        base = 0.38 + (0.18 - 0.38) * ((t - 420) / 180)
    else:
        base = 0.14
    return base / STAGE_SCALE


def burst(t):
    # 7:00-10:00 ramps 4 -> 5 (a literal 3 -> 5 would step backwards from 4).
    if t < 60:
        return 1
    if t < 180:
        return round(1 + (2 - 1) * ((t - 60) / 120))
    if t < 420:
        return round(2 + (4 - 2) * ((t - 180) / 240))
    if t < 600:
        return round(4 + (5 - 4) * ((t - 420) / 180))
    return 5


def speed_scale(t):
    if t <= 150:
        base = 0.80 + (1.0 - 0.80) * (t / 150)
    else:
        base = 1.0 + (1.55 - 1.0) * ((t - 150) / 390)
    return min(1.55, base * STAGE_SCALE)


def hp_scale(t):
    if t <= 180:
        base = 1 + t / 90
    else:
        base = 3 + (t - 180) / 40
    return base * STAGE_SCALE


def elite_chance(t):
    if t < ELITE_UNLOCK:
        return 0.0
    u = max(0.0, min(1.0, (t - ELITE_UNLOCK) / (600 - ELITE_UNLOCK)))
    return 0.04 + (0.12 - 0.04) * u


def kind_weights(t):
    return {"Chaser": 10, "Swarm": 8 if t >= SWARM_UNLOCK else 0, "Brute": 4 if t >= BRUTE_UNLOCK else 0}


# Enemy.cs base data
BASE_HP = {"Chaser": 3.0, "Swarm": 1.2, "Brute": 12.0, "Warden": 60.0, "Golem": 150.0}
BASE_ORBS = {"Chaser": 1, "Swarm": 1, "Brute": 3, "Warden": 8, "Golem": 14}

WARDEN_EVERY = 30.0
GOLEM_EVERY = 60.0


# --------------------------------------------------------------------------- #
# XpSystem curve (must match Core/XpSystem.cs)
# --------------------------------------------------------------------------- #
def xp_to_next(level):
    return 5 + 5 * (level - 1) + int(0.75 * max(0, level - 8) ** 2)


def level_for(total_xp):
    level, xp = 1, total_xp
    while xp >= xp_to_next(level):
        xp -= xp_to_next(level)
        level += 1
    return level


# --------------------------------------------------------------------------- #
# Player power model (heuristic, documented)
# --------------------------------------------------------------------------- #
START_WEAPON_DPS = 4.6  # mean single-target DPS of the starter weapons at level 1
WEAPON_SLOTS = 4
LEVELS_PER_NEW_WEAPON = 4.0
STAT_GROWTH = 0.10
HORDE_GROWTH = 0.30
HORDE_CAP = 7.0


def player_dps(level):
    weapons = min(WEAPON_SLOTS, 1 + int((level - 1) // LEVELS_PER_NEW_WEAPON))
    weapon_level = 1 + (level - 1) * 0.45
    per_weapon = START_WEAPON_DPS * (1 + 0.25 * (weapon_level - 1)) / (0.95 ** (weapon_level - 1))
    single = weapons * per_weapon * (1 + STAT_GROWTH * (level - 1))
    horde_mult = min(HORDE_CAP, 1 + HORDE_GROWTH * (level - 1))
    return single, single * horde_mult


def kill_fraction(t):
    if t < 60:
        return 0.70
    if t < 180:
        return 0.85
    if t < 420:
        return 0.92
    if t < 600:
        return 0.90
    return 0.85


# --------------------------------------------------------------------------- #
# Gold model: every stage-1 source, spread over the stage
# --------------------------------------------------------------------------- #
POT_GOLD = 20 * (0.9 * 0.45 * 6.0 + 0.1 * 12.0)
GREED_GOLD = 2 * 12
OBJECTIVE_GOLD = 20 + 40 + 120
TOTAL_GOLD = POT_GOLD + GREED_GOLD + OBJECTIVE_GOLD
GOLD_FRONTLOAD = 0.55


def gold_by(t):
    u = min(1.0, t / 600.0)
    if u <= 0.5:
        return TOTAL_GOLD * GOLD_FRONTLOAD * (u / 0.5)
    return TOTAL_GOLD * (GOLD_FRONTLOAD + (1 - GOLD_FRONTLOAD) * ((u - 0.5) / 0.5))


def chest_cost(i):
    if i <= 0:
        return 30
    if i == 1:
        return 50
    prev, cur = 30, 50
    for _ in range(2, i + 1):
        prev, cur = cur, prev + cur
    return cur


# --------------------------------------------------------------------------- #
# Integration
# --------------------------------------------------------------------------- #
def sample_table(minutes, seed, include_bosses):
    rng = random.Random(seed)
    dt = 0.05
    end = minutes * 60.0
    t = 0.0
    spawn_timer = 0.0
    next_warden, next_golem = WARDEN_EVERY, GOLEM_EVERY
    spawned = killed = 0.0
    total_xp = 0.0
    rows = []
    next_sample = 0.0

    while t <= end + 1e-9:
        if t >= next_sample - 1e-9:
            weights = kind_weights(t)
            kinds = list(weights)
            probs = [weights[k] / sum(weights.values()) for k in kinds]
            e = elite_chance(t)
            hp = sum(
                p * BASE_HP[k] * (1 + e * 1.2)
                for k, p in zip(kinds, probs)
            ) * hp_scale(t)
            level = level_for(total_xp)
            single, horde = player_dps(level)
            ttk = hp / max(0.001, single)
            rows.append({
                "t": t,
                "interval": spawn_interval(t),
                "burst": burst(t),
                "elite": e * 100,
                "speed": speed_scale(t),
                "hp": hp_scale(t),
                "avg_hp": hp,
                "alive": spawned - killed,
                "level": level,
                "dps": single,
                "horde_dps": horde,
                "ttk": ttk,
                "gold": gold_by(t),
            })
            next_sample += 30.0

        spawn_timer -= dt
        while spawn_timer <= 0:
            spawn_timer += spawn_interval(t)
            n = burst(t)
            spawned += n
            kf = kill_fraction(t)
            killed += n * kf
            weights = kind_weights(t)
            kinds = list(weights)
            probs = [weights[k] / sum(weights.values()) for k in kinds]
            orbs = 0.0
            e = elite_chance(t)
            for _ in range(n):
                kind = rng.choices(kinds, probs)[0]
                base = BASE_ORBS[kind]
                elite = rng.random() < e
                orbs += min(3, base + 1) if elite and kind in ("Chaser", "Swarm", "Brute") else base
            total_xp += kf * orbs

        if include_bosses:
            if t >= next_warden:
                next_warden += WARDEN_EVERY
                spawned += 1
                killed += 1
                total_xp += BASE_ORBS["Warden"]
            if t >= next_golem:
                next_golem += GOLEM_EVERY
                spawned += 1
                killed += 1
                total_xp += BASE_ORBS["Golem"]

        total_xp += (18 * 0.35 * 3) / 600.0 * dt  # pot XP
        t += dt

    return rows


def flags_for(row, prev_level):
    flags = []
    if row["ttk"] < 0.25:
        flags.append("TOO EASY (TTK<0.25s)")
    if row["ttk"] > 4.0:
        flags.append("DAMAGE WALL (TTK>4s)")
    if row["alive"] > 300:
        flags.append("PERF (alive>300)")
    if row["level"] - prev_level > 3:
        flags.append("LEVEL SPIKE")
    return flags


def main():
    parser = argparse.ArgumentParser(description="RiftSurvivors ten-minute balance simulation")
    parser.add_argument("--minutes", type=float, default=10)
    parser.add_argument("--seed", type=int, default=1)
    parser.add_argument("--no-bosses", action="store_true", help="exclude Warden/Golem milestone spawns")
    args = parser.parse_args()

    rows = sample_table(args.minutes, args.seed, not args.no_bosses)

    print(f"RiftSurvivors balance sim - {args.minutes:g} min, seed {args.seed}, stage 1, no meta")
    print("")
    header = (f"{'time':>5} {'interval':>8} {'burst':>5} {'elite%':>6} {'speed':>5} {'hpX':>5} "
              f"{'avgHP':>6} {'alive':>6} {'level':>5} {'DPS':>7} {'TTK':>5} {'gold':>4}  flags")
    print(header)
    print("-" * len(header))
    prev_level = 1
    all_flags = []
    for row in rows:
        flags = flags_for(row, prev_level)
        prev_level = row["level"]
        all_flags.extend((round(row["t"]), f) for f in flags)
        mmss = f"{int(row['t']) // 60}:{int(row['t']) % 60:02d}"
        print(f"{mmss:>5} {row['interval']:>8.3f} {row['burst']:>5} {row['elite']:>5.1f}% {row['speed']:>5.2f} "
              f"{row['hp']:>5.2f} {row['avg_hp']:>6.1f} {row['alive']:>6.0f} {row['level']:>5} "
              f"{row['dps']:>7.1f} {row['ttk']:>5.2f} {row['gold']:>4.0f}  {', '.join(flags)}")

    print("")
    print("Checks")
    first, one_min = rows[0], rows[2]
    print(f"  opening minute        : {60 / first['interval'] * first['burst']:.0f} -> "
          f"{60 / one_min['interval'] * one_min['burst']:.0f} spawns/min, "
          f"{first['elite']:.0f}% elites, speed {first['speed']:.2f} -> {one_min['speed']:.2f}")
    print(f"  level at 1/3/10 min   : {one_min['level']} / {rows[6]['level']} / {rows[-1]['level']}")
    print(f"  final spawn rate      : {60 / rows[-1]['interval'] * rows[-1]['burst']:.0f}/min "
          f"(interval {rows[-1]['interval']:.2f}s, burst {rows[-1]['burst']})")
    print(f"  chest chain 30/50/80/130/210, shops 20/45, gold by {args.minutes:g} min: {rows[-1]['gold']:.0f}")

    if all_flags:
        counts = {}
        for _, flag in all_flags:
            counts[flag] = counts.get(flag, 0) + 1
        print("  flags                : " + "; ".join(f"{name} x{n}" for name, n in counts.items()))
    else:
        print("  flags                : none")


if __name__ == "__main__":
    main()
