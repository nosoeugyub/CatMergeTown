# 마을 8 달콤 숲 마을 — 복구 오브젝트 10개 (12-14). 마을 7(village07_iso.py)과 같은 방식.
# 설정: 카카오 나무가 자라는 숲속 마을. 가시 덩굴이 마을을 뒤덮고 나무가 쓰러졌다 (1 태풍, 2 산사태, 3 가뭄, 4 안개, 5 모래, 6 석탄 먼지, 7 눈보라와 다르게).
# 자리: 섬 동쪽 끝, 마을 7 동쪽. 마을 땅에 짙은 숲 바닥(이끼·낙엽)을 깐다. 주민이 동물이라 숲 동물은 그리지 않는다.
import math
import random
import zlib

import bpy
import village01_iso as vi
import village03_iso as v3
import village04_iso as v4
import village05_iso as v5
from mathutils import Vector

ic, C = vi.ic, vi.C
box, cyl, ball, cone = v3.box, v3.cyl, v3.ball, v3.cone
Ruin, Home = vi.Ruin, vi.Home
turned, names, tilt = v4.turned, v5.names, v5.tilt

for _k, _v in {"choc_dk": (0.40, 0.25, 0.18), "choc_mid": (0.58, 0.37, 0.25), "choc_lt": (0.74, 0.52, 0.36), "caramel": (0.90, 0.62, 0.32),
               "pod": (0.98, 0.64, 0.24), "pod_red": (0.90, 0.40, 0.24), "pod_y": (0.98, 0.82, 0.34), "pod_dead": (0.50, 0.42, 0.32),
               "marsh": (1.0, 0.95, 0.93), "marsh_p": (1.0, 0.82, 0.86), "thorn": (0.40, 0.24, 0.30), "thorn_dk": (0.28, 0.17, 0.22),
               "vine": (0.42, 0.58, 0.30), "vine_dk": (0.30, 0.44, 0.24), "forest_g": (0.50, 0.66, 0.32), "forest_dk": (0.42, 0.56, 0.28),
               "litter": (0.70, 0.52, 0.30), "moss_g": (0.56, 0.70, 0.34), "dead_leaf": (0.58, 0.50, 0.34), "dead_wood": (0.52, 0.44, 0.38),
               "shroom_r": (0.90, 0.36, 0.30), "shroom_c": (1.0, 0.93, 0.80), "acorn": (0.76, 0.52, 0.28), "acorn_cap": (0.50, 0.36, 0.24),
               "apricot": (1.0, 0.70, 0.36), "copper": (0.82, 0.50, 0.32), "copper_dk": (0.62, 0.36, 0.24), "rope_g": (0.62, 0.70, 0.40),
               "owl_roof": (0.48, 0.58, 0.40), "owl_dk": (0.36, 0.44, 0.32)}.items():
    C.setdefault(_k, _v)

OBJECTS = ["grove", "path", "stall", "chocolatier", "roastery", "cafe", "treehouse", "swing", "fountain", "chief"]
# 광장 중심(SITES V08)에서 평면 거리: a = 화면 오른쪽, b = 화면 위쪽 땅
SPOT = {"chief": (-2.4, 6.6), "grove": (4.4, 2.6), "roastery": (-3.4, 1.4), "treehouse": (4.6, 8.4), "path": (6.0, -1.8),
        "chocolatier": (2.8, -4.5), "cafe": (-3.3, -4.7), "stall": (0.4, -8.6), "swing": (5.2, -8.6), "fountain": (-2.9, -9.5)}
SIZE = {"chocolatier": 1.4, "cafe": 1.4, "chief": 1.6}
CLEAR = {"chief": 2.9, "grove": 3.0, "roastery": 2.4, "treehouse": 2.4, "path": 2.6, "chocolatier": 2.6, "cafe": 2.6, "stall": 2.0, "swing": 2.2, "fountain": 2.2}
QUEST_Z = {"chief": 4.4, "grove": 4.2, "roastery": 3.8, "treehouse": 5.2, "path": 2.0, "chocolatier": 4.0, "cafe": 4.0, "stall": 3.0, "swing": 3.4, "fountain": 2.6}
RESIDENT = {"N58": ("grove", -2.6, -1.8), "N59": ("chocolatier", -1.6, -2.4), "N60": ("cafe", 1.4, -2.4), "N61": ("chief", 1.0, -3.2), "N62": ("path", -2.6, 0.6),
            "N63": ("stall", -1.8, 0.4), "N64": ("roastery", 2.2, -1.2), "N65": ("treehouse", -2.2, -1.4)}


# ───────── 공통 부품 (turned 안: x = 화면 오른쪽, -y = 보는 쪽) ─────────

def front(r, pts, x, y, depth, col, outline=0.018):
    """정면(x, z) 다각형을 앞뒤로 depth 만큼 민 덩어리."""
    return ic._prism(r.nm("Front"), [(-px, z) for px, z in pts], depth, col, (x, y, 0), math.radians(90), outline=outline)


def strips(r, pts, x, y, depth, thick, col, lift=0.0, outline=0.015):
    """정면 꺾은선을 따라 얹는 지붕 판."""
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        t = math.atan2(z1 - z0, x1 - x0)
        n = (-math.sin(t), math.cos(t))
        box(r.nm("Strip"), (x + (x0 + x1) / 2 + n[0] * lift, y, (z0 + z1) / 2 + n[1] * lift), (math.hypot(x1 - x0, z1 - z0) + 0.08, depth, thick), col, rot=(0, -t, 0), outline=outline)


def pod(r, x, y, z, s=1.0, col="pod", lean=0.0):
    """카카오 열매: 길쭉한 골진 타원."""
    ball(r.nm("Pod"), (x, y, z), 0.13 * s, col, scale=(0.78, 0.78, 1.45), outline=0.008, sub=2).rotation_euler = (0, lean, 0)
    cyl(r.nm("PodS"), (x, y, z + 0.2 * s), 0.018 * s, 0.08 * s, "wood_dark", verts=6, outline=0.0)


def canopy(r, x, y, z, rr, cols=("leaf_dark", "leaf_mid", "leaf"), n=4, seed=0):
    """잎 덩이 (이름에 Leaf 가 있어 크레용 보풀이 붙는다)."""
    g = random.Random(seed)
    ball(r.nm("LeafA"), (x, y, z), rr, cols[0], outline=0.02)
    for k in range(n):
        t = math.tau * k / n + g.uniform(-0.4, 0.4)
        ball(r.nm("LeafB"), (x + math.cos(t) * rr * 0.62, y + math.sin(t) * rr * 0.5 - 0.1, z - rr * 0.22 + g.uniform(-0.1, 0.12)), rr * g.uniform(0.55, 0.7), cols[1 + k % 2], outline=0.016)


def cacao_tree(r, x, y, s=1.0, st=1, seed=0):
    """카카오 나무: 굵은 줄기에 달린 주황·노랑 열매, 넓은 잎 지붕. 파손 = 잎이 시들고 가시 덩굴이 감았다."""
    cyl(r.nm("Trunk"), (x, y, 0.75 * s), 0.16 * s, 1.5 * s, "trunk" if st else "dead_wood", verts=10, outline=0.013)
    for sg in (-1, 1):
        box(r.nm("Branch"), (x + sg * 0.32 * s, y, 1.42 * s), (0.62 * s, 0.1 * s, 0.1 * s), "trunk" if st else "dead_wood", rot=(0, -0.7 * sg, 0), outline=0.009)
    if st:
        canopy(r, x, y, 1.95 * s, 0.82 * s, seed=seed)
        for k, (dx, z, c) in enumerate(((-0.17, 0.62, "pod"), (0.17, 0.9, "pod_red"), (-0.15, 1.12, "pod_y"), (0.16, 0.48, "pod_y"), (0.02, 1.25, "pod"))):
            pod(r, x + dx * s, y - 0.12 * s, z * s, s, c, lean=0.25 * (1 if dx > 0 else -1))
    else:
        canopy(r, x, y, 1.82 * s, 0.6 * s, ("dead_leaf", "dry_leaf", "dead_leaf"), 3, seed)
        for dx, z in ((-0.17, 0.5), (0.2, 0.3)):
            pod(r, x + dx * s, y - 0.12 * s, z * s, s * 0.9, "pod_dead", lean=0.6)
        coil(r, x, y, 0.2 * s, 1.2 * s, 0.22 * s, seed)


def coil(r, x, y, z0, z1, rad, seed=0, col="thorn"):
    """줄기를 감고 올라간 가시 덩굴."""
    n = int((z1 - z0) / 0.1) + 2
    ph = seed * 1.7
    for k in range(n):
        t = k / (n - 1)
        a = ph + t * 7.5
        p = (x + math.cos(a) * rad, y + math.sin(a) * rad, z0 + (z1 - z0) * t)
        ball(r.nm("Thorn"), p, 0.065, col, outline=0.006, sub=1)
        if k % 3 == 0:
            cone(r.nm("ThornT"), (p[0] + math.cos(a) * 0.06, p[1] + math.sin(a) * 0.06, p[2]), 0.03, 0.0, 0.1, "thorn_dk", verts=5, rot=(0, math.radians(90), a), outline=0.0)


