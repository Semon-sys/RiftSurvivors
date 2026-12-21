# CONTRACTS

Cross-chat API contracts for RiftSurvivors. Each section is owned by the chat that
maintains it; treat the signatures here as locked unless the owning chat updates them.

## Audio (Chat 7)

`AudioDirector` lives in `Assets/Rift/Scripts/Audio/AudioDirector.cs` and loads clips from
`Resources/Audio/Sfx` and `Resources/Audio/Music`. The original cue set is unchanged; the
following cues were added on top of it:

```
sfx_bhop_tick      sfx_slide_loop   sfx_pot_crack    sfx_pot_shatter
sfx_shrine_hum     sfx_shop_buy     sfx_overtime_horn
bgm_overtime
```

`sfx_crit_bonk` already shipped and now has a sub-bass thump added.

### Existing API (kept, do not break)

```csharp
public void Play(string name, float volume = 1f, float pitchJitter = 0.06f);
public void PlayMusic();
public void PlayMusic(string trackName);
public void SetMusicPitch(float pitch);
public void SetMusicVolume(float slider);   // 0-1 UI slider, decibel-curved internally
public void SetSfxVolume(float slider);      // 0-1 UI slider, decibel-curved internally
```

Legacy aliases (`shoot`, `hit`, `explode`, `pickup`, `levelup`, `dash`, `hurt`,
`gameover`, `music`) still resolve exactly as before.

### New optional API (call these from gameplay when the events exist)

```csharp
// One-shot with an explicit pitch multiplier (chain-scaled ticks).
public void PlayPitched(string name, float volume, float pitch, float pitchJitter = 0f);

// Bunnyhop chain tick: one semitone up per chained hop, capped an octave.
// Wire to PlayerController.HopChained(int chain, float speedMultiplier).
public void PlayBhopTick(int chainCount);

// Looping SFX beds (own AudioSource each, faded in/out, capped at 3).
public void StartLoop(string name, float level = 1f, float fadeSeconds = 0.12f);
public void StopLoop(string name, float fadeSeconds = 0.15f);
public void StopAllLoops(float fadeSeconds = 0.2f);

// Convenience beds: intensity/progress are 0-1.
public void SetSlideLoop(bool active, float intensity = 1f);       // sfx_slide_loop, downhill slides
public void SetShrineHum(bool active, float progress = 1f);        // sfx_shrine_hum, ChargeShrine

// BGM: crossfade to a track over a custom duration ("bgm_boss" or bare "boss").
public void FadeToTrack(string trackName, float fadeSeconds = 0.8f);

// Briefly pull the music down under a heavy hit (0-1 level, hold seconds).
public void DuckMusic(float level = 0.6f, float seconds = 0.25f);

// Per-cue rate-limit override in seconds (0 disables it); tuning hook only.
public void SetCueCooldown(string name, float seconds);

// 0-1 slider -> amplitude along a 24 dB curve; pure, unit-testable.
public static float SliderToVolume(float slider);
```

### Mix behaviour built into the director

- 8 pooled one-shot voices; when all are busy the oldest voice is stolen.
- Per-cue cooldowns (0.045 s for bonk/crit, 0.05 s for enemy pops, 0.03 s for XP) so
  hordes collapse into clean hits instead of clipping.
- Default pitch jitter is +/-6% (0.94-1.06); XP pickups climb a semitone per rapid
  pickup inside a 0.6 s window and decay after it lapses.
- `sfx_crit_bonk`, `sfx_boss_roar`, `sfx_nuke`, `sfx_pot_shatter` and `sfx_overtime_horn`
  duck the music briefly.
- Overtime: call `FadeToTrack("bgm_overtime", 0.8f)` at the 10:00 mark (and play
  `sfx_overtime_horn`); boss music stays `FadeToTrack("bgm_boss", 0.8f)`.

### Suggested wiring (outside Chat 7's ownership)

- `PlayerController`: on `HopChained` -> `audio.PlayBhopTick(chain)`;
  while sliding -> `audio.SetSlideLoop(true, speed01)` / `SetSlideLoop(false)`.
- `BreakablePot`: on crack -> `Play("sfx_pot_crack", 0.4f)`; on break -> `Play("sfx_pot_shatter", 0.7f)`.
- `ShopNpc` / gold purchases -> `Play("sfx_shop_buy", 0.6f)`.
- `ChargeShrine`: while charging -> `SetShrineHum(true, progress)`; on completion -> `SetShrineHum(false)`.
