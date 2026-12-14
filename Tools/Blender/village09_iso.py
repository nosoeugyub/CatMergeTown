# 마을 9 윙윙 꿀벌 마을 — 복구 오브젝트 10개 (12-14). 마을 8(village08_iso.py)과 같은 방식.
# 설정: 꽃과 꿀의 마을. 큰비가 지나가 진흙탕·물웅덩이가 생기고 꽃이 쓰러졌다 (1~8 마을 재해와 다르게: 홍수).
# 자리: 섬 서쪽, 세 번째 띠(마을 9~12)의 서쪽 끝. 마을 땅에 꽃밭 바닥을 깐다 (파손일 때도 바닥은 그대로, 진흙은 오브젝트가 들고 온다).
import math
import random
import zlib

import bpy
import village01_iso as vi
import village03_iso as v3
import village04_iso as v4
import village05_iso as v5
import village08_iso as v8
from mathutils import Vector

ic, C = vi.ic, vi.C
box, cyl, ball, cone = v3.box, v3.cyl, v3.ball, v3.cone
Ruin, Home = vi.Ruin, vi.Home
turned, names, tilt = v4.turned, v5.names, v5.tilt
front, strips, canopy, lantern = v8.front, v8.strips, v8.canopy, v8.lantern
flower, sunflower, hive, bee = v3.flower, v3.sunflower, v3.hive, v3.bee

for _k, _v in {"honey_lt": (1.0, 0.84, 0.40), "honey_dk": (0.86, 0.58, 0.18), "comb": (0.98, 0.76, 0.30), "lav": (0.70, 0.60, 0.88), "lav_dk": (0.54, 0.46, 0.74),
               "petal_pk": (1.0, 0.72, 0.80), "clover": (0.52, 0.72, 0.36), "meadow_g": (0.62, 0.80, 0.40), "meadow_dk": (0.54, 0.72, 0.36),
               "mud_w": (0.60, 0.48, 0.36), "mud_dk2": (0.46, 0.36, 0.28), "puddle": (0.62, 0.74, 0.78), "wet_wood": (0.50, 0.44, 0.40), "wet_wall": (0.72, 0.68, 0.62),
               "wax": (1.0, 0.94, 0.72), "queen_roof": (0.96, 0.70, 0.26), "queen_dk": (0.78, 0.52, 0.22), "stripe_k": (0.30, 0.24, 0.22),
               "sail_y": (1.0, 0.92, 0.66), "sail_p": (1.0, 0.82, 0.86)}.items():
    C.setdefault(_k, _v)

OBJECTS = ["meadow", "bridge", "stand", "bakery", "apiary", "teahouse", "cottage", "windmill", "garden", "chief"]
SPOT = {"chief": (-1.6, 6.8), "meadow": (5.2, 7.6), "windmill": (-6.6, 5.2), "apiary": (5.8, 2.0), "bridge": (-5.6, -0.6),
        "bakery": (3.0, -4.6), "teahouse": (-3.4, -4.8), "stand": (0.2, -8.8), "cottage": (6.4, -7.4), "garden": (-5.4, -9.4)}
SIZE = {"bakery": 1.4, "teahouse": 1.4, "chief": 1.6}
CLEAR = {"chief": 2.9, "meadow": 3.0, "windmill": 2.4, "apiary": 2.6, "bridge": 2.6, "bakery": 2.6, "teahouse": 2.6, "stand": 2.0, "cottage": 2.2, "garden": 2.6}
QUEST_Z = {"chief": 4.6, "meadow": 2.2, "windmill": 5.0, "apiary": 2.8, "bridge": 2.0, "bakery": 4.0, "teahouse": 4.0, "stand": 3.0, "cottage": 3.4, "garden": 2.8}
RESIDENT = {"N66": ("apiary", -2.4, -1.6), "N67": ("bakery", -1.6, -2.4), "N68": ("teahouse", 1.4, -2.4), "N69": ("chief", 1.0, -3.2), "N70": ("bridge", 2.4, 0.4),
            "N71": ("stand", -1.8, 0.4), "N72": ("meadow", -2.6, -1.8), "N73": ("cottage", -2.0, 0.6)}
PET = ("flower_pink", "flower_yellow", "flower_white", "lav", "petal_pk")


# ───────── 공통 부품 ─────────

def mud(r, x, y, rx, ry, seed=1, puddles=2):
    """진흙탕 + 고인 물웅덩이."""
    g = random.Random(seed)
    ph = g.uniform(0, 6)
    pts = [(x + math.cos(t) * rx * (1 + 0.12 * math.sin(3 * t + ph)), y + math.sin(t) * ry * (1 + 0.1 * math.cos(4 * t + ph))) for t in [math.tau * i / 26 for i in range(26)]]
    vi.poly(r.nm("Mud"), pts, 0.04, 0.03, "mud_w", outline=0.01)
    for k in range(puddles):
        px, py = x + g.uniform(-0.45, 0.45) * rx, y + g.uniform(-0.4, 0.4) * ry
        pr = g.uniform(0.25, 0.42) * min(rx, ry) * 1.6
        pts = [(px + math.cos(t) * pr * (1 + 0.1 * math.sin(3 * t + k)), py + math.sin(t) * pr * 0.7) for t in [math.tau * i / 20 for i in range(20)]]
        vi.poly(r.nm("Pud"), pts, 0.072, 0.01, "puddle", outline=0.006)
        box(r.nm("PudL"), (px - pr * 0.3, py, 0.08), (pr * 0.6, 0.04, 0.005), "awning_white", rot=(0, 0, 0.3), outline=0.0)
    for k in range(5):  # 진흙 덩이
        ball(r.nm("MudB"), (x + g.uniform(-0.8, 0.8) * rx, y + g.uniform(-0.7, 0.7) * ry, 0.05), g.uniform(0.08, 0.16), "mud_dk2", scale=(1.3, 1, 0.5), outline=0.006, sub=1)


def fallen_flowers(r, x, y, n, rx, ry, seed=2):
    """비에 쓰러진 꽃: 눕힌 줄기 + 떨어진 꽃잎."""
    g = random.Random(seed)
    for k in range(n):
        px, py = x + g.uniform(-1, 1) * rx, y + g.uniform(-1, 1) * ry
        t = g.uniform(0, math.tau)
        box(r.nm("Stem"), (px, py, 0.06), (0.32, 0.025, 0.025), "dry_stem", rot=(0, 0, t), outline=0.0)
        ball(r.nm("Petal"), (px + math.cos(t) * 0.17, py + math.sin(t) * 0.17, 0.07), 0.06, g.choice(("dead_leaf", "wet_wall", "petal_pk")), scale=(1.2, 1, 0.5), outline=0.004, sub=1)


