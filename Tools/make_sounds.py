"""Synthesises the sound effects of the game into Assets/Audio/Effects. Needs numpy.

Run from the project folder: python3 Tools/make_sounds.py, or with "howitzer" for the howitzer only.
"""
import sys
import wave
from pathlib import Path

import numpy as np

RATE = 44100
OUT = Path("Assets/Audio/Effects")
rng = np.random.default_rng(2026)


def time(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def noise(seconds):
    return rng.standard_normal(int(seconds * RATE))


def lowpass(signal, cutoff):
    """Two one-pole filters in a row. The cutoff may change over time."""
    mix = 1 - np.exp(-2 * np.pi * np.broadcast_to(cutoff, signal.shape) / RATE)
    out = np.empty_like(signal)
    a = b = 0.0
    for i, (x, k) in enumerate(zip(signal.tolist(), mix.tolist())):
        a += k * (x - a)
        b += k * (a - b)
        out[i] = b
    return out


def highpass(signal, cutoff):
    return signal - lowpass(signal, cutoff)


def sweep(t, start, end, speed):
    """A falling sine, the thump under every shot."""
    return np.sin(2 * np.pi * np.cumsum(end + (start - end) * np.exp(-t * speed)) / RATE)


def echo(signal, seconds, cutoff, amount):
    """The answer of the hills: a dark tail behind a dry sound."""
    t = time(seconds)
    tail = lowpass(noise(seconds) * np.exp(-t * 5 / seconds), cutoff)
    tail /= np.sqrt(np.sum(tail ** 2))
    size = len(signal) + len(tail)
    wet = np.fft.irfft(np.fft.rfft(signal, size) * np.fft.rfft(tail, size), size)
    out = np.zeros(size)
    out[: len(signal)] = signal
    return out + wet * amount


def crackle(seconds, count, start, cutoff):
    out = np.zeros(int(seconds * RATE))
    for _ in range(count):
        at = int(rng.uniform(start, seconds - 0.06) * RATE)
        t = time(rng.uniform(0.01, 0.05))
        out[at : at + len(t)] += rng.standard_normal(len(t)) * np.exp(-t * 120) * rng.uniform(0.2, 1) * (1 - at / len(out))
    return lowpass(out, cutoff)


def save(name, signal, peak=0.85, loop=False):
    """One row is mono, two rows are left and right."""
    signal = signal - np.mean(signal, axis=-1, keepdims=True)
    if not loop:
        fade = min(signal.shape[-1] // 4, int(0.03 * RATE))
        signal[..., -fade:] *= np.linspace(1, 0, fade)
    signal = signal / np.max(np.abs(signal)) * peak
    with wave.open(str(OUT / f"{name}.wav"), "wb") as file:
        file.setnchannels(signal.ndim)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes((signal.T * 32767).astype("<i2").tobytes())


def blast(seconds, bright, dark, decay, thump, drive):
    t = time(seconds)
    crack = highpass(noise(seconds), 1500) * np.exp(-t * 160) * 0.8
    body = lowpass(noise(seconds), dark + (bright - dark) * np.exp(-t * 9))
    body = body / np.max(np.abs(body)) * np.exp(-t * decay)
    low = sweep(t, thump * 2.4, thump, 16) * np.exp(-t * decay * 0.9)
    return np.tanh((crack + body * 1.1 + low * 1.2) * drive)


def weapons():
    for i in range(3):
        dry = blast(1.8, 5200 - i * 500, 110, 2.6 + i * 0.3, 34 + i * 3, 2.2) + crackle(1.8, 90, 0.25, 3500) * 0.5
        save(f"explosion_{i + 1}", echo(dry, 1.6, 700, 0.5))
    for i in range(2):
        save(f"tank_gun_{i + 1}", echo(blast(0.7, 9000, 260, 7 + i, 52 + i * 4, 2.6), 1.3, 1300, 0.55))
    for i in range(2):
        burst = np.zeros(int(0.75 * RATE))
        at = 0.0
        for _ in range(5 + i):
            t = time(0.12)
            shot = highpass(noise(0.12), 700) * np.exp(-t * 75) + lowpass(noise(0.12), 900) * np.exp(-t * 45) * 2.5 + sweep(t, 330, 120, 60) * np.exp(-t * 50) * 0.7
            start = int(at * RATE)
            burst[start : start + len(shot)] += np.tanh(shot * 1.4) * rng.uniform(0.75, 1)
            at += rng.uniform(0.085, 0.12)
        save(f"rifles_{i + 1}", echo(burst, 0.9, 2200, 0.4), 0.7)

    t = time(0.5)
    tone = np.sin(2 * np.pi * np.cumsum(1900 - 1100 * (t / 0.5) ** 1.4) / RATE)
    air = highpass(lowpass(noise(0.5), 3200), 700)
    save("shell_fall", (tone * 0.5 + air * 0.6) * (t / 0.5) ** 1.6, 0.5)

    t = time(1.3)
    water = highpass(lowpass(noise(1.3), 900 + 4200 * np.exp(-t * 4)), 250) * np.minimum(t * 40, 1) * np.exp(-t * 3.4)
    save("splash", water * 2 + sweep(t, 160, 50, 14) * np.exp(-t * 9) * 0.6 + crackle(1.3, 70, 0.3, 5000) * 0.5, 0.75)

    t = time(1.8)
    fall = lowpass(noise(1.8), 420) * np.minimum(t * 12, 1) * np.exp(-t * 2.2) * 4
    save("rubble", fall + crackle(1.8, 160, 0.05, 1900) * 1.6, 0.75)


def howitzer():
    """Three layers: the shot at the gun, the wide answer of the land, and the gun running back into battery."""
    for i in range(3):
        t = time(2.2)
        # The shock wave: one sharp push and pull of the air, then torn high noise.
        shock = np.exp(-((t - 0.004) / 0.0011) ** 2) - 0.8 * np.exp(-((t - 0.009) / 0.0024) ** 2)
        crack = highpass(noise(2.2), 1100) * np.exp(-t * (95 - i * 12))
        roar = lowpass(noise(2.2), 130 + 5200 * np.exp(-t * 11))
        roar = roar / np.max(np.abs(roar)) * np.exp(-t * (3.4 + i * 0.3))
        # Small speakers cannot play the lowest tone, so an octave above goes with it.
        low = sweep(t, 125, 31 + i * 2, 13) * np.exp(-t * 2.6) + 0.6 * sweep(t, 250, 64 + i * 4, 13) * np.exp(-t * 3.6)
        flutter = 1 + 0.35 * lowpass(noise(2.2), 14) * 12 * np.exp(-t * 1.5)
        save("howitzer" if i == 0 else f"howitzer_{i + 1}", np.tanh((shock * 1.6 + crack * 0.9 + roar * 1.2 * flutter + low * 1.3) * 2.6) * (0.12 + 0.88 * np.exp(-t * 3.2)) * np.exp(-t * 0.8), 0.95)

    for i in range(2):
        t = time(5)
        sides = []
        for side in range(2):
            tail = lowpass(noise(5), 170 + 900 * np.exp(-t * 1.6)) * np.exp(-t * 0.95) * np.minimum(t * 9, 1)
            tail /= np.std(tail) * 5
            # Echoes from hills at different distances reach the ears at different moments.
            for at, power in ((0.42 + side * 0.21, 1.0), (0.95 - side * 0.17, 0.7), (1.6 + side * 0.33, 0.45), (2.5 - side * 0.2, 0.25)):
                at += rng.uniform(-0.05, 0.05)
                late = np.maximum(t - at, 0)
                tail += lowpass(noise(5), 420) * (t > at) * np.exp(-late * 5) * np.minimum(late * 60, 1) * power * 2.2
            sides.append(tail)
        save(f"howitzer_tail_{i + 1}", np.array(sides), 0.8)

    t = time(0.9)
    metal = np.zeros(len(t))
    for at, power in ((0.0, 1.0), (0.13, 0.55), (0.42, 0.8)):
        late = np.maximum(t - at, 0)
        for tone in (213, 387, 611, 947, 1480, 2310):
            metal += (t >= at) * np.sin(2 * np.pi * tone * rng.uniform(0.98, 1.02) * late) * np.exp(-late * (14 + tone / 60)) * power * 0.3
        metal += (t >= at) * highpass(noise(0.9), 900) * np.exp(-late * 90) * power * 0.5
    save("howitzer_breech", metal + highpass(lowpass(noise(0.9), 3500), 900) * np.exp(-t * 5) * 0.12, 0.6)


def movement():
    # Whole numbers of cycles make the loops seamless.
    t = time(2)
    buzz = sum(np.sin(2 * np.pi * f * n * t + n) / n ** 1.15 for f in (186, 191.5, 197, 203.5) for n in range(1, 13))
    save("drone", buzz * (1 + 0.12 * np.sin(2 * np.pi * 5.5 * t)), 0.5, loop=True)

    steps = np.zeros(int(1.2 * RATE))
    for i in range(6):
        t = time(0.1)
        grit = highpass(lowpass(noise(0.1), 2600), 350) * np.exp(-t * 42) * np.minimum(t * 250, 1)
        at = int((i * 0.2 + rng.uniform(0.01, 0.06)) * RATE)
        steps[at : at + len(t)] += grit * rng.uniform(0.6, 1)
    save("steps", steps, 0.6, loop=True)


def nature():
    seconds = 20
    size = seconds * RATE
    frequency = np.fft.rfftfreq(size, 1 / RATE)

    def band(low, high):
        # Shaped in the spectrum, so the end flows into the beginning.
        shape = 1 / (1 + (low / np.maximum(frequency, 1)) ** 4) / (1 + (frequency / high) ** 3)
        return np.fft.irfft(shape * np.exp(2j * np.pi * rng.random(len(frequency))), size)

    t = time(seconds)
    turn = 2 * np.pi * t / seconds
    gust = 0.55 + 0.25 * np.sin(turn * 2 + 1) + 0.2 * np.sin(turn * 5 + 0.4)
    low, leaves = band(60, 320), band(900, 2600)
    save("wind", low / np.std(low) * gust + leaves / np.std(leaves) * 0.22 * gust ** 2, 0.6, loop=True)

    for i in range(3):
        song = np.zeros(int(1.6 * RATE))
        pitch = rng.uniform(2700, 3900)
        for j in range(rng.integers(3, 6)):
            t = time(rng.uniform(0.07, 0.14))
            bend = pitch * rng.uniform(0.9, 1.15) + rng.uniform(-500, 500) * np.sin(np.pi * t / t[-1])
            at = int((0.05 + j * rng.uniform(0.17, 0.24)) * RATE)
            song[at : at + len(t)] += np.sin(2 * np.pi * np.cumsum(bend) / RATE) * np.sin(np.pi * t / t[-1]) ** 2 * rng.uniform(0.5, 1)
        save(f"bird_{i + 1}", echo(song, 0.8, 5000, 0.25), 0.3)


def pluck(frequency, seconds, decay):
    t = time(seconds)
    return (np.sin(2 * np.pi * frequency * t) + 0.35 * np.sin(4 * np.pi * frequency * t) * np.exp(-t * 20)) * np.exp(-t * decay) * np.minimum(t * 400, 1)


def melody(notes, step, decay):
    out = np.zeros(int((step * len(notes) + 0.35) * RATE))
    for i, note in enumerate(notes):
        tone = pluck(note, 0.34, decay)
        at = int(i * step * RATE)
        out[at : at + len(tone)] += tone
    return out


def interface():
    t = time(0.05)
    save("click", highpass(noise(0.05), 1200) * np.exp(-t * 220) + np.sin(2 * np.pi * 900 * t) * np.exp(-t * 130), 0.35)
    save("select", melody([523], 0.05, 18), 0.4)
    save("order", melody([523, 784], 0.07, 15), 0.45)
    save("cancel", melody([440, 330], 0.07, 18), 0.4)
    t = time(0.22)
    save("error", np.tanh(3 * np.sin(2 * np.pi * 138 * t)) * np.exp(-t * 9) * (np.sin(2 * np.pi * 9 * t) > -0.2), 0.3)
    t = time(0.8)
    drum = sweep(t, 150, 58, 25) * np.exp(-t * 7) + lowpass(noise(0.8), 1500) * np.exp(-t * 40)
    chord = np.zeros(len(t))
    for note in (196, 294, 392):
        tone = pluck(note, 0.8, 6)
        chord[: len(tone)] += tone * 0.3
    save("ready", drum + chord, 0.6)
    t = time(0.09)
    save("tick", np.sin(2 * np.pi * 1250 * t) * np.exp(-t * 75), 0.4)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    if sys.argv[1:] == ["howitzer"]:
        howitzer()
    else:
        weapons()
        howitzer()
        movement()
        nature()
        interface()
