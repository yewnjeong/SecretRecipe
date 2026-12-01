import sys, os
from engine import *

OUT = os.path.join(os.path.dirname(__file__), 'out')
os.makedirs(OUT, exist_ok=True)

# ================================================================ main theme (별가루 마을), written in F major
THEME_A_CH = ['Fmaj7', 'Dm7', 'Gm7', 'C7', 'Fmaj7', 'A7', 'Dm7 G7', 'Gm7 C7']
THEME_A = ("r/.5 C5/.5 F5/.5 A5/.5 G5/.5 F5/.5 E5/.5 F5/.5 | A5/1.5 G5/.5 F5/.5 D5/1 r/.5 | "
           "r/.5 Bb4/.5 D5/.5 F5/.5 A5/.5 G5/.5 F5/.5 D5/.5 | E5/1.5 G5/.5 C5/2 | "
           "r/.5 C5/.5 F5/.5 A5/.5 C6/.5 A5/.5 G5/.5 F5/.5 | E5/.5 F5/.5 G5/.5 C#5/1 E5/.5 A4/1 | "
           "F5/.5 E5/.5 D5/.5 F5/.5 B4/.5 D5/.5 F5/.5 A5/.5 | G5/1 F5/.5 E5/.5 C5/1 r/1")
THEME_A2_CH = ['Fmaj7', 'Dm7', 'Gm7', 'C7', 'Fmaj7', 'A7', 'Gm7 C7', 'F6']
THEME_A2 = ("r/.5 C5/.5 F5/.5 A5/.5 G5/.5 F5/.5 E5/.5 F5/.5 | A5/1.5 G5/.5 F5/.5 D5/1 r/.5 | "
            "r/.5 Bb4/.5 D5/.5 F5/.5 A5/.5 G5/.5 F5/.5 D5/.5 | E5/1.5 G5/.5 C5/2 | "
            "r/.5 C5/.5 F5/.5 A5/.5 D6/1 C6/1 | Bb5/.5 A5/.5 G5/.5 E5/.5 C#5/1 r/1 | "
            "Bb5/.5 A5/.5 G5/.5 F5/.5 E5/.5 G5/.5 Bb4/.5 E5/.5 | F5/2 r/2")
THEME_B_CH = ['Bbmaj7', 'Bbm6', 'Am7', 'D7', 'Gm7', 'C7', 'Am7 D7', 'Gm7 C7']
THEME_B = ("D5/1 F5/.5 A5/1.5 F5/.5 D5/.5 | Db5/1 F5/.5 G5/1.5 r/1 | "
           "C5/.5 E5/.5 G5/.5 A5/.5 G5/.5 E5/.5 C5/.5 E5/.5 | F#5/1.5 A5/.5 D5/1 r/1 | "
           "r/.5 G4/.5 Bb4/.5 D5/.5 F5/1 D5/1 | E5/.5 F5/.5 G5/.5 Bb5/.5 A5/.5 G5/.5 E5/1 | "
           "C6/1 A5/1 F#5/.5 A5/.5 C6/1 | Bb5/1 G5/.5 E5/.5 C5/1 r/1")


def village_day():
    s = Song(112, swing=.62)
    base = {'bass': dict(style='bounce'), 'comp': dict(style='stab', v=.42), 'drums': dict(style='light')}
    s.section(8, THEME_A_CH, {**base, 'sparkle': dict(prob=.25)}, THEME_A, [('flute', dict(vel=.75))])
    s.section(8, THEME_A2_CH, {**base, 'sparkle': dict(prob=.3, seed=2)}, THEME_A2, [('marimba', dict(vel=.85)), ('flute', dict(vel=.35, octave=-1))])
    s.section(8, THEME_B_CH, {'bass': dict(style='walk'), 'comp': dict(style='off', v=.4), 'drums': dict(style='light', v=.85),
                              'comp#2': dict(style='pad', inst='accordion', v=.25, low=60)}, THEME_B, [('flute', dict(vel=.75))])
    s.section(8, THEME_A2_CH, {**base, 'sparkle': dict(prob=.45, seed=5)}, THEME_A2, [('flute', dict(vel=.7)), ('xylo', dict(vel=.35))])
    mix = {'flute': dict(db=-1, pan=.05, rev=.25), 'marimba': dict(db=-2, pan=-.15, rev=.2), 'epiano': dict(db=-5, pan=-.25, rev=.2),
           'bass': dict(db=-1, rev=.02, lp=1800), 'xylo': dict(db=-6, pan=.35, rev=.35), 'accordion': dict(db=-9, pan=.3),
           'kick': dict(db=-4, rev=0), 'rim': dict(db=-4, pan=.2), 'shaker': dict(db=-6, pan=.4, rev=.05), 'block': dict(db=-5, pan=-.3)}
    return s.render(mix)