def flower_bed(r, x, y, rx, ry, n, seed=3, z=0.04):
    g = random.Random(seed)
    for k in range(n):
        t = g.uniform(0, math.tau)
        q = math.sqrt(g.random())
        flower(r, x + math.cos(t) * rx * q, y + math.sin(t) * ry * q, z, PET[k % 5], g.uniform(1.0, 1.25), g.uniform(0.18, 0.3))


def honey_jar(r, x, y, z, s=1.0, lid="awning_white"):
    cyl(r.nm("Honey"), (x, y, z + 0.13 * s), 0.11 * s, 0.26 * s, "honey", verts=16, outline=0.009)
    cyl(r.nm("HoneyL"), (x, y, z + 0.28 * s), 0.12 * s, 0.05 * s, lid, verts=16, outline=0.006)
    ball(r.nm("HoneyC"), (x, y, z + 0.33 * s), 0.07 * s, "cloth_pink" if lid == "awning_white" else "awning_white", scale=(1.4, 1.4, 0.4), outline=0.004, sub=1)


def hexagon(r, x, y, z, rad, col, depth=0.06, rot_y=0.0):
    """앞을 보는 육각 판 (벌집 창)."""
    cyl(r.nm("Hex"), (x, y, z), rad, depth, col, verts=6, rot=(math.radians(90), 0, math.radians(30) + rot_y), outline=0.008)


def skep(r, x, y, s=1.0, col="straw"):
    for k in range(4):
        cyl(r.nm("Skep"), (x, y, (0.2 + k * 0.14) * s), (0.34 - 0.07 * k) * s, 0.15 * s, col, verts=18, outline=0.01)
    ball(r.nm("SkepTop"), (x, y, 0.74 * s), 0.12 * s, col, outline=0.01)
    ball(r.nm("SkepHole"), (x, y - 0.33 * s, 0.2 * s), 0.09 * s, "hollow", scale=(1, 0.4, 1), outline=0.0)


# ───────── 오브젝트 ─────────

def obj_meadow(loc, st, rng):
    """꽃 들판: 줄지은 꽃 이랑 다섯 줄, 허수아비 대신 꿀벌 모양 바람개비. 파손 = 진흙탕에 쓰러진 꽃."""
    x, y = loc
    r = Ruin("Mead%d" % st, loc, 1.0, rng)
    vi.poly(r.nm("Bed"), [(x + math.cos(t) * 2.7, y + math.sin(t) * 1.9) for t in [math.tau * i / 26 for i in range(26)]], 0.035, 0.03, "soil" if st else "mud_w", outline=0.012)
    if st:
        for row in range(5):
            yy = y - 1.3 + 0.65 * row
            col = PET[row]
            for k in range(9):
                xx = x - 2.0 + 0.5 * k + (0.2 if row % 2 else 0)
                if math.hypot((xx - x) / 2.6, (yy - y) / 1.8) > 0.95:
                    continue
                ball(r.nm("RowLf"), (xx, yy, 0.12), 0.15, "leaf" if k % 2 else "leaf_mid", scale=(1.2, 1, 0.7), outline=0.006, sub=1)
                ball(r.nm("Petal"), (xx, yy - 0.04, 0.26), 0.1, col, outline=0.005, sub=1)
        px, py = x + 1.8, y + 0.6  # 꿀벌 바람개비
        cyl(r.nm("WhP"), (px, py, 0.8), 0.04, 1.6, "wood_light", verts=8, outline=0.007)
        for k in range(4):
            t = math.radians(45 + 90 * k)
            box(r.nm("WhB"), (px + math.cos(t) * 0.2, py - 0.05, 1.6 + math.sin(t) * 0.2), (0.4, 0.03, 0.14), ("honey_lt", "stripe_k")[k % 2], rot=(0, -t, 0), outline=0.006)
        for dx, dy, z in ((-1.2, -0.6, 1.0), (0.3, 0.2, 1.2), (1.0, -0.8, 0.9), (-0.4, 0.8, 1.3)):
            bee(r, x + dx, y + dy, z)
        return
    mud(r, x, y, 2.4, 1.6, 4, 3)
    fallen_flowers(r, x, y, 18, 2.2, 1.4, 5)
    before = names()
    cyl(r.nm("WhP"), (x + 1.8, y + 0.6, 0.5), 0.04, 1.4, "wet_wood", verts=8, outline=0.007)
    tilt(before, Vector((x + 1.8, y + 0.6, 0.0)), (0.2, 1.1, 0))


def obj_bridge(loc, st, rng):
    """꽃잎 다리: 개울 위 둥근 나무 다리, 난간에 꽃 덩굴. 파손 = 불어난 개울에 판자가 떠내려갔다."""
    x, y = loc
    r = Ruin("Brg%d" % st, loc, 1.0, rng)
    pts = [(x + 0.55 * math.sin(t * 2.0) + w, y + t * 1.6) for w, t in [(-0.7, k / 8 - 0.5) for k in range(9)]]
    pts += [(x + 0.55 * math.sin(t * 2.0) + 0.7, y + t * 1.6) for t in [0.5 - k / 8 for k in range(9)]]
    if not st:
        pts = [(px * 1.0 + (0.3 if px > x else -0.3), py) for px, py in pts]
    vi.poly(r.nm("Creek"), [(px, py * 1.0) for px, py in pts], 0.03, 0.02, "water" if st else "murky", outline=0.01)
    for sg in (-1, 1):  # 개울 둑 돌
        for k in range(5):
            ball(r.nm("BankS"), (x + sg * (0.95 + (0.3 if not st else 0)) + 0.1 * math.sin(k), y - 1.6 + 0.8 * k, 0.06), 0.16, "stone", scale=(1.3, 1, 0.6), outline=0.008, sub=1)
    N = 11
    for k in range(N):
        if not st and k in (3, 4, 5, 6, 7):
            continue
        t = (k - (N - 1) / 2) * 0.3
        z = 0.2 + 0.36 * math.cos(t / 1.5 * math.pi / 2)
        ti = 0.34 * math.sin(t / 1.5 * math.pi / 2)
        box(r.nm("Plank"), (x + t, y, z if st else z * 0.8), (0.28, 1.4, 0.08), ("wood_light" if k % 2 else "wood") if st else "wet_wood",
            rot=(0 if st else rng.uniform(-0.15, 0.15), ti, 0 if st else rng.uniform(-0.15, 0.15)), outline=0.01)
    if st:
        for sg in (-1, 1):
            prev = None
            for k, t in enumerate((-1.6, -0.8, 0.0, 0.8, 1.6)):
                z = 0.2 + 0.36 * math.cos(t / 1.6 * math.pi / 2)
                p = Vector((x + t, y + sg * 0.72, z))
                box(r.nm("Post"), tuple(p + Vector((0, 0, 0.28))), (0.1, 0.1, 0.6), "fence", outline=0.009)
                top = p + Vector((0, 0, 0.56))
                if prev is not None:
                    v = top - prev
                    o = box(r.nm("Rail"), tuple((top + prev) / 2), (v.length, 0.07, 0.07), "fence", outline=0.007)
                    o.rotation_euler = v.to_track_quat("X", "Z").to_euler()
                    for j in range(3):
                        q = prev + v * ((j + 0.5) / 3)
                        ball(r.nm("Vine"), tuple(q + Vector((0, -0.05 * sg, 0.02))), 0.07, "leaf", outline=0.004, sub=1)
                        ball(r.nm("Petal"), tuple(q + Vector((0.05, -0.08 * sg, 0.08))), 0.055, PET[(k + j) % 5], outline=0.003, sub=1)
                prev = top
        for k in range(8):  # 개울에 뜬 꽃잎
            ball(r.nm("FloatP"), (x + rng.uniform(-0.6, 0.6), y + rng.uniform(-1.6, 1.6), 0.06), 0.05, PET[k % 5], scale=(1.3, 1, 0.3), outline=0.003, sub=1)
        return
    for k in range(4):  # 떠내려간 판자
        box(r.nm("PlankFall"), (x + rng.uniform(-0.5, 0.5), y + rng.uniform(-1.8, -0.6), 0.06), (0.26, 1.1, 0.07), "wet_wood", rot=(rng.uniform(-0.2, 0.2), 0.1, rng.uniform(0, 3)), outline=0.01)
    mud(r, x - 1.9, y + 0.2, 0.8, 1.0, 6, 1)
    mud(r, x + 1.9, y - 0.2, 0.8, 1.0, 7, 1)


