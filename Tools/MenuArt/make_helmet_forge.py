"""The suit-up's helmet hit: the last (heaviest) of the three hammer hits in forger.ogg, alone,
in a big dark hall with echoes off its far walls, so it lands with weight.
Usage: make_helmet_forge.py <forger as 44.1 kHz mono wav> <out.wav>"""
import sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, fftconvolve
SR = 44100
sr, x = wavfile.read(sys.argv[1])
x = x.astype(np.float64) / 32768
hit = x[int(0.655 * SR):]                                  # the third hit, to the end of its ring
hit[: int(0.003 * SR)] *= np.linspace(0, 1, int(0.003 * SR))
length = int(5.0 * SR)
dry = np.zeros(length); dry[: len(hit)] = hit
# A low thump under it, for weight
t = np.arange(length) / SR
dry += 0.35 * np.sin(2 * np.pi * np.cumsum(45 + 40 * np.exp(-t / 0.05)) / SR) * np.exp(-t / 0.5) * np.clip(t / 0.003, 0, 1)
dry /= np.max(np.abs(dry))

def hall(seed):
    r = np.random.default_rng(seed)
    n = int(SR * 4.0)
    it = np.arange(n) / SR
    ir = r.standard_normal(n) * np.exp(-it / 1.2)
    ir = sosfilt(butter(2, 3000, "lowpass", fs=SR, output="sos"), ir)
    ir[: int(0.025 * SR)] = 0
    for delay, gain in ((0.24 + 0.006 * seed, 0.6), (0.48, 0.42), (0.75, 0.27), (1.05, 0.16), (1.4, 0.09)):
        k = int(delay * SR); ir[k:k + 64] += gain * np.hanning(64) * 40
    return ir / np.max(np.abs(ir))

out = []
for side in (0, 1):
    wet = fftconvolve(dry, hall(side))[:length]
    wet = sosfilt(butter(2, 70, "highpass", fs=SR, output="sos"), wet)
    wet /= np.max(np.abs(wet))
    out.append(dry * 0.8 + wet * 0.7)
stereo = np.stack(out, axis=1)
fade = int(0.8 * SR)
stereo[-fade:] *= (np.linspace(1, 0, fade) ** 2)[:, None]
stereo /= np.max(np.abs(stereo)); stereo *= 10 ** (-1 / 20)
wavfile.write(sys.argv[2], SR, (stereo * 32767).astype(np.int16))
print("wrote", sys.argv[2])