def village_evening():
    s = Song(90, swing=.6, tr=-2)  # Eb major, sunset guitar
    base = {'bass': dict(style='two', inst='upright'), 'comp': dict(style='strum', inst='guitar', v=.3, strum=.012, low=52),
            'drums': dict(style='brush', v=.8)}
    s.section(8, THEME_A_CH, {**base, 'comp#2': dict(style='pad', inst='pad', v=.25, low=60)}, THEME_A, [('guitar', dict(vel=.9, octave=0))])
    s.section(8, THEME_B_CH, {**base, 'comp#2': dict(style='pad', inst='accordion', v=.25, low=60)}, THEME_B, [('accordion', dict(vel=.55))])
    s.section(8, THEME_A2_CH, {**base, 'comp#2': dict(style='pad', inst='pad', v=.25, low=60), 'sparkle': dict(inst='glock', prob=.3, v=.2)},
              THEME_A2, [('guitar', dict(vel=.9)), ('ocarina', dict(vel=.3))])
    mix = {'guitar': dict(db=-2, pan=-.05, rev=.3), 'accordion': dict(db=-5, pan=.25, rev=.25), 'pad': dict(db=-8, rev=.4),
           'upright': dict(db=0, rev=.05, lp=1500), 'ocarina': dict(db=-6, pan=.2, rev=.35), 'glock': dict(db=-10, pan=.4, rev=.5),
           'kick': dict(db=-7, rev=0), 'brush': dict(db=-5, pan=.2), 'hat': dict(db=-9, pan=.3)}
    return s.render(mix, lofi=8000)


def village_night():
    s = Song(72, swing=.58, tr=-4)  # Db major, lullaby
    base = {'bass': dict(style='sparse', inst='upright', v=.7), 'comp': dict(style='arp', inst='epiano', v=.22, low=57),
            'comp#2': dict(style='pad', inst='pad', v=.22, low=58), 'drums': dict(style='night')}
    s.section(8, THEME_A_CH, base, THEME_A, [('musicbox', dict(vel=.7, octave=0))])
    s.section(8, THEME_A2_CH, {**base, 'sparkle': dict(inst='glock', prob=.35, v=.18, octave=6)}, THEME_A2,
              [('musicbox', dict(vel=.6)), ('ocarina', dict(vel=.28, octave=-1))])
    mix = {'musicbox': dict(db=-1, rev=.45), 'ocarina': dict(db=-6, pan=-.2, rev=.4), 'epiano': dict(db=-6, pan=.2, rev=.35),
           'pad': dict(db=-8, rev=.5), 'upright': dict(db=-2, lp=1000, rev=.1), 'glock': dict(db=-12, pan=.35, rev=.6),
           'shaker': dict(db=-11, pan=.5), 'tri': dict(db=-16, pan=-.4, rev=.6), '_room': 2.4}
    return s.render(mix, lofi=7000, tail=5)


def title():
    s = Song(96, swing=.6, tr=-5)  # C major
    s.section(8, THEME_A_CH, {'comp': dict(style='pad', inst='pad', v=.22, low=58), 'bass': dict(style='sparse', inst='upright', v=.6)},
              THEME_A, [('musicbox', dict(vel=.75))])
    s.section(8, THEME_A2_CH, {'bass': dict(style='bounce'), 'comp': dict(style='stab', v=.38), 'drums': dict(style='light', v=.8),
                               'sparkle': dict(prob=.35)}, THEME_A2, [('flute', dict(vel=.7)), ('musicbox', dict(vel=.35, octave=1))])
    mix = {'musicbox': dict(db=-2, rev=.4), 'flute': dict(db=-1, rev=.25), 'pad': dict(db=-8, rev=.45), 'epiano': dict(db=-5, pan=-.25),
           'upright': dict(db=-2, lp=1200), 'bass': dict(db=-1, lp=1800, rev=.02), 'xylo': dict(db=-6, pan=.35, rev=.35),
           'kick': dict(db=-5, rev=0), 'rim': dict(db=-4, pan=.2), 'shaker': dict(db=-7, pan=.4), 'block': dict(db=-5, pan=-.3)}
    return s.render(mix)