def obj_stand(loc, st, rng):
    """꿀 가판: 노랑·크림 줄무늬 천막, 층층이 꿀단지, 지붕 위 큰 꿀단지와 꿀벌 간판."""
    x, y = loc
    r = Ruin("Hon%d" % st, loc, 1.0, rng)
    if st:
        box(r.nm("Cnt"), (x, y, 0.5), (2.2, 0.9, 0.8), "honey_dk", outline=0.016)
        box(r.nm("CntT"), (x, y - 0.04, 0.95), (2.4, 1.08, 0.1), "wood_light", outline=0.012)
        for k in range(5):
            hexagon(r, x - 0.8 + 0.4 * k, y - 0.46, 0.5, 0.14, "comb")
        for sx in (-1, 1):
            for sy in (-0.42, 0.42):
                cyl(r.nm("SP"), (x + sx * 1.05, y + sy, 1.5), 0.055, 1.2, "wood_light", verts=10, outline=0.009)
        for k in range(7):
            cxx = x - 1.17 + 0.39 * k
            col = "honey_lt" if k % 2 == 0 else "awning_white"
            box(r.nm("Aw"), (cxx, y, 2.2), (0.395, 1.42, 0.07), col, rot=(0.34, 0, 0), outline=0.011)
            ball(r.nm("AwF"), (cxx, y - 0.68, 1.93), 0.195, col, scale=(1, 0.3, 0.9), outline=0.009, sub=2)
        honey_jar(r, x, y + 0.15, 2.4, 2.6)  # 지붕 위 큰 꿀단지
        bee(r, x + 0.55, y + 0.05, 3.25)
        for j, z in enumerate((1.0, 1.32)):
            for k in range(5 - j):
                honey_jar(r, x - 0.7 + 0.32 * k + 0.16 * j, y - 0.25 + 0.15 * j, z, 0.85, ("awning_white", "cloth_pink")[(k + j) % 2])
        for dx in (-1.5, 1.55):
            box(r.nm("Crate"), (x + dx, y - 0.4, 0.2), (0.5, 0.4, 0.4), "wood_light", outline=0.01)
            honey_jar(r, x + dx, y - 0.4, 0.4, 0.8)
        return
    before = names()
    box(r.nm("Cnt"), (x, y, 0.42), (2.1, 0.86, 0.74), "wet_wood", outline=0.016)
    box(r.nm("CntT"), (x + 0.1, y - 0.04, 0.84), (1.9, 1.0, 0.09), "wet_wood", outline=0.012)
    for sx, h in ((-1, 1.1), (1, 0.6)):
        cyl(r.nm("SP"), (x + sx * 1.0, y + 0.4, 0.8 + h / 2), 0.055, h, "wet_wood", verts=10, outline=0.009)
    tilt(before, Vector((x, y, 0.2)), (0.05, 0.14, 0.06))
    for k in range(5):
        box(r.nm("Aw"), (x - 0.74 + 0.37 * k, y + 0.2, 1.62 - 0.2 * k), (0.385, 1.2, 0.06), "mud_w" if k % 2 == 0 else "wet_wall", rot=(0.36, 0.48, 0.06), outline=0.011)
    for k in range(3):
        p0 = names()
        honey_jar(r, x - 0.8 + 0.7 * k, y - 1.0, 0.0, 0.9, "wet_wall")
        tilt(p0, Vector((x - 0.8 + 0.7 * k, y - 1.0, 0.1)), (1.4, 0, 0.8 * k))
    mud(r, x, y - 0.6, 1.9, 0.9, 8, 2)