def bramble(r, x, y, rr=0.6, seed=1, h=0.55):
    """가시 덤불: 굽은 가시 줄기를 엉켜 놓은 덩어리 + 짙은 잎."""
    g = random.Random(seed)
    ball(r.nm("BramL"), (x, y, h * 0.3), rr * 0.55, "thorn_dk", scale=(1.2, 1.0, 0.6), outline=0.012)
    for k in range(4):
        a0 = g.uniform(0, math.tau)
        cx, cy = x + math.cos(a0) * rr * 0.3, y + math.sin(a0) * rr * 0.3
        R, zc = rr * g.uniform(0.5, 0.8), h * g.uniform(0.35, 0.7)
        tilt_ = g.uniform(-0.6, 0.6)
        for j in range(9):
            t = j / 8 * math.pi * 1.3 + a0
            p = (cx + math.cos(t) * R, cy + math.sin(t) * R * 0.7, zc + math.sin(t) * R * 0.45 * tilt_)
            ball(r.nm("Thorn"), p, 0.075, "thorn" if k % 2 else "thorn_dk", outline=0.006, sub=1)
            if j % 2 == 1:
                cone(r.nm("ThornT"), (p[0], p[1], p[2] + 0.1), 0.04, 0.0, 0.16, "thorn_dk", verts=5, outline=0.003)
            if j == 4 and k % 2 == 0:
                ball(r.nm("BramLf"), (p[0], p[1] - 0.05, p[2] + 0.04), 0.09, "vine_dk", scale=(1.4, 0.8, 0.5), outline=0.004, sub=1)


def bramble_patch(r, x, y, spots, seed=3):
    for k, (dx, dy, rr) in enumerate(spots):
        bramble(r, x + dx, y + dy, rr, seed + k)


def house_bramble(r, spots, seed=5):
    for k, (lx, ly, rr) in enumerate(spots):
        p = r.q(lx, ly, 0)
        bramble(r, p[0], p[1], rr, seed + k)


def fallen_log(r, x, y, ln=2.0, rot=0.3, rad=0.2, col="dead_wood"):
    cyl(r.nm("Log"), (x, y, rad), rad, ln, col, verts=12, rot=(0, math.radians(90), rot), outline=0.013)
    for sg in (-1, 1):
        cyl(r.nm("LogE"), (x + sg * math.cos(rot) * ln / 2, y + sg * math.sin(rot) * ln / 2, rad), rad * 0.8, 0.02, "wood_light", verts=12, rot=(0, math.radians(90), rot), outline=0.0)
    for k in range(2):
        t = (k - 0.5) * 0.6
        cyl(r.nm("LogB"), (x + math.cos(rot) * ln * t, y + math.sin(rot) * ln * t, rad * 1.8), 0.04, 0.5, col, verts=6, rot=(0.6, 0.3 * (k * 2 - 1), rot), outline=0.006)


def mushroom(r, x, y, s=1.0, col="shroom_r"):
    cyl(r.nm("ShrS"), (x, y, 0.16 * s), 0.07 * s, 0.32 * s, "shroom_c", verts=10, outline=0.008)
    ball(r.nm("ShrC"), (x, y, 0.34 * s), 0.2 * s, col, scale=(1, 1, 0.6), outline=0.01, sub=2)
    for k in range(3):
        t = 1.3 * k + 0.4
        ball(r.nm("ShrD"), (x + math.cos(t) * 0.11 * s, y - 0.1 * s, 0.4 * s + 0.02 * k), 0.03 * s, "shroom_c", outline=0.0, sub=1)


def lantern(r, x, y, z, s=1.0, lit=True):
    v5.glass_lamp(r, x, y, z, s, "lamp_on" if lit else "dead_wood")


def choco_bar(r, x, y, z, w=0.6, h=0.9, rot=0.0, col="choc_mid"):
    """세운 초콜릿 판 (네모 칸)."""
    box(r.nm("Bar"), (x, y, z), (w, 0.12, h), col, rot=(0, rot, 0), outline=0.013)
    for i in range(2):
        for j in range(3):
            box(r.nm("BarC"), (x + (i - 0.5) * w * 0.48, y - 0.07, z + (j - 1) * h * 0.3), (w * 0.4, 0.03, h * 0.24), "choc_lt", rot=(0, rot, 0), outline=0.004)


def mug(r, x, y, z, s=1.0, col="wall_pink", marsh=True):
    """핫초코 잔: 손잡이 + 위에 갈색 코코아와 마시멜로."""
    cyl(r.nm("Mug"), (x, y, z + 0.3 * s), 0.3 * s, 0.6 * s, col, verts=22, outline=0.014)
    cyl(r.nm("MugT"), (x, y, z + 0.585 * s), 0.27 * s, 0.03 * s, "choc_mid", verts=22, outline=0.0)
    cyl(r.nm("MugH"), (x + 0.34 * s, y, z + 0.32 * s), 0.13 * s, 0.07 * s, col, verts=16, rot=(math.radians(90), 0, 0), outline=0.009)
    cyl(r.nm("MugHi"), (x + 0.34 * s, y - 0.01, z + 0.32 * s), 0.07 * s, 0.09 * s, "hollow", verts=12, rot=(math.radians(90), 0, 0), outline=0.0)
    if marsh:
        for k, (dx, dy) in enumerate(((-0.1, -0.05), (0.1, 0.02), (0.0, 0.12))):
            box(r.nm("Marsh"), (x + dx * s, y + dy * s, z + 0.64 * s), (0.13 * s, 0.13 * s, 0.1 * s), ("marsh", "marsh_p", "marsh")[k], rot=(0.2, 0.1, k), outline=0.006)


# ───────── 오브젝트 ─────────

def obj_grove(loc, st, rng):
    """카카오 숲: 카카오 나무 다섯 그루, 열매 바구니와 사다리. 파손 = 쓰러진 나무와 가시 덤불."""
    x, y = loc
    r = Ruin("Grove%d" % st, loc, 1.0, rng)
    trees = ((-1.5, 0.6, 1.05), (0.1, 1.0, 1.15), (1.6, 0.5, 1.0), (-0.8, -0.7, 0.9), (0.95, -0.8, 0.92))
    if st:
        vi.poly(r.nm("Moss"), [(x + math.cos(t) * 2.6, y + math.sin(t) * 1.8) for t in [math.tau * i / 24 for i in range(24)]], 0.03, 0.02, "moss_g")
        for k, (dx, dy, s) in enumerate(trees):
            cacao_tree(r, x + dx, y + dy, s, 1, k)
        bx, by = x + 0.1, y - 1.5  # 열매 바구니
        cyl(r.nm("Bsk"), (bx, by, 0.24), 0.36, 0.44, "straw", verts=20, outline=0.013)
        cyl(r.nm("BskR"), (bx, by, 0.46), 0.38, 0.06, "hay_dk", verts=20, outline=0.008)
        for k in range(5):
            t = 1.3 * k
            pod(r, bx + math.cos(t) * 0.17, by + math.sin(t) * 0.12, 0.56, 0.9, ("pod", "pod_red", "pod_y")[k % 3], lean=1.2 + 0.3 * k)
        for k, (dx, c) in enumerate(((-0.6, "pod"), (0.75, "pod_y"))):
            pod(r, bx + dx, by - 0.1, 0.1, 0.9, c, lean=1.5)
        before = names()  # 기대 놓은 사다리
        for sg in (-1, 1):
            box(r.nm("Lad"), (x + 2.35 + sg * 0.17, y - 0.4, 0.9), (0.06, 0.06, 1.8), "wood_light", outline=0.007)
        for k in range(5):
            box(r.nm("LadR"), (x + 2.35, y - 0.4, 0.25 + 0.34 * k), (0.34, 0.05, 0.05), "wood_light", outline=0.005)
        tilt(before, Vector((x + 2.35, y - 0.4, 0)), (0, -0.28, 0))
        for k in range(3):
            mushroom(r, x - 2.1 + 0.25 * k, y - 0.9 - 0.15 * k, 0.8 + 0.15 * k, ("shroom_r", "caramel", "shroom_r")[k])
        return
    vi.poly(r.nm("Moss"), [(x + math.cos(t) * 2.4, y + math.sin(t) * 1.7) for t in [math.tau * i / 24 for i in range(24)]], 0.03, 0.02, "dead_leaf")
    for k, (dx, dy, s) in enumerate(trees[:3]):
        cacao_tree(r, x + dx, y + dy, s * 0.95, 0, k)
    fallen_log(r, x - 0.1, y - 0.9, 2.6, 0.25, 0.24)
    canopy(r, x + 1.3, y - 0.6, 0.45, 0.5, ("dead_leaf", "dry_leaf", "dead_leaf"), 3, 9)
    p0 = names()
    cyl(r.nm("BskO"), (x - 1.6, y - 1.4, 0.2), 0.34, 0.4, "dead_wood", verts=20, outline=0.012)
    tilt(p0, Vector((x - 1.6, y - 1.4, 0)), (1.2, 0.3, 0.4))
    for dx, dy in ((-1.2, -1.7), (-0.6, -1.9)):
        pod(r, x + dx, y + dy, 0.1, 0.9, "pod_dead", lean=1.5)
    bramble_patch(r, x, y, ((-2.0, 0.0, 0.7), (0.9, 0.2, 0.65), (2.2, -0.6, 0.6), (-0.6, -1.6, 0.5), (0.4, 1.6, 0.6)))


