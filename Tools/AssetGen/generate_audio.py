#!/usr/bin/env python3
"""RiftSurvivors procedural audio generator.

Creates the full retro sound-effect set and the looping BGM beds as 16-bit
mono 44100 Hz WAV files.  Pure Python standard library only (wave, math,
struct, random) - no numpy, no external packages - and fully deterministic
thanks to fixed random seeds.

Every file is written twice: once to the Resources folder the game loads
from (``Resources/Audio/Sfx`` / ``Resources/Audio/Music``) and once to the
mirror under ``Assets/Rift/Audio``.

BGM loops render every note with wraparound (see ``make_music``), and each loop is
then closed by ``seamless_loop``: a 30 ms equal-power crossfade of the tail into
the head followed by a rotation to the quietest zero crossing, so the wrap is
click-free.

Looping SFX beds (slide whoosh, shrine hum) are closed with the same
``seamless_loop`` treatment as the music so they can run on a looping source.

Usage:
    python Tools/AssetGen/generate_audio.py            # regenerate everything
    python Tools/AssetGen/generate_audio.py bgm_boss   # regenerate named jobs only
    python Tools/AssetGen/generate_audio.py --audit    # analyse shipped WAVs, change nothing
"""

import filecmp
import math
import os
import random
import shutil
import struct
import sys
import wave

SR = 44100
CHANNELS = 1
SAMPLE_WIDTH = 2  # bytes -> 16-bit PCM

# Jobs rendered as seamless loops (closed by ``seamless_loop`` before writing).
LOOPING = {
    "bgm_menu", "bgm_forest", "bgm_desert", "bgm_boss", "bgm_overtime",
    "sfx_slide_loop", "sfx_shrine_hum",
}

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SFX_RESOURCES = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Resources", "Audio", "Sfx")
MUSIC_RESOURCES = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Resources", "Audio", "Music")
SFX_MIRROR = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Audio", "Sfx")
MUSIC_MIRROR = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Audio", "Music")


# --------------------------------------------------------------------- utils