def obj_apiary(loc, st, rng):
    """양봉장: 알록달록 상자 벌통 넷과 짚 벌집, 꿀 짜는 통, 둘레에 꽃. 파손 = 비바람에 벌통이 쓰러지고 진흙에 빠졌다."""
    x, y = loc
    r = Ruin("Api%d" % st, loc, 1.0, rng)
    if st:
        vi.poly(r.nm("ApiBed"), [(x + math.cos(t) * 2.2, y + math.sin(t) * 1.6) for t in [math.tau * i / 26 for i in range(26)]], 0.05, 0.04, "soil", outline=0.012)
        for k, (dx, dy, cols) in enumerate(((-1.25, 0.3, ("hive_white", "hive_blue")), (-0.4, 0.6, ("honey_lt", "hive_white")), (0.45, 0.6, ("petal_pk", "hive_white")), (1.3, 0.3, ("hive_blue", "honey_lt")))):
            hive(r, x + dx, y + dy, 0.0, cols)
        skep(r, x - 0.5, y - 0.75, 1.0)
        skep(r, x + 0.3, y - 0.8, 0.85, "honey_lt")
        cx, cy = x + 1.2, y - 0.7  # 꿀 짜는 통
        cyl(r.nm("Ext"), (cx, cy, 0.36), 0.3, 0.7, "tin", verts=20, outline=0.012)
        cyl(r.nm("ExtL"), (cx, cy, 0.73), 0.32, 0.05, "iron", verts=20, outline=0.008)
        box(r.nm("ExtH"), (cx, cy, 0.86), (0.05, 0.05, 0.24), "iron", outline=0.005)
        cyl(r.nm("ExtS"), (cx, cy - 0.3, 0.2), 0.04, 0.12, "honey_dk", verts=8, rot=(math.radians(90), 0, 0), outline=0.004)
        honey_jar(r, cx, cy - 0.5, 0.0, 0.8)
        flower_bed(r, x, y, 2.0, 1.45, 30, 11)
        for dx, dy, z in ((-0.9, -0.4, 1.4), (0.2, -0.3, 1.25), (1.0, 0.0, 1.5), (-1.6, 0.5, 1.3), (0.7, 1.0, 1.4)):
            bee(r, x + dx, y + dy, z)
        return
    mud(r, x, y, 2.1, 1.5, 9, 2)
    hive(r, x - 1.0, y + 0.2, 0.3, ("wet_wall",), tip=1.3)
    hive(r, x + 0.8, y + 0.4, -0.5, ("wet_wall",), tip=-0.9)
    hive(r, x - 0.1, y + 0.7, 0.2, ("wet_wood",), tip=0.7)
    for k in range(4):
        box(r.nm("Frame"), (x - 0.3 + k * 0.3, y - 0.7 + 0.12 * (k % 2), 0.1), (0.42, 0.3, 0.05), "wet_wood", rot=(0.1, 0.1, 0.5 * k), outline=0.01)
    p0 = names()
    skep(r, x + 1.4, y - 0.6, 0.9, "wet_wood")
    tilt(p0, Vector((x + 1.4, y - 0.6, 0.1)), (1.3, 0.4, 0))
    fallen_flowers(r, x, y, 12, 1.9, 1.3, 12)


def obj_cottage(loc, st, rng):
    """꽃잎 오두막: 둥근 꽃잎 지붕을 얹은 작은 둥근 집, 클로버 문, 둘레 꽃 울타리."""
    x, y = loc
    r = Ruin("Cot%d" % st, loc, 1.0, rng)
    box(r.nm("Base"), (x, y, 0.06), (2.4, 2.0, 0.12), "stone" if st else "boulder", outline=0.012)
    if st:
        cyl(r.nm("Wall"), (x, y + 0.2, 0.62), 0.92, 1.1, "wall_cream", verts=24, outline=0.016)
        for k in range(8):  # 꽃잎 지붕
            t = math.tau * k / 8
            ball(r.nm("RoofP"), (x + math.cos(t) * 0.62, y + 0.2 + math.sin(t) * 0.62, 1.32), 0.5, ("petal_pk", "flower_pink")[k % 2], scale=(1.15, 1.15, 0.5), outline=0.014, sub=3)
        ball(r.nm("RoofC"), (x, y + 0.2, 1.62), 0.5, "flower_yellow", scale=(1, 1, 0.7), outline=0.014, sub=3)
        cyl(r.nm("Chim"), (x + 0.45, y + 0.45, 1.85), 0.12, 0.5, "brick", verts=12, outline=0.01)
        box(r.nm("Door"), (x - 0.1, y - 0.72, 0.5), (0.42, 0.06, 0.76), "clover", outline=0.01)
        ball(r.nm("DoorT"), (x - 0.1, y - 0.74, 0.88), 0.21, "clover", scale=(1, 0.3, 0.7), outline=0.008, sub=2)
        for sg in (-1, 1):
            cyl(r.nm("Win"), (x + 0.5 * sg + 0.1, y - 0.68 + 0.08 * (sg + 1), 0.72), 0.14, 0.05, "warm_in", verts=14, rot=(math.radians(90), 0, 0.5 * sg), outline=0.008)
        for k in range(14):  # 꽃 울타리
            t = math.radians(200 + 140 * k / 13)
            px, py = x + math.cos(t) * 1.3, y + 0.1 + math.sin(t) * 1.0
            box(r.nm("Pick"), (px, py, 0.24), (0.08, 0.06, 0.42), "fence", outline=0.006)
            flower(r, px + 0.05, py - 0.06, 0.06, PET[k % 5], 1.0, 0.22)
        return
    cyl(r.nm("Wall"), (x, y + 0.2, 0.42), 0.92, 0.7, "wet_wall", verts=24, outline=0.016)
    cyl(r.nm("WallI"), (x, y + 0.2, 0.78), 0.84, 0.02, "hollow", verts=24, outline=0.0)
    for k in range(3):
        t = 1.2 + 1.6 * k
        ball(r.nm("RoofP"), (x + math.cos(t) * 1.4, y + math.sin(t) * 1.0 - 0.3, 0.12), 0.45, "dead_leaf", scale=(1.1, 1.1, 0.35), outline=0.012, sub=3)
    mud(r, x - 0.4, y - 0.8, 1.2, 0.6, 13, 1)
    fallen_flowers(r, x, y - 0.3, 8, 1.2, 0.7, 14)


def obj_windmill(loc, st, rng):
    """꽃바람 풍차: 흰 탑에 꿀빛 지붕, 노랑·분홍 천 날개. 파손 = 날개가 부러져 진흙에 박혔다."""
    x, y = loc
    r = Ruin("Mill%d" % st, loc, 1.0, rng)
    cyl(r.nm("Base"), (x, y, 0.1), 1.05, 0.2, "stone" if st else "boulder", verts=20, outline=0.013)
    cone(r.nm("Tower"), (x, y, 1.5), 0.8, 0.55, 2.8, "wall_cream" if st else "wet_wall", verts=16, outline=0.018)
    if st:
        cone(r.nm("Cap"), (x, y, 3.25), 0.7, 0.05, 0.9, "queen_roof", verts=16, outline=0.016)
        box(r.nm("Door"), (x, y - 0.78, 0.5), (0.4, 0.06, 0.7), "wood", outline=0.01)
        cyl(r.nm("Win"), (x, y - 0.62, 1.9), 0.13, 0.05, "warm_in", verts=14, rot=(math.radians(90), 0, 0), outline=0.008)
        hx, hy, hz = x, y - 0.75, 2.75
        cyl(r.nm("Hub"), (hx, hy, hz), 0.14, 0.24, "wood_dark", verts=12, rot=(math.radians(90), 0, 0), outline=0.009)
        for k in range(4):
            t = math.radians(20 + 90 * k)
            box(r.nm("Arm"), (hx + math.cos(t) * 0.9, hy - 0.08, hz + math.sin(t) * 0.9), (1.8, 0.05, 0.07), "wood_light", rot=(0, -t, 0), outline=0.006)
            n = (-math.sin(t), math.cos(t))
            box(r.nm("Sail"), (hx + math.cos(t) * 1.05 + n[0] * 0.18, hy - 0.1, hz + math.sin(t) * 1.05 + n[1] * 0.18), (1.25, 0.03, 0.36), ("sail_y", "sail_p")[k % 2], rot=(0, -t, 0), outline=0.008)
        for k in range(10):
            t = math.tau * k / 10
            flower(r, x + math.cos(t) * 1.15, y + math.sin(t) * 0.95, 0.04, PET[k % 5], 1.1, 0.22)
        return
    cyl(r.nm("TopI"), (x, y, 2.9), 0.52, 0.04, "hollow", verts=16, outline=0.0)
    before = names()
    cone(r.nm("Cap"), (x + 1.2, y - 0.9, 0.3), 0.7, 0.05, 0.9, "queen_dk", verts=16, outline=0.016)
    tilt(before, Vector((x + 1.2, y - 0.9, 0.0)), (0.6, 1.0, 0))
    for k, (dx, dy, t) in enumerate(((-1.3, -0.8, 0.4), (-0.6, -1.3, 1.4), (0.8, 0.9, 2.2))):
        box(r.nm("Arm"), (x + dx, y + dy, 0.1), (1.6, 0.06, 0.07), "wet_wood", rot=(0.1, 0.25, t), outline=0.006)
        box(r.nm("Sail"), (x + dx + 0.1, y + dy - 0.1, 0.12), (1.1, 0.34, 0.03), "wet_wall", rot=(0.1, 0.2, t), outline=0.008)
    mud(r, x, y - 0.9, 1.4, 0.6, 15, 1)