def obj_path(loc, st, rng):
    """숲속 오솔길: 통나무 디딤판 길, 버섯 등불과 나무 안내판. 파손 = 쓰러진 나무와 가시 덩굴이 길을 막았다."""
    x, y = loc
    r = Ruin("Path%d" % st, loc, 1.0, rng)
    if st:
        for k in range(7):  # 통나무 디딤판
            cyl(r.nm("StepL"), (x - 2.3 + 0.76 * k, y + (0.12 if k % 2 else -0.12), 0.07), 0.28, 0.1, "wood_light", verts=14, outline=0.009)
            cyl(r.nm("StepR"), (x - 2.3 + 0.76 * k, y + (0.12 if k % 2 else -0.12), 0.125), 0.18, 0.012, "trunk", verts=14, outline=0.0)
        for sg in (-1, 1):  # 길가 버섯 등
            for k, dx in enumerate((-2.0, 0.0, 2.0)):
                px, py = x + dx + 0.3 * sg, y + sg * 1.15
                cyl(r.nm("ShrS"), (px, py, 0.3), 0.08, 0.6, "shroom_c", verts=10, outline=0.009)
                ball(r.nm("ShrC"), (px, py, 0.62), 0.3, ("shroom_r", "caramel")[k % 2], scale=(1, 1, 0.55), outline=0.012, sub=2)
                ball(r.nm("ShrL"), (px, py, 0.5), 0.1, "lamp_on", outline=0.0, sub=2)
        for sg in (-1, 1):  # 양옆 낮은 덤불과 꽃
            for k in range(5):
                dx = -2.4 + 1.2 * k
                ball(r.nm("LeafS"), (x + dx, y + sg * 1.55, 0.22), 0.32, "leaf" if k % 2 else "leaf_mid", scale=(1.3, 1, 0.75), outline=0.012)
                ball(r.nm("Fl"), (x + dx + 0.2, y + sg * 1.5 - 0.2, 0.42), 0.07, ("flower_pink", "flower_yellow", "flower_white")[k % 3], outline=0.004, sub=1)
        sx, sy = x + 2.7, y - 0.9  # 안내판: 나무 화살표 두 개
        cyl(r.nm("SgP"), (sx, sy, 0.75), 0.06, 1.5, "trunk", verts=10, outline=0.01)
        for zz, sg, c in ((1.3, 1, "caramel"), (0.98, -1, "choc_lt")):
            box(r.nm("Sg"), (sx + 0.22 * sg, sy - 0.04, zz), (0.7, 0.07, 0.22), c, outline=0.011)
            cone(r.nm("SgT"), (sx + 0.6 * sg, sy - 0.04, zz), 0.16, 0.0, 0.16, c, verts=3, rot=(math.radians(90), math.radians(-90 * sg), 0), outline=0.008)
        canopy(r, sx, sy + 0.05, 1.62, 0.18, ("leaf", "leaf_mid", "leaf"), 2, 4)
        return
    fallen_log(r, x - 0.4, y + 0.1, 3.2, 0.12, 0.28)
    canopy(r, x + 1.4, y + 0.3, 0.55, 0.62, ("dead_leaf", "dry_leaf", "dead_leaf"), 3, 2)
    for k in range(3):
        fallen_log(r, x - 1.6 + 1.3 * k, y - 0.6 + 0.3 * (k % 2), 0.9, 0.9 * (k - 1), 0.08)
    bramble_patch(r, x, y, ((-2.2, 0.5, 0.75), (-0.6, -0.8, 0.62), (1.0, -0.6, 0.6), (2.3, 0.4, 0.7), (0.2, 1.0, 0.55)))
    before = names()  # 쓰러진 안내판
    cyl(r.nm("SgP"), (x + 2.4, y - 1.0, 0.6), 0.06, 1.3, "dead_wood", verts=10, outline=0.01)
    box(r.nm("Sg"), (x + 2.6, y - 1.06, 1.0), (0.7, 0.07, 0.22), "dead_wood", outline=0.011)
    tilt(before, Vector((x + 2.4, y - 1.0, 0.1)), (0.15, 0.8, 0.0))


def obj_stall(loc, st, rng):
    """열매 가판: 초록·크림 줄무늬 천막, 살구·사과·카카오 열매 상자, 지붕 위 커다란 살구."""
    x, y = loc
    r = Ruin("Fruit%d" % st, loc, 1.0, rng)
    if st:
        box(r.nm("Cnt"), (x, y, 0.5), (2.2, 0.9, 0.8), "wood", outline=0.016)
        box(r.nm("CntT"), (x, y - 0.04, 0.95), (2.4, 1.08, 0.1), "wood_light", outline=0.012)
        for k in range(5):
            box(r.nm("CntS"), (x - 0.88 + 0.44 * k, y - 0.47, 0.5), (0.2, 0.03, 0.76), "wood_light", outline=0.0)
        for sx in (-1, 1):
            for sy in (-0.42, 0.42):
                cyl(r.nm("SP"), (x + sx * 1.05, y + sy, 1.5), 0.055, 1.2, "trunk", verts=10, outline=0.009)
        for k in range(7):  # 천막
            cxx = x - 1.17 + 0.39 * k
            col = "vine" if k % 2 == 0 else "awning_white"
            box(r.nm("Aw"), (cxx, y, 2.2), (0.395, 1.42, 0.07), col, rot=(0.34, 0, 0), outline=0.011)
            ball(r.nm("AwF"), (cxx, y - 0.68, 1.93), 0.195, col, scale=(1, 0.3, 0.9), outline=0.009, sub=2)
        ball(r.nm("Apri"), (x, y + 0.15, 2.82), 0.42, "apricot", outline=0.016, sub=3)  # 지붕 위 큰 살구
        cyl(r.nm("ApriS"), (x, y + 0.15, 3.28), 0.03, 0.14, "wood_dark", verts=6, outline=0.004)
        box(r.nm("ApriL"), (x + 0.16, y + 0.15, 3.3), (0.3, 0.04, 0.13), "leaf", rot=(0, -0.5, 0), outline=0.006)
        for k, (c, fruit) in enumerate((("wood_light", "apricot"), ("wood", "apple_red"), ("wood_light", "pod"))):  # 앞 상자 셋
            cxx = x - 0.72 + 0.72 * k
            box(r.nm("Crate"), (cxx, y - 0.25, 1.12), (0.6, 0.44, 0.24), c, outline=0.01)
            for j in range(4):
                if fruit == "pod":
                    pod(r, cxx - 0.18 + 0.12 * j, y - 0.25, 1.3, 0.75, ("pod", "pod_y")[j % 2], lean=1.4)
                else:
                    ball(r.nm("Fruit"), (cxx - 0.18 + 0.12 * j, y - 0.28 + 0.06 * (j % 2), 1.3), 0.09, fruit, outline=0.006, sub=2)
        for dx, s in ((-1.5, 1.0), (1.55, 0.9)):  # 땅의 바구니
            cyl(r.nm("Bsk"), (x + dx, y - 0.4, 0.2), 0.28 * s, 0.38 * s, "straw", verts=18, outline=0.011)
            for j in range(3):
                ball(r.nm("Fruit"), (x + dx - 0.1 + 0.1 * j, y - 0.45, 0.42 * s), 0.09, ("apricot", "apple_red", "apricot")[j], outline=0.006, sub=2)
        return
    before = names()
    box(r.nm("Cnt"), (x, y, 0.42), (2.1, 0.86, 0.74), "dead_wood", outline=0.016)
    box(r.nm("CntT"), (x + 0.1, y - 0.04, 0.84), (1.9, 1.0, 0.09), "dead_wood", outline=0.012)
    for sx, h in ((-1, 1.1), (1, 0.6)):
        cyl(r.nm("SP"), (x + sx * 1.0, y + 0.4, 0.8 + h / 2), 0.055, h, "dead_wood", verts=10, outline=0.009)
    tilt(before, Vector((x, y, 0.2)), (0.05, 0.14, 0.06))
    for k in range(5):
        box(r.nm("Aw"), (x - 0.74 + 0.37 * k, y + 0.2, 1.62 - 0.2 * k), (0.385, 1.2, 0.06), "vine_dk" if k % 2 == 0 else "old_wall", rot=(0.36, 0.48, 0.06), outline=0.011)
    coil(r, x - 1.0, y + 0.4, 0.8, 1.9, 0.08, 2)
    for k in range(3):
        p0 = names()
        box(r.nm("Crate"), (x - 0.9 + 0.8 * k, y - 1.0, 0.14), (0.6, 0.44, 0.24), "dead_wood", outline=0.01)
        tilt(p0, Vector((x - 0.9 + 0.8 * k, y - 1.0, 0)), (0.4 * (k - 1), 0.2, 0.5 * k))
    for k in range(4):
        ball(r.nm("Fruit"), (x - 1.2 + 0.6 * k, y - 1.4, 0.08), 0.09, "pod_dead", outline=0.006, sub=2)
    bramble_patch(r, x, y, ((-1.3, 0.5, 0.6), (1.3, 0.3, 0.62), (0.1, 0.8, 0.5), (1.6, -0.9, 0.42)))


