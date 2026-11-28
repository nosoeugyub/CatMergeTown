"""T-035·T-036: 마을 대표 장소 복구 3단계 (0% 파손 → 40% 중간 → 100% 복구).
컨셉 §5: 같은 구도·장소 유지, 복구 전은 낮은 채도·파손 소품, 복구 후는 따뜻한 색·정돈된 소품.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import art_lib as A  # noqa: E402
from art_lib import R, cone, cube, cyl, sphere, torus  # noqa: E402

BASE = dict(A.P)
BASE.update({
    "grass": (0.66, 0.86, 0.55), "sand": (0.97, 0.88, 0.68), "sea": (0.55, 0.80, 0.95), "wall": (1.0, 0.94, 0.84),
    "plank": (0.80, 0.62, 0.45), "awning_a": (0.98, 0.62, 0.62), "awning_b": (1.0, 0.98, 0.95), "lamp": (1.0, 0.92, 0.55),
    "mud": (0.72, 0.58, 0.46), "stone": (0.78, 0.76, 0.74), "trunk": (0.62, 0.45, 0.32), "canopy": (0.52, 0.80, 0.46),
    "flower_a": (1.0, 0.65, 0.75), "flower_b": (1.0, 0.88, 0.45), "flower_c": (0.75, 0.68, 0.98), "puddle": (0.62, 0.70, 0.78),
})


def palette(stage):
    """0: 낮은 채도·어둡게 / 1: 중간 / 2: 원래 색."""
    sat, val = {0: (0.35, 0.80), 1: (0.70, 0.92), 2: (1.0, 1.0)}[stage]
    A.P.clear()
    for k, (r, g, b) in BASE.items():
        gray = 0.3 * r + 0.59 * g + 0.11 * b
        A.P[k] = tuple(max(0, min(1, (gray + (c - gray) * sat) * val)) for c in (r, g, b))


def flower_pot(loc, k):
    cyl("roof", loc, 0.16, 0.22, v=20, bevel=0.02)
    for i in range(3):
        a = i * 2.1
        sphere(k, (loc[0] + math.cos(a) * 0.09, loc[1] + math.sin(a) * 0.09, loc[2] + 0.2), 0.09)


def tree(loc, apples, s=1.0, fallen=False):
    if fallen:
        cyl("trunk", (loc[0], loc[1], loc[2] + 0.15), 0.14 * s, 1.4 * s, rot=(0, 80, 25), v=16)
        sphere("canopy", (loc[0] + 0.75 * s, loc[1] + 0.3, loc[2] + 0.35), 0.5 * s, (1.1, 1, 0.7))
        return
    cyl("trunk", (loc[0], loc[1], loc[2] + 0.5 * s), 0.13 * s, 1.0 * s, v=16)
    sphere("canopy", (loc[0], loc[1], loc[2] + 1.3 * s), 0.62 * s, (1, 1, 0.9))
    if apples:
        for i in range(6):
            a = i * 1.05
            sphere("apple", (loc[0] + math.cos(a) * 0.5 * s, loc[1] - 0.25 * s + math.sin(a) * 0.2, loc[2] + 1.25 * s + math.sin(a * 2) * 0.25 * s), 0.09 * s)


# ───────── 챕터 1: 바닷가 빵집 항구 ─────────
def harbor(stage):
    cyl("sand", (0, 0, -0.15), 3.2, 0.3, v=64, bevel=0.06)
    cyl("sea", (1.2, -1.6, -0.25), 1.9, 0.12, v=48, bevel=0)
    # 부두
    planks = range(7) if stage == 2 else (range(5) if stage == 1 else (0, 1, 3, 5))
    for i in planks:
        cube("plank", (1.0 + i * 0.32, -1.9, 0.02), (0.28, 1.1, 0.08), bevel=0.02)
    if stage == 0:
        cube("plank", (2.4, -1.3, 0.05), (0.28, 1.1, 0.08), rot=(10, 0, 35), bevel=0.02)  # 떨어진 판자
    # 빵집 건물
    cube("wall", (-0.9, 0.6, 0.85), (2.2, 1.6, 1.7), bevel=0.06)
    roof_parts = [(-1.45, "roof"), (-0.35, "roof")] if stage > 0 else [(-1.45, "roof")]
    for x, k in roof_parts:
        cube(k, (x, 0.6, 1.95), (1.15, 1.9, 0.18), rot=(0, 0, 0), bevel=0.05)
    if stage == 0:
        cube("roof", (0.4, -0.3, 0.12), (1.0, 0.9, 0.14), rot=(15, 10, 25), bevel=0.05)  # 날아간 지붕 조각
    cube("wood_dark", (-0.9, -0.21, 0.45), (0.5, 0.05, 0.9), bevel=0.03)  # 문
    for x in (-1.6, -0.2):
        cube("glass" if stage < 2 else "lamp", (x, -0.21, 0.95), (0.45, 0.04, 0.45), bevel=0.03)
    # 간판
    if stage == 0:
        cube("wood_light", (0.6, -0.5, 0.25), (0.9, 0.08, 0.4), rot=(-60, 0, 20), bevel=0.03)
    else:
        cube("wood_light", (-0.9, -0.27, 1.55), (1.0, 0.06, 0.32), bevel=0.03)
        A.loaf((-0.9, -0.33, 1.56), 0.12)
    # 차양 (100%만)
    if stage == 2:
        for i in range(6):
            cube("awning_a" if i % 2 == 0 else "awning_b", (-1.85 + i * 0.37, -0.45, 1.3), (0.37, 0.6, 0.06), rot=(25, 0, 0), bevel=0)
    # 잔해 / 정돈된 소품
    if stage == 0:
        for x, y, r in ((1.5, 0.9, 30), (0.9, 1.4, -20), (-2.3, -0.8, 50)):
            cube("plank", (x, y, 0.08), (0.9, 0.18, 0.08), rot=(0, 0, r), bevel=0.02)
        cyl("puddle", (0.2, -1.0, 0.01), 0.45, 0.02, v=32, bevel=0)
        cube("wood", (1.7, 0.4, 0.2), (0.5, 0.5, 0.5), rot=(20, 15, 35), bevel=0.04)
    if stage >= 1:
        cube("wood", (1.4, 0.6, 0.25), (0.5, 0.5, 0.5), bevel=0.04)
        cube("wood", (1.4, 0.6, 0.75), (0.45, 0.45, 0.45), bevel=0.04)
    if stage == 2:
        A.cake((1.4, 0.6, 1.12), 0.25)
        for x, k in ((-2.1, "flower_a"), (0.3, "flower_b")):
            flower_pot((x, -0.5, 0.11), k)
        cyl("wood_dark", (0.9, -0.7, 0.75), 0.05, 1.5, v=10, bevel=0)
        sphere("lamp", (0.9, -0.7, 1.55), 0.16)
        cube("roof", (2.9, -2.4, 0.0), (0.9, 0.4, 0.25), bevel=0.1, seg=6)  # 작은 배
        cyl("wood_dark", (2.9, -2.4, 0.45), 0.03, 0.7, v=8, bevel=0)
        cone("white", (3.05, -2.4, 0.55), 0.25, 0, 0.6, rot=(0, 0, 0), v=3)


# ───────── 챕터 2: 과수원 언덕 ─────────
def orchard(stage):
    cyl("grass", (0, 0, -0.15), 3.2, 0.3, v=64, bevel=0.06)
    sphere("grass", (-1.2, 1.2, -0.2), 1.6, (1.2, 1, 0.45))
    # 작은 헛간
    cube("wall", (-1.2, 1.0, 0.75), (1.6, 1.3, 1.3), bevel=0.05)
    if stage > 0:
        bpy_roof = cube("red" if stage == 2 else "roof", (-1.2, 1.0, 1.65), (1.8, 1.45, 0.25), bevel=0.06)
    else:
        cube("roof", (-0.3, 0.1, 0.12), (1.3, 0.8, 0.15), rot=(10, 12, -30), bevel=0.05)
    cube("wood_dark", (-1.2, 0.33, 0.45), (0.55, 0.05, 0.8), bevel=0.03)
    # 산사태 흙더미
    if stage == 0:
        sphere("mud", (0.9, 0.9, 0.3), 1.0, (1.3, 1, 0.6))
        for x, y in ((0.3, 0.2), (1.5, 0.1), (1.0, -0.4)):
            sphere("stone", (x, y, 0.12), 0.22, (1, 1, 0.7))
    elif stage == 1:
        sphere("mud", (1.7, 1.4, 0.2), 0.6, (1.2, 1, 0.55))
    # 나무
    tree((1.3, 0.6, 0.1), apples=False, fallen=(stage == 0))
    if stage >= 1:
        tree((0.2, 1.6, 0.1), apples=(stage == 2), s=0.9)
    if stage == 2:
        tree((1.3, 0.6, 0.1), apples=True)
        tree((2.0, -0.6, 0.1), apples=True, s=0.8)
    # 울타리
    posts = range(7) if stage == 2 else (range(4) if stage == 1 else (0, 2))
    for i in posts:
        cube("wood_light", (-2.4 + i * 0.45, -1.6, 0.25), (0.1, 0.1, 0.6), bevel=0.02)
    if stage >= 1:
        n = 7 if stage == 2 else 4
        for z in (0.2, 0.42):
            cube("wood_light", (-2.4 + (n - 1) * 0.225, -1.6, z), ((n - 1) * 0.45 + 0.1, 0.05, 0.08), bevel=0.01)
    if stage == 0:
        cube("wood_light", (-1.2, -1.1, 0.06), (0.9, 0.08, 0.08), rot=(0, 0, 25), bevel=0.01)
    # 정돈된 소품
    if stage == 2:
        for x in (0.2, 0.75):
            cube("wood", (x, -0.9, 0.2), (0.45, 0.4, 0.35), bevel=0.04)
            for j in range(3):
                sphere("apple", (x - 0.12 + j * 0.12, -0.9, 0.42), 0.09)
        for i, k in enumerate(("flower_a", "flower_b", "flower_c", "flower_a")):
            sphere(k, (-2.2 + i * 0.3, -1.25, 0.06), 0.1)
        A.basket("wood_light") if False else None


def run():
    for name, fn in (("ch1_빵집항구", harbor), ("ch2_과수원언덕", orchard)):
        for stage, label in ((0, "0_파손"), (1, "1_중간40"), (2, "2_복구100")):
            A.reset()
            palette(stage)
            fn(stage)
            A.frame_and_render(f"{name}_{label}", direction=(-0.55, -1.0, 0.75), margin=1.08, res=1024)
    print("DONE")


if __name__ == "__main__":
    run()
