"""Generates the one sound mini-3 needs that no other branch has: a soft landing thud.

Usage: python Tools/generate_mini3_sfx.py
Writes Assets/Mini3_EnvironmentEffects/Audio/land_thud.wav (44.1 kHz, 16-bit mono).
"""
import os
import wave

import numpy as np

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Mini3_EnvironmentEffects", "Audio", "land_thud.wav")


def lowpass(signal, cutoff):
    alpha = np.exp(-2 * np.pi * cutoff / SR)
    out = np.empty_like(signal)
    y = 0.0
    for i, x in enumerate(signal):
        y = (1 - alpha) * x + alpha * y
        out[i] = y
    return out


def land_thud(duration=0.32):
    t = np.arange(int(SR * duration)) / SR
    # body: a sine that drops from 95 Hz to 45 Hz, fading out fast
    freq = 45 + 50 * np.exp(-t * 18)
    body = np.sin(2 * np.pi * np.cumsum(freq) / SR) * np.exp(-t * 14)
    # dust: a short burst of low-passed noise for the scuff on the ground
    rng = np.random.default_rng(3)
    dust = lowpass(rng.standard_normal(len(t)), 900) * np.exp(-t * 30) * 0.9
    s = body + dust
    s[: int(SR * 0.003)] *= np.linspace(0, 1, int(SR * 0.003))  # no click at the start
    return s / np.max(np.abs(s)) * 0.85


def write(path, signal):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = (np.clip(signal, -1, 1) * 32767).astype(np.int16)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


if __name__ == "__main__":
    write(os.path.normpath(OUT), land_thud())
    print("wrote", os.path.normpath(OUT))