def obj_roastery(loc, st, rng):
    """콩 볶는 집: 통나무 오두막, 지붕 위 굵은 구리 굴뚝, 앞에 돌아가는 큰 볶음 통과 콩 자루."""
    x, y = loc
    r = Ruin("Roast%d" % st, loc, 1.0, rng)
    ROOF = [(-1.45, 1.35), (0.0, 2.35), (1.45, 1.35)]
    if st:
        box(r.nm("Base"), (x, y + 0.2, 0.08), (3.1, 2.0, 0.16), "stone", outline=0.013)
        box(r.nm("Body"), (x, y + 0.35, 0.78), (2.6, 1.5, 1.3), "wall_log", outline=0.016)
        for k in range(5):
            for sg in (-1, 1):
                cyl(r.nm("LogE"), (x + sg * 1.3, y - 0.42, 0.22 + 0.27 * k), 0.135, 0.12, "wood_light", verts=14, rot=(math.radians(90), 0, 0), outline=0.009)
        front(r, ROOF, x, y - 0.42, 0.12, "wall_log", 0.014)
        strips(r, [(-1.7, 1.2), (0.0, 2.48), (1.7, 1.2)], x, y + 0.35, 1.95, 0.13, "cocoa_roof")
        box(r.nm("Door"), (x - 0.5, y - 0.44, 0.62), (0.56, 0.06, 0.96), "choc_mid", outline=0.011)
        box(r.nm("Win"), (x + 0.6, y - 0.44, 0.86), (0.5, 0.06, 0.44), "warm_in", outline=0.011)
        for k in range(2):
            box(r.nm("WinB"), (x + 0.6, y - 0.47, 0.86), (0.5 if k else 0.05, 0.03, 0.05 if k else 0.44), "wood_dark", outline=0.0)
        cx, cy = x + 0.75, y + 0.55  # 구리 굴뚝
        cyl(r.nm("Chim"), (cx, cy, 2.45), 0.2, 1.2, "copper", verts=16, outline=0.013)
        cyl(r.nm("ChimR"), (cx, cy, 3.08), 0.26, 0.1, "copper_dk", verts=16, outline=0.009)
        for k in range(3):
            cyl(r.nm("ChimB"), (cx, cy, 2.0 + 0.35 * k), 0.21, 0.04, "copper_dk", verts=16, outline=0.0)
        dx, dy = x - 0.3, y - 1.2  # 볶음 통 (옆으로 누운 원통 + 받침 + 불)
        for sg in (-1, 1):
            box(r.nm("DrL"), (dx + sg * 0.55, dy, 0.42), (0.08, 0.5, 0.84), "iron_dk", outline=0.008)
        cyl(r.nm("Drum"), (dx, dy, 0.82), 0.36, 1.0, "copper", verts=22, rot=(0, math.radians(90), 0), outline=0.014)
        for k in range(3):
            cyl(r.nm("DrumB"), (dx - 0.35 + 0.35 * k, dy, 0.82), 0.37, 0.05, "copper_dk", verts=22, rot=(0, math.radians(90), 0), outline=0.0)
        cyl(r.nm("DrumH"), (dx + 0.62, dy, 0.82), 0.04, 0.3, "iron", verts=8, rot=(0, math.radians(90), 0), outline=0.006)
        box(r.nm("DrumK"), (dx + 0.78, dy, 0.98), (0.05, 0.05, 0.36), "iron", outline=0.005)
        ball(r.nm("Fire"), (dx, dy, 0.24), 0.2, "fire", scale=(1.4, 1, 0.8), outline=0.006, sub=2)
        for k in range(4):
            box(r.nm("Wood"), (dx - 0.22 + 0.15 * k, dy, 0.1), (0.1, 0.42, 0.08), "trunk", rot=(0, 0, 0.3 * k), outline=0.005)
        for k, (sx_, s) in enumerate(((x + 1.0, 1.0), (x + 1.45, 0.85))):  # 콩 자루
            ball(r.nm("Sack"), (sx_, y - 1.1, 0.32 * s), 0.34 * s, "sack", scale=(1, 0.9, 1.1), outline=0.012, sub=2)
            ball(r.nm("Bean"), (sx_, y - 1.1, 0.68 * s), 0.18 * s, "choc_dk", scale=(1, 1, 0.5), outline=0.006, sub=2)
        return
    box(r.nm("Base"), (x, y + 0.2, 0.08), (3.1, 2.0, 0.16), "boulder", outline=0.013)
    front(r, [(-1.3, 0.1), (-1.3, 1.3), (-0.8, 1.6), (-0.3, 1.1), (0.4, 1.4), (0.8, 0.8), (1.3, 1.0), (1.3, 0.1)], x, y + 1.0, 0.18, "dead_wood", 0.015)
    box(r.nm("Side"), (x - 1.3, y + 0.35, 0.65), (0.18, 1.4, 1.1), "dead_wood", outline=0.015)
    box(r.nm("Side"), (x + 1.3, y + 0.55, 0.42), (0.18, 1.0, 0.7), "dead_wood", outline=0.015)
    box(r.nm("RfSl"), (x - 0.4, y + 0.2, 1.2), (2.0, 1.7, 0.13), "cocoa_dk", rot=(0.1, 0.42, 0.05), outline=0.018)
    before = names()  # 쓰러진 구리 굴뚝
    cyl(r.nm("Chim"), (x + 1.4, y - 0.6, 0.22), 0.2, 1.3, "copper_dk", verts=16, rot=(0, math.radians(90), 0.5), outline=0.013)
    before = names()
    cyl(r.nm("Drum"), (x - 0.4, y - 1.2, 0.36), 0.36, 1.0, "rust", verts=22, rot=(0, math.radians(90), 0.3), outline=0.014)
    coil(r, x - 1.3, y + 1.0, 0.2, 1.3, 0.14, 4)
    fallen_log(r, x + 0.2, y + 0.4, 2.4, -0.5, 0.2)
    bramble_patch(r, x, y, ((-1.6, -0.5, 0.62), (0.6, -0.4, 0.55), (1.5, 0.6, 0.6), (-0.4, 0.9, 0.5)))