def fade_edges(samples, fade_in=0.002, fade_out=0.02):
    """Apply short linear fades so a file never starts or ends on a click.

    Not used for music loops: a fade would leave an audible dip at the seam.
    """
    count = len(samples)
    in_length = min(int(fade_in * SR), count // 2)
    out_length = min(int(fade_out * SR), count // 2)
    for i in range(in_length):
        samples[i] *= i / in_length
    for i in range(out_length):
        samples[count - 1 - i] *= i / out_length


def remove_dc(samples):
    """Subtract the mean so the clip sits symmetrically around zero."""
    if not samples:
        return samples
    mean = sum(samples) / len(samples)
    return [value - mean for value in samples]


def write_wav(path, samples, peak=0.7):
    """Normalise to `peak`, clamp to [-1, 1] and write a 16-bit mono WAV."""
    loudest = max((abs(value) for value in samples), default=0.0) or 1.0
    gain = peak / loudest
    values = [int(round(max(-1.0, min(1.0, value * gain)) * 32767)) for value in samples]

    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as wav:
        wav.setnchannels(CHANNELS)
        wav.setsampwidth(SAMPLE_WIDTH)
        wav.setframerate(SR)
        for start in range(0, len(values), 4096):
            chunk = values[start:start + 4096]
            wav.writeframes(struct.pack("<%dh" % len(chunk), *chunk))
    return path


def mirror(source, destination):
    """Copy a generated WAV to the Art mirror tree."""
    os.makedirs(os.path.dirname(destination), exist_ok=True)
    shutil.copy2(source, destination)
    return destination


# ----------------------------------------------------------- wave primitives

def sine(phase):
    return math.sin(phase)


def square(phase):
    return 1.0 if math.sin(phase) >= 0.0 else -1.0


def saw(phase):
    return (phase / (2.0 * math.pi)) % 1.0 * 2.0 - 1.0


def triangle(phase):
    return 2.0 / math.pi * math.asin(max(-1.0, min(1.0, math.sin(phase))))


def decay_envelope(t, attack, tau):
    return min(1.0, t / attack) * math.exp(-t / tau)


# ------------------------------------------------------------- sound effects

def make_bonk_hit():
    """Hollow square thump with a fast pitch drop - the default weapon impact."""
    duration = 0.12
    out = []
    phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        freq = 190.0 * (70.0 / 190.0) ** min(1.0, t / 0.09)
        phase += 2.0 * math.pi * freq / SR
        body = 0.8 * square(phase) + 0.3 * sine(2.0 * phase)
        out.append(math.tanh(1.6 * body) * decay_envelope(t, 0.001, 0.035))
    out = remove_dc(out)
    fade_edges(out, 0.001, 0.01)
    return out


def make_crit_bonk():
    """Brighter, nastier bonk: harder drive, a noise crack and a sub thump."""
    rng = random.Random(11)
    duration = 0.20
    out = []
    phase = 0.0
    sub_phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        freq = 340.0 * (95.0 / 340.0) ** min(1.0, t / 0.16)
        phase += 2.0 * math.pi * freq / SR
        sub_freq = 95.0 * (45.0 / 95.0) ** min(1.0, t / 0.18)
        sub_phase += 2.0 * math.pi * sub_freq / SR
        bright = 0.55 * square(phase) + 0.45 * saw(phase)
        crack = rng.uniform(-1.0, 1.0) * math.exp(-t / 0.012)
        sub = sine(sub_phase) * decay_envelope(t, 0.001, 0.07)
        out.append(math.tanh(4.0 * bright) * decay_envelope(t, 0.001, 0.055) + 0.45 * crack + 0.55 * sub)
    out = remove_dc(out)
    fade_edges(out, 0.001, 0.015)
    return out


def make_enemy_pop():
    """Bubbly pop: descending sine blip with a short noise burst."""
    rng = random.Random(21)
    duration = 0.14
    out = []
    phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        freq = 720.0 * (140.0 / 720.0) ** min(1.0, t / 0.12)
        phase += 2.0 * math.pi * freq / SR
        tone = sine(phase) + 0.4 * sine(2.0 * phase)
        noise = rng.uniform(-1.0, 1.0) * math.exp(-t / 0.018)
        out.append((0.8 * tone + 0.5 * noise) * decay_envelope(t, 0.001, 0.035))
    fade_edges(out, 0.001, 0.012)
    return out


def make_player_hurt():
    """Harsh descending distorted saw for taking damage."""
    rng = random.Random(31)
    duration = 0.28
    out = []
    phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        freq = 420.0 * (110.0 / 420.0) ** min(1.0, t / duration)
        phase += 2.0 * math.pi * freq / SR
        voice = math.tanh(3.5 * saw(phase)) + 0.3 * rng.uniform(-1.0, 1.0)
        out.append(voice * decay_envelope(t, 0.002, 0.10))
    fade_edges(out, 0.001, 0.02)
    return out


def make_jump():
    """Springy upward chirp: square core over a sine sweep."""
    duration = 0.16
    out = []
    phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        freq = 220.0 * (680.0 / 220.0) ** min(1.0, t / 0.11)
        phase += 2.0 * math.pi * freq / SR
        voice = 0.6 * square(phase) + 0.5 * sine(phase)
        out.append(voice * decay_envelope(t, 0.002, 0.06))
    fade_edges(out, 0.001, 0.012)
    return out


def make_slide():
    """Swooshy slide: noise swept through a falling band-pass resonator."""
    rng = random.Random(41)
    duration = 0.24
    out = []
    low = 0.0
    band = 0.0
    damping = 0.9
    for i in range(int(duration * SR)):
        t = i / SR
        u = t / duration
        centre = 2400.0 * (500.0 / 2400.0) ** u
        f = 2.0 * math.sin(math.pi * centre / SR)
        noise = rng.uniform(-1.0, 1.0)
        # Chamberlin state-variable filter; `band` is the band-pass output.
        low += f * band
        high = noise - low - damping * band
        band += f * high
        out.append(band * math.sin(math.pi * u) ** 1.2)
    fade_edges(out, 0.003, 0.02)
    return out


def make_xp_pickup():
    """Bright ascending sine chirp for XP gems (880 Hz -> 1760 Hz)."""
    duration = 0.09
    out = []
    phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        u = t / duration
        freq = 880.0 * (1760.0 / 880.0) ** u
        phase += 2.0 * math.pi * freq / SR
        voice = sine(phase) + 0.25 * sine(2.0 * phase)
        out.append(voice * decay_envelope(t, 0.003, 0.045))
    fade_edges(out, 0.001, 0.01)
    return out


def make_gold_pickup():
    """Fat coin ding: two bright notes (B5 then E6) with a shimmer tail."""
    out = [0.0] * int(0.30 * SR)
    for start, hz, gain in ((0.0, 987.77, 1.0), (0.07, 1318.51, 0.9)):
        offset = int(start * SR)
        for i in range(int(0.20 * SR)):
            position = offset + i
            if position >= len(out):
                break
            t = i / SR
            voice = sine(2.0 * math.pi * hz * t) + 0.35 * sine(4.0 * math.pi * hz * t)
            out[position] += gain * voice * decay_envelope(t, 0.002, 0.06)
    fade_edges(out, 0.001, 0.03)
    return out


def make_silver_pickup():
    """Rounder, lower coin: A5 then C#6 with a soft third harmonic."""
    out = [0.0] * int(0.26 * SR)
    for start, hz, gain in ((0.0, 880.0, 1.0), (0.06, 1108.73, 0.85)):
        offset = int(start * SR)
        for i in range(int(0.18 * SR)):
            position = offset + i
            if position >= len(out):
                break
            t = i / SR
            voice = sine(2.0 * math.pi * hz * t) + 0.2 * sine(6.0 * math.pi * hz * t)
            out[position] += gain * voice * decay_envelope(t, 0.002, 0.07)
    fade_edges(out, 0.001, 0.03)
    return out


def make_levelup():
    """Triumphant C5-E5-G5-C6 arpeggio with a short echo."""
    duration = 0.7
    count = int(duration * SR)
    out = [0.0] * count
    notes = [523.25, 659.25, 783.99, 1046.50]          # C5 E5 G5 C6
    for index, freq in enumerate(notes):
        start = 0.05 + index * 0.10
        for i in range(int(0.22 * SR)):
            t = i / SR
            position = int(start * SR) + i
            if position >= count:
                break
            phase = 2.0 * math.pi * freq * t
            voice = 0.65 * sine(phase) + 0.35 * triangle(phase)
            out[position] += voice * decay_envelope(t, 0.004, 0.07)

    # Two echo taps (set after the dry arpeggio is built).
    delay = int(0.09 * SR)
    echo = [0.0] * count
    for i, value in enumerate(out):
        if value:
            for tap, gain in ((delay, 0.32), (2 * delay, 0.12)):
                j = i + tap
                if j < count:
                    echo[j] += value * gain
    for i in range(count):
        out[i] += echo[i]
    fade_edges(out, 0.002, 0.03)
    return out


def make_chest_open():
    """Creaky lid (rising filtered noise) followed by a treasure chime."""
    rng = random.Random(51)
    duration = 0.55
    count = int(duration * SR)
    out = [0.0] * count
    low = 0.0
    band = 0.0
    damping = 0.8
    for i in range(count):
        t = i / SR
        u = min(1.0, t / 0.30)
        centre = 300.0 + 1500.0 * u
        f = 2.0 * math.sin(math.pi * centre / SR)
        noise = rng.uniform(-1.0, 1.0)
        low += f * band
        high = noise - low - damping * band
        band += f * high
        out[i] += band * (0.25 + 0.75 * u) * (1.0 - u) * 1.4

    # Chime when the lid is open.
    for start, hz, gain in ((0.22, 1318.51, 0.9), (0.26, 1975.53, 0.55), (0.32, 2637.02, 0.35)):
        offset = int(start * SR)
        for i in range(int(0.25 * SR)):
            position = offset + i
            if position >= count:
                break
            t = i / SR
            out[position] += gain * sine(2.0 * math.pi * hz * t) * decay_envelope(t, 0.003, 0.09)
    fade_edges(out, 0.002, 0.04)
    return out


def make_shrine_tick():
    """Tiny metallic tick while a shrine charges."""
    rng = random.Random(61)
    duration = 0.06
    out = []
    phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        phase += 2.0 * math.pi * 1900.0 / SR
        tick = 0.7 * square(phase) + 0.3 * rng.uniform(-1.0, 1.0)
        out.append(tick * decay_envelope(t, 0.0005, 0.008))
    fade_edges(out, 0.0005, 0.01)
    return out


def make_shrine_complete():
    """Rising shimmer chord when a shrine finishes charging."""
    duration = 0.9
    count = int(duration * SR)
    out = [0.0] * count
    notes = [440.0, 554.37, 659.25, 880.0]              # A4 C#5 E5 A5
    for index, hz in enumerate(notes):
        for i in range(count):
            t = i / SR
            swell = min(1.0, t / (0.08 + 0.05 * index)) * math.exp(-t / 0.45)
            tremolo = 0.8 + 0.2 * math.sin(2.0 * math.pi * 6.0 * t)
            phase = 2.0 * math.pi * hz * t
            out[i] += (sine(phase) + 0.25 * sine(2.0 * phase)) * swell * tremolo * 0.4
    fade_edges(out, 0.002, 0.06)
    return out


def make_portal_activate():
    """Rising resonant whoosh with vibrato - a portal spinning up."""
    rng = random.Random(71)
    duration = 0.9
    count = int(duration * SR)
    out = []
    phase = 0.0
    low = 0.0
    band = 0.0
    damping = 0.7
    for i in range(count):
        t = i / SR
        u = t / duration
        centre = 180.0 * (900.0 / 180.0) ** u
        vibrato = 1.0 + 0.04 * math.sin(2.0 * math.pi * 9.0 * t)
        phase += 2.0 * math.pi * centre * vibrato / SR
        f = 2.0 * math.sin(math.pi * centre * 2.0 / SR)
        noise = rng.uniform(-1.0, 1.0)
        low += f * band
        high = noise - low - damping * band
        band += f * high
        voice = 0.55 * sine(phase) + 0.25 * saw(phase) + 0.35 * band
        envelope = (u ** 0.7) * min(1.0, (1.0 - u) / 0.15)
        out.append(voice * envelope)
    fade_edges(out, 0.002, 0.05)
    return out


def make_boss_roar():
    """Low saw growl with a noisy, wobbling throat."""
    rng = random.Random(81)
    duration = 1.1
    count = int(duration * SR)
    out = []
    phase = 0.0
    rumble = 0.0
    for i in range(count):
        t = i / SR
        u = t / duration
        freq = 55.0 * (40.0 / 55.0) ** u
        wobble = 1.0 + 0.10 * math.sin(2.0 * math.pi * 7.0 * t)
        phase += 2.0 * math.pi * freq * wobble / SR
        growl = math.tanh(3.0 * saw(phase))
        noise = rng.uniform(-1.0, 1.0)
        rumble += 0.06 * (noise - rumble)
        throat = rumble * (0.6 + 0.4 * math.sin(2.0 * math.pi * 13.0 * t))
        envelope = min(1.0, t / 0.05) * math.exp(-t / 0.55)
        out.append((0.8 * growl + 1.6 * throat) * envelope)
    fade_edges(out, 0.01, 0.12)
    return out


def make_powerup():
    """Fast sparkle arpeggio: E5-G#5-B5-E6 with echo."""
    duration = 0.5
    count = int(duration * SR)
    out = [0.0] * count
    notes = [659.25, 830.61, 987.77, 1318.51]
    for index, hz in enumerate(notes):
        start = 0.02 + index * 0.055
        for i in range(int(0.18 * SR)):
            position = int(start * SR) + i
            if position >= count:
                break
            t = i / SR
            phase = 2.0 * math.pi * hz * t
            out[position] += (sine(phase) + 0.3 * sine(2.0 * phase)) * decay_envelope(t, 0.002, 0.06)

    delay = int(0.08 * SR)
    echo = [0.0] * count
    for i, value in enumerate(out):
        if value and i + delay < count:
            echo[i + delay] += value * 0.3
    for i in range(count):
        out[i] += echo[i]
    fade_edges(out, 0.002, 0.03)
    return out


def make_nuke():
    """Huge boom: sharp crack over a long filtered-noise blast and a sub drop."""
    rng = random.Random(91)
    duration = 1.2
    count = int(duration * SR)
    out = []
    lp1 = 0.0
    lp2 = 0.0
    phase = 0.0
    for i in range(count):
        t = i / SR
        noise = rng.uniform(-1.0, 1.0)
        # Two cascaded one-poles whose cutoff keeps closing -> rumble.
        coeff = 0.015 + 0.7 * math.exp(-t / 0.12)
        lp1 += coeff * (noise - lp1)
        lp2 += coeff * (lp1 - lp2)
        freq = 28.0 + 62.0 * math.exp(-t / 0.10)
        phase += 2.0 * math.pi * freq / SR
        sub = sine(phase) * math.exp(-t / 0.22)
        crack = (noise - lp1) * math.exp(-t / 0.02)
        blast = 2.2 * lp2 * min(1.0, t / 0.003) * math.exp(-t / 0.30)
        out.append(blast + 0.9 * sub + 0.6 * crack)
    fade_edges(out, 0.002, 0.08)
    return out


def make_ui_hover():
    """Soft high blip for menu hover."""
    duration = 0.05
    out = []
    for i in range(int(duration * SR)):
        t = i / SR
        out.append(sine(2.0 * math.pi * 1200.0 * t) * decay_envelope(t, 0.001, 0.015))
    fade_edges(out, 0.0005, 0.008)
    return out


def make_ui_click():
    """Crisp click for menu presses."""
    rng = random.Random(111)
    duration = 0.06
    out = []
    phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        freq = 900.0 * (600.0 / 900.0) ** min(1.0, t / duration)
        phase += 2.0 * math.pi * freq / SR
        voice = 0.7 * square(phase) + 0.3 * rng.uniform(-1.0, 1.0)
        out.append(voice * decay_envelope(t, 0.0005, 0.010))
    fade_edges(out, 0.0005, 0.008)
    return out


def make_bhop_tick():
    """Crisp micro-chime for a bunnyhop chain; the director raises its pitch per hop."""
    duration = 0.05
    out = []
    phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        freq = 1250.0 * (1600.0 / 1250.0) ** min(1.0, t / 0.03)
        phase += 2.0 * math.pi * freq / SR
        voice = 0.7 * sine(phase) + 0.3 * triangle(2.0 * phase)
        out.append(voice * decay_envelope(t, 0.0005, 0.010))
    fade_edges(out, 0.0005, 0.006)
    return out


def make_slide_loop():
    """Loopable gravel/wind whoosh bed for downhill crouch-slides."""
    rng = random.Random(43)
    duration = 0.60
    count = int(duration * SR)
    out = []
    low = 0.0
    band = 0.0
    damping = 1.0
    for i in range(count):
        t = i / SR
        u = t / duration
        # Slow periodic sweeps keep the texture moving without a seam.
        centre = 900.0 + 500.0 * math.sin(2.0 * math.pi * 2.0 * u) \
            + 220.0 * math.sin(2.0 * math.pi * 5.0 * u)
        f = 2.0 * math.sin(math.pi * centre / SR)
        noise = rng.uniform(-1.0, 1.0)
        low += f * band
        high = noise - low - damping * band
        band += f * high
        grain = 0.5 + 0.5 * math.sin(2.0 * math.pi * 13.0 * u)     # periodic grit
        out.append((0.65 * band + 0.18 * noise) * (0.6 + 0.4 * grain))
    return out


def make_pot_crack():
    """Sharp ceramic crack: high-passed noise snap with a brittle ring."""
    rng = random.Random(53)
    duration = 0.14
    out = []
    previous = 0.0
    ring_phase = 0.0
    for i in range(int(duration * SR)):
        t = i / SR
        noise = rng.uniform(-1.0, 1.0)
        bright = noise - previous
        previous = noise
        ring_phase += 2.0 * math.pi * 2350.0 / SR
        crack = bright * math.exp(-t / 0.008)
        ring = 0.35 * (sine(ring_phase) + 0.4 * sine(2.0 * ring_phase)) * math.exp(-t / 0.045)
        out.append(0.8 * crack + ring)
    fade_edges(out, 0.0005, 0.01)
    return out


def make_pot_shatter():
    """Ceramic burst: crack, scattered shard ticks and a low clay thump."""
    rng = random.Random(54)
    duration = 0.42
    count = int(duration * SR)
    out = [0.0] * count

    previous = 0.0
    for i in range(int(0.10 * SR)):
        t = i / SR
        noise = rng.uniform(-1.0, 1.0)
        bright = noise - previous
        previous = noise
        out[i] += 1.1 * bright * math.exp(-t / 0.02)

    for _ in range(9):
        start = rng.uniform(0.03, 0.30)
        hz = rng.uniform(1400.0, 3400.0)
        gain = rng.uniform(0.2, 0.55)
        offset = int(start * SR)
        for i in range(int(0.05 * SR)):
            position = offset + i
            if position >= count:
                break
            t = i / SR
            out[position] += gain * sine(2.0 * math.pi * hz * t) * math.exp(-t / 0.012)

    phase = 0.0
    for i in range(int(0.18 * SR)):
        t = i / SR
        phase += 2.0 * math.pi * (120.0 * math.exp(-t / 0.05) + 55.0) / SR
        out[i] += 0.7 * sine(phase) * math.exp(-t / 0.06)

    fade_edges(out, 0.0005, 0.03)
    return out


def make_shrine_hum():
    """Loopable warm charge hum: an A-minor-ish chord with a slow shimmer."""
    duration = 1.20
    count = int(duration * SR)
    out = [0.0] * count
    for hz, gain in ((110.0, 1.0), (164.81, 0.5), (220.0, 0.45), (329.63, 0.2)):
        for i in range(count):
            t = i / SR
            tremolo = 0.75 + 0.25 * math.sin(2.0 * math.pi * (0.5 + hz / 440.0) * t)
            phase = 2.0 * math.pi * hz * t
            out[i] += gain * (sine(phase) + 0.2 * sine(2.0 * phase)) * tremolo
    return out


def make_shop_buy():
    """Warm coin jingle: quick E6-G#6-B6 arpeggio with a silver shimmer."""
    duration = 0.40
    count = int(duration * SR)
    out = [0.0] * count
    for index, hz in enumerate((1318.51, 1661.22, 1975.53)):
        start = 0.015 + index * 0.045
        for i in range(int(0.22 * SR)):
            position = int(start * SR) + i
            if position >= count:
                break
            t = i / SR
            voice = sine(2.0 * math.pi * hz * t) + 0.3 * sine(4.0 * math.pi * hz * t)
            out[position] += (1.0 - 0.2 * index) * voice * decay_envelope(t, 0.002, 0.06)
    fade_edges(out, 0.001, 0.03)
    return out


def make_overtime_horn():
    """Dramatic horn: stacked saws rising a fifth with vibrato and echo."""
    duration = 1.3
    count = int(duration * SR)
    out = [0.0] * count
    for index, hz in enumerate((164.81, 246.94, 329.63)):        # E3 B3 E4
        phase = 0.0
        for i in range(count):
            t = i / SR
            u = min(1.0, t / 0.8)
            freq = hz * (1.0 + 0.5 * u) * (1.0 + 0.01 * math.sin(2.0 * math.pi * 6.0 * t))
            phase += 2.0 * math.pi * freq / SR
            breath = 0.18 * math.sin(2.0 * math.pi * 5.0 * t) * math.exp(-t / 0.4)
            out[i] += (0.32 / (1 + index)) * (math.tanh(1.8 * saw(phase)) + breath) \
                * min(1.0, t / 0.03) * math.exp(-t / 0.6)

    delay = int(0.11 * SR)
    echo = [0.0] * count
    for i, value in enumerate(out):
        if not value:
            continue
        for tap, gain in ((delay, 0.3), (2 * delay, 0.12)):
            j = i + tap
            if j < count:
                echo[j] += value * gain
    for i in range(count):
        out[i] += echo[i]
    out = remove_dc(out)
    fade_edges(out, 0.002, 0.08)
    return out


# --------------------------------------------------------------------- music

def make_music(bpm, bars, bass_pattern, arp_pattern, *, seed=7, arp_step=2,
               bass_gain=0.9, arp_gain=0.35, arp_bright=0.3, kick_gain=0.5,
               pump_depth=0.35, hat_gain=0.0, bass_drive=1.0):
    """Render one seamless loop of bass + arpeggio + kick.

    Every event is rendered with wraparound (``add_at`` uses modulo), so note
    tails and echoes that run past the loop end continue at the start: the
    waveform is periodic by construction and loops without a click.  The
    sample count is an exact whole number of beats, so the pump and kick also
    line up across the seam.
    """
    beats_per_bar = 4
    total_beats = bars * beats_per_bar
    # Whole samples per beat keep every beat and eighth exactly on the sample
    # grid, so the loop is an exact number of beats long and the seam is clean.
    samples_per_beat = int(round(60.0 / bpm * SR))
    beat = samples_per_beat / float(SR)
    count = total_beats * samples_per_beat

    music = [0.0] * count

    def add_at(seconds, samples, gain=1.0):
        start = int(round(seconds * SR)) % count
        for i, value in enumerate(samples):
            music[(start + i) % count] += value * gain

    # --- instruments ---------------------------------------------------
    def bass_note(hz, length=0.17, tau=0.06):
        samples = []
        phase = 0.0
        low = 0.0
        for i in range(int(length * SR)):
            t = i / SR
            phase += 2.0 * math.pi * hz / SR
            low += 0.08 * (saw(phase) - low)                     # dark low-pass
            samples.append(math.tanh(bass_drive * low) * decay_envelope(t, 0.004, tau))
        return samples

    def arp_note(hz, length=0.22, tau=0.07):
        samples = []
        for i in range(int(length * SR)):
            t = i / SR
            phase = 2.0 * math.pi * hz * t
            voice = sine(phase) + arp_bright * sine(2.0 * phase)
            samples.append(voice * decay_envelope(t, 0.003, tau))
        return samples

    def kick(length=0.16):
        samples = []
        phase = 0.0
        for i in range(int(length * SR)):
            t = i / SR
            hz = 42.0 + 58.0 * math.exp(-t / 0.03)
            phase += 2.0 * math.pi * hz / SR
            samples.append(sine(phase) * decay_envelope(t, 0.002, 0.05))
        return samples

    def hat(length=0.05):
        rng = random.Random(seed)
        samples = []
        previous = 0.0
        for i in range(int(length * SR)):
            t = i / SR
            noise = rng.uniform(-1.0, 1.0)
            bright = noise - previous                            # crude high-pass
            previous = noise
            samples.append(bright * math.exp(-t / 0.012))
        return samples

    # --- bass line: eighth-note pulses, one chord root per bar ---------
    echo_delay = 0.75 * beat                                  # dotted-eighth slapback
    for bar in range(bars):
        hz = bass_pattern[bar % len(bass_pattern)]
        for eighth in range(8):
            position = bar * beats_per_bar * beat + eighth * (beat / 2.0)
            accent = 1.0 if eighth == 0 else 0.8
            note = bass_note(hz)
            add_at(position, note, bass_gain * accent)
            add_at(position + echo_delay, note, bass_gain * accent * 0.18)

    # --- arpeggio with dotted-eighth echo ------------------------------
    echo_taps = ((0.75 * beat, 0.30), (1.5 * beat, 0.10))
    for step in range(total_beats // arp_step):
        hz = arp_pattern[step % len(arp_pattern)]
        position = step * arp_step * beat
        note = arp_note(hz)
        add_at(position, note, arp_gain)
        for delay, gain in echo_taps:
            add_at(position + delay, note, arp_gain * gain)

    # --- hats on every half beat for the driving tracks ----------------
    if hat_gain > 0.0:
        hat_hit = hat()
        for half in range(total_beats * 2):
            add_at(half * (beat / 2.0), hat_hit, hat_gain * (1.0 if half % 2 == 0 else 0.6))

    # --- sidechain-style pumping (smooth, fully periodic) --------------
    for i in range(count):
        u = (i / SR) % beat
        dip = min(1.0, u / 0.004) * math.exp(-max(0.0, u - 0.004) / 0.10)
        music[i] *= 1.0 - pump_depth * dip

    # --- kick on every beat, added after the pump so it stays punchy ---
    kick_hit = kick()
    for b in range(total_beats):
        add_at(b * beat, kick_hit, kick_gain)

    return music


def make_bgm_menu():
    """124 BPM, 8 bars (~15.5 s): mellow A-minor menu loop."""
    return make_music(
        124.0, 8,
        [110.00, 87.31, 130.81, 98.00],                    # A2 F2 C3 G2
        [440.00, 523.25, 659.25, 783.99],                  # A4 C5 E5 G5
        arp_bright=0.2, kick_gain=0.4, pump_depth=0.28)


def make_bgm_forest():
    """140 BPM, 8 bars (~13.7 s): bright pentatonic romp."""
    return make_music(
        140.0, 8,
        [98.00, 110.00, 130.81, 146.83],                   # G2 A2 C3 D3
        [440.00, 523.25, 587.33, 659.25, 783.99],          # A4 C5 D5 E5 G5
        arp_bright=0.35, kick_gain=0.5, pump_depth=0.32)


def make_bgm_desert():
    """132 BPM, 8 bars (~14.5 s): sparse phrygian heat haze."""
    return make_music(
        132.0, 8,
        [73.42, 77.78, 65.41, 82.41],                      # D2 Eb2 C2 E2
        [587.33, 698.46, 440.00, 523.25],                  # D5 F5 A4 C5
        seed=23, arp_bright=0.15, kick_gain=0.35, pump_depth=0.25)


def make_bgm_boss():
    """150 BPM, 8 bars (~12.8 s): driving E-minor boss loop."""
    return make_music(
        150.0, 8,
        [82.41, 98.00, 116.54, 123.47],                    # E2 G2 Bb2 B2
        [329.63, 392.00, 466.16, 493.88],                  # E4 G4 Bb4 B4
        seed=13, arp_step=1, arp_bright=0.5, kick_gain=0.6, pump_depth=0.4,
        hat_gain=0.12, bass_drive=2.2)


def make_bgm_overtime():
    """160 BPM, 8 bars (~12.0 s): tense E-phrygian overtime loop with driving hats."""
    return make_music(
        160.0, 8,
        [82.41, 87.31, 98.00, 110.00],                     # E2 F2 G2 A2
        [329.63, 349.23, 392.00, 440.00, 493.88],          # E4 F4 G4 A4 B4
        seed=17, arp_step=1, arp_bright=0.55, kick_gain=0.62, pump_depth=0.42,
        hat_gain=0.10, bass_drive=2.4)


def seamless_loop(samples, fade=0.030):
    """Close a rendered BGM loop: 30 ms equal-power crossfade plus rotation.

    The last ``fade`` seconds are blended into the head (equal-power weights,
    ``sin``/``cos``, so the summed loudness stays constant) and the blended tail
    is trimmed off, which makes the waveform continuous across the wrap.  The
    loop is then rotated to the sample where the waveform moves the least, so
    the seam lands on a quiet zero crossing instead of an arbitrary beat.
    """
    count = len(samples)
    length = int(fade * SR)
    if length <= 0 or 2 * length >= count:
        return samples

    out = list(samples[:count - length])
    for i in range(length):
        theta = (i + 0.5) / length * (math.pi / 2.0)
        out[i] = samples[i] * math.sin(theta) + samples[count - length + i] * math.cos(theta)

    best_index = 0
    best_step = None
    previous = out[-1]
    for index, value in enumerate(out):
        step = abs(value - previous)
        if best_step is None or step < best_step:
            best_step = step
            best_index = index
        previous = value
    return out[best_index:] + out[:best_index]


# -------------------------------------------------------------- verification

def loop_seam(path):
    """Return (seam step, max adjacent step, peak) of a WAV in int16 units.

    A seamless loop wraps the last sample straight into the first, so the step
    across the seam should be tiny - the generator holds bgm seams under 0.1%
    of peak (see ``seamless_loop``).
    """
    with wave.open(path, "rb") as wav:
        count = wav.getnframes()
        raw = wav.readframes(count)
    values = struct.unpack("<%dh" % count, raw)
    peak = max(abs(value) for value in values) or 1
    seam = abs(values[0] - values[-1])
    max_step = 0
    previous = values[0]
    for value in values[1:]:
        step = abs(value - previous)
        if step > max_step:
            max_step = step
        previous = value
    return seam, max_step, peak


def verify(paths):
    """Re-open every file with the wave module and report its properties."""
    print("\nVerification (re-opened with the wave module):")
    all_ok = True
    for path in paths:
        name = os.path.basename(path)
        try:
            with wave.open(path, "rb") as wav:
                frames = wav.getnframes()
                rate = wav.getframerate()
                channels = wav.getnchannels()
                bits = wav.getsampwidth() * 8
            duration = frames / float(rate)
            print("  %-22s frames=%7d  rate=%d Hz  channels=%d  bits=%d  duration=%.3f s"
                  % (name, frames, rate, channels, bits, duration))
            if frames <= 0 or rate != SR or channels != 1 or bits != 16:
                print("      INVALID")
                all_ok = False
            if os.path.splitext(name)[0] in LOOPING:
                seam, max_step, peak = loop_seam(path)
                percent = 100.0 * seam / peak
                ok = percent <= 0.1
                print("      loop-gap: seam step=%d (%.4f%% of peak, limit 0.1%%)  max adjacent step=%d  -> %s"
                      % (seam, percent, max_step, "PASS" if ok else "FAIL"))
                all_ok = all_ok and ok
        except Exception as exc:  # noqa: BLE001 - report, don't crash the run
            print("  FAILED %s: %s" % (name, exc))
            all_ok = False
    return all_ok


def verify_mirrors(pairs):
    """Check the Assets/Rift/Audio mirror copies are byte-identical."""
    print("\nMirror check (Resources copy vs Assets/Rift/Audio copy):")
    all_ok = True
    for source, copy in pairs:
        same = os.path.exists(copy) and filecmp.cmp(source, copy, shallow=False)
        print("  %-22s -> %s" % (os.path.basename(source), "OK" if same else "MISMATCH"))
        all_ok = all_ok and same
    return all_ok


def analyse(path):
    """Return loudness, DC and seam statistics for one 16-bit mono WAV."""
    with wave.open(path, "rb") as wav:
        count = wav.getnframes()
        raw = wav.readframes(count)
    values = struct.unpack("<%dh" % count, raw)
    peak = max((abs(value) for value in values), default=0) or 1
    mean = sum(values) / float(count) if count else 0.0
    seam = abs(values[0] - values[-1]) if count else 0
    peak_dbfs = 20.0 * math.log10(peak / 32768.0) if peak else -120.0
    return {
        "frames": count,
        "peak": peak,
        "peak_dbfs": peak_dbfs,
        "dc": mean / 32768.0,
        "seam_percent": 100.0 * seam / peak,
        "head": abs(values[0]) / peak if count else 0.0,
        "tail": abs(values[-1]) / peak if count else 0.0,
    }


def audit(root):
    """Scan every shipped WAV under ``root`` and flag clipping, DC and clicks."""
    print("Audio audit of %s" % root)
    files = []
    for folder, _dirs, names in os.walk(root):
        for name in sorted(names):
            if name.lower().endswith(".wav"):
                files.append(os.path.join(folder, name))

    problems = 0
    for path in sorted(files):
        info = analyse(path)
        flags = []
        if info["peak_dbfs"] > -1.0:
            flags.append("CLIP")
        if abs(info["dc"]) > 0.002:
            flags.append("DC")
        looping = os.path.splitext(os.path.basename(path))[0] in LOOPING
        if looping and info["seam_percent"] > 0.1:
            flags.append("SEAM")
        if not looping and (info["head"] > 0.05 or info["tail"] > 0.05):
            flags.append("EDGE")
        print("  %-44s peak=%6.2f dBFS  dc=%+.4f  seam=%6.3f%%  head=%4.2f tail=%4.2f  %s"
              % (os.path.relpath(path, root), info["peak_dbfs"], info["dc"],
                 info["seam_percent"], info["head"], info["tail"],
                 " ".join(flags) if flags else "ok"))
        if flags:
            problems += 1

    print("Audited %d files, %d flagged." % (len(files), problems))
    return problems == 0


# --------------------------------------------------------------------- entry

SFX_JOBS = [
    ("sfx_bonk_hit", make_bonk_hit, 0.75),
    ("sfx_crit_bonk", make_crit_bonk, 0.80),
    ("sfx_enemy_pop", make_enemy_pop, 0.70),
    ("sfx_player_hurt", make_player_hurt, 0.80),
    ("sfx_jump", make_jump, 0.60),
    ("sfx_slide", make_slide, 0.55),
    ("sfx_slide_loop", make_slide_loop, 0.50),
    ("sfx_bhop_tick", make_bhop_tick, 0.42),
    ("sfx_xp_pickup", make_xp_pickup, 0.55),
    ("sfx_gold_pickup", make_gold_pickup, 0.65),
    ("sfx_silver_pickup", make_silver_pickup, 0.60),
    ("sfx_shop_buy", make_shop_buy, 0.60),
    ("sfx_levelup", make_levelup, 0.70),
    ("sfx_chest_open", make_chest_open, 0.70),
    ("sfx_pot_crack", make_pot_crack, 0.62),
    ("sfx_pot_shatter", make_pot_shatter, 0.70),
    ("sfx_shrine_tick", make_shrine_tick, 0.45),
    ("sfx_shrine_hum", make_shrine_hum, 0.38),
    ("sfx_shrine_complete", make_shrine_complete, 0.65),
    ("sfx_portal_activate", make_portal_activate, 0.65),
    ("sfx_boss_roar", make_boss_roar, 0.80),
    ("sfx_powerup", make_powerup, 0.65),
    ("sfx_nuke", make_nuke, 0.85),
    ("sfx_overtime_horn", make_overtime_horn, 0.78),
    ("sfx_ui_hover", make_ui_hover, 0.35),
    ("sfx_ui_click", make_ui_click, 0.45),
]

MUSIC_JOBS = [
    ("bgm_menu", make_bgm_menu, 0.50),
    ("bgm_forest", make_bgm_forest, 0.50),
    ("bgm_desert", make_bgm_desert, 0.50),
    ("bgm_boss", make_bgm_boss, 0.55),
    ("bgm_overtime", make_bgm_overtime, 0.55),
]


def main(only=()):
    selected = set(only)

    def wanted(name):
        return not selected or name in selected

    for folder in (SFX_RESOURCES, MUSIC_RESOURCES, SFX_MIRROR, MUSIC_MIRROR):
        os.makedirs(folder, exist_ok=True)

    paths = []
    mirrors = []

    print("SFX:")
    for name, make, peak in SFX_JOBS:
        if not wanted(name):
            continue
        samples = make()
        if name in LOOPING:
            samples = seamless_loop(samples)
        path = write_wav(os.path.join(SFX_RESOURCES, name + ".wav"), samples, peak)
        copy = mirror(path, os.path.join(SFX_MIRROR, name + ".wav"))
        print("  wrote %-20s (%6d samples, %.3f s)" % (name, len(samples), len(samples) / SR))
        paths.append(path)
        mirrors.append((path, copy))
        del samples

    print("Music:")
    for name, make, peak in MUSIC_JOBS:
        if not wanted(name):
            continue
        samples = seamless_loop(make())
        path = write_wav(os.path.join(MUSIC_RESOURCES, name + ".wav"), samples, peak)
        copy = mirror(path, os.path.join(MUSIC_MIRROR, name + ".wav"))
        print("  wrote %-20s (%7d samples, %.3f s)" % (name, len(samples), len(samples) / SR))
        paths.append(path)
        mirrors.append((path, copy))
        del samples

    ok = verify(paths)
    ok = verify_mirrors(mirrors) and ok
    if not ok:
        raise SystemExit("verification failed")
    print("\nAll %d WAV files generated and verified (%d SFX + %d BGM jobs in the set)."
          % (len(paths), len(SFX_JOBS), len(MUSIC_JOBS)))


if __name__ == "__main__":
    arguments = sys.argv[1:]
    if arguments and arguments[0] == "--audit":
        audit_root = arguments[1] if len(arguments) > 1 else os.path.join(
            PROJECT_ROOT, "Assets", "Rift", "Resources", "Audio")
        raise SystemExit(0 if audit(audit_root) else 1)
    main(arguments)