def obj_garden(loc, st, rng):
    """해바라기 정원: 해바라기 무리와 둥근 돌 테 화단, 물뿌리개와 나무 의자. 파손 = 고개 숙이고 쓰러진 해바라기, 물웅덩이."""
    x, y = loc
    r = Ruin("Sun%d" % st, loc, 1.0, rng)
    for k in range(18):  # 돌 테
        t = math.tau * k / 18
        ball(r.nm("Rim"), (x + math.cos(t) * 1.9, y + math.sin(t) * 1.35, 0.08), 0.17, "stone" if st else "boulder", scale=(1.3, 1, 0.65), outline=0.008, sub=1)
    vi.poly(r.nm("Bed"), [(x + math.cos(t) * 1.8, y + math.sin(t) * 1.25) for t in [math.tau * i / 24 for i in range(24)]], 0.04, 0.03, "soil" if st else "mud_w", outline=0.01)
    if st:
        for k, (dx, dy, h) in enumerate(((-1.0, 0.4, 1.5), (-0.4, 0.7, 1.75), (0.3, 0.6, 1.6), (0.95, 0.3, 1.4), (-0.7, -0.2, 1.2), (0.0, 0.0, 1.35), (0.65, -0.3, 1.15), (-0.2, -0.65, 0.95), (0.6, -0.8, 0.9))):
            sunflower(r, x + dx, y + dy, 0.04, h, 1.2)
        px, py = x - 1.4, y - 1.2  # 물뿌리개
        cyl(r.nm("Can"), (px, py, 0.18), 0.15, 0.3, "hive_blue", verts=14, outline=0.008)
        cyl(r.nm("CanS"), (px + 0.2, py, 0.28), 0.03, 0.34, "hive_blue", verts=8, rot=(0, -0.9, 0), outline=0.005)
        box(r.nm("Bench"), (x + 1.4, y - 1.3, 0.34), (0.9, 0.34, 0.07), "wood_light", outline=0.009)
        for sg in (-1, 1):
            box(r.nm("BenchL"), (x + 1.4 + sg * 0.36, y - 1.3, 0.16), (0.07, 0.3, 0.32), "wood", outline=0.006)
        for dx, dy, z in ((-0.6, -0.5, 1.6), (0.7, 0.2, 1.8)):
            bee(r, x + dx, y + dy, z)
        return
    for k, (dx, dy, h, t) in enumerate(((-0.8, 0.3, 1.3, 0.9), (0.1, 0.5, 1.4, -1.0), (0.8, 0.0, 1.2, 0.6), (-0.3, -0.4, 1.0, 1.3))):
        before = names()
        sunflower(r, x + dx, y + dy, 0.04, h, 1.0)
        tilt(before, Vector((x + dx, y + dy, 0.04)), (0.0, t, 0.0))
    mud(r, x + 0.2, y - 0.5, 1.2, 0.6, 16, 2)


# ───────── 집 3채 ─────────

def obj_bakery(loc, st, rng):
    """꿀 과자점: 크림 벽에 꿀빛 지붕, 지붕 위 꿀이 흐르는 큰 쿠키, 창가에 쿠키 탑."""
    s = SIZE["bakery"]
    if st:
        h = Home("BakeNew9", loc, s, "wall_butter", "honey_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("brick")
        p = q(-0.2, -0.38, h.top + 0.55)
        cyl(r.nm("Cookie"), p, 0.45 * s, 0.14 * s, "bread", verts=24, rot=(math.radians(70), 0, 0.15), outline=0.016)
        for k in range(5):
            t = 1.2 * k
            ball(r.nm("Chip"), (p[0] + math.cos(t) * 0.22 * s, p[1] - 0.1 * s, p[2] + math.sin(t) * 0.22 * s), 0.05 * s, "choco", outline=0.0, sub=1)
        for k in range(4):  # 위에서 흘러내리는 꿀
            cyl(r.nm("Drip"), (p[0] - 0.24 * s + 0.16 * s * k, p[1] - 0.1 * s, p[2] + 0.3 * s - 0.08 * (k % 2)), 0.05 * s, 0.22 * s, "honey", verts=8, outline=0.004)
        ball(r.nm("HoneyTop"), (p[0], p[1] - 0.06 * s, p[2] + 0.42 * s), 0.3 * s, "honey", scale=(1.3, 0.6, 0.35), outline=0.008, sub=2)
        for k in range(5):
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "honey_lt" if k % 2 == 0 else "awning_white", rot=(math.radians(-25), 0, 0), outline=0.01)
        p = q(0.95, -0.3, 0)
        box(r.nm("Tbl"), (p[0], p[1], 0.36), (0.66, 0.66, 0.7), "wood", outline=0.012)
        for k in range(4):
            cyl(r.nm("CkT"), (p[0], p[1], 0.76 + 0.08 * k), 0.24 - 0.04 * k, 0.07, ("bread", "honey_lt")[k % 2], verts=18, outline=0.008)
        honey_jar(r, p[0] + 0.2, p[1] - 0.35, 0.72, 0.7)
        h.pots(("flower_yellow", "flower_white", "flower_yellow"))
        return
    r = Ruin("BakeOld9", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.9), (-0.2, 1.0), (0.1, 0.66), (0.5, 0.94)], color="wet_wall")
    r.wall("left", [(-0.5, 0.3), (0.0, 0.6), (0.5, 0.9)], color="wet_wall")
    r.wall("right", [(-0.5, 0.4), (0.0, 0.5), (0.5, 0.94)], color="wet_wall")
    r.wall("front", [(0.16, 0.4), (0.5, 0.5)], color="wet_wall")
    r.hole_back(0.0, 0.5)
    r.b("RoofSlab", -0.1, 0.24, 0.98, (0.9, 0.6, 0.07), "queen_dk", rot=(0.46, -0.2, 0.05), outline=0.018)
    r.b("RoofSlab", 0.84, -0.2, 0.12, (0.6, 0.5, 0.06), "queen_dk", rot=(0.14, 0.5, 0.2), outline=0.016)
    r.beam((-0.46, 0.3, 0.8), (0.3, -0.4, 0.14), thick=0.08, color="wet_wood")
    r.rubble(6, 4, 4)
    p = r.q(0.1, -0.9, 0)
    mud(r, p[0], p[1], 1.3, 0.6, 21, 2)