def obj_treehouse(loc, st, rng):
    """나무 위 집: 굵은 고목 위 판자 마루에 작은 둥근 지붕 집, 줄사다리와 도르래 바구니."""
    x, y = loc
    r = Ruin("Tree%d" % st, loc, 1.0, rng)
    fz = 2.1
    cyl(r.nm("Trunk"), (x, y + 0.2, 1.7), 0.42, 3.4, "trunk" if st else "dead_wood", verts=16, outline=0.016)
    for k in range(4):
        t = math.tau * k / 4 + 0.4
        box(r.nm("Root"), (x + math.cos(t) * 0.5, y + 0.2 + math.sin(t) * 0.42, 0.14), (0.6, 0.2, 0.18), "trunk" if st else "dead_wood", rot=(0, 0.3, t), outline=0.01)
    if st:
        canopy(r, x - 0.2, y + 0.5, 3.9, 1.2, seed=8)
        canopy(r, x + 0.9, y + 0.6, 3.3, 0.8, seed=9)
        box(r.nm("Deck"), (x, y, fz), (2.3, 1.7, 0.14), "wood_light", outline=0.014)
        for k in range(4):
            sx, sy = (-1, 1)[k % 2], (-1, 1)[k // 2]
            box(r.nm("Brace"), (x + sx * 0.7, y + sy * 0.5, fz - 0.45), (0.08, 0.08, 0.9), "wood", rot=(0, 0.5 * sx, 0), outline=0.008)
        for k in range(9):  # 난간
            box(r.nm("Rail"), (x - 1.1 + 0.275 * k, y - 0.82, fz + 0.28), (0.05, 0.05, 0.44), "wood", outline=0.005)
        box(r.nm("RailT"), (x, y - 0.82, fz + 0.5), (2.3, 0.07, 0.07), "wood", outline=0.006)
        hx, hy = x + 0.2, y + 0.25  # 작은 집
        box(r.nm("Hut"), (hx, hy, fz + 0.62), (1.3, 1.0, 1.0), "wall_butter", outline=0.015)
        cone(r.nm("HutR"), (hx, hy, fz + 1.5), 1.02, 0.08, 0.9, "leaf_roof", verts=12, outline=0.016)
        ball(r.nm("HutT"), (hx, hy, fz + 1.98), 0.1, "pod", outline=0.007, sub=2)
        cyl(r.nm("HutW"), (hx + 0.3, hy - 0.51, fz + 0.75), 0.17, 0.05, "warm_in", verts=16, rot=(math.radians(90), 0, 0), outline=0.009)
        box(r.nm("HutD"), (hx - 0.3, hy - 0.51, fz + 0.48), (0.34, 0.05, 0.6), "choc_mid", outline=0.009)
        for k in range(6):  # 줄사다리
            box(r.nm("LadR"), (x - 0.75, y - 0.95, 0.25 + 0.32 * k), (0.42, 0.05, 0.05), "wood_light", outline=0.005)
        for sg in (-1, 1):
            cyl(r.nm("LadS"), (x - 0.75 + sg * 0.2, y - 0.95, fz / 2), 0.02, fz, "rope", verts=6, outline=0.0)
        box(r.nm("Pul"), (x + 1.25, y - 0.4, fz + 0.9), (0.06, 0.06, 1.0), "wood", outline=0.006)  # 도르래 바구니
        box(r.nm("PulA"), (x + 1.45, y - 0.4, fz + 1.38), (0.5, 0.06, 0.06), "wood", outline=0.006)
        cyl(r.nm("PulR"), (x + 1.68, y - 0.4, fz + 0.4), 0.012, 1.9, "rope", verts=5, outline=0.0)
        cyl(r.nm("PulB"), (x + 1.68, y - 0.4, 0.75), 0.24, 0.3, "straw", verts=16, outline=0.01)
        for j in range(3):
            pod(r, x + 1.6 + 0.08 * j, y - 0.4, 0.95, 0.7, ("pod", "pod_y", "pod_red")[j], lean=0.6 * (j - 1))
        lantern(r, x - 1.05, y - 0.86, fz + 0.75, 1.0)
        for k, c in enumerate(("flower_pink", "flower_white", "flower_yellow")):
            ball(r.nm("Fl"), (x + 0.75 + 0.14 * k, y - 0.75, fz + 0.14), 0.08, c, outline=0.004, sub=1)
        return
    canopy(r, x - 0.2, y + 0.5, 3.7, 0.9, ("dead_leaf", "dry_leaf", "dead_leaf"), 3, 8)
    before = names()
    box(r.nm("Deck"), (x + 0.2, y, fz - 0.2), (1.8, 1.5, 0.14), "dead_wood", outline=0.014)
    tilt(before, Vector((x, y, fz)), (0.15, 0.32, 0.0))
    before = names()  # 떨어진 지붕
    cone(r.nm("HutR"), (x + 1.3, y - 1.0, 0.4), 0.9, 0.08, 0.8, "owl_dk", verts=12, outline=0.016)
    tilt(before, Vector((x + 1.3, y - 1.0, 0.0)), (0.5, 0.9, 0.0))
    for k in range(4):
        box(r.nm("Plank"), (x - 1.0 + 0.5 * k, y - 1.2 - 0.1 * k, 0.06), (0.9, 0.16, 0.05), "dead_wood", rot=(0, 0, 0.6 * k), outline=0.007)
    coil(r, x, y + 0.2, 0.2, 3.0, 0.46, 6)
    bramble_patch(r, x, y, ((-1.2, -0.5, 0.65), (1.0, 0.6, 0.55), (-0.2, -1.2, 0.45)))


def obj_swing(loc, st, rng):
    """덩굴 그네: 두 나무 사이 굵은 가지에 꽃 덩굴로 매단 나무 그네와 해먹."""
    x, y = loc
    r = Ruin("Swing%d" % st, loc, 1.0, rng)
    for sg in (-1, 1):
        cyl(r.nm("Trunk"), (x + sg * 1.3, y + 0.3, 1.3), 0.22, 2.6, "trunk" if st else "dead_wood", verts=12, outline=0.014)
    if st:
        for sg in (-1, 1):
            canopy(r, x + sg * 1.35, y + 0.4, 2.8, 0.85, seed=20 + sg)
        cyl(r.nm("Bough"), (x, y + 0.3, 2.45), 0.12, 2.8, "trunk", verts=10, rot=(0, math.radians(90), 0), outline=0.012)
        for k in range(12):  # 가지를 감은 꽃 덩굴
            t = k / 11
            ball(r.nm("Vine"), (x - 1.2 + 2.4 * t, y + 0.18, 2.45 + 0.1 * math.sin(k * 1.7)), 0.09, "vine", outline=0.005, sub=1)
            if k % 2:
                ball(r.nm("Fl"), (x - 1.2 + 2.4 * t, y + 0.12, 2.32), 0.06, ("flower_pink", "flower_white", "flower_yellow")[k % 3], outline=0.003, sub=1)
        sx = x - 0.45
        for sg in (-1, 1):  # 그네 줄 (덩굴)
            for k in range(12):
                ball(r.nm("Rope"), (sx + sg * 0.32, y + 0.25, 0.75 + 1.65 * k / 11), 0.035, "rope_g", outline=0.0, sub=1)
            ball(r.nm("Fl"), (sx + sg * 0.32, y + 0.2, 1.3), 0.06, "flower_pink", outline=0.003, sub=1)
        box(r.nm("Seat"), (sx, y + 0.25, 0.72), (0.86, 0.32, 0.07), "caramel", outline=0.01)
        for k in range(10):  # 해먹 (오른쪽, 낮게 처진 그물)
            t = k / 9
            ball(r.nm("Ham"), (x + 0.4 + 0.75 * t, y + 0.3, 1.1 - 0.35 * math.sin(math.pi * t)), 0.12, "cloth_pink" if k % 2 else "marsh", scale=(1, 1.8, 0.4), outline=0.006, sub=2)
        for k in range(3):
            mushroom(r, x + 1.6 + 0.25 * k, y - 0.6 - 0.1 * k, 0.75, ("shroom_r", "caramel", "shroom_r")[k])
        return
    for sg in (-1, 1):
        canopy(r, x + sg * 1.35, y + 0.4, 2.6, 0.62, ("dead_leaf", "dry_leaf", "dead_leaf"), 3, 20 + sg)
    before = names()  # 부러져 내려앉은 가지
    cyl(r.nm("Bough"), (x, y + 0.3, 1.2), 0.12, 2.8, "dead_wood", verts=10, rot=(0, math.radians(90), 0), outline=0.012)
    tilt(before, Vector((x - 1.3, y + 0.3, 2.4)), (0, 0.55, 0))
    box(r.nm("Seat"), (x - 0.2, y - 0.6, 0.06), (0.86, 0.32, 0.07), "dead_wood", rot=(0, 0.1, 0.5), outline=0.01)
    coil(r, x - 1.3, y + 0.3, 0.2, 2.3, 0.26, 7)
    coil(r, x + 1.3, y + 0.3, 0.2, 2.0, 0.26, 8)
    bramble_patch(r, x, y, ((-0.4, -0.2, 0.7), (0.9, -0.6, 0.6), (0.2, 0.8, 0.5)))


def obj_fountain(loc, st, rng):
    """초콜릿 샘: 세 단 접시를 타고 흘러내리는 초콜릿, 둘레에 딸기·마시멜로 꼬치. 파손 = 마르고 덩굴에 묻힘."""
    x, y = loc
    r = Ruin("Fount%d" % st, loc, 1.0, rng)
    cyl(r.nm("Pool"), (x, y, 0.22), 1.35, 0.44, "stone", verts=30, outline=0.016)
    cyl(r.nm("PoolI"), (x, y, 0.4), 1.18, 0.1, "choc_mid" if st else "dry_soil", verts=30, outline=0.0)
    if st:
        cyl(r.nm("Col"), (x, y, 0.9), 0.14, 1.2, "stone", verts=14, outline=0.011)
        for k, (z, rad) in enumerate(((0.95, 0.78), (1.42, 0.52), (1.82, 0.3))):
            cyl(r.nm("Tier"), (x, y, z), rad, 0.12, "wall_stone", verts=24, outline=0.012)
            cyl(r.nm("TierC"), (x, y, z + 0.065), rad * 0.88, 0.02, "choc_mid", verts=24, outline=0.0)
            for j in range(10):  # 흘러내리는 초콜릿
                t = math.tau * j / 10 + k * 0.3
                ln = (0.18, 0.3, 0.22)[j % 3]
                cyl(r.nm("Drip"), (x + math.cos(t) * rad, y + math.sin(t) * rad, z - ln / 2), 0.045, ln, "choc_mid", verts=8, outline=0.0)
                ball(r.nm("DripB"), (x + math.cos(t) * rad, y + math.sin(t) * rad, z - ln), 0.05, "choc_mid", outline=0.0, sub=1)
        ball(r.nm("Top"), (x, y, 2.02), 0.16, "choc_dk", scale=(1, 1, 0.8), outline=0.01, sub=2)
        for k in range(6):  # 꼬치
            t = math.tau * k / 6 + 0.3
            px, py = x + math.cos(t) * 1.5, y + math.sin(t) * 1.15
            cyl(r.nm("Skw"), (px, py, 0.45), 0.02, 0.9, "wood_light", verts=6, outline=0.0)
            for j, c in enumerate(("strawb", "marsh", "apricot")):
                ball(r.nm("SkwF"), (px, py, 0.62 + 0.15 * j), 0.075, c, outline=0.005, sub=2)
        return
    cyl(r.nm("Col"), (x + 0.1, y, 0.65), 0.14, 0.7, "boulder", verts=14, outline=0.011)
    before = names()
    cyl(r.nm("Tier"), (x + 0.9, y - 0.9, 0.3), 0.52, 0.12, "boulder", verts=24, outline=0.012)
    tilt(before, Vector((x + 0.9, y - 0.9, 0.2)), (0.6, 0.2, 0))
    cyl(r.nm("Tier"), (x - 0.4, y - 1.3, 0.1), 0.3, 0.12, "boulder", verts=24, rot=(0.3, 0.8, 0), outline=0.012)
    bramble_patch(r, x, y, ((-0.6, 0.4, 0.6), (0.7, 0.3, 0.55), (-1.4, -0.4, 0.5), (1.5, 0.5, 0.45)))


# ───────── 집 3채 ─────────

def obj_chocolatier(loc, st, rng):
    """쇼콜라 공방: 크림 벽에 초콜릿 지붕, 지붕 위 반쯤 깐 큰 초콜릿 판, 진열장에 초콜릿 상자."""
    s = SIZE["chocolatier"]
    if st:
        h = Home("ChocNew", loc, s, "wall_cream", "cocoa_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("choc_mid")
        p = q(-0.18, -0.36, h.top + 0.62)
        choco_bar(r, p[0], p[1], p[2], 0.62 * s, 0.82 * s, 0.25)
        box(r.nm("Wrap"), (p[0] - 0.05, p[1] - 0.02, p[2] - 0.32 * s), (0.7 * s, 0.16, 0.36 * s), "awning_red", rot=(0, 0.25, 0), outline=0.012)
        box(r.nm("WrapG"), (p[0] - 0.05, p[1] - 0.11, p[2] - 0.32 * s), (0.7 * s, 0.02, 0.06 * s), "gold_trim", rot=(0, 0.25, 0), outline=0.0)
        for k in range(5):  # 차양
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "choc_mid" if k % 2 == 0 else "marsh", rot=(math.radians(-25), 0, 0), outline=0.01)
        p = q(0.95, -0.3, 0)  # 진열대
        box(r.nm("Disp"), (p[0], p[1], 0.36), (0.66, 0.9, 0.7), "choc_dk", outline=0.012)
        box(r.nm("DispT"), (p[0], p[1], 0.74), (0.74, 0.98, 0.07), "wood_light", outline=0.009)
        for k, (c, rb) in enumerate((("wall_pink", "gold_trim"), ("cap_blue", "marsh"), ("pod_y", "awning_red"))):
            box(r.nm("Gift"), (p[0], p[1] - 0.3 + 0.3 * k, 0.88), (0.24, 0.24, 0.2), c, rot=(0, 0, 0.2 * k), outline=0.008)
            box(r.nm("GiftR"), (p[0], p[1] - 0.3 + 0.3 * k, 0.88), (0.06, 0.25, 0.21), rb, rot=(0, 0, 0.2 * k), outline=0.0)
        h.pots(("flower_pink", "flower_white", "flower_pink"))
        return
    r = Ruin("ChocOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.9), (-0.2, 1.0), (0.1, 0.66), (0.5, 0.94)], color="old_wall")
    r.wall("left", [(-0.5, 0.3), (0.0, 0.6), (0.5, 0.9)], color="old_wall")
    r.wall("right", [(-0.5, 0.4), (0.0, 0.5), (0.5, 0.94)], color="old_wall")
    r.wall("front", [(0.16, 0.4), (0.5, 0.5)], color="old_wall")
    r.hole_back(0.0, 0.5)
    r.b("RoofSlab", -0.1, 0.24, 0.98, (0.9, 0.6, 0.07), "cocoa_dk", rot=(0.46, -0.2, 0.05), outline=0.018)
    r.b("RoofSlab", 0.84, -0.2, 0.12, (0.6, 0.5, 0.06), "cocoa_dk", rot=(0.14, 0.5, 0.2), outline=0.016)
    p = r.q(0.6, -0.95, 0)
    before = names()
    choco_bar(r, p[0], p[1], 0.3, 0.6 * s, 0.8 * s, 0, "pod_dead")
    tilt(before, Vector((p[0], p[1], 0.1)), (1.2, 0.4, 0.3))
    r.beam((-0.46, 0.3, 0.8), (0.3, -0.4, 0.14), thick=0.08, color="dead_wood")
    r.rubble(6, 4, 4)
    p = r.q(-0.4, 0.5, 0)
    coil(r, p[0], p[1], r.z0, r.z0 + 1.0 * s, 0.1, 11)
    house_bramble(r, ((0.05, -0.1, 0.55), (-0.7, -0.3, 0.5), (0.2, -0.86, 0.42), (0.8, -0.5, 0.45), (0.85, 0.4, 0.42)))


def obj_cafe(loc, st, rng):
    """핫초코 카페: 분홍 벽에 캐러멜 지붕, 지붕 위 김 나는 큰 핫초코 잔, 바깥 버섯 탁자."""
    s = SIZE["cafe"]
    if st:
        h = Home("CafeNew", loc, s, "wall_pink", "amber_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        p = q(-0.2, -0.36, h.top + 0.36)
        mug(r, p[0], p[1], p[2], 1.25, "marsh")
        for k, (dx, dz, rr) in enumerate(((0.0, 0.95, 0.12), (0.08, 1.12, 0.15), (-0.04, 1.32, 0.12))):
            ball(r.nm("Steam"), (p[0] + dx, p[1], p[2] + dz), rr, "smoke", scale=(1.1, 1, 0.85), outline=0.008)
        for k in range(5):
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "caramel" if k % 2 == 0 else "marsh", rot=(math.radians(-25), 0, 0), outline=0.01)
        p = q(0.98, -0.3, 0)  # 버섯 탁자와 둥근 의자
        cyl(r.nm("TbL"), (p[0], p[1], 0.28), 0.12, 0.54, "shroom_c", verts=12, outline=0.009)
        ball(r.nm("TbT"), (p[0], p[1], 0.6), 0.5, "shroom_r", scale=(1, 1, 0.3), outline=0.013, sub=3)
        for k in range(3):
            t = 0.5 + 2.1 * k
            cyl(r.nm("Stl"), (p[0] + math.cos(t) * 0.78, p[1] + math.sin(t) * 0.78, 0.18), 0.17, 0.34, ("caramel", "wall_pink", "pod_y")[k], verts=14, outline=0.011)
        for dx, dy in ((-0.18, -0.12), (0.2, -0.04)):
            mug(r, p[0] + dx, p[1] + dy, 0.72, 0.32, ("wall_mint", "marsh")[dx > 0])
        h.pots(("flower_pink", "flower_yellow", "flower_pink"))
        return
    r = Ruin("CafeOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.7), (-0.1, 0.96), (0.2, 0.8), (0.5, 1.0)], color="old_wall")
    r.wall("left", [(-0.5, 0.5), (0.1, 0.4), (0.5, 0.7)], color="old_wall")
    r.wall("right", [(-0.5, 0.3), (0.0, 0.6), (0.5, 1.0)], color="old_wall")
    r.wall("front", [(0.2, 0.5), (0.5, 0.36)], color="old_wall")
    r.hole_back(0.2, 0.5)
    r.b("RoofSlab", -0.3, 0.2, 0.86, (0.9, 0.62, 0.07), "amber_dk", rot=(0.42, 0.3, 0.08), outline=0.018)
    r.b("RoofSlab", -0.3, -0.84, 0.04, (0.66, 0.44, 0.06), "amber_dk", rot=(0.18, -0.1, 0.4), outline=0.016)
    p = r.q(0.56, -0.92, 0)  # 쓰러진 잔
    before = names()
    mug(r, p[0], p[1], 0.0, 1.1, "old_wall", False)
    tilt(before, Vector((p[0], p[1], 0.3)), (1.4, 0.0, 0.6))
    r.post(-0.46, -0.46, 0.8, 0.14)
    r.rubble(6, 4, 4)
    house_bramble(r, ((0.0, -0.05, 0.55), (0.82, 0.1, 0.5), (-0.2, -0.9, 0.4), (-0.7, -0.5, 0.45)), 21)


def obj_chief(loc, st, rng):
    """숲 촌장 집: 이끼빛 지붕 위 부엉이 둥지 같은 둥근 망루, 도토리 꼭지, 집 옆을 감싸는 큰 나무 (마을에서 가장 크다)."""
    s = SIZE["chief"]
    if st:
        p = Ruin("ChiefTree8", loc, s, rng).q(-0.62, 0.42, 0)  # 집 뒤 큰 나무
        cyl("ChiefTree8Trunk", (p[0], p[1], 1.4), 0.3, 2.8, "trunk", verts=14, outline=0.015)
        r0 = Ruin("ChiefTree8L", (p[0], p[1]), 1.0, rng)
        canopy(r0, p[0], p[1], 3.2, 1.25, seed=31)
        h = Home("ChiefNew8", loc, s, "wall_log", "owl_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("stone")
        tx, ty = 0.04, -0.14
        p = q(tx, ty, h.top + 0.52)  # 둥근 망루
        cyl(r.nm("TwB"), p, 0.34 * s, 0.6 * s, "wall_butter", verts=20, outline=0.015)
        cyl(r.nm("TwW"), (p[0], p[1] - 0.33 * s, p[2] + 0.05), 0.12 * s, 0.05, "warm_in", verts=16, rot=(math.radians(90), 0, 0), outline=0.009)
        p = q(tx, ty, h.top + 0.82)
        cone(r.nm("TwR"), (p[0], p[1], p[2] + 0.28 * s), 0.5 * s, 0.05, 0.62 * s, "owl_roof", verts=16, outline=0.016)
        p = q(tx, ty, h.top + 1.48)  # 도토리 꼭지
        ball(r.nm("Acorn"), (p[0], p[1], p[2]), 0.13 * s, "acorn", scale=(1, 1, 1.2), outline=0.01, sub=2)
        ball(r.nm("AcornC"), (p[0], p[1], p[2] + 0.1 * s), 0.14 * s, "acorn_cap", scale=(1, 1, 0.55), outline=0.009, sub=2)
        cyl(r.nm("AcornS"), (p[0], p[1], p[2] + 0.2 * s), 0.02 * s, 0.08 * s, "wood_dark", verts=6, outline=0.0)
        for k in range(2):
            b("Stair", -0.09, -0.68 - k * 0.12, -0.03 - k * 0.05, (0.84 + k * 0.14, 0.16, 0.09), "stone", outline=0.01)
        h.bunting(("pod", "leaf", "caramel", "marsh"))
        for lx in (-0.44, 0.28):
            lantern(r, *q(lx, -0.66, 0.56), 1.25)
        p = q(0.95, -0.35, 0)  # 카카오 화분 둘
        for k in range(2):
            cyl(r.nm("Pot"), (p[0] + 0.1 * k, p[1] - 0.5 * k, 0.2), 0.22, 0.4, "pot", verts=16, outline=0.01)
            cacao_tree(r, p[0] + 0.1 * k, p[1] - 0.5 * k, 0.5, 1, 40 + k)
        return
    r = Ruin("ChiefOld8", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.8), (-0.24, 1.1), (0.0, 0.9), (0.24, 1.12), (0.5, 0.9)], color="dead_wood")
    r.wall("left", [(-0.5, 0.5), (-0.1, 0.7), (0.5, 0.94)], color="dead_wood")
    r.wall("right", [(-0.5, 0.4), (0.1, 0.72), (0.5, 1.0)], color="dead_wood")
    r.wall("front", [(0.16, 0.6), (0.34, 0.4), (0.5, 0.52)], color="dead_wood")
    r.hole_back(0.06, 0.56)
    r.b("RoofSlab", -0.2, 0.2, 1.06, (0.9, 0.62, 0.07), "owl_dk", rot=(0.46, -0.14, 0.05), outline=0.018)
    r.b("RoofSlab", 0.84, -0.1, 0.14, (0.64, 0.54, 0.06), "owl_dk", rot=(0.14, 0.52, 0.2), outline=0.016)
    p = r.q(-0.62, 0.42, 0)  # 쓰러진 큰 나무가 지붕을 눌렀다
    fallen_log(r, p[0] + 0.9, p[1] - 0.2, 3.0, -0.6, 0.26)
    p = r.q(0.34, -0.98, 0)
    cone(r.nm("TwR"), (p[0], p[1], 0.4), 0.7, 0.05, 0.8, "owl_dk", verts=16, rot=(0.6, 1.0, 0), outline=0.016)
    r.beam((-0.46, 0.3, 0.86), (0.34, -0.4, 0.14), thick=0.09, color="dead_wood")
    r.post(0.46, -0.46, 0.8, 0.14)
    r.rubble(8, 5, 5)
    house_bramble(r, ((0.0, -0.1, 0.6), (0.84, -0.5, 0.5), (-0.5, -0.85, 0.46), (-0.8, 0.3, 0.55), (0.6, 0.5, 0.5)), 31)


OBJ_FUNCS = {"grove": turned(obj_grove), "path": turned(obj_path), "stall": turned(obj_stall), "roastery": turned(obj_roastery), "treehouse": turned(obj_treehouse),
             "swing": turned(obj_swing), "fountain": turned(obj_fountain), "chocolatier": obj_chocolatier, "cafe": obj_cafe, "chief": obj_chief}


# ───────── 마을 자리 갈아 끼우기 ─────────

def plan(iso, center):
    s = v3.Site()
    s.c = center
    s.at = {k: (center[0] + a, center[1] + b) for k, (a, b) in SPOT.items()}
    print("V08 오솔길", round(s.at["path"][0] - center[0], 2), round(s.at["path"][1] - center[1], 2), flush=True)
    return s


def quest_point(s, key, P2V):
    return P2V(*s.at[key], QUEST_Z[key])


def resident_points(s, P2V):
    return {rid: P2V(s.at[k][0] + da, s.at[k][1] + db) for rid, (k, da, db) in RESIDENT.items()}


def camera_points(s, P2V):
    a, b = s.c
    return [P2V(a + da, b + db, z) for da in (-6.2, 8.4) for db, z in ((-12.6, 0.0), (11.2, 3.6))]


def cacao_proto():
    """숲 바닥에 심는 카카오 나무 (원본 하나를 여러 번 놓는다)."""
    r = Ruin("PCacao", (0, 0), 1.0, random.Random(5))
    cacao_tree(r, 0, 0, 1.0, 1, 3)


def broad_tree():
    cyl("PTrunk", (0, 0, 0.6), 0.14, 1.2, "trunk", verts=10, outline=0.012)
    ball("BLeafTop", (0, 0, 1.6), 0.86, "leaf_dark", outline=0.02)
    ball("BLeafSide", (0.36, -0.34, 1.3), 0.56, "leaf_mid", outline=0.016)
    ball("BLeafSide2", (-0.4, -0.2, 1.36), 0.5, "leaf", outline=0.016)


def shroom_proto():
    r = Ruin("PShroom", (0, 0), 1.0, random.Random(6))
    mushroom(r, 0, 0, 1.0)
    mushroom(r, 0.28, -0.12, 0.7, "caramel")


def rebuild(iso, center):
    """섬에서 마을 8 자리만 새로 짓는다 (v7.rebuild 와 같은 흐름)."""
    P2W, W2P, inst = iso.P2W, iso.W2P, iso.inst
    before = names()
    rng = random.Random(808)
    s = plan(iso, center)
    ca, cb = center

    def north(a):
        return min(iso.RIVERS[1], key=lambda q: abs(q[0] - a))[1]

    def south(a):
        return min(iso.RIVERS[0], key=lambda q: abs(q[0] - a))[1]

    def mine(a, b):
        return a - ca > -5.6 and iso.inside_island(a, b, 1.5) and south(a) + 1.2 < b < north(a) - 1.2

    bpy.context.view_layer.update()
    fields = []
    for o in list(bpy.data.objects):  # 밭은 이 자리에 걸치면 걷는다
        if o.type == "MESH" and "Field" in o.name[:9]:
            pts = [W2P(*(o.matrix_world @ Vector(v)).xy) for v in o.bound_box]
            x0, x1, y0, y1 = min(p[0] for p in pts), max(p[0] for p in pts), min(p[1] for p in pts), max(p[1] for p in pts)
            if mine((x0 + x1) / 2, (y0 + y1) / 2):
                fields.append((x0, x1, y0, y1))
                print("V08 밭 걷음", o.name, round(x0 - ca, 1), round(y0 - cb, 1), flush=True)
                if not o.name.startswith("V08"):
                    bpy.data.objects.remove(o)
    for o in list(bpy.data.objects):
        if o.name.startswith("V08") and not o.name.startswith(("V08Plaza", "V08Stone")):
            bpy.data.objects.remove(o)
    ponds = set()
    for o in list(bpy.data.objects):
        if o.name.startswith("Pond") and o.name.endswith("Bank"):
            c = o.matrix_world @ (sum((Vector(v) for v in o.bound_box), Vector()) / 8)
            if mine(*W2P(c.x, c.y)):
                ponds.add(o.name[:-4])
    for o in list(bpy.data.objects):
        if any(o.name.startswith(p) and not o.name[len(p):len(p) + 1].isdigit() for p in ponds):
            bpy.data.objects.remove(o)
    bpy.context.view_layer.update()

    def blocked(a, b, kind, pad=0.0):
        tall = "tree" in kind or "pine" in kind or "cacao" in kind or "broad" in kind
        for k, (x, y) in s.at.items():
            rr = CLEAR[k] + pad
            if math.hypot(a - x, (b - y) * 0.8) < rr + (0.5 if tall else 0.0):
                return True
            if tall and abs(a - x) < rr + 0.6 and 0 < y - b < rr + 3.4:
                return True
        return False

    walks = []
    for key in ("chief", "cafe", "chocolatier"):
        x, y = P2W(*s.at[key])
        door = W2P(x - 0.12 * SIZE[key], y - 1.15 * SIZE[key])
        edge = {"chief": (ca - 1.2, cb + 2.2), "cafe": (ca - 1.2, cb - 2.0), "chocolatier": (ca + 1.2, cb - 2.2)}[key]
        mid = ((door[0] + edge[0]) / 2 + 0.3, (door[1] + edge[1]) / 2)
        walks.append((key, [door, mid, edge], 0.85))
    for key, pts in {"grove": [(-1.2, -1.2), (-2.6, -1.8), (-3.8, -2.2)], "roastery": [(0.6, -1.6), (2.0, -1.4), (3.0, -0.8)], "treehouse": [(-0.6, -1.6), (-1.6, -3.4), (-2.6, -5.0)],
                     "path": [(-2.6, 0.2), (-1.0, 0.0), (1.4, -0.2)],
                     "stall": [(0.0, 1.2), (0.0, 3.0), (-0.2, 4.6)], "swing": [(-1.0, 0.9), (-2.6, 1.8), (-4.4, 2.4)], "fountain": [(1.2, 1.0), (2.2, 2.0), (3.0, 3.0)]}.items():
        x, y = s.at[key]
        walks.append((key, [(x + a, y + b) for a, b in pts], 0.8))

    def on_walk(a, b, d):
        return any(iso.dist_to_polyline((a, b), p) < d for _, p, _ in walks)

    def floor_r(t):
        """숲 바닥 가장자리: 마을 땅 모양 (강가와 마을 7 쪽, 바닷가에서 멈춘다)."""
        c_, s_ = math.cos(t), math.sin(t)
        r_ = 1.0 / ((abs(c_ / 7.6) ** 3 + abs(s_ / 12.0) ** 3) ** (1 / 3))
        r_ *= 1 + 0.045 * math.sin(5 * t + 1.0) + 0.035 * math.sin(9 * t + 2.0)
        while r_ > 2:
            a, b = ca + 1.4 + c_ * r_, cb - 0.6 + s_ * r_
            if south(a) + 2.0 < b < north(a) - 2.0 and a - ca > -5.3 + 0.3 * math.sin(2.2 * b) and iso.inside_island(a, b, 2.4):
                break
            r_ -= 0.12
        return r_
    ring = [(math.tau * i / 150, floor_r(math.tau * i / 150)) for i in range(150)]
    iso.use_collection("BG")
    for name, grow, z, col in (("W8FloorRim", 0.16, 0.016, "forest_dk"), ("W8FloorTop", 0.0, 0.024, "forest_g")):  # 길·광장보다 낮게 깐다
        vi.poly(name, [P2W(ca + 1.4 + math.cos(t) * (q + grow), cb - 0.6 + math.sin(t) * (q + grow)) for t, q in ring], z, 0.02, col)

    def in_floor(a, b):
        da, db = a - ca - 1.4, b - cb + 0.6
        return math.hypot(da, db) < ring[int(math.atan2(db, da) % math.tau / math.tau * 150) % 150][1]

    old_props = ("debris", "tape", "weeds", "barrel", "crates", "planter", "lamp", "cart", "logs", "stump", "haystack", "bench")
    for o in list(bpy.data.objects):
        if not o.name.startswith("I_"):
            continue
        a, b = W2P(o.location.x, o.location.y)
        if not mine(a, b):
            continue
        kind = o.name[2:].split(".")[0]
        near = math.hypot(a - ca, (b - cb) * 0.8)
        tall = kind.startswith(("tree", "pine"))
        in_field = any(x0 - 0.5 < a < x1 + 0.5 and y0 - 0.5 < b < y1 + 0.5 for x0, x1, y0, y1 in fields)
        if kind in old_props or blocked(a, b, kind) or near < 3.6 or in_field or on_walk(a, b, 1.2 if tall else 0.9) or (not tall and in_floor(a, b)):
            bpy.data.objects.remove(o)
        elif tall and kind.startswith("pine") and in_floor(a, b):
            bpy.data.objects.remove(o)  # 숲 마을은 바늘잎나무 대신 넓은잎나무

    for name, pts, w in walks:
        iso.ribbon_plan(f"W8Walk{name}", iso.smooth(pts, 5), w, 0.034, "path")

    r = Ruin("W8Mid", P2W(ca, cb), 1.0, rng)  # 광장 가운데: 큰 카카오 열매 돌상

    def statue(loc, st, g):
        x, y = loc
        for rad, z, col in ((0.95, 0.16, "stone"), (0.62, 0.42, "boulder")):
            cyl(r.nm("Ring"), (x, y, z / 2 + 0.02), rad, z, col, verts=22, outline=0.014)
        ball(r.nm("Pod"), (x, y, 1.12), 0.42, "pod", scale=(0.8, 0.8, 1.45), outline=0.016, sub=3)
        for k in range(6):
            t = math.tau * k / 6
            ball(r.nm("PodR"), (x + math.cos(t) * 0.3, y + math.sin(t) * 0.3, 1.12), 0.08, "pod_red", scale=(0.6, 0.6, 6.2), outline=0.0, sub=2)
        cyl(r.nm("PodS"), (x, y, 1.78), 0.05, 0.22, "wood_dark", verts=8, outline=0.006)
        for sg in (-1, 1):
            box(r.nm("PodL"), (x + sg * 0.22, y, 1.86), (0.42, 0.05, 0.18), "leaf", rot=(0, -0.5 * sg, 0), outline=0.008)
        for k in range(5):
            t = math.tau * k / 5 + 0.3
            ball(r.nm("Fl"), (x + math.cos(t) * 0.82, y + math.sin(t) * 0.82, 0.2), 0.08, ("flower_pink", "flower_yellow", "flower_white")[k % 3], outline=0.004, sub=1)
    v3.facing(statue)(P2W(ca, cb + 0.9), 1, rng)
    for t in (0.75, 2.4, 5.5):
        inst("lamp", ca + math.cos(t) * 3.1, cb + math.sin(t) * 3.0)

    iso.proto("cacao", cacao_proto)
    iso.proto("broadtree", broad_tree)
    iso.proto("shrooms", shroom_proto)
    iso.use_collection("BG")
    placed = []
    for o in list(bpy.data.objects):
        if o.name.startswith(("I_tree", "I_pine")):
            a, b = W2P(o.location.x, o.location.y)
            if mine(a, b):
                if 0.0 < a - ca < 8 and b - cb > 11.5:  # 숲 촌장 집·나무 위 집 뒤로 겹쳐 보이는 나무
                    bpy.data.objects.remove(o)
                    continue
                placed.append((a, b))
                if in_floor(a, b) and rng.random() < 0.35:
                    o.instance_collection = iso.PROTO["broadtree"]
    for da, db, f in ((-5.0, 4.0, 1.0), (7.2, 6.4, 1.0), (7.4, -2.6, 0.95), (-5.0, -7.6, 1.0), (7.4, -11.0, 0.9), (1.6, 11.0, 1.05), (-4.8, 10.0, 0.95), (2.6, -11.6, 0.9)):
        if not iso.near_road(ca + da, cb + db, 1.2) and mine(ca + da, cb + db):
            inst("broadtree", ca + da, cb + db, rotz=da, s=f)
            placed.append((ca + da, cb + db))
    for da, db in ((1.4, 4.9), (0.2, 5.6), (2.2, 6.0)):  # 광장 위(촌장 집과 나무 위 집 사이) 빈 풀밭에 카카오나무 숲
        if not blocked(ca + da, cb + db, "fl") and not on_walk(ca + da, cb + db, 0.8):
            inst("cacao", ca + da, cb + db, rotz=da, s=0.95)
            placed.append((ca + da, cb + db))
    for _ in range(1500):
        a, b = ca + rng.uniform(-5.6, 9.0), cb + rng.uniform(-12.8, 12.0)
        if not mine(a, b) or iso.near_road(a, b, 1.15) or iso.near_river(a, b, 2.0) or blocked(a, b, "fl", 0.05) or on_walk(a, b, 0.9) or math.hypot(a - ca, (b - cb) * 0.8) < 3.8:
            continue
        if any(math.dist((a, b), q) < 1.35 for q in placed):
            continue
        placed.append((a, b))
        u = rng.random()
        if not in_floor(a, b):
            inst(rng.choice(["fl_white", "fl_pink", "bush"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.75, 1.0))
        elif u < 0.22 and not blocked(a, b, "cacao") and not iso.near_road(a, b, 1.7):
            inst("cacao", a, b, rotz=rng.uniform(-0.4, 0.4), s=rng.uniform(0.8, 1.05))
        elif u < 0.36 and not blocked(a, b, "broad") and not iso.near_road(a, b, 1.7):
            inst("broadtree", a, b, rotz=rng.uniform(0, 6), s=rng.uniform(0.8, 1.05))
        elif u < 0.56:
            inst("shrooms", a, b, rotz=rng.uniform(-0.5, 0.5), s=rng.uniform(0.75, 1.0))
        elif u < 0.74:
            inst(rng.choice(["bush", "fl_pink", "fl_yellow"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.75, 1.0))
        elif u < 0.86:
            inst(rng.choice(["rock0", "rock1"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.6, 0.9))
        else:
            inst("shrooms", a, b, rotz=rng.uniform(-0.5, 0.5), s=rng.uniform(0.6, 0.8))

    for key in OBJECTS:
        for st in (0, 1):
            iso.use_collection(f"OBJ8_{key}_{st}")
            OBJ_FUNCS[key](P2W(*s.at[key]), st, random.Random(zlib.crc32(("V08" + key).encode())))
    iso.use_collection("BG")

    frng = random.Random(81)
    for name in sorted(names() - before):
        o = bpy.data.objects[name]
        if o.type != "MESH":
            continue
        if "Leaf" in name:
            if len(o.data.vertices) >= 42:
                ic.fluff(o, frng)
            for p in o.data.polygons:
                p.use_smooth = True
        elif any(t in name for t in ("Pod", "Shr", "Marsh", "Apri", "Acorn", "Sack", "Mug", "Ham", "Fire", "Steam")) and len(o.data.vertices) > 30:
            for p in o.data.polygons:
                p.use_smooth = True
    return s
