"""Tiny additive/FM synth + sequencer for cozy, Animal-Crossing-like loops."""
import numpy as np, soundfile as sf
from scipy.signal import fftconvolve, butter, sosfilt

SR = 44100
PI2 = 2 * np.pi
NOTE = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}
SRC = "C:/Users/mbc/Downloads/사운드/"


def midi(n):
    pc, i = NOTE[n[0]], 1
    while i < len(n) and n[i] in '#b':
        pc += 1 if n[i] == '#' else -1
        i += 1
    return pc + 12 * (int(n[i:]) + 1)


def hz(m): return 440.0 * 2 ** ((m - 69) / 12)
def T(sec): return np.arange(max(1, int(sec * SR))) / SR
def att(t, a): return np.clip(t / a, 0, 1)


def gate(t, dur, rel):
    g = np.ones_like(t)
    m = t > dur
    g[m] = np.clip(1 - (t[m] - dur) / rel, 0, 1)
    return g


def sos(kind, f, order=2): return butter(order, f, kind, fs=SR, output='sos')
def filt(x, kind, f, order=2): return sosfilt(sos(kind, f, order), x)


rng = np.random.default_rng(11)
NOISE = rng.standard_normal(SR * 4)


def noise(n): return NOISE[:n] if n <= len(NOISE) else rng.standard_normal(n)


# ---------------------------------------------------------------- pitched instruments
def epiano(f, d, v):
    t = T(d + .45)
    I = 1.5 * np.exp(-t * 5) + .25
    y = np.sin(PI2 * f * t + I * np.sin(PI2 * f * t))
    y += .10 * np.sin(PI2 * f * 4 * t) * np.exp(-t * 25)
    e = att(t, .004) * np.exp(-t * 1.4) * gate(t, d, .22)
    return y * e * v


def bass(f, d, v):
    t = T(d + .1)
    ph = PI2 * f * t
    y = np.sin(ph) + .45 * np.sin(2 * ph) * np.exp(-t * 5) + .22 * np.sin(3 * ph) * np.exp(-t * 9)
    y += .25 * noise(len(t)) * np.exp(-t * 250)  # finger thump
    e = att(t, .003) * (.5 + .5 * np.exp(-t * 7)) * np.exp(-t * .9) * gate(t, d * .9, .05)
    return np.tanh(1.4 * y) * e * v


def upright(f, d, v):
    t = T(d + .15)
    ph = PI2 * f * t
    y = np.sin(ph) + .3 * np.sin(2 * ph) * np.exp(-t * 4) + .12 * np.sin(3 * ph) * np.exp(-t * 7)
    e = att(t, .006) * np.exp(-t * 2.2) * gate(t, d * .95, .08)
    return np.tanh(1.2 * y) * e * v


def marimba(f, d, v):
    t = T(1.1)
    y = (np.sin(PI2 * f * t) * np.exp(-t * 6)
         + .28 * np.sin(PI2 * f * 3.93 * t) * np.exp(-t * 22)
         + .07 * np.sin(PI2 * f * 9.4 * t) * np.exp(-t * 55))
    y += .05 * noise(len(t)) * np.exp(-t * 400)
    return y * att(t, .001) * v


def vibes(f, d, v):
    t = T(d + 1.2)
    y = np.sin(PI2 * f * t) + .22 * np.sin(PI2 * f * 4 * t) * np.exp(-t * 6)
    trem = 1 - .28 * (.5 + .5 * np.sin(PI2 * 5.5 * t))
    e = att(t, .002) * np.exp(-t * 1.3) * gate(t, d + .3, .6) * trem
    return y * e * v


def musicbox(f, d, v):
    t = T(2.2)
    y = (np.sin(PI2 * f * t) * np.exp(-t * 2.0)
         + .30 * np.sin(PI2 * f * 3.0 * t) * np.exp(-t * 7)
         + .12 * np.sin(PI2 * f * 5.9 * t) * np.exp(-t * 16))
    return y * att(t, .001) * v


def glock(f, d, v):
    t = T(1.6)
    y = (np.sin(PI2 * f * t) * np.exp(-t * 3)
         + .35 * np.sin(PI2 * f * 2.76 * t) * np.exp(-t * 9)
         + .15 * np.sin(PI2 * f * 5.4 * t) * np.exp(-t * 20))
    return y * att(t, .0008) * v


