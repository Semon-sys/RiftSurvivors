#!/usr/bin/env python3
"""NeonRift procedural audio generator.

Creates every sound effect and the looping music bed for NeonRift as 16-bit
mono 44100 Hz WAV files.  Pure Python standard library only (wave, math,
struct, random) - no numpy, no external packages - and fully deterministic
thanks to fixed random seeds.

Usage:
    python Tools/generate_audio.py
"""

import math
import os
import random
import struct
import wave

SR = 44100
CHANNELS = 1
SAMPLE_WIDTH = 2  # bytes -> 16-bit PCM

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Resources", "Audio")


# --------------------------------------------------------------------- utils

def fade_edges(samples, fade_in=0.002, fade_out=0.02):
    """Apply short linear fades so a file never starts or ends on a click."""
    count = len(samples)
    in_length = min(int(fade_in * SR), count // 2)
    out_length = min(int(fade_out * SR), count // 2)
    for i in range(in_length):
        samples[i] *= i / in_length
    for i in range(out_length):
        samples[count - 1 - i] *= i / out_length


def write_wav(name, samples, peak=0.7):
    """Normalise to `peak`, clamp to [-1, 1] and write a 16-bit mono WAV."""
    loudest = max((abs(value) for value in samples), default=0.0) or 1.0
    gain = peak / loudest
    values = [int(round(max(-1.0, min(1.0, value * gain)) * 32767)) for value in samples]

    path = os.path.join(OUT_DIR, name)
    with wave.open(path, "wb") as wav:
        wav.setnchannels(CHANNELS)
        wav.setsampwidth(SAMPLE_WIDTH)
        wav.setframerate(SR)
        for start in range(0, len(values), 4096):
            chunk = values[start:start + 4096]
            wav.writeframes(struct.pack("<%dh" % len(chunk), *chunk))
    return path


# ------------------------------------------------------------- sound effects

def make_shoot():
    """Short laser blip: descending square/saw sweep with a snappy decay."""
    duration = 0.08
    count = int(duration * SR)
    out = []
    phase = 0.0
    for i in range(count):
        t = i / SR
        u = t / duration
        freq = 1200.0 * (500.0 / 1200.0) ** u          # 1200 Hz -> 500 Hz
        phase += 2.0 * math.pi * freq / SR
        saw = (phase / (2.0 * math.pi)) % 1.0 * 2.0 - 1.0
        square = 1.0 if math.sin(phase) >= 0.0 else -1.0
        tone = 0.55 * square + 0.45 * saw
        attack = min(1.0, t / 0.002)
        decay = math.exp(-t / 0.018)
        out.append(tone * attack * decay)
    fade_edges(out, 0.001, 0.006)
    return out


def make_hit():
    """Impact tick: bright noise burst with a fast decay plus a low thump."""
    rng = random.Random(101)
    duration = 0.06
    count = int(duration * SR)
    out = []
    previous = 0.0
    phase = 0.0
    for i in range(count):
        t = i / SR
        noise = rng.uniform(-1.0, 1.0)
        bright = noise - previous                      # crude high-pass, keeps it ticky
        previous = noise
        thump_freq = 70.0 + 90.0 * math.exp(-t / 0.015)
        phase += 2.0 * math.pi * thump_freq / SR
        thump = math.sin(phase) * math.exp(-t / 0.012)
        crack = bright * math.exp(-t / 0.007)
        out.append(0.8 * crack + 0.5 * thump)
    fade_edges(out, 0.001, 0.008)
    return out


def make_explode():
    """Explosion: filtered noise plus a pitch-dropping low sine body."""
    rng = random.Random(202)
    duration = 0.5
    count = int(duration * SR)
    out = []
    lp1 = 0.0
    lp2 = 0.0
    phase = 0.0
    for i in range(count):
        t = i / SR
        noise = rng.uniform(-1.0, 1.0)
        # Two cascaded one-poles whose cutoff keeps closing -> rumble.
        coeff = 0.02 + 0.6 * math.exp(-t / 0.10)
        lp1 += coeff * (noise - lp1)
        lp2 += coeff * (lp1 - lp2)
        body_freq = 35.0 + 95.0 * math.exp(-t / 0.10)
        phase += 2.0 * math.pi * body_freq / SR
        body = math.sin(phase) * math.exp(-t / 0.17)
        noise_env = min(1.0, t / 0.003) * math.exp(-t / 0.13)
        out.append(2.0 * lp2 * noise_env + 0.9 * body)
    fade_edges(out, 0.002, 0.05)
    return out


def make_pickup():
    """Bright ascending sine chirp for XP pickups (900 Hz -> 1600 Hz)."""
    duration = 0.09
    count = int(duration * SR)
    out = []
    phase = 0.0
    for i in range(count):
        t = i / SR
        u = t / duration
        freq = 900.0 * (1600.0 / 900.0) ** u
        phase += 2.0 * math.pi * freq / SR
        tone = math.sin(phase) + 0.25 * math.sin(2.0 * phase)
        attack = min(1.0, t / 0.003)
        decay = math.exp(-t / 0.045)
        out.append(tone * attack * decay)
    fade_edges(out, 0.001, 0.01)
    return out


def make_levelup():
    """Triumphant C5-E5-G5-C6 arpeggio with a short echo."""
    duration = 0.6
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
            ph = 2.0 * math.pi * freq * t
            sine = math.sin(ph)
            triangle = 2.0 / math.pi * math.asin(max(-1.0, min(1.0, sine)))
            env = min(1.0, t / 0.004) * math.exp(-t / 0.07)
            out[position] += (0.65 * sine + 0.35 * triangle) * env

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


def make_dash():
    """Whoosh: noise through a sweeping band-pass resonator."""
    rng = random.Random(303)
    duration = 0.18
    count = int(duration * SR)
    out = []
    low = 0.0
    band = 0.0
    damping = 0.9
    for i in range(count):
        t = i / SR
        u = t / duration
        centre = 700.0 + 2800.0 * math.sin(math.pi * u)   # sweeps up then back down
        f = 2.0 * math.sin(math.pi * centre / SR)
        noise = rng.uniform(-1.0, 1.0)
        # Chamberlin state-variable filter; `band` is the band-pass output.
        low += f * band
        high = noise - low - damping * band
        band += f * high
        envelope = math.sin(math.pi * u) ** 1.5
        out.append(band * envelope)
    fade_edges(out, 0.003, 0.02)
    return out


def make_hurt():
    """Harsh descending distorted saw for taking damage (400 Hz -> 120 Hz)."""
    duration = 0.25
    count = int(duration * SR)
    out = []
    phase = 0.0
    for i in range(count):
        t = i / SR
        u = t / duration
        freq = 400.0 * (120.0 / 400.0) ** u
        phase += 2.0 * math.pi * freq / SR
        saw = (phase / (2.0 * math.pi)) % 1.0 * 2.0 - 1.0
        distorted = math.tanh(3.5 * saw)
        attack = min(1.0, t / 0.002)
        decay = math.exp(-t / 0.10)
        out.append(distorted * attack * decay)
    fade_edges(out, 0.001, 0.02)
    return out


def make_gameover():
    """Somber descending A4-F4-D4-A3 motif with decaying tails."""
    duration = 1.2
    count = int(duration * SR)
    out = [0.0] * count
    notes = [440.0, 349.23, 293.66, 220.0]              # A4 F4 D4 A3
    step = 0.26
    for index, freq in enumerate(notes):
        start = 0.05 + index * step
        for i in range(int(0.45 * SR)):
            t = i / SR
            position = int(start * SR) + i
            if position >= count:
                break
            ph = 2.0 * math.pi * freq * t
            tone = math.sin(ph) + 0.3 * math.sin(2.0 * ph) + 0.1 * math.sin(3.0 * ph)
            env = min(1.0, t / 0.008) * math.exp(-t / 0.16)
            out[position] += tone * env
    fade_edges(out, 0.003, 0.06)
    return out


# --------------------------------------------------------------------- music

def make_music():
    """Seamless 8-bar dark synthwave loop (148 BPM, exact sample count).

    Every event is rendered with wraparound (``add_at`` uses modulo), so note
    tails and echoes that run past the loop end continue at the start: the
    waveform is periodic by construction and loops without a click.
    """
    bpm = 148.0
    bars = 8
    beats_per_bar = 4
    total_beats = bars * beats_per_bar
    # Whole samples per beat keep every beat and eighth exactly on the sample
    # grid, so the loop is an exact number of beats long and the seam is clean.
    samples_per_beat = int(round(60.0 / bpm * SR))      # 17878 -> ~148.003 BPM
    beat = samples_per_beat / float(SR)
    count = total_beats * samples_per_beat              # exactly 572096 samples

    music = [0.0] * count

    def add_at(buffer, seconds, samples, gain=1.0):
        start = int(round(seconds * SR)) % count
        for i, value in enumerate(samples):
            buffer[(start + i) % count] += value * gain

    # --- instruments ---------------------------------------------------
    def bass_note(freq, length=0.17, tau=0.06):
        length_samples = int(length * SR)
        samples = []
        phase = 0.0
        lp = 0.0
        for i in range(length_samples):
            t = i / SR
            phase += 2.0 * math.pi * freq / SR
            saw = (phase / (2.0 * math.pi)) % 1.0 * 2.0 - 1.0
            lp += 0.08 * (saw - lp)                     # dark low-pass
            env = min(1.0, t / 0.004) * math.exp(-t / tau)
            samples.append(lp * env)
        return samples

    def arp_note(freq, length=0.22, tau=0.07):
        length_samples = int(length * SR)
        samples = []
        for i in range(length_samples):
            t = i / SR
            ph = 2.0 * math.pi * freq * t
            env = min(1.0, t / 0.003) * math.exp(-t / tau)
            samples.append((math.sin(ph) + 0.3 * math.sin(2.0 * ph)) * env)
        return samples

    def kick(length=0.16):
        length_samples = int(length * SR)
        samples = []
        phase = 0.0
        for i in range(length_samples):
            t = i / SR
            freq = 42.0 + 58.0 * math.exp(-t / 0.03)
            phase += 2.0 * math.pi * freq / SR
            env = min(1.0, t / 0.002) * math.exp(-t / 0.05)
            samples.append(math.sin(phase) * env)
        return samples

    # --- bass line: A2 A2 C3 G2 per bar, eighth-note pulses -------------
    a2, c3, g2 = 110.0, 130.8128, 97.9989
    bass_pattern = [a2, a2, c3, g2]
    bass_echo_delay = 0.75 * beat                      # dotted-eighth slapback
    for bar in range(bars):
        freq = bass_pattern[bar % len(bass_pattern)]
        for eighth in range(8):
            position = bar * 4 * beat + eighth * (beat / 2)
            accent = 1.0 if eighth == 0 else 0.8
            note = bass_note(freq)
            add_at(music, position, note, 0.9 * accent)
            add_at(music, position + bass_echo_delay, note, 0.9 * accent * 0.18)

    # --- sparse arpeggio with dotted-eighth echo ------------------------
    arp_pattern = [440.0, 523.2511, 659.2551, 783.9909]  # A4 C5 E5 G5
    echo_taps = ((0.75 * beat, 0.30), (1.5 * beat, 0.10))
    for step in range(total_beats // 2):                # one note every two beats
        freq = arp_pattern[step % len(arp_pattern)]
        position = step * 2 * beat
        note = arp_note(freq)
        add_at(music, position, note, 0.35)
        for delay, gain in echo_taps:
            add_at(music, position + delay, note, 0.35 * gain)

    # --- sidechain-style pumping (smooth, fully periodic, a bit tighter)
    depth = 0.35
    for i in range(count):
        u = (i / SR) % beat
        dip = min(1.0, u / 0.004) * math.exp(-max(0.0, u - 0.004) / 0.10)
        music[i] *= 1.0 - depth * dip

    # --- soft kick on every beat, added after the pump so it stays punchy
    kick_hit = kick()
    for b in range(total_beats):
        add_at(music, b * beat, kick_hit, 0.5)

    return music


# -------------------------------------------------------------- verification

def verify(paths):
    """Re-open every file with the wave module and report its properties."""
    print("\nVerification (re-opened with the wave module):")
    all_ok = True
    for path in paths:
        try:
            with wave.open(path, "rb") as wav:
                frames = wav.getnframes()
                rate = wav.getframerate()
                channels = wav.getnchannels()
                bits = wav.getsampwidth() * 8
                duration = frames / float(rate)
                print("  %s\n      frames=%d  rate=%d Hz  channels=%d  bits=%d  duration=%.3f s"
                      % (path, frames, rate, channels, bits, duration))
                if frames <= 0 or rate != SR or channels != 1 or bits != 16:
                    print("      INVALID")
                    all_ok = False
        except Exception as exc:  # noqa: BLE001 - report, don't crash the run
            print("  FAILED %s: %s" % (path, exc))
            all_ok = False
    return all_ok


# --------------------------------------------------------------------- entry

def main():
    os.makedirs(OUT_DIR, exist_ok=True)

    # Only the music bed is generated here; the existing SFX WAVs are left
    # untouched (their generators still live above, but are not run).
    jobs = [
        ("music.wav", make_music, 0.5),
    ]

    paths = []
    for name, make, peak in jobs:
        samples = make()
        path = write_wav(name, samples, peak)
        print("wrote %s (%d samples, %.3f s)" % (path, len(samples), len(samples) / SR))
        paths.append(path)
        del samples

    if not verify(paths):
        raise SystemExit("verification failed")
    print("\nAll %d WAV files generated and verified." % len(paths))


if __name__ == "__main__":
    main()