def obj_teahouse(loc, st, rng):
    """꿀차 찻집: 연보라 벽에 보라 지붕, 지붕 위 김 나는 꿀 찻주전자, 바깥 찻상."""
    s = SIZE["teahouse"]
    if st:
        h = Home("TeaNew9", loc, s, "wall_blush", "plum_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        p = q(-0.2, -0.38, h.top + 0.42)
        ball(r.nm("Pot"), (p[0], p[1], p[2] + 0.3), 0.42, "lav", scale=(1.15, 1.15, 0.9), outline=0.016, sub=3)
        cyl(r.nm("PotL"), (p[0], p[1], p[2] + 0.66), 0.2, 0.08, "lav_dk", verts=18, outline=0.01)
        ball(r.nm("PotK"), (p[0], p[1], p[2] + 0.75), 0.07, "honey", outline=0.006, sub=2)
        cyl(r.nm("PotS"), (p[0] + 0.5, p[1], p[2] + 0.42), 0.06, 0.4, "lav", verts=10, rot=(0, -0.8, 0), outline=0.008)
        cyl(r.nm("PotH"), (p[0] - 0.45, p[1], p[2] + 0.36), 0.15, 0.06, "lav_dk", verts=14, rot=(math.radians(90), 0, 0), outline=0.008)
        for k, (dx, dz, rr) in enumerate(((0.66, 0.68, 0.09), (0.74, 0.84, 0.12), (0.7, 1.02, 0.09))):
            ball(r.nm("Steam"), (p[0] + dx, p[1], p[2] + dz), rr, "smoke", scale=(1.1, 1, 0.85), outline=0.007)
        for k in range(5):
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "lav" if k % 2 == 0 else "awning_white", rot=(math.radians(-25), 0, 0), outline=0.01)
        p = q(0.98, -0.3, 0)  # 낮은 찻상과 방석
        box(r.nm("Tbl"), (p[0], p[1], 0.22), (0.8, 0.7, 0.07), "wood_dark", outline=0.01)
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(r.nm("TblL"), (p[0] + sx * 0.32, p[1] + sy * 0.27, 0.1), (0.06, 0.06, 0.2), "wood_dark", outline=0.004)
        for k in range(3):
            t = 0.5 + 2.1 * k
            cyl(r.nm("Cush"), (p[0] + math.cos(t) * 0.68, p[1] + math.sin(t) * 0.6, 0.06), 0.2, 0.1, ("lav", "honey_lt", "petal_pk")[k], verts=14, outline=0.008)
        for dx in (-0.16, 0.16):
            cyl(r.nm("Cup"), (p[0] + dx, p[1] - 0.1, 0.3), 0.07, 0.09, "awning_white", verts=12, outline=0.006)
            cyl(r.nm("CupT"), (p[0] + dx, p[1] - 0.1, 0.345), 0.06, 0.01, "honey", verts=12, outline=0.0)
        h.pots(("lav", "flower_white", "lav"))
        return
    r = Ruin("TeaOld9", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.7), (-0.1, 0.96), (0.2, 0.8), (0.5, 1.0)], color="wet_wall")
    r.wall("left", [(-0.5, 0.5), (0.1, 0.4), (0.5, 0.7)], color="wet_wall")
    r.wall("right", [(-0.5, 0.3), (0.0, 0.6), (0.5, 1.0)], color="wet_wall")
    r.wall("front", [(0.2, 0.5), (0.5, 0.36)], color="wet_wall")
    r.hole_back(0.2, 0.5)
    r.b("RoofSlab", -0.3, 0.2, 0.86, (0.9, 0.62, 0.07), "plum_dk", rot=(0.42, 0.3, 0.08), outline=0.018)
    r.b("RoofSlab", -0.3, -0.84, 0.04, (0.66, 0.44, 0.06), "plum_dk", rot=(0.18, -0.1, 0.4), outline=0.016)
    p = r.q(0.56, -0.92, 0)
    before = names()
    ball(r.nm("Pot"), (p[0], p[1], 0.36), 0.38, "wet_wall", scale=(1.15, 1.15, 0.9), outline=0.016, sub=3)
    tilt(before, Vector((p[0], p[1], 0.1)), (1.2, 0.3, 0.4))
    r.post(-0.46, -0.46, 0.8, 0.14)
    r.rubble(6, 4, 4)
    p = r.q(-0.3, -0.95, 0)
    mud(r, p[0], p[1], 1.2, 0.55, 22, 2)