def flute(f, d, v):
    t = T(d + .1)
    vib = 1 + .006 * np.sin(PI2 * 5.3 * t) * np.clip((t - .2) / .25, 0, 1)
    ph = PI2 * f * np.cumsum(vib) / SR
    y = np.sin(ph) + .13 * np.sin(2 * ph) + .04 * np.sin(3 * ph)
    br = filt(noise(len(t)), 'bandpass', [min(f * 1.5, 8000), min(f * 3, 12000)]) * .05
    e = att(t, .03) * gate(t, d * .93, .07) * (.85 + .15 * np.exp(-t * 4))
    return (y + br) * e * v


def ocarina(f, d, v):
    t = T(d + .1)
    vib = 1 + .004 * np.sin(PI2 * 5.0 * t) * np.clip((t - .25) / .3, 0, 1)
    ph = PI2 * f * np.cumsum(vib) / SR
    y = np.sin(ph) + .05 * np.sin(2 * ph)
    e = att(t, .045) * gate(t, d * .95, .09)
    return y * e * v


def clarinet(f, d, v):
    t = T(d + .08)
    ph = PI2 * f * t
    y = sum(np.sin(k * ph) / k ** 1.3 for k in (1, 3, 5, 7)) + .08 * np.sin(2 * ph)
    e = att(t, .025) * gate(t, d * .9, .05)
    return filt(y, 'lowpass', 3500) * e * v


def pluck_gen(decay_base, decay_k, n=12, pos=.18):
    def inst(f, d, v):
        t = T(min(d + .6, 3.0))
        y = np.zeros_like(t)
        for k in range(1, n + 1):
            if f * k > 15000: break
            y += np.sin(np.pi * k * pos) / k * np.sin(PI2 * f * k * t) * np.exp(-t * (decay_base + decay_k * k))
        e = att(t, .002) * gate(t, d + .05, .12)
        return y * e * v
    return inst


guitar = pluck_gen(1.4, .9)        # nylon guitar
uke = pluck_gen(3.0, 1.6, pos=.25)  # ukulele / harp-ish
pizz = pluck_gen(7.0, 2.5, pos=.3)  # pizzicato strings


def pad(f, d, v):
    t = T(d + .5)
    y = np.zeros_like(t)
    for det in (-.004, .004):
        ph = PI2 * f * (1 + det) * t
        for k in range(1, 7):
            y += np.sin(k * ph) / k
    e = att(t, .25) * gate(t, d, .45)
    return filt(y, 'lowpass', 2200) * e * v * .5


def accordion(f, d, v):
    t = T(d + .12)
    y = np.zeros_like(t)
    for det in (-.0035, 0, .0035):
        ph = PI2 * f * (1 + det) * t
        y += sum(np.sin(k * ph) / k ** 1.1 for k in range(1, 8))
    e = att(t, .04) * gate(t, d * .95, .1)
    return filt(y, 'lowpass', 3000) * e * v * .35


# ---------------------------------------------------------------- sampled instrument (Varco SFX)
def _load(name):
    x, sr = sf.read(SRC + name)
    if x.ndim > 1: x = x.mean(1)
    if sr != SR:
        x = np.interp(np.arange(int(len(x) * SR / sr)) * sr / SR, np.arange(len(x)), x)
    a = np.abs(x)
    i = np.argmax(a > a.max() * .05)
    x = x[max(0, i - 40):]
    return x / np.abs(x).max()