def ending():
    s = Song(86, swing=.58)
    pads = {'comp#2': dict(style='pad', inst='pad', v=.3, low=58)}
    s.section(8, THEME_A_CH, {'bass': dict(style='two', inst='upright'), 'comp': dict(style='arp', inst='epiano', v=.28), **pads},
              THEME_A, [('musicbox', dict(vel=.7))])
    s.section(8, THEME_B_CH, {'bass': dict(style='walk'), 'comp': dict(style='half', v=.35), 'drums': dict(style='brush', v=.8), **pads},
              THEME_B, [('flute', dict(vel=.7))])
    s.section(8, THEME_A2_CH, {'bass': dict(style='bounce'), 'comp': dict(style='stab', v=.4), 'drums': dict(style='grand'), **pads,
                               'sparkle': dict(inst='glock', prob=.5, v=.25)},
              THEME_A2, [('flute', dict(vel=.75)), ('glock', dict(vel=.35, octave=1)), ('marimba', dict(vel=.4, octave=-1))])
    # final held chord
    for m in voicing(*chord('Fmaj9')[:2], 58) + [midi('F2'), midi('F3')]:
        s.note(s.beat, 'pad', m, 6, .35)
    s.note(s.beat, 'musicbox', midi('F6'), 2, .5); s.note(s.beat, 'glock', midi('C6'), 2, .3)
    s.hit(s.beat, 'tri', .4)
    s.beat += 8
    mix = {'musicbox': dict(db=-2, rev=.45), 'flute': dict(db=-1, rev=.3), 'glock': dict(db=-8, pan=.3, rev=.5),
           'marimba': dict(db=-6, pan=-.3), 'epiano': dict(db=-5, pan=-.2, rev=.3), 'pad': dict(db=-6, rev=.5),
           'upright': dict(db=-2, lp=1200), 'bass': dict(db=-1, lp=1800), 'kick': dict(db=-5, rev=0), 'snare': dict(db=-7, rev=.3),
           'brush': dict(db=-5), 'hat': dict(db=-9), 'shaker': dict(db=-8, pan=.4), 'tri': dict(db=-12, rev=.6), '_room': 2.2}
    return s.render(mix, loop=False, tail=1, fade_end=3)


# ================================================================ 내 빵집 / 공방 (G major)
SHOP_CH = ['Gmaj7', 'Em7', 'Am7', 'D7', 'Bm7', 'E7', 'Am7', 'D7sus4 D7',
           'Cmaj7', 'Cm6', 'Bm7', 'E7', 'Am7', 'D7', 'Gmaj7', 'Am7 D7']
SHOP = ("B4/.5 D5/.5 G5/1 F#5/.5 D5/.5 B4/1 | r/.5 E5/.5 G5/.5 B5/.5 A5/1 G5/1 | C5/.5 E5/.5 A5/1 G5/.5 E5/.5 C5/1 | F#5/1.5 E5/.5 D5/2 | "
        "D5/.5 F#5/.5 B5/1 A5/.5 F#5/.5 D5/1 | G#5/1 B5/.5 G#5/.5 E5/2 | A5/.5 G5/.5 E5/.5 C5/.5 E5/1 A5/1 | G5/1 F#5/1 r/2 | "
        "E5/1.5 G5/.5 B5/2 | Eb5/1.5 G5/.5 A5/2 | D5/.5 F#5/.5 A5/.5 B5/.5 A5/1 F#5/1 | G#5/.5 B5/.5 D6/1 B5/.5 G#5/.5 E5/1 | "
        "C6/1 B5/.5 A5/.5 G5/1 E5/1 | F#5/1 A5/.5 F#5/.5 D5/1 C5/1 | B4/1 D5/1 G5/2 | r/2 D5/.5 E5/.5 F#5/.5 A5/.5")