def obj_chief(loc, st, rng):
    """여왕벌 저택: 꿀빛 지붕에 육각 벌집 창, 지붕 위 왕관 망루, 양옆 꿀단지 기둥 (마을에서 가장 크다)."""
    s = SIZE["chief"]
    if st:
        h = Home("ChiefNew9", loc, s, "wall_butter", "queen_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("stone")
        for k, (lx, z) in enumerate(((-0.34, 0.62), (-0.18, 0.72), (-0.26, 0.48))):  # 벌집 창
            p = q(lx, -0.52, z)
            hexagon(r, p[0], p[1], p[2], 0.09 * s, "honey_dk", 0.05)
            hexagon(r, p[0], p[1] - 0.02, p[2], 0.07 * s, "warm_in", 0.04)
        tx, ty = 0.04, -0.14
        p = q(tx, ty, h.top + 0.48)
        cyl(r.nm("TwB"), p, 0.34 * s, 0.56 * s, "wall_butter", verts=6, outline=0.015)
        for k in range(6):  # 왕관 뾰족
            t = math.tau * k / 6
            cone(r.nm("Crown"), (p[0] + math.cos(t) * 0.3 * s, p[1] + math.sin(t) * 0.3 * s, p[2] + 0.42 * s), 0.08 * s, 0.0, 0.26 * s, "gold_trim", verts=6, outline=0.008)
            ball(r.nm("CrownG"), (p[0] + math.cos(t) * 0.3 * s, p[1] + math.sin(t) * 0.3 * s, p[2] + 0.56 * s), 0.035 * s, ("petal_pk", "hive_blue")[k % 2], outline=0.0, sub=1)
        cyl(r.nm("CrownB"), (p[0], p[1], p[2] + 0.3 * s), 0.36 * s, 0.08 * s, "gold_trim", verts=24, outline=0.01)
        hexagon(r, p[0], p[1] - 0.32 * s, p[2], 0.12 * s, "warm_in", 0.05)
        for sg in (-1, 1):  # 꿀단지 기둥
            p = q(0.25 + sg * 0.5, -0.72, 0)
            cyl(r.nm("Col"), (p[0], p[1], 0.35), 0.1, 0.7, "wall_cream", verts=12, outline=0.009)
            honey_jar(r, p[0], p[1], 0.7, 1.0)
        for k in range(2):
            b("Stair", -0.09, -0.68 - k * 0.12, -0.03 - k * 0.05, (0.84 + k * 0.14, 0.16, 0.09), "stone", outline=0.01)
        h.bunting(("honey_lt", "petal_pk", "lav", "awning_white"))
        for dx, dy, z in ((-0.6, -1.2, 2.2), (0.9, -1.0, 2.6), (1.4, -0.5, 1.9)):
            bee(r, loc[0] + dx, loc[1] + dy, z)
        return
    r = Ruin("ChiefOld9", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.8), (-0.24, 1.1), (0.0, 0.9), (0.24, 1.12), (0.5, 0.9)], color="wet_wall")
    r.wall("left", [(-0.5, 0.5), (-0.1, 0.7), (0.5, 0.94)], color="wet_wall")
    r.wall("right", [(-0.5, 0.4), (0.1, 0.72), (0.5, 1.0)], color="wet_wall")
    r.wall("front", [(0.16, 0.6), (0.34, 0.4), (0.5, 0.52)], color="wet_wall")
    r.hole_back(0.06, 0.56)
    r.b("RoofSlab", -0.2, 0.2, 1.06, (0.9, 0.62, 0.07), "queen_dk", rot=(0.46, -0.14, 0.05), outline=0.018)
    r.b("RoofSlab", 0.84, -0.1, 0.14, (0.64, 0.54, 0.06), "queen_dk", rot=(0.14, 0.52, 0.2), outline=0.016)
    p = r.q(0.34, -0.98, 0)
    for k in range(4):  # 떨어진 왕관 조각
        cone(r.nm("Crown"), (p[0] + 0.2 * k, p[1] - 0.1 * (k % 2), 0.1), 0.1, 0.0, 0.3, "queen_dk", verts=6, rot=(1.4, 0, 0.8 * k), outline=0.008)
    r.beam((-0.46, 0.3, 0.86), (0.34, -0.4, 0.14), thick=0.09, color="wet_wood")
    r.post(0.46, -0.46, 0.8, 0.14)
    r.rubble(8, 5, 5)
    p = r.q(0.0, -1.0, 0)
    mud(r, p[0], p[1], 1.5, 0.6, 23, 2)


OBJ_FUNCS = {"meadow": turned(obj_meadow), "bridge": turned(obj_bridge), "stand": turned(obj_stand), "apiary": turned(obj_apiary), "cottage": turned(obj_cottage),
             "windmill": turned(obj_windmill), "garden": turned(obj_garden), "bakery": obj_bakery, "teahouse": obj_teahouse, "chief": obj_chief}


# ───────── 마을 자리 갈아 끼우기 ─────────

def plan(iso, center):
    s = v3.Site()
    s.c = center
    s.at = {k: (center[0] + a, center[1] + b) for k, (a, b) in SPOT.items()}
    return s


def quest_point(s, key, P2V):
    return P2V(*s.at[key], QUEST_Z[key])


def resident_points(s, P2V):
    return {rid: P2V(s.at[k][0] + da, s.at[k][1] + db) for rid, (k, da, db) in RESIDENT.items()}


def camera_points(s, P2V):
    a, b = s.c
    return [P2V(a + da, b + db, z) for da in (-9.4, 9.2) for db, z in ((-12.4, 0.0), (11.0, 3.8))]


def flower_proto():
    r = Ruin("PFlower", (0, 0), 1.0, random.Random(7))
    for k in range(5):
        t = math.tau * k / 5
        flower(r, math.cos(t) * 0.2, math.sin(t) * 0.16, 0.0, PET[k], 1.1, 0.2 + 0.05 * (k % 2))
    ball("PFlowerLeaf", (0, 0, 0.06), 0.2, "leaf", scale=(1.3, 1.1, 0.5), outline=0.008)


def hive_proto():
    r = Ruin("PHive", (0, 0), 1.0, random.Random(8))
    skep(r, 0, 0, 0.8)