def _pitch(x):
    seg = x[:SR // 3] * np.hanning(len(x[:SR // 3]))
    sp = np.abs(np.fft.rfft(seg, 1 << 17))
    fr = np.fft.rfftfreq(1 << 17, 1 / SR)
    hps = sp.copy()
    for h in (2, 3):
        hps[:len(sp) // h] *= sp[::h][:len(sp) // h]
    m = (fr > 200) & (fr < 3000)
    return fr[m][np.argmax(hps[m])]


XYLO = _load("xylophone_ding(GEN_2).wav")[:int(SR * .9)]
XYLO *= np.exp(-np.arange(len(XYLO)) / SR * 3)
XYLO_F = _pitch(XYLO)


def xylo(f, d, v):
    r = f / XYLO_F
    n = int(len(XYLO) / r)
    return np.interp(np.arange(n) * r, np.arange(len(XYLO)), XYLO) * v


CLICK = None


def _click():
    global CLICK
    if CLICK is None:
        x = _load("button_click(GEN_2).wav")
        CLICK = x[:int(SR * .08)] * np.exp(-np.arange(int(SR * .08)) / SR * 40)
    return CLICK


# ---------------------------------------------------------------- percussion
def kick(v):
    t = T(.35)
    f = 48 + 90 * np.exp(-t * 30)
    return np.sin(PI2 * np.cumsum(f) / SR) * np.exp(-t * 10) * v


def snare(v):
    t = T(.25)
    y = filt(noise(len(t)), 'bandpass', [900, 6000]) * np.exp(-t * 20) + .4 * np.sin(PI2 * 190 * t) * np.exp(-t * 30)
    return y * v


def brush(v):
    t = T(.22)
    return filt(noise(len(t)), 'bandpass', [1500, 7000]) * att(t, .012) * np.exp(-t * 14) * v * .6


def hat(v, open_=False):
    t = T(.3 if open_ else .08)
    return filt(noise(len(t)), 'highpass', 7000) * np.exp(-t * (10 if open_ else 55)) * v


def shaker(v):
    t = T(.09)
    return filt(noise(len(t)), 'highpass', 5000) * att(t, .01) * np.exp(-t * 35) * v


def clap(v):
    t = T(.2)
    e = np.zeros_like(t)
    for o in (0, .009, .019):
        e += (t >= o) * np.exp(-np.clip(t - o, 0, None) * (160 if o < .019 else 22))
    return filt(noise(len(t)), 'bandpass', [900, 5000]) * e * v * .7


def block(v, hi=True):
    t = T(.12)
    f = 1250 if hi else 880
    y = np.sin(PI2 * f * t) * np.exp(-t * 45) + .4 * np.sin(PI2 * f * 2.3 * t) * np.exp(-t * 80)
    return y * v


def rim(v): return _click() * v * 1.4


def tri(v):
    t = T(1.2)
    return sum(np.sin(PI2 * 4200 * k * t) / k for k in (1, 1.5, 2.3)) * np.exp(-t * 4) * v * .3


PERC = {'kick': kick, 'snare': snare, 'brush': brush, 'hat': hat, 'ohat': lambda v: hat(v, True), 'shaker': shaker,
        'clap': clap, 'block': block, 'block_lo': lambda v: block(v, False), 'rim': rim, 'tri': tri}
INST = {'epiano': epiano, 'bass': bass, 'upright': upright, 'marimba': marimba, 'vibes': vibes, 'musicbox': musicbox,
        'glock': glock, 'flute': flute, 'ocarina': ocarina, 'clarinet': clarinet, 'guitar': guitar, 'uke': uke,
        'pizz': pizz, 'pad': pad, 'accordion': accordion, 'xylo': xylo}

# ---------------------------------------------------------------- harmony
QUAL = {'maj7': [0, 4, 7, 11], 'maj9': [0, 4, 7, 11, 14], 'm7': [0, 3, 7, 10], 'm9': [0, 3, 7, 10, 14], '7': [0, 4, 7, 10],
        '9': [0, 4, 7, 10, 14], '6': [0, 4, 7, 9], 'm6': [0, 3, 7, 9], '': [0, 4, 7], 'm': [0, 3, 7], 'add9': [0, 4, 7, 14],
        'sus4': [0, 5, 7], '7sus4': [0, 5, 7, 10], 'dim7': [0, 3, 6, 9], 'm7b5': [0, 3, 6, 10], 'aug': [0, 4, 8],
        '7b9': [0, 4, 7, 10, 13], '69': [0, 4, 7, 9, 14]}


def chord(sym, tr=0):
    bass_sym = None
    if '/' in sym: sym, bass_sym = sym.split('/')
    i = 1
    while i < len(sym) and sym[i] in '#b': i += 1
    root = (midi(sym[:i] + '0') - 12 + tr) % 12
    ivs = QUAL[sym[i:]]
    b = (midi(bass_sym + '0') - 12 + tr) % 12 if bass_sym else root
    return root, ivs, b


def voicing(root, ivs, low=55):
    pcs = [(root + x) % 12 for x in ivs]
    if len(pcs) >= 4: pcs = pcs[1:] if 14 not in ivs else [p for p in pcs if p != root]
    out = []
    for pc in pcs:
        m = low + ((pc - low) % 12)
        out.append(m)
    return sorted(out)


# ---------------------------------------------------------------- song
class Song:
    def __init__(self, bpm, swing=.5, tr=0):
        self.bpm, self.swing, self.tr = bpm, swing, tr
        self.ev = []  # (beat, kind, name, midi, dur_beats, vel)
        self.beat = 0.0
        self.mix = {}

    def sec(self, b):
        k = np.floor(b)
        f = b - k
        s = self.swing
        f2 = np.where(f < .5, f / .5 * s, s + (f - .5) / .5 * (1 - s))
        return (k + f2) * 60 / self.bpm

    def note(self, b, name, m, d, v): self.ev.append((b, 'n', name, m, d, v))
    def hit(self, b, name, v): self.ev.append((b, 'p', name, None, 0, v))

    def melody(self, name, text, start, vel=.8, octave=0, gate_=1.0):
        b = start
        for tok in text.replace('|', ' ').split():
            n, d = tok.split('/')
            d = float(d)
            if n != 'r':
                self.note(b, name, midi(n) + self.tr + 12 * octave, d * gate_, vel)
            b += d
        return b - start

    def section(self, bars, chords, parts, melody=None, lead=None, start=None):
        """chords: list of bar strings ('Fmaj7' or 'Dm7 G7'). parts: dict of generator name -> args."""
        b0 = self.beat if start is None else start
        assert len(chords) == bars, (len(chords), bars)
        if melody:
            for name, opts in lead:
                L = self.melody(name, melody, b0, **opts)
            assert abs(L - bars * 4) < 1e-6, f"melody length {L} != {bars * 4}"
            # per-bar check
            acc, bar = 0, 1
            for chunk in melody.split('|'):
                s = sum(float(t.split('/')[1]) for t in chunk.split())
                assert abs(s - 4) < 1e-6, f"bar {bar} = {s}: {chunk}"
                bar += 1
        segs = []
        for i, bar in enumerate(chords):
            cs = bar.split()
            L = 4 / len(cs)
            for j, c in enumerate(cs):
                segs.append((b0 + i * 4 + j * L, L, chord(c, self.tr)))
        for k, (beat, L, ch) in enumerate(segs):
            nxt = segs[(k + 1) % len(segs)][2]
            for gen, args in parts.items():
                GEN[gen.split('#')[0]](self, beat, L, ch, nxt, **args)
        for i in range(bars):
            bb = b0 + i * 4
            for gen, args in parts.items():
                if gen.startswith('drums'):
                    DRUMS[args['style']](self, bb, i, bars, args.get('v', 1.0))
        self.beat = b0 + bars * 4

    # ------------------------------------------------------------ render
    def render(self, mix, loop=True, tail=3.0, lofi=9500, name='out', target_rms=-18.0, fade_end=0.0):
        total_sec = self.sec(self.beat)
        n = int((total_sec + tail) * SR) + SR
        buses = {}
        jit = np.random.default_rng(3)
        for b, kind, name_, m, d, v in self.ev:
            cfg = mix.get(name_, {})
            if cfg.get('mute'): continue
            t0 = self.sec(b) + jit.normal(0, .004) * (kind == 'n' or name_ in ('shaker', 'hat', 'brush'))
            vv = v * (1 + jit.normal(0, .06))
            if kind == 'n':
                dsec = self.sec(b + d) - self.sec(b)
                y = INST[name_](hz(m), max(dsec, .03), vv)
            else:
                y = PERC[name_](vv)
            s = max(0, int(t0 * SR))
            if name_ not in buses: buses[name_] = np.zeros(n)
            e = min(n, s + len(y))
            buses[name_][s:e] += y[:e - s]
        L = np.zeros(n); R = np.zeros(n); send = np.zeros((2, n))
        for name_, x in buses.items():
            cfg = mix.get(name_, {})
            g = 10 ** (cfg.get('db', 0) / 20)
            if 'lp' in cfg: x = filt(x, 'lowpass', cfg['lp'])
            if 'hp' in cfg: x = filt(x, 'highpass', cfg['hp'])
            p = cfg.get('pan', 0)
            gl, gr = np.cos((p + 1) * np.pi / 4), np.sin((p + 1) * np.pi / 4)
            L += x * g * gl; R += x * g * gr
            rv = cfg.get('rev', .15)
            send[0] += x * g * gl * rv; send[1] += x * g * gr * rv
        # reverb: decorrelated decaying noise IR
        rt = mix.get('_room', 1.6)
        ir_t = T(rt)
        irs = [filt(np.random.default_rng(s).standard_normal(len(ir_t)), 'lowpass', 5000) * np.exp(-ir_t * 6.9 / rt) for s in (1, 2)]
        pre = int(.018 * SR)
        for c in range(2):
            wet = fftconvolve(send[c], irs[c])[:n] * .12
            wet = np.concatenate([np.zeros(pre), wet[:-pre]])
            (L if c == 0 else R)[:] += wet
        out = np.stack([L, R], 1)
        out = filt(out.T, 'lowpass', min(lofi * 1.5, 15000)).T
        out = match_eq(out)
        out = filt(out.T, 'highpass', 35).T
        if loop:
            ln = int(total_sec * SR)
            tl = n - ln
            out[:tl] += out[ln:ln + tl]
            out = out[:ln]
        else:
            ln = int((total_sec + tail) * SR)
            out = out[:ln]
            if fade_end:
                fl = int(fade_end * SR)
                out[-fl:] *= np.linspace(1, 0, fl)[:, None] ** 2
        rms = np.sqrt((out ** 2).mean())
        out *= 10 ** (target_rms / 20) / rms
        out = np.tanh(out * 1.05) / 1.05  # gentle soft clip
        pk = np.abs(out).max()
        if pk > .95: out *= .95 / pk
        return out


# ---------------------------------------------------------------- tonal balance matched to the Varco tracks
CENTERS = 31.25 * 2 ** np.arange(10)  # 31 Hz .. 16 kHz octave centres
_TARGET = None


def band_profile(x):
    from scipy.signal import welch
    f, P = welch(x if x.ndim == 1 else x.mean(1), SR, nperseg=8192)
    out = []
    for c in CENTERS:
        m = (f >= c / 1.414) & (f < c * 1.414)
        out.append(10 * np.log10(P[m].sum() + 1e-20))
    out = np.array(out)
    return out - out.max()


def target_profile():
    global _TARGET
    if _TARGET is None:
        import glob, os
        cache = os.path.join(os.path.dirname(__file__), 'target_profile.npy')
        if os.path.exists(cache): _TARGET = np.load(cache)
        else:
            profs = []
            for p in sorted(glob.glob(SRC + '*.mp3')):
                x, sr = sf.read(p)
                profs.append(band_profile(x[:sr * 90]))
            _TARGET = np.mean(profs, 0)
            np.save(cache, _TARGET)
    return _TARGET


def match_eq(out, limit=9.0, amount=.8):
    from scipy.signal import firwin2
    diff = np.clip((target_profile() - band_profile(out)) * amount, -limit, limit)
    diff -= diff[3:8].mean()  # keep the mids where they are, tilt around them
    freqs = np.concatenate([[0], CENTERS, [SR / 2]]) / (SR / 2)
    gains = 10 ** (np.concatenate([[diff[0]], diff, [diff[-1]]]) / 20)
    fir = firwin2(2047, freqs, gains)
    y = np.stack([fftconvolve(out[:, c], fir)[1023:1023 + len(out)] for c in range(out.shape[1])], 1)
    return y


# ---------------------------------------------------------------- generators
def g_bass(s, beat, L, ch, nxt, style='bounce', inst='bass', v=.9, octave=2):
    root, ivs, b = ch
    base = 12 * (octave + 1) + b
    if base < 36: base += 12
    fifth = base + 7
    third = base + ivs[1]
    nroot = 12 * (octave + 1) + nxt[2]
    if nroot < 36: nroot += 12
    appr = nroot - 1 if (nroot - 1 - base) % 12 not in (0,) else nroot + 1
    if appr < base - 6: appr += 12
    if appr > base + 8: appr -= 12
    pats = {
        'bounce': {4: [(0, 'R', .9), (1.5, 'R', .35), (2, '5', .9), (3, '8', .35), (3.5, 'A', .35)],
                   2: [(0, 'R', .9), (1, '5', .4), (1.5, 'A', .35)]},
        'walk': {4: [(0, 'R', .9), (1, '3', .9), (2, '5', .9), (3, 'A', .9)], 2: [(0, 'R', .9), (1, 'A', .9)]},
        'two': {4: [(0, 'R', 1.8), (2, '5', 1.8)], 2: [(0, 'R', 1.8)]},
        'sparse': {4: [(0, 'R', 3.8)], 2: [(0, 'R', 1.9)]},
        'stacc': {4: [(0, 'R', .3), (1, '5', .3), (2, 'R', .3), (2.5, '3', .3), (3, 'A', .3)],
                  2: [(0, 'R', .3), (1, 'A', .3)]},
        'drive': {4: [(x * .5, 'R' if x % 4 != 3 else '5', .35) for x in range(8)],
                  2: [(x * .5, 'R' if x != 3 else 'A', .35) for x in range(4)]},
        'pop': {4: [(0, 'R', .45), (.5, '8', .3), (1.5, '5', .4), (2, 'R', .45), (2.5, '8', .3), (3.5, 'A', .4)],
                2: [(0, 'R', .45), (.5, '8', .3), (1.5, 'A', .4)]},
    }
    for o, w, d in pats[style][int(round(L))]:
        m = {'R': base, '5': fifth, '8': base + 12, '3': third, 'A': appr}[w]
        s.note(beat + o, inst, m, d, v * (1 if o == 0 else .82))


def g_comp(s, beat, L, ch, nxt, style='stab', inst='epiano', v=.45, low=55, strum=0.0):
    root, ivs, _ = ch
    vo = voicing(root, ivs, low)
    pats = {
        'stab': {4: [(0, 1.0), (1.5, .4), (2.5, .4), (3.5, .35)], 2: [(0, 1.0), (1.5, .4)]},
        'off': {4: [(.5, .3), (1.5, .3), (2.5, .3), (3.5, .3)], 2: [(.5, .3), (1.5, .3)]},
        'pad': {4: [(0, 3.95)], 2: [(0, 1.95)]},
        'half': {4: [(0, 1.9), (2, 1.9)], 2: [(0, 1.9)]},
        'strum': {4: [(0, 1.4), (1.5, .4), (2, .9), (3, .4), (3.5, .4)], 2: [(0, 1.4), (1.5, .4)]},
        'charl': {4: [(0, .6), (1.5, .5)], 2: [(0, .6), (1.5, .4)]},
        'four': {4: [(0, .4), (1, .4), (2, .4), (3, .4)], 2: [(0, .4), (1, .4)]},
    }
    if style == 'arp':
        seq = vo + [vo[-1] + 12 - 12 * (len(vo) > 3)] if False else vo + [vo[1] + 12]
        steps = int(L * 2)
        order = seq + seq[-2:0:-1]
        for k in range(steps):
            s.note(beat + k * .5, inst, order[k % len(order)], .55, v * (1 if k % 2 == 0 else .75))
        return
    for o, d in pats[style][int(round(L))]:
        for j, m in enumerate(vo):
            s.note(beat + o + j * strum, inst, m, d, v * (1 if o == 0 else .8))


def g_sparkle(s, beat, L, ch, nxt, inst='xylo', v=.35, prob=.35, seed=0, octave=6):
    root, ivs, _ = ch
    r = np.random.default_rng(int(beat * 7) + seed)
    if r.random() > prob: return
    pcs = [(root + x) % 12 for x in ivs]
    base = 12 * (octave + 1)
    o = r.choice([.5, 1.5, 2.5]) if L >= 4 else .5
    notes = sorted(base + p for p in r.choice(pcs, 2 if r.random() < .5 else 3, replace=False))
    if r.random() < .5: notes = notes[::-1]
    for k, m in enumerate(notes):
        s.note(beat + o + k * .25, inst, m, .25, v * (1 - .15 * k))


def g_drums(s, *a, **k): pass


GEN = {'bass': g_bass, 'comp': g_comp, 'sparkle': g_sparkle, 'drums': g_drums}


def d_light(s, b, i, bars, v):
    s.hit(b, 'kick', .8 * v); s.hit(b + 2, 'kick', .65 * v); s.hit(b + 2.5, 'kick', .4 * v)
    s.hit(b + 1, 'rim', .55 * v); s.hit(b + 3, 'rim', .55 * v)
    for k in range(8): s.hit(b + k * .5, 'shaker', (.35 if k % 2 == 0 else .22) * v)
    if i % 8 == 7: [s.hit(b + 3 + x * .25, 'block', .3 * v) for x in range(4)]


def d_brush(s, b, i, bars, v):
    s.hit(b, 'kick', .45 * v); s.hit(b + 2, 'kick', .35 * v)
    for x in (1, 3): s.hit(b + x, 'brush', .7 * v)
    for k in range(8): s.hit(b + k * .5, 'hat', (.12 if k % 2 == 0 else .07) * v)


def d_night(s, b, i, bars, v):
    s.hit(b + 1, 'shaker', .18 * v); s.hit(b + 3, 'shaker', .18 * v)
    if i % 4 == 0: s.hit(b, 'tri', .25 * v)


def d_sneak(s, b, i, bars, v):
    s.hit(b, 'kick', .5 * v); s.hit(b + 2, 'kick', .35 * v)
    for k in range(4): s.hit(b + k, 'block' if k % 2 == 0 else 'block_lo', .32 * v)
    s.hit(b + 1, 'rim', .4 * v); s.hit(b + 3, 'rim', .4 * v)
    for k in range(8): s.hit(b + k * .5, 'shaker', .12 * v)


def d_chase(s, b, i, bars, v):
    for k in range(4): s.hit(b + k, 'kick', .75 * v)
    s.hit(b + 1, 'snare', .6 * v); s.hit(b + 3, 'snare', .6 * v)
    for k in range(8): s.hit(b + k * .5, 'hat', (.3 if k % 2 else .2) * v)
    if i % 4 == 3: [s.hit(b + 3 + x * .25, 'snare', (.3 + .1 * x) * v) for x in range(4)]


def d_kitchen(s, b, i, bars, v):
    s.hit(b, 'kick', .8 * v); s.hit(b + 1.5, 'kick', .5 * v); s.hit(b + 2, 'kick', .7 * v)
    s.hit(b + 1, 'clap', .6 * v); s.hit(b + 3, 'clap', .6 * v)
    for k in range(16): s.hit(b + k * .25, 'shaker', (.3 if k % 4 == 0 else .2 if k % 2 == 0 else .12) * v)
    if i % 8 == 7: [s.hit(b + 3 + x * .25, 'block', .35 * v) for x in range(4)]


def d_none(s, b, i, bars, v): pass


def d_grand(s, b, i, bars, v):
    s.hit(b, 'kick', .7 * v); s.hit(b + 2, 'kick', .6 * v)
    s.hit(b + 1, 'snare', .35 * v); s.hit(b + 3, 'snare', .35 * v)
    for k in range(8): s.hit(b + k * .5, 'shaker', .2 * v)
    if i % 4 == 0: s.hit(b, 'tri', .3 * v)


DRUMS = {'light': d_light, 'brush': d_brush, 'night': d_night, 'sneak': d_sneak, 'chase': d_chase,
         'kitchen': d_kitchen, 'none': d_none, 'grand': d_grand}


def save(out, path):
    if not path.endswith('.ogg'):
        sf.write(path, out, SR, subtype='PCM_16'); return
    # libsndfile's vorbis encoder overflows the stack on big single writes, so stream it in blocks
    with sf.SoundFile(path, 'w', SR, out.shape[1] if out.ndim > 1 else 1, format='OGG', subtype='VORBIS', compression_level=.35) as f:
        for i in range(0, len(out), 4096):
            f.write(np.ascontiguousarray(out[i:i + 4096]))