def shop():
    s = Song(100, swing=.6)
    base = {'bass': dict(style='two'), 'comp': dict(style='strum', inst='uke', v=.3, strum=.01, low=60), 'drums': dict(style='brush', v=.9)}
    s.section(16, SHOP_CH, {**base, 'sparkle': dict(prob=.2)}, SHOP, [('epiano', dict(vel=.75))])
    s.section(16, SHOP_CH, {**base, 'comp#2': dict(style='pad', inst='accordion', v=.2, low=60), 'sparkle': dict(prob=.3, seed=4)}, SHOP,
              [('flute', dict(vel=.65)), ('marimba', dict(vel=.35, octave=-1))])
    mix = {'epiano': dict(db=-2, pan=-.1, rev=.25), 'flute': dict(db=-1, rev=.25), 'marimba': dict(db=-7, pan=-.3), 'uke': dict(db=-6, pan=.3, rev=.2),
           'accordion': dict(db=-10, pan=-.3), 'bass': dict(db=-1, lp=1600), 'xylo': dict(db=-7, pan=.35, rev=.35),
           'kick': dict(db=-6, rev=0), 'brush': dict(db=-5, pan=.2), 'hat': dict(db=-9, pan=.3)}
    return s.render(mix, lofi=8500)


# ================================================================ 구름카페 (Bb jazz)
CAFE_A_CH = ['Bbmaj7', 'G7', 'Cm7', 'F7', 'Dm7', 'G7', 'Cm7 F7', 'Bbmaj7']
CAFE_A = ("r/.5 F5/.5 D5/.5 Bb4/.5 C5/.5 D5/.5 F5/1 | B4/1.5 D5/.5 F5/.5 Ab5/1 G5/.5 | Eb5/.5 G5/.5 Bb5/1 G5/.5 Eb5/.5 C5/1 | "
          "A4/.5 C5/.5 Eb5/.5 F5/.5 A5/2 | r/.5 A5/.5 F5/.5 D5/.5 E5/.5 F5/.5 A5/1 | G5/1.5 F5/.5 D5/.5 B4/1.5 | "
          "C5/.5 Eb5/.5 G5/.5 Bb5/.5 A5/.5 F5/.5 Eb5/.5 C5/.5 | D5/2 r/2")
CAFE_B_CH = ['Ebmaj7', 'Ab7', 'Bbmaj7', 'G7', 'Cm7', 'F7', 'Dm7 G7', 'Cm7 F7']
CAFE_B = ("G5/1 Bb5/.5 D6/1.5 Bb5/.5 G5/.5 | Gb5/1 Eb5/.5 C5/1.5 r/1 | F5/.5 D5/.5 Bb4/.5 D5/.5 F5/.5 A5/.5 Bb5/1 | "
          "B5/1 Ab5/.5 G5/.5 F5/.5 D5/.5 B4/1 | C5/.5 D5/.5 Eb5/.5 G5/.5 Bb5/1 G5/1 | A5/1.5 G5/.5 Eb5/.5 C5/.5 A4/1 | "
          "F5/.5 A5/.5 C6/.5 A5/.5 B5/.5 G5/.5 F5/.5 D5/.5 | Eb5/1 C5/.5 A4/.5 F4/1 r/1")


def cafe():
    s = Song(104, swing=.65)
    base = {'bass': dict(style='walk', inst='upright', v=.95), 'comp': dict(style='charl', v=.4, low=57), 'drums': dict(style='brush')}
    s.section(8, CAFE_A_CH, base, CAFE_A, [('vibes', dict(vel=.7))])
    s.section(8, CAFE_B_CH, base, CAFE_B, [('vibes', dict(vel=.7))])
    s.section(8, CAFE_A_CH, {**base, 'sparkle': dict(inst='glock', prob=.3, v=.2)}, CAFE_A, [('epiano', dict(vel=.65, octave=0)), ('flute', dict(vel=.35, octave=1))])
    mix = {'vibes': dict(db=-1, pan=.1, rev=.35), 'epiano': dict(db=-4, pan=-.2, rev=.25), 'flute': dict(db=-9, rev=.4),
           'upright': dict(db=0, lp=1400, rev=.05), 'glock': dict(db=-12, pan=.4, rev=.5),
           'kick': dict(db=-8, rev=0), 'brush': dict(db=-3, pan=.25), 'hat': dict(db=-7, pan=.35), '_room': 1.8}
    return s.render(mix, lofi=8500)


