"""NPC talk blips: round little bubble chirps ("뾱 · 삐 · 뿌") instead of vowel-like babble."""
import os, numpy as np, soundfile as sf
from scipy.signal import butter, sosfilt

SR, PI2 = 44100, 2 * np.pi
def T(sec): return np.arange(int(sec * SR)) / SR
def att(t, a): return np.clip(t / a, 0, 1)
def filt(x, kind, f): return sosfilt(butter(2, f, kind, fs=SR, output='sos'), x)
def noise(n): return np.random.default_rng(5).standard_normal(n)

OUT = os.path.join(os.path.dirname(__file__), 'out', 'sfx')
os.makedirs(OUT, exist_ok=True)


def chirp(f0=620, dur=.075, bend=(0.86, 1.14), shape='up'):
    t = T(dur)
    u = t / dur
    if shape == 'up': k = bend[0] + (bend[1] - bend[0]) * np.sqrt(u)          # 삐: rises
    elif shape == 'down': k = bend[1] - (bend[1] - bend[0]) * u ** .7        # 뿌: falls
    else: k = bend[0] + (bend[1] - bend[0]) * np.sin(np.pi * np.clip(u * 1.2, 0, 1))  # 뾱: up and back
    ph = PI2 * np.cumsum(f0 * k) / SR
    y = np.sin(ph) + .22 * np.sin(2 * ph) * np.exp(-t * 40) + .06 * np.sin(3 * ph) * np.exp(-t * 60)
    y += .04 * filt(noise(len(t)), 'bandpass', [2000, 6000]) * np.exp(-t * 300)  # tiny lip pop
    e = att(t, .004) * np.sin(np.pi * np.clip(u, 0, 1)) ** .6
    y = filt(y * e, 'lowpass', 5000)
    return y / np.abs(y).max() * 10 ** (-9 / 20)


if __name__ == '__main__':
    for name, shape, dur in (('pip', 'up', .07), ('pup', 'down', .08), ('pop', 'arch', .075)):
        sf.write(os.path.join(OUT, f'voice_{name}.wav'), chirp(shape=shape, dur=dur).astype(np.float32), SR, subtype='PCM_16')
        print('voice_' + name)