def rebuild(iso, center):
    """섬에서 마을 9 자리만 새로 짓는다 (v8.rebuild 와 같은 흐름)."""
    P2W, W2P, inst = iso.P2W, iso.W2P, iso.inst
    before = names()
    rng = random.Random(909)
    s = plan(iso, center)
    ca, cb = center

    def north(a):
        return min(iso.RIVERS[2], key=lambda q: abs(q[0] - a))[1]

    def south(a):
        return min(iso.RIVERS[1], key=lambda q: abs(q[0] - a))[1]

    def mine(a, b):
        return a - ca < 10.4 and iso.inside_island(a, b, 1.5) and south(a) + 1.2 < b < north(a) - 1.2

    bpy.context.view_layer.update()
    fields = []
    for o in list(bpy.data.objects):
        if o.type == "MESH" and "Field" in o.name[:9]:
            pts = [W2P(*(o.matrix_world @ Vector(v)).xy) for v in o.bound_box]
            x0, x1, y0, y1 = min(p[0] for p in pts), max(p[0] for p in pts), min(p[1] for p in pts), max(p[1] for p in pts)
            if mine((x0 + x1) / 2, (y0 + y1) / 2):
                fields.append((x0, x1, y0, y1))
                if not o.name.startswith("V09"):
                    bpy.data.objects.remove(o)
    for o in list(bpy.data.objects):
        if o.name.startswith("V09") and not o.name.startswith(("V09Plaza", "V09Stone")):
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
        tall = "tree" in kind or "pine" in kind
        for k, (x, y) in s.at.items():
            rr = CLEAR[k] + pad
            if math.hypot(a - x, (b - y) * 0.8) < rr + (0.5 if tall else 0.0):
                return True
            if tall and abs(a - x) < rr + 0.6 and 0 < y - b < rr + 3.4:
                return True
        return False

    walks = []
    for key in ("chief", "teahouse", "bakery"):
        x, y = P2W(*s.at[key])
        door = W2P(x - 0.12 * SIZE[key], y - 1.15 * SIZE[key])
        edge = {"chief": (ca - 0.6, cb + 2.3), "teahouse": (ca - 1.2, cb - 2.0), "bakery": (ca + 1.2, cb - 2.2)}[key]
        mid = ((door[0] + edge[0]) / 2 + 0.3, (door[1] + edge[1]) / 2)
        walks.append((key, [door, mid, edge], 0.85))
    for key, pts in {"meadow": [(-0.6, -2.0), (-2.2, -3.6), (-3.6, -5.2)], "windmill": [(1.0, -1.4), (2.6, -2.6), (4.2, -3.6)], "apiary": [(-1.0, -1.4), (-2.6, -1.8), (-4.0, -2.0)],
                     "bridge": [(2.0, 0.0), (3.2, 0.3), (4.6, 0.6)], "stand": [(0.0, 1.2), (0.0, 3.0), (-0.2, 4.6)], "cottage": [(-1.2, 0.9), (-2.8, 2.0), (-4.6, 2.8)], "garden": [(1.4, 1.0), (2.6, 2.2), (3.6, 3.6)]}.items():
        x, y = s.at[key]
        walks.append((key, [(x + a, y + b) for a, b in pts], 0.8))

    def on_walk(a, b, d):
        return any(iso.dist_to_polyline((a, b), p) < d for _, p, _ in walks)

    def floor_r(t):
        c_, s_ = math.cos(t), math.sin(t)
        r_ = 1.0 / ((abs(c_ / 9.6) ** 3 + abs(s_ / 11.6) ** 3) ** (1 / 3))
        r_ *= 1 + 0.045 * math.sin(5 * t + 1.0) + 0.035 * math.sin(9 * t + 2.0)
        while r_ > 2:
            a, b = ca + c_ * r_, cb - 0.6 + s_ * r_
            if south(a) + 2.0 < b < north(a) - 2.0 and a - ca < 10.0 and iso.inside_island(a, b, 2.4):
                break
            r_ -= 0.12
        return r_
    ring = [(math.tau * i / 150, floor_r(math.tau * i / 150)) for i in range(150)]
    iso.use_collection("BG")
    for name, grow, z, col in (("W9FloorRim", 0.16, 0.016, "meadow_dk"), ("W9FloorTop", 0.0, 0.024, "meadow_g")):
        vi.poly(name, [P2W(ca + math.cos(t) * (q + grow), cb - 0.6 + math.sin(t) * (q + grow)) for t, q in ring], z, 0.02, col)

    def in_floor(a, b):
        da, db = a - ca, b - cb + 0.6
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
        thin = tall and in_floor(a, b) and rng.random() < 0.5  # 꽃 마을은 탁 트이게
        if kind in old_props or blocked(a, b, kind) or near < 3.6 or in_field or thin or on_walk(a, b, 1.2 if tall else 0.9) or (not tall and in_floor(a, b)):
            bpy.data.objects.remove(o)

    for name, pts, w in walks:
        iso.ribbon_plan(f"W9Walk{name}", iso.smooth(pts, 5), w, 0.034, "path")

    r = Ruin("W9Mid", P2W(ca, cb), 1.0, rng)  # 광장 가운데: 큰 벌집 돌상

    def statue(loc, st, g):
        x, y = loc
        for rad, z, col in ((0.95, 0.16, "stone"), (0.62, 0.42, "boulder")):
            cyl(r.nm("Ring"), (x, y, z / 2 + 0.02), rad, z, col, verts=22, outline=0.014)
        for k, (dx, dz) in enumerate(((0.0, 1.0), (-0.3, 0.72), (0.3, 0.72), (-0.15, 1.28), (0.15, 1.28), (0.0, 0.5))):
            hexagon(r, x + dx, y, dz, 0.17, ("comb", "honey_lt")[k % 2], 0.22)
        bee(r, x + 0.42, y - 0.2, 1.55)
        for k in range(6):
            t = math.tau * k / 6 + 0.3
            flower(r, x + math.cos(t) * 0.82, y + math.sin(t) * 0.82, 0.16, PET[k % 5], 1.1, 0.18)
    v3.facing(statue)(P2W(ca, cb + 0.9), 1, rng)
    for t in (0.75, 2.4, 5.5):
        inst("lamp", ca + math.cos(t) * 3.1, cb + math.sin(t) * 3.0)

    iso.proto("flowers9", flower_proto)
    iso.proto("skep9", hive_proto)
    iso.use_collection("BG")
    placed = []
    for o in list(bpy.data.objects):
        if o.name.startswith(("I_tree", "I_pine")):
            a, b = W2P(o.location.x, o.location.y)
            if mine(a, b):
                if -4 < a - ca < 8 and b - cb > 10.5:
                    bpy.data.objects.remove(o)
                    continue
                placed.append((a, b))
    for _ in range(1600):
        a, b = ca + rng.uniform(-9.6, 10.0), cb + rng.uniform(-12.4, 11.6)
        if not mine(a, b) or iso.near_road(a, b, 1.15) or iso.near_river(a, b, 2.0) or blocked(a, b, "fl", 0.05) or on_walk(a, b, 0.9) or math.hypot(a - ca, (b - cb) * 0.8) < 3.8:
            continue
        if any(math.dist((a, b), q) < 1.2 for q in placed):
            continue
        placed.append((a, b))
        u = rng.random()
        if not in_floor(a, b):
            inst(rng.choice(["fl_white", "fl_pink", "bush"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.75, 1.0))
        elif u < 0.5:
            inst("flowers9", a, b, rotz=rng.uniform(0, 6), s=rng.uniform(0.85, 1.1))
        elif u < 0.62:
            inst(rng.choice(["fl_white", "fl_pink", "fl_yellow"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.85, 1.05))
        elif u < 0.7:
            inst("skep9", a, b, rotz=rng.uniform(-0.3, 0.3), s=rng.uniform(0.8, 1.0))
        elif u < 0.84:
            inst("bush", a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.75, 1.0))
        else:
            inst(rng.choice(["rock0", "rock1"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.6, 0.9))

    for key in OBJECTS:
        for st in (0, 1):
            iso.use_collection(f"OBJ9_{key}_{st}")
            OBJ_FUNCS[key](P2W(*s.at[key]), st, random.Random(zlib.crc32(("V09" + key).encode())))
    iso.use_collection("BG")

    frng = random.Random(91)
    for name in sorted(names() - before):
        o = bpy.data.objects[name]
        if o.type != "MESH":
            continue
        if "Leaf" in name:
            if len(o.data.vertices) >= 42:
                ic.fluff(o, frng)
            for p in o.data.polygons:
                p.use_smooth = True
        elif any(t in name for t in ("RoofP", "RoofC", "Pot", "Honey", "Skep", "Steam", "Cookie")) and len(o.data.vertices) > 30:
            for p in o.data.polygons:
                p.use_smooth = True
    return s
