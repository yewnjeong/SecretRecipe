"""Cut one-shots out of the Varco takes, synthesize jingles/voices in the BGM palette, build ambience loops."""
import os, numpy as np, soundfile as sf
from engine import *

OUT = os.path.join(os.path.dirname(__file__), 'out', 'sfx')
os.makedirs(OUT, exist_ok=True)


def load(name):
    x, sr = sf.read(SRC + name)
    if x.ndim > 1: x = x.mean(1)
    if sr != SR: x = np.interp(np.arange(int(len(x) * SR / sr)) * sr / SR, np.arange(len(x)), x)
    return x


def env(x, ms=5):
    w = max(1, int(SR * ms / 1000))
    return np.sqrt(np.convolve(x ** 2, np.ones(w) / w, 'same'))


def onsets(x, thresh=.25, gap=.15):
    e = env(x)
    pk = e.max()
    out, i, n = [], 0, len(e)
    g = int(gap * SR)
    floor = pk * thresh
    armed = True
    for k in range(n):
        if armed and e[k] > floor:
            # walk back to where it started rising
            j = k
            while j > 0 and e[j - 1] < e[j] and e[j] > pk * .02: j -= 1
            out.append(max(0, j - int(.003 * SR)))
            armed = False
            last = k
        elif not armed and e[k] < floor * .35 and k - last > g:
            armed = True
    return out