# ================================================================ 잠입 (C minor, tiptoe)
SNEAK_CH = ['Cm', 'Cm', 'Ab7', 'G7', 'Cm', 'Cm', 'Db7', 'G7', 'Fm', 'Fm', 'Cm', 'Cm', 'Ab7', 'G7', 'Cm', 'G7']
SNEAK = ("r/1 G4/.5 Ab4/.5 G4/.5 r/.5 Eb4/.5 r/.5 | C4/.5 r/.5 D4/.5 Eb4/.5 F4/.5 r/.5 G4/1 | r/1 Ab4/.5 Bb4/.5 C5/.5 r/.5 Eb5/.5 r/.5 | "
         "D5/.5 r/.5 B4/.5 r/.5 G4/1 F#4/.5 G4/.5 | r/1 G4/.5 Ab4/.5 G4/.5 r/.5 C5/.5 r/.5 | Eb5/.5 r/.5 D5/.5 C5/.5 B4/.5 r/.5 G4/1 | "
         "r/.5 F4/.5 Ab4/.5 B4/.5 Db5/.5 r/.5 C5/.5 r/.5 | B4/1 D5/.5 F5/.5 G5/1 r/1 | "
         "F5/.5 r/.5 Eb5/.5 r/.5 C5/.5 Ab4/.5 F4/1 | r/.5 Ab4/.5 C5/.5 F5/.5 E5/.5 F5/.5 r/1 | G5/.5 r/.5 Eb5/.5 r/.5 C5/.5 G4/.5 Eb4/1 | "
         "r/.5 G4/.5 C5/.5 Eb5/.5 D5/.5 Eb5/.5 r/1 | C5/.5 r/.5 Eb5/.5 Gb5/.5 Ab5/1 Gb5/1 | F5/.5 D5/.5 B4/.5 G4/.5 Ab4/.5 B4/.5 D5/1 | "
         "C5/.5 r/.5 G4/.5 r/.5 Eb4/.5 r/.5 C4/1 | r/2 B3/.5 C4/.5 D4/.5 F4/.5")


def sneak():
    s = Song(96, swing=.54)
    base = {'bass': dict(style='stacc', inst='pizz', v=1.0, octave=2), 'comp': dict(style='off', inst='pizz', v=.25, low=55),
            'drums': dict(style='sneak')}
    s.section(16, SNEAK_CH, base, SNEAK, [('clarinet', dict(vel=.7, gate_=.7))])
    s.section(16, SNEAK_CH, {**base, 'comp#2': dict(style='pad', inst='pad', v=.15, low=55)}, SNEAK,
              [('pizz', dict(vel=.9, octave=1)), ('marimba', dict(vel=.35))])
    mix = {'clarinet': dict(db=-2, pan=.1, rev=.2), 'pizz': dict(db=-2, pan=-.15, rev=.2), 'marimba': dict(db=-8, pan=.3),
           'pad': dict(db=-12, rev=.5), 'kick': dict(db=-6, rev=0), 'block': dict(db=-5, pan=-.35), 'block_lo': dict(db=-5, pan=.35),
           'rim': dict(db=-5, pan=.15), 'shaker': dict(db=-11, pan=.45)}
    return s.render(mix, lofi=8000)


def chase():
    s = Song(150, swing=.5)
    base = {'bass': dict(style='drive', v=.9), 'comp': dict(style='off', inst='epiano', v=.35, low=55), 'drums': dict(style='chase')}
    s.section(16, SNEAK_CH, base, SNEAK, [('xylo', dict(vel=.7, octave=1, gate_=.8)), ('clarinet', dict(vel=.5, gate_=.7))])
    mix = {'xylo': dict(db=-3, rev=.2), 'clarinet': dict(db=-5, pan=.15), 'epiano': dict(db=-7, pan=-.25), 'bass': dict(db=-1, lp=1800),
           'kick': dict(db=-3, rev=0), 'snare': dict(db=-4, rev=.2), 'hat': dict(db=-7, pan=.35)}
    return s.render(mix, lofi=9000)


