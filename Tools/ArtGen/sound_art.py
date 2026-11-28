"""T-042: 효과음 8종 + BGM 2종 (합성, 프로토타입용). 콘텐츠 §5 사운드 톤: 경쾌하고 잔잔함.
실행: blender -b --factory-startup -P sound_art.py  (Blender 내장 numpy 사용) 또는 numpy 가 있는 python.
"""
import math
import os
import wave

import numpy as np

OUT = os.environ.get("ICON_OUT", "C:/Temp/sound")
os.makedirs(OUT, exist_ok=True)
SR = 44100


def t(sec):
    return np.arange(int(SR * sec)) / SR


def env(n, a=0.005, d=0.2, s=0.0, total=None):
    x = np.arange(n) / SR
    e = np.minimum(1, x / max(a, 1e-4)) * np.exp(-x / max(d, 1e-4))
    return e + s * (x >= a)


def note(f):
    return 440.0 * 2 ** ((f - 69) / 12)


def mallet(freq, dur, decay=0.35, bright=0.4):
    x = t(dur)
    w = np.sin(2 * math.pi * freq * x) + bright * np.sin(2 * math.pi * freq * 4 * x) * np.exp(-x * 18) + 0.25 * np.sin(2 * math.pi * freq * 2 * x)
    return w * env(len(x), 0.003, decay)


def bell(freq, dur, decay=0.6):
    x = t(dur)
    w = sum(a * np.sin(2 * math.pi * freq * r * x) for r, a in ((1, 1), (2.76, 0.5), (5.4, 0.25), (8.9, 0.12)))
    return w * env(len(x), 0.002, decay)


def mix(*parts, length=None):
    n = length or max(len(p) + o for p, o in parts)
    out = np.zeros(n)
    for p, o in parts:
        out[o:o + len(p)] += p[: max(0, n - o)]
    return out


