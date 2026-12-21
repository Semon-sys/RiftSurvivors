---
name: rift-balance-sim
description: Headless 600-second pacing, XP and DPS simulation protocol for RiftSurvivors - validate balance numbers in Python before touching Unity code. Use for any spawn-curve, XP-curve, enemy-scaling or damage tuning.
---

# Rift balance sim

Tune in a script first, then port to C#.

## What to simulate

1. **Spawn pressure** over 600 s: `SpawnInterval(t)`, `BurstSize(t)`, `EliteChance(t)`.
   Expected enemies alive follows `dN/dt = Burst/SpawnInterval - killRate(N)`.
2. **XP curve**: `XpToNext(L) = 5 + 5(L-1) + floor(0.75 * max(0, L-8)^2)`.
   Levels reached by minute for expected kill counts.
3. **DPS**: weapon damage at level `L` x attack rate x projectiles x crit expectation.
   Compare to `HpScale(t) * baseEnemyHp` - time-to-kill (TTK) should stay in a
   readable band (~0.5-2 s for trash, longer for elites).

## Protocol

```powershell
python Tools\BalanceSim\sim.py --minutes 10 --seed 1
```

(Write the script under `Tools/BalanceSim/` if it does not exist - the tools folder is shared.)

- Print a table per 30 s: interval, burst, elite %, speed scale, HP scale, expected alive, level, DPS, TTK.
- Flag: TTK < 0.25 s (too easy), TTK > 4 s (damage wall), alive > 300 (perf), level spikes.
- Only after the numbers look right, port the constants to `WaveDirector.cs` / `XpSystem.cs` and
  run the Unity gates from `rift-unity-gates`.