# ================================================================ 제빵 미니게임 (A major)
BAKE_A_CH = ['A', 'F#m7', 'Bm7', 'E7', 'A', 'C#7', 'D Dm6', 'E7']
BAKE_A = ("E5/.5 A5/.5 C#6/.5 A5/.5 E5/.5 C#5/.5 E5/1 | F#5/.5 E5/.5 C#5/.5 A4/.5 C#5/1 r/1 | D5/.5 F#5/.5 B5/.5 F#5/.5 D5/.5 B4/.5 D5/1 | "
          "E5/.5 G#5/.5 B5/.5 D6/.5 C#6/.5 B5/.5 G#5/1 | A5/1 C#6/.5 E6/1.5 C#6/.5 A5/.5 | G#5/.5 F5/.5 C#5/.5 F5/.5 G#5/.5 B5/.5 G#5/1 | "
          "F#5/.5 A5/.5 D6/1 F5/.5 B5/.5 D6/1 | C#6/.5 B5/.5 G#5/.5 E5/.5 D5/.5 B4/.5 G#4/1")
BAKE_B_CH = ['D', 'E', 'C#m7', 'F#m7', 'Bm7', 'E7', 'A F#7', 'Bm7 E7']
BAKE_B = ("r/.5 A4/.5 D5/.5 F#5/.5 A5/1 F#5/1 | r/.5 B4/.5 E5/.5 G#5/.5 B5/1 G#5/1 | G#5/.5 E5/.5 C#5/.5 E5/.5 G#5/.5 B5/.5 C#6/1 | "
          "A5/1.5 F#5/.5 C#5/2 | D5/.5 E5/.5 F#5/.5 A5/.5 B5/.5 A5/.5 F#5/.5 D5/.5 | E5/.5 F#5/.5 G#5/.5 B5/.5 D6/1 B5/1 | "
          "C#6/1 A5/1 A#5/.5 C#6/.5 E6/1 | D6/1 B5/.5 F#5/.5 G#5/1 B5/1")


def baking():
    s = Song(118, swing=.53, tr=-2)  # G major keeps the marimba out of the shrill range
    base = {'bass': dict(style='pop', v=.9), 'comp': dict(style='strum', inst='uke', v=.3, strum=.008, low=58), 'drums': dict(style='kitchen')}
    s.section(8, BAKE_A_CH, base, BAKE_A, [('marimba', dict(vel=.85, octave=-1))])
    s.section(8, BAKE_B_CH, {**base, 'comp#2': dict(style='off', inst='epiano', v=.3, low=55)}, BAKE_B, [('marimba', dict(vel=.85, octave=-1))])
    s.section(8, BAKE_A_CH, {**base, 'sparkle': dict(prob=.4)}, BAKE_A, [('flute', dict(vel=.7, octave=-1)), ('xylo', dict(vel=.3))])
    s.section(8, BAKE_B_CH, {**base, 'sparkle': dict(prob=.4, seed=9)}, BAKE_B, [('flute', dict(vel=.7, octave=-1)), ('marimba', dict(vel=.45, octave=-1))])
    mix = {'marimba': dict(db=-1, pan=-.05, rev=.18), 'flute': dict(db=-1, rev=.22), 'uke': dict(db=-6, pan=.3), 'epiano': dict(db=-8, pan=-.3),
           'bass': dict(db=-1, lp=1800, rev=.02), 'xylo': dict(db=-7, pan=.35, rev=.3), 'kick': dict(db=-4, rev=0), 'clap': dict(db=-3, rev=.2),
           'shaker': dict(db=-7, pan=.4), 'block': dict(db=-5, pan=-.3)}
    return s.render(mix, lofi=9500)


SONGS = {'bgm_village_day': village_day, 'bgm_village_evening': village_evening, 'bgm_village_night': village_night,
         'bgm_title': title, 'bgm_ending': ending, 'bgm_shop': shop, 'bgm_cafe': cafe, 'bgm_sneak': sneak, 'bgm_chase': chase,
         'bgm_baking': baking}

if __name__ == '__main__':
    names = sys.argv[1:] or list(SONGS)
    print('xylo sample pitch', XYLO_F)
    for n in names:
        out = SONGS[n]()
        save(out, os.path.join(OUT, n + '.ogg'))
        print(f'{n}: {len(out) / SR:.1f}s peak {20 * np.log10(np.abs(out).max()):.1f}dB')