def save(name, y, vol=0.7):
    y = y / (np.max(np.abs(y)) + 1e-9) * vol
    fade = min(len(y), int(SR * 0.01))
    y[-fade:] *= np.linspace(1, 0, fade)
    data = (y * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print("SAVED", name, f"{len(y) / SR:.2f}s")


def at(sec):
    return int(sec * SR)


# ───────── 효과음 ─────────
def sfx_merge():  # 뽁: 위로 휘는 사인 + 딸깍
    x = t(0.18)
    f = 380 + 900 * (x / 0.18) ** 0.6
    pop = np.sin(2 * math.pi * np.cumsum(f) / SR) * env(len(x), 0.002, 0.06)
    click = np.random.default_rng(1).normal(0, 1, at(0.01)) * np.linspace(1, 0, at(0.01)) * 0.3
    return mix((pop, 0), (click, 0), (mallet(note(84), 0.25, 0.08, 0.2) * 0.5, at(0.05)))


def sfx_produce():  # 퐁: 짧은 마림바
    return mix((mallet(note(72), 0.3, 0.12), 0), (mallet(note(79), 0.3, 0.1) * 0.6, at(0.06)))


def sfx_deliver():  # 납품: 종 아르페지오 도-미-솔-도
    return mix(*[(bell(note(n), 0.9, 0.35) * 0.8, at(i * 0.09)) for i, n in enumerate((72, 76, 79, 84))])


def sfx_restore():  # 복구: 반짝이며 올라가는 아르페지오
    seq = (67, 71, 74, 79, 83, 86, 91)
    parts = [(bell(note(n), 1.2, 0.5) * 0.7, at(i * 0.07)) for i, n in enumerate(seq)]
    x = t(1.3)
    shimmer = np.random.default_rng(2).normal(0, 1, len(x)) * np.exp(-x * 2.5) * 0.05
    return mix(*parts, (shimmer, 0))


def sfx_augment():  # 증강: 글리산도 + 종
    x = t(0.6)
    f = note(60) * 2 ** (2 * x / 0.6)
    sweep = np.sin(2 * math.pi * np.cumsum(f) / SR) * env(len(x), 0.05, 0.4) * 0.5
    return mix((sweep, 0), (bell(note(84), 1.4, 0.7), at(0.45)), (bell(note(91), 1.4, 0.7) * 0.6, at(0.5)))


def sfx_click():
    return mallet(note(88), 0.08, 0.025, 0.1)


def sfx_coin():  # 띵띵
    return mix((bell(note(88), 0.5, 0.18), 0), (bell(note(95), 0.7, 0.3), at(0.08)))


def sfx_error():  # 부드러운 '뿌'
    x = t(0.35)
    f = 300 - 120 * x / 0.35
    return np.sin(2 * math.pi * np.cumsum(f) / SR) * env(len(x), 0.01, 0.15) + 0.3 * np.sin(2 * math.pi * np.cumsum(f * 2) / SR) * env(len(x), 0.01, 0.1)


# ───────── BGM (오르골·마림바 루프) ─────────
def bgm(chords, melody, bpm, bars_rep=2, inst=mallet):
    beat = 60 / bpm
    total = len(chords) * 4 * beat * bars_rep
    parts = []
    for rep in range(bars_rep):
        base = rep * len(chords) * 4 * beat
        for bi, ch in enumerate(chords):
            bar = base + bi * 4 * beat
            parts.append((mallet(note(ch[0] - 12), 4 * beat, 0.9, 0.1) * 0.45, at(bar)))  # 베이스
            for k in range(4):  # 화음 분산
                parts.append((mallet(note(ch[(k % 3)]), beat * 1.5, 0.4, 0.15) * 0.22, at(bar + k * beat)))
        for (b, n, d) in melody:
            parts.append((inst(note(n), d * beat + 0.6, 0.45) * 0.5, at(base + b * beat)))
    return mix(*parts, length=at(total))


LOBBY_CHORDS = [(60, 64, 67), (57, 60, 64), (65, 69, 72), (67, 71, 74)] * 2  # C Am F G
LOBBY_MEL = [(0, 76, 1), (1, 79, 1), (2, 81, 2), (4, 79, 1), (5, 76, 1), (6, 74, 2), (8, 72, 1), (9, 74, 1), (10, 76, 2),
             (12, 74, 1), (13, 72, 1), (14, 74, 2), (16, 76, 1), (17, 79, 1), (18, 84, 2), (20, 81, 2), (22, 79, 2),
             (24, 77, 1), (25, 76, 1), (26, 74, 2), (28, 72, 3)]
VILLAGE_CHORDS = [(65, 69, 72), (60, 64, 67), (62, 65, 69), (58, 62, 65)] * 2  # F C Dm Bb
VILLAGE_MEL = [(0, 77, 0.5), (0.5, 79, 0.5), (1, 81, 1), (2, 84, 1), (3, 81, 1), (4, 79, 1), (5, 76, 1), (6, 79, 2),
               (8, 81, 0.5), (8.5, 79, 0.5), (9, 77, 1), (10, 74, 1), (11, 77, 1), (12, 79, 2), (14, 77, 2),
               (16, 77, 0.5), (16.5, 79, 0.5), (17, 81, 1), (18, 84, 1.5), (19.5, 86, 0.5), (20, 84, 2), (22, 81, 2),
               (24, 79, 1), (25, 81, 1), (26, 77, 1), (27, 76, 1), (28, 77, 3)]

for name, fn in (("sfx_merge", sfx_merge), ("sfx_produce", sfx_produce), ("sfx_deliver", sfx_deliver),
                 ("sfx_restore", sfx_restore), ("sfx_augment", sfx_augment), ("sfx_click", sfx_click),
                 ("sfx_coin", sfx_coin), ("sfx_error", sfx_error)):
    save(name, fn())
save("bgm_lobby", bgm(LOBBY_CHORDS, LOBBY_MEL, 84, 2, bell), 0.6)
save("bgm_village", bgm(VILLAGE_CHORDS, VILLAGE_MEL, 104, 2), 0.6)
print("DONE")