def cut(x, start, maxlen, nxt=None, floor_db=-45):
    end = min(len(x), start + int(maxlen * SR))
    if nxt is not None: end = min(end, nxt - int(.01 * SR))
    y = x[start:end].copy()
    e = env(y, 10)
    pk = e.max()
    tail = np.where(e > pk * 10 ** (floor_db / 20))[0]
    if len(tail): y = y[:min(len(y), tail[-1] + int(.02 * SR))]
    fi, fo = int(.003 * SR), min(len(y) // 3, int(.04 * SR))
    y[:fi] *= np.linspace(0, 1, fi)
    y[-fo:] *= np.linspace(1, 0, fo) ** 2
    return y


def norm(y, db=-3.0):
    y = y - y.mean() if len(y) > 2000 else y
    return y / (np.abs(y).max() + 1e-9) * 10 ** (db / 20)


def pitch(y, ratio):
    n = int(len(y) / ratio)
    return np.interp(np.arange(n) * ratio, np.arange(len(y)), y)


def hit(name, maxlen, index=0, thresh=.25, quiet_db=-26, **kw):
    """The first sound event: from its onset until it has gone quiet for 60 ms (or maxlen)."""
    x = load(name)
    on = onsets(x, thresh)
    s = on[min(index, len(on) - 1)]
    e = env(x[s:s + int(maxlen * SR)], 8)
    pk = e.max()
    quiet = e < pk * 10 ** (quiet_db / 20)
    run, end = 0, len(e)
    for k in range(int(.05 * SR), len(e)):
        run = run + 1 if quiet[k] else 0
        if run > .06 * SR: end = k; break
    return cut(x, s, end / SR, None, **kw)


def hits(name, maxlen, count, thresh=.3, min_len=.08):
    x = load(name)
    on = onsets(x, thresh, gap=.12)
    out = []
    for i, s in enumerate(on):
        y = cut(x, s, maxlen, on[i + 1] if i + 1 < len(on) else None)
        if len(y) > min_len * SR: out.append(y)
        if len(out) >= count: break
    return out


written = []


def write(name, y, db=-3.0):
    y = norm(np.asarray(y, float), db)
    sf.write(os.path.join(OUT, name + '.wav'), y.astype(np.float32), SR, subtype='PCM_16')
    written.append((name, len(y) / SR))


# ================================================================ Varco foley
def win(name, a, b, fade_out=.04):
    """A hand-picked window (seconds) of a Varco take, read off its loudness plot."""
    x = load(name)
    y = x[int(a * SR):int(b * SR)].copy()
    fi, fo = int(.003 * SR), min(len(y) // 3, int(fade_out * SR))
    y[:fi] *= np.linspace(0, 1, fi)
    y[-fo:] *= np.linspace(1, 0, fo) ** 2
    return y


def loudest(name, count, before=.06, after=.3, gap=.45):
    """The count loudest separate moments of a take, each cut from just before its peak."""
    x = load(name)
    e = env(x, 15)
    picks = []
    for k in np.argsort(e)[::-1]:
        if all(abs(k - p) > gap * SR for p in picks): picks.append(k)
        if len(picks) == count: break
    return [win(name, max(0, p / SR - before), p / SR + after) for p in sorted(picks)]


def foley():
    write('ui_hover', win('ui_tick(GEN_2).wav', 1.13, 1.27), -10)
    write('ui_click', win('button_click(GEN_2).wav', .05, .2), -7)
    write('ui_page', win('page_flip(GEN_1).wav', .04, .22), -6)
    write('ui_confirm', win('ui_confirm(GEN_2).wav', 1.05, 1.18), -6)
    write('notify', win('chime_pop(GEN_2).wav', 0, 1.6, .5), -7)
    write('coin', win('coin_clink(GEN_3).wav', .05, .45), -5)
    write('buy', win('register_ding(GEN_1).wav', 0, 1.5, .4), -4)
    write('stamp', win('stamp_thunk(GEN_2).wav', .86, 1.1), -3)
    write('door_open', win('shop_door(GEN_2).wav', .6, 1.8, .3), -5)
    write('door_bell', win('door_bell_chime(GEN_1).wav', .05, 1.4, .4), -6)
    write('hide_in', win('cupboard_creak(GEN_1).wav', .08, 1.1, .15), -5)
    write('hide_out', win('cupboard_creak(GEN_3).wav', .05, 1.3, .15), -5)
    write('passage_open', win('vent_clank(GEN_3).wav', .15, 1.0, .3), -5)
    write('passage_close', win('vent_clunk(GEN_2).wav', 1.5, 2.6, .2), -5)
    write('siren', win('cartoon_alarm(GEN_3).wav', .05, 1.75, .3), -4)
    write('siren_off', pitch(win('soft_thunk(GEN_3).wav', 1.15, 1.4), .8), -9)
    write('clue', win('note_pick(GEN_1).wav', .05, .55), -4)
    write('steal', win('bread_swoosh(GEN_1).wav', .8, 1.12), -4)
    write('spotted', win('cartoon_sting(GEN_2) (1).wav', .03, .9, .2), -4)
    write('caught', win('trombone_wah(GEN_1).wav', .45, 2.2, .3), -4)
    write('stage_fail', win('trombone_wah(GEN_2).wav', 0, 2.6, .4), -5)
    write('bin_lid', pitch(win('vent_clank(GEN_3).wav', .15, .7), 1.3), -6)
    write('ingredient_pick', win('soft_lift(GEN_2).wav', .05, .22), -6)
    write('ingredient_drop', win('flour_pour(GEN_2).wav', .05, .75, .2), -5)
    for i, y in enumerate(loudest('dough_knead(GEN_1).wav', 3)): write(f'knead_{i + 1}', y, -4)
    write('check_miss', win('soft_thunk(GEN_2).wav', .95, 1.25), -5)
    write('shape_roll', win('dough_roll(GEN_1).wav', 1.0, 1.75, .2), -5)
    write('shape_point', win('sparkle_tick(GEN_2).wav', 5.05, 5.3), -10)
    write('oven_open', win('oven_open(GEN_3).wav', .2, 1.5, .4), -5)
    write('oven_close', win('oven_clunk(GEN_1).wav', .12, .8, .2), -5)
    write('oven_miss', win('comical_burn(GEN_3).wav', .05, 1.2, .3), -4)
    write('bake_flop', win('bread_clunk(GEN_1).wav', .05, .6), -3)
    write('chair', pitch(win('stamp_thunk(GEN_3).wav', 1.35, 1.6), 1.1), -5)
    for i, y in enumerate(loudest('dough_knead(GEN_2).wav', 2, after=.22)): write(f'pet_eat_{i + 1}', pitch(y, 1.5), -6)
    for surface, src in (('dirt', 'soft_step(GEN_2).wav'), ('floor', 'child_step(GEN_3).wav'), ('sneak', 'sneaky_steps(GEN_2).wav')):
        for i, y in enumerate(hits(src, .28, 4, thresh=.3)): write(f'step_{surface}_{i + 1}', y, -6)


# ================================================================ jingles in the BGM palette (F major)
def seq(bpm, notes, length, tail=1.2, room=.18):
    """notes: (beat, inst, note-name or midi, dur, vel)"""
    n = int((length * 60 / bpm + tail) * SR)
    y = np.zeros(n)
    for b, inst, m, d, v in notes:
        if isinstance(m, str): m = midi(m)
        s = int(b * 60 / bpm * SR)
        z = INST[inst](hz(m), d * 60 / bpm, v) if inst in INST else PERC[inst](v)
        e = min(n, s + len(z)); y[s:e] += z[:e - s]
    ir = np.random.default_rng(4).standard_normal(int(1.2 * SR)) * np.exp(-np.arange(int(1.2 * SR)) / SR * 5)
    y = y + fftconvolve(y, ir)[:n] * room * .05
    fo = int(.25 * SR); y[-fo:] *= np.linspace(1, 0, fo)
    return y


def chordnotes(b, inst, names, d, v): return [(b, inst, nm, d, v) for nm in names]


def jingles():
    write('jingle_quest_accept', seq(150, [(0, 'marimba', 'C5', .5, .8), (.5, 'marimba', 'F5', .5, .8), (1, 'marimba', 'A5', .5, .85),
                                           (1, 'glock', 'C6', 1.5, .4), (1.5, 'marimba', 'C6', 1.5, .9)], 3), -4)
    write('jingle_quest_complete', seq(140, [(0, 'flute', 'C5', .4, .8), (.5, 'flute', 'F5', .4, .8), (1, 'flute', 'A5', .4, .8),
                                             (1.5, 'flute', 'G5', .4, .8), (2, 'flute', 'C6', 2, .9), (2, 'glock', 'C6', 2, .5), (2, 'glock', 'F6', 2, .35)]
                                        + chordnotes(2, 'epiano', ['F4', 'A4', 'C5', 'E5'], 2, .45) + [(2, 'bass', 'F2', 2, .8), (2, 'tri', None, 0, .3)], 4.5), -3)
    write('jingle_recipe_learn', seq(120, [(i * .25, 'musicbox', n, .5, .7) for i, n in enumerate(['F5', 'A5', 'C6', 'E6', 'F6', 'A6'])]
                                      + chordnotes(1.5, 'pad', ['F4', 'A4', 'C5', 'E5'], 2.5, .4) + [(1.5, 'glock', 'C7', 2, .35), (1.5, 'tri', None, 0, .35)], 4), -3)
    write('jingle_bake_success', seq(150, [(0, 'marimba', 'F5', .5, .85), (.5, 'marimba', 'A5', .5, .85), (1, 'marimba', 'C6', .5, .85),
                                           (1.5, 'marimba', 'A5', .5, .8), (2, 'flute', 'F6', 2, .7), (2, 'glock', 'F6', 2, .45), (2, 'glock', 'A6', 2, .35)]
                                        + chordnotes(2, 'epiano', ['A4', 'C5', 'F5'], 2, .45) + [(2, 'bass', 'F2', 2, .8), (2, 'clap', None, 0, .5), (0, 'kick', None, 0, .6), (2, 'kick', None, 0, .7)], 4.5), -3)
    write('jingle_bake_fail', seq(110, [(0, 'clarinet', 'E4', .7, .7), (.75, 'clarinet', 'Eb4', .7, .7), (1.5, 'clarinet', 'D4', .7, .7),
                                        (2.25, 'clarinet', 'Db4', 1.5, .75), (2.25, 'bass', 'Db2', 1.5, .6)], 4), -4)
    write('jingle_item_get', seq(160, [(0, 'xylo', 'C6', .25, .8), (.25, 'xylo', 'E6', .25, .8), (.5, 'xylo', 'G6', .25, .8), (.75, 'xylo', 'C7', .75, .9),
                                       (.75, 'glock', 'E6', 1, .4), (.75, 'glock', 'G6', 1, .35)], 2.5), -4)
    write('jingle_daily_complete', seq(150, [(0, 'marimba', 'A5', .5, .8), (.5, 'marimba', 'C6', .5, .8), (1, 'marimba', 'F6', 1.5, .9),
                                             (1, 'glock', 'A6', 1.5, .4), (1, 'bass', 'F2', 1.5, .7)] + chordnotes(1, 'epiano', ['A4', 'C5', 'F5'], 1.5, .4), 3), -4)
    write('jingle_befriend', seq(130, [(0, 'musicbox', 'A5', .5, .7), (.5, 'musicbox', 'Bb5', .5, .7), (1, 'musicbox', 'C6', .5, .7),
                                       (1.5, 'musicbox', 'F6', 1.5, .8)] + chordnotes(1.5, 'pad', ['F4', 'A4', 'C5'], 1.5, .35), 3.2), -4)
    write('jingle_morning', seq(120, [(0, 'flute', 'C5', .5, .7), (.5, 'flute', 'F5', .5, .7), (1, 'flute', 'G5', .5, .7), (1.5, 'flute', 'A5', 1.5, .75),
                                      (1.5, 'glock', 'C6', 1.5, .3), (1.5, 'tri', None, 0, .3)] + chordnotes(1.5, 'epiano', ['F4', 'A4', 'C5'], 1.5, .35), 3.2), -6)
    write('jingle_evening', seq(100, [(0, 'guitar', 'Bb4', .5, .8), (.5, 'guitar', 'D5', .5, .8), (1, 'guitar', 'F5', .5, .8), (1.5, 'guitar', 'A5', 1.5, .85)]
                                      + chordnotes(1.5, 'accordion', ['Bb3', 'D4', 'F4', 'A4'], 1.5, .35), 3.2), -6)
    write('jingle_night', seq(84, [(0, 'musicbox', 'F5', .5, .65), (.5, 'musicbox', 'C5', .5, .6), (1, 'musicbox', 'Db5', .5, .6), (1.5, 'musicbox', 'Ab4', 1.5, .65)]
                                   + chordnotes(1.5, 'pad', ['Db4', 'F4', 'Ab4'], 1.5, .3), 3.2), -6)
    write('jingle_final', seq(120, [(0, 'flute', 'C5', .5, .8), (.5, 'flute', 'F5', .5, .8), (1, 'flute', 'A5', .5, .8), (1.5, 'flute', 'C6', .5, .8),
                                    (2, 'flute', 'D6', .5, .8), (2.5, 'flute', 'C6', .5, .8), (3, 'flute', 'F6', 3, .9),
                                    (3, 'glock', 'F6', 3, .5), (3, 'glock', 'C7', 3, .35), (3, 'tri', None, 0, .45), (3, 'bass', 'F2', 3, .8),
                                    (0, 'kick', None, 0, .5), (3, 'kick', None, 0, .7), (3, 'clap', None, 0, .4)]
                                   + chordnotes(3, 'pad', ['F4', 'A4', 'C5', 'E5', 'G5'], 3, .45) + chordnotes(2, 'epiano', ['Bb4', 'D5', 'F5'], 1, .4), 6.5, tail=2), -2)
    write('jingle_start', seq(150, [(0, 'glock', 'C6', .5, .6), (.5, 'glock', 'F6', .5, .6), (1, 'glock', 'A6', 1.5, .7), (1, 'musicbox', 'F5', 1.5, .5)], 3), -5)
    write('check_ok', seq(200, [(0, 'xylo', 'C6', .5, .9), (0, 'glock', 'G6', .5, .3)], 1, tail=.6), -6)
    write('technique_done', seq(200, [(0, 'xylo', 'G5', .5, .8), (.5, 'xylo', 'C6', .5, .85), (1, 'xylo', 'E6', 1, .9), (1, 'glock', 'C7', 1, .3)], 2, tail=.6), -5)
    # "?" — a curious upward wobble; it only needs to read as a question
    t = T(.45)
    f = 520 * (1 + .45 * np.clip(t / .35, 0, 1) ** 2)
    q = np.sin(PI2 * np.cumsum(f) / SR) + .3 * np.sin(2 * PI2 * np.cumsum(f) / SR)
    write('suspicious', q * att(t, .02) * gate(t, .32, .1), -8)
    # camera shutter: two clicks with a short noise burst
    t = T(.18)
    sh = filt(noise(len(t)), 'bandpass', [1500, 9000]) * (np.exp(-t * 90) + .7 * np.exp(-np.clip(t - .07, 0, None) * 120) * (t > .07))
    write('shutter', sh, -5)


# ================================================================ voices: animalese-style syllables
FORMANTS = {'a': (800, 1200), 'e': (500, 1900), 'i': (320, 2300), 'o': (500, 900), 'u': (350, 800)}


def syllable(vowel, f0=330, dur=.075):
    t = T(dur)
    f1, f2 = FORMANTS[vowel]
    y = np.zeros_like(t)
    for k in range(1, 25):
        fk = f0 * k
        if fk > 6000: break
        a = np.exp(-((fk - f1) / 160) ** 2) + .6 * np.exp(-((fk - f2) / 260) ** 2) + .05 / k
        y += a * np.sin(PI2 * fk * t)
    e = att(t, .006) * gate(t, dur - .02, .02)
    return y * e


def voices():
    for v in 'aeiou': write(f'voice_{v}', syllable(v), -8)


# ================================================================ ambience loops
def loopify(x, fade=1.0):
    f = int(fade * SR)
    body = x[:-f].copy()
    body[:f] = body[:f] * np.linspace(0, 1, f) + x[-f:] * np.linspace(1, 0, f)
    return body


def ambience():
    for name, src, lp in (('amb_village', 'village_ambience(GEN_2).wav', None), ('amb_bakery', 'bakery_ambience(GEN_3).wav', None),
                          ('amb_hearth', 'oven_fire(GEN_2).wav', None), ('amb_stream', 'stream_babble(GEN_2).wav', None)):
        x = load(src)
        x = x[int(.15 * SR):int(len(x) - .1 * SR)]
        y = loopify(x, 1.2)
        rms = np.sqrt((y ** 2).mean())
        y = y / rms * 10 ** (-24 / 20)
        y = np.clip(y, -.95, .95)
        save(np.stack([y, y], 1), os.path.join(OUT, name + '.ogg'))
        written.append((name, len(y) / SR))


if __name__ == '__main__':
    foley(); jingles(); voices(); ambience()
    for n, d in written: print(f'{n:24s} {d:5.2f}s')
