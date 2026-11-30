"""Builds the suit-up 'hammer hit': a heavy, cinematic metal impact with a long echoing tail.

Layers recordings already in the project (all CC0 / CC-BY, see ASSETS.md), pitched down so they
sound huge, over a synthesized sub boom, then puts it in a big hall with echoes:
  - Impacts/clang_heavy_1.wav  (cast iron, CC0 by bart)  pitched down 1 and 2 octaves: the metal 'DONG'
  - Impacts/clang_heavy_2.wav  (cast iron, CC0 by bart)  at pitch, trimmed short: the strike's bite
  - Robots/ground_pound.wav    (Osare.10 pack, CC-BY 3.0) pitched down a little: the body of the hit
Usage: make_clang.py <Assets/Audio/Sfx dir> <out.wav>
"""
import sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, fftconvolve, resample

SR = 44100
src, out_path = sys.argv[1], sys.argv[2]
rng = np.random.default_rng(2010)
LENGTH = int(SR * 5.0)

def load(name):
    sr, x = wavfile.read(f"{src}/{name}")
    x = x.astype(np.float64)
    if x.ndim > 1:
        x = x.mean(axis=1)
    x /= np.max(np.abs(x)) + 1e-9
    return x

def pitch(x, factor):
    """Plays x 'factor' times slower (lower and longer), like slowing a tape"""
    return resample(x, int(len(x) * factor))

def place(x, gain, at=0.0):
    y = np.zeros(LENGTH)
    start = int(at * SR)
    n = min(len(x), LENGTH - start)
    y[start:start + n] = x[:n] * gain
    return y

def bandpass(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, hi], "bandpass", fs=SR, output="sos"), x)

def lowpass(x, f, order=2):
    return sosfilt(butter(order, f, "lowpass", fs=SR, output="sos"), x)

def highpass(x, f, order=2):
    return sosfilt(butter(order, f, "highpass", fs=SR, output="sos"), x)

clang1, clang2, pound = load("Impacts/clang_heavy_1.wav"), load("Impacts/clang_heavy_2.wav"), load("Robots/ground_pound.wav")

# The metal: the cast-iron clang an octave down (heavy plate) and two octaves down (huge, dark)
dong = place(pitch(clang1, 2.0), 0.9) + place(lowpass(pitch(clang1, 4.0), 2500), 0.7)
# The bite: the bright strike, cut to its first 80 ms
bite = clang2[: int(0.08 * SR)] * np.linspace(1, 0, int(0.08 * SR)) ** 2
bite = place(highpass(bite, 900), 0.55)
# The body: the ground pound, a little lower
body = place(lowpass(pitch(pound, 1.25), 1200), 1.0)
# The sub: a 50 Hz boom that drops in pitch on impact
t = np.arange(LENGTH) / SR
f = 38 + 55 * np.exp(-t / 0.06)
sub = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.7) * np.clip(t / 0.002, 0, 1)

dry = dong + bite + body + 1.1 * sub
dry = np.tanh(dry / np.max(np.abs(dry)) * 2.2)          # glue it together, heavy and dense

def hall(seed_offset):
    """A big dark hall: dense decaying noise, with a few strong early echoes off far walls"""
    r = np.random.default_rng(77 + seed_offset)
    n = int(SR * 4.2)
    it = np.arange(n) / SR
    ir = r.standard_normal(n) * np.exp(-it / 1.35)
    ir = lowpass(ir, 2600)
    ir[: int(0.03 * SR)] = 0                              # pre-delay
    for delay, gain in ((0.21, 0.55), (0.43, 0.38), (0.71, 0.24), (1.02, 0.14)):   # echoes
        k = int((delay + 0.004 * seed_offset) * SR)
        ir[k: k + 64] += gain * np.hanning(64) * 40
    return ir / np.max(np.abs(ir))

channels = []
for side in (0, 1):                                       # decorrelated left/right tails: wide
    wet = fftconvolve(dry, hall(side))[:LENGTH]
    wet = highpass(wet, 60)
    wet /= np.max(np.abs(wet))
    mix = dry * 0.75 + wet * 0.75
    channels.append(mix)
stereo = np.stack(channels, axis=1)

fade = int(0.8 * SR)
stereo[-fade:] *= (np.linspace(1, 0, fade) ** 2)[:, None]
stereo /= np.max(np.abs(stereo))
stereo *= 10 ** (-1 / 20)
wavfile.write(out_path, SR, (stereo * 32767).astype(np.int16))
print("wrote", out_path)
