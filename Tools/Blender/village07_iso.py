# 마을 7 눈송이 목장 마을 — 복구 오브젝트 10개 (12-13). 마을 6(village06_iso.py)과 같은 방식.
# 설정: 때 아닌 눈보라에 얼어붙은 목장. 눈더미에 파묻히고 고드름·얼음이 덮였다 (1 태풍, 2 산사태, 3 가뭄, 4 안개, 5 모래, 6 석탄 먼지와 다르게).
# 자리: 섬 안쪽, 마을 6 동쪽. 마을 땅에만 눈밭을 깐다 (길과 광장은 드러난다). 주민이 동물이라 목장 동물은 그리지 않는다.
import math
import random
import zlib

import bpy
import village01_iso as vi
import village03_iso as v3
import village04_iso as v4
import village05_iso as v5
import village06_iso as v6
from mathutils import Vector

ic, C = vi.ic, vi.C
box, cyl, ball, cone = v3.box, v3.cyl, v3.ball, v3.cone
Ruin, Home = vi.Ruin, vi.Home
turned, names, tilt = v4.turned, v5.names, v5.tilt

for _k, _v in {"snow": (0.97, 0.98, 1.0), "snow_g": (0.92, 0.95, 0.98), "snow_sh": (0.78, 0.86, 0.94), "ice": (0.68, 0.88, 0.97), "ice_dk": (0.48, 0.73, 0.89), "frost_wall": (0.70, 0.75, 0.80),
               "frost_red": (0.62, 0.46, 0.46), "frost_wood": (0.58, 0.57, 0.59), "barn_red": (0.88, 0.37, 0.31), "barn_dk": (0.66, 0.27, 0.25), "milk": (0.99, 0.97, 0.91),
               "cocoa_roof": (0.68, 0.47, 0.36), "cocoa_dk": (0.47, 0.38, 0.36), "mintice_roof": (0.54, 0.83, 0.74), "mintice_dk": (0.42, 0.60, 0.60), "berry_roof": (0.78, 0.34, 0.44), "berry_dk": (0.52, 0.34, 0.41),
               "cheese": (1.0, 0.81, 0.34), "cheese_dk": (0.90, 0.64, 0.24), "strawb": (0.99, 0.66, 0.74), "vanilla": (1.0, 0.92, 0.72), "choco": (0.52, 0.34, 0.26), "waffle": (0.92, 0.68, 0.38),
               "cap_blue": (0.42, 0.64, 0.88), "cap_dk": (0.40, 0.50, 0.62), "tin": (0.74, 0.79, 0.84), "meadow_n": (0.64, 0.78, 0.40), "crocus": (0.68, 0.52, 0.90), "hay_y": (0.95, 0.80, 0.42), "hay_dk": (0.76, 0.64, 0.42),
               "sled_red": (0.86, 0.30, 0.28), "barn_old": (0.54, 0.35, 0.36)}.items():
    C.setdefault(_k, _v)

OBJECTS = ["barn", "path", "stall", "dairy", "fence", "parlor", "pasture", "windmill", "sled", "chief"]
# 광장 중심(SITES V07)에서 평면 거리: a = 화면 오른쪽, b = 화면 위쪽 땅
SPOT = {"chief": (-3.5, 5.6), "barn": (4.8, 5.2), "windmill": (10.9, 4.6), "path": (6.9, -0.4), "fence": (9.3, -4.6), "pasture": (10.6, -10.8),
        "parlor": (-4.0, -4.7), "stall": (-0.1, -5.4), "dairy": (-3.1, -10.8), "sled": (1.7, -11.3)}
SIZE = {"dairy": 1.4, "parlor": 1.4, "chief": 1.6}
CLEAR = {"chief": 2.9, "barn": 3.3, "windmill": 2.3, "path": 2.8, "fence": 3.0, "pasture": 3.1, "parlor": 2.6, "stall": 2.0, "dairy": 2.6, "sled": 2.4}
QUEST_Z = {"chief": 4.4, "barn": 4.0, "windmill": 5.0, "path": 1.9, "fence": 2.2, "pasture": 2.2, "parlor": 4.0, "stall": 3.0, "dairy": 3.6, "sled": 3.0}
RESIDENT = {"N50": ("barn", -1.9, -2.6), "N51": ("dairy", 1.3, -2.3), "N52": ("parlor", -0.6, -2.9), "N53": ("chief", -0.8, -3.2), "N54": ("path", -2.9, -0.4),
            "N55": ("stall", 1.8, 0.4), "N56": ("fence", -2.4, 1.0), "N57": ("pasture", -2.9, 1.2)}


# ───────── 공통 부품 (turned 안: x = 화면 오른쪽, -y = 보는 쪽) ─────────

def snow(r, spots, x=0.0, y=0.0):
    """바람에 쌓인 눈더미."""
    for dx, dy, rr in spots:
        ball(r.nm("SnowP"), (x + dx, y + dy, 0.0), rr, "snow", scale=(1.4, 1.1, 0.66), outline=0.013, sub=3)
        ball(r.nm("SnowP"), (x + dx + rr * 0.85, y + dy - rr * 0.35, 0.0), rr * 0.58, "snow_sh", scale=(1.4, 1.0, 0.6), outline=0.01, sub=3)


def house_snow(r, spots):
    for lx, ly, rr in spots:
        p = r.q(lx, ly, 0)
        snow(r, ((0, 0, rr),), p[0], p[1])


def puff(r, x, y, z, rr, sx=1.3, sz=0.6):
    """어디에 얹힌 눈 한 덩이."""
    ball(r.nm("SnowC"), (x, y, z), rr, "snow", scale=(sx, 1.0, sz), outline=0.01, sub=3)


def icicles(r, x0, x1, y, z, n, s=1.0):
    for k in range(n):
        h = s * (0.42, 0.24, 0.34, 0.18, 0.38)[k % 5]
        cone(r.nm("Icic"), (x0 + (x1 - x0) * (k + 0.5) / n, y, z - h / 2), 0.0, 0.065 * s, h, "ice", verts=7, outline=0.006)


def ice_rock(r, x, y, s=1.0):
    """솟아 얼어붙은 얼음 덩이."""
    for k, (dx, f, l1) in enumerate(((0.0, 1.0, 0.0), (-0.24, 0.66, -0.4), (0.26, 0.74, 0.36))):
        v6.crystal(r, x + dx * s, y - 0.05 * k, -0.02, f * s * 1.15, "ice" if k != 1 else "ice_dk", lean=l1)


def ice_sheet(r, x, y, rx, ry, seed=1, z=0.05):
    rng = random.Random(seed)
    ph = rng.uniform(0, 6)
    pts = [(x + math.cos(t) * rx * (1 + 0.09 * math.sin(3 * t + ph)), y + math.sin(t) * ry * (1 + 0.1 * math.cos(4 * t + ph))) for t in [math.tau * i / 30 for i in range(30)]]
    vi.poly(r.nm("Ice"), pts, z, 0.04, "ice", outline=0.008)
    for k in range(4):
        box(r.nm("IceL"), (x + rng.uniform(-0.5, 0.5) * rx, y + rng.uniform(-0.5, 0.5) * ry, z + 0.012), (0.5 * rx, 0.045, 0.01), "snow", rot=(0, 0, rng.uniform(-0.5, 0.9)), outline=0.0)


def front(r, pts, x, y, depth, col, outline=0.018):
    """정면(x, z) 다각형을 앞뒤로 depth 만큼 민 덩어리."""
    return ic._prism(r.nm("Front"), [(-px, z) for px, z in pts], depth, col, (x, y, 0), math.radians(90), outline=outline)


def strips(r, pts, x, y, depth, thick, col, lift=0.0, outline=0.015):
    """정면 꺾은선을 따라 얹는 지붕 판."""
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        t = math.atan2(z1 - z0, x1 - x0)
        n = (-math.sin(t), math.cos(t))
        box(r.nm("Strip"), (x + (x0 + x1) / 2 + n[0] * lift, y, (z0 + z1) / 2 + n[1] * lift), (math.hypot(x1 - x0, z1 - z0) + 0.08, depth, thick), col, rot=(0, -t, 0), outline=outline)


def snow_on_line(r, p0, p1, x, y, n, rr=0.2, lift=0.1):
    """지붕 앞선을 따라 도톰하게 얹힌 눈."""
    for k in range(n):
        f = (k + 0.5) / n
        ball(r.nm("SnowC"), (x + p0[0] + (p1[0] - p0[0]) * f, y, p0[1] + (p1[1] - p0[1]) * f + lift), rr * (0.86 + 0.22 * (k % 2)), "snow", scale=(1.2, 0.9, 0.72), outline=0.01, sub=3)


ANG, SL = math.atan2(0.8455, 0.75), math.hypot(0.8455, 0.75)


def on_roof(h, lx, t, off=0.045):
    """집 앞지붕 위 점: t = -0.5(용마루)~0.5(처마)."""
    y = -0.375 - math.cos(ANG) * t * SL - math.sin(ANG) * off
    z = h.top + 0.217 - math.sin(ANG) * t * SL + math.cos(ANG) * off
    return lx, y / 1.1, z


def roof_snow(h, depth=0.42):
    """집 지붕 위쪽에 포근하게 얹힌 눈 + 처마 끝 작은 고드름."""
    r, s = h.r, h.s
    lx, ly, z = on_roof(h, 0, -0.5 + depth / 2, 0.075)
    r.b("SnowC", lx, ly, z, (1.64, depth * SL, 0.1), "snow", rot=(ANG, 0, 0), outline=0.012)
    r.b("SnowC", 0, 0, h.top + 0.7, (1.72, 0.24, 0.12), "snow", outline=0.012)
    for k in range(9):
        f = k / 8 - 0.5
        ball(r.nm("SnowC"), r.q(*on_roof(h, f * 1.2, -0.5 + depth + 0.03 * (k % 2), 0.06)), (0.13 + 0.03 * (k % 3)) * s, "snow", scale=(1.15, 0.9, 0.8), outline=0.009, sub=3)
    for k in range(7):
        p = r.q(*on_roof(h, (k / 6 - 0.5) * 1.16, 0.5, 0.02))
        ball(r.nm("SnowC"), p, 0.085 * s, "snow", scale=(1.5, 0.8, 0.7), outline=0.008, sub=2)
        if k % 2 == 0:
            cone(r.nm("Icic"), (p[0] + 0.1, p[1] - 0.02, p[2] - 0.15 * s), 0.0, 0.04 * s, 0.2 * s, "ice", verts=7, outline=0.005)
    # 굴뚝 위에는 눈을 얹지 않는다 (연기 구멍이 막혀 보인다)


def milk_can(r, x, y, s=1.0, col="tin"):
    cyl(r.nm("Can"), (x, y, 0.26 * s), 0.17 * s, 0.46 * s, col, verts=16, outline=0.01)
    cone(r.nm("CanS"), (x, y, 0.55 * s), 0.17 * s, 0.1 * s, 0.14 * s, col, verts=16, outline=0.008)
    cyl(r.nm("CanL"), (x, y, 0.65 * s), 0.12 * s, 0.07 * s, "cap_blue" if col == "tin" else "frost_wood", verts=16, outline=0.007)


def milk_bottle(r, x, y, z, s=1.0, cap="cap_blue"):
    cyl(r.nm("MBot"), (x, y, z + 0.2 * s), 0.14 * s, 0.4 * s, "milk", verts=18, outline=0.01)
    cone(r.nm("MBotN"), (x, y, z + 0.48 * s), 0.14 * s, 0.075 * s, 0.17 * s, "milk", verts=18, outline=0.008)
    cyl(r.nm("MBotC"), (x, y, z + 0.6 * s), 0.095 * s, 0.08 * s, cap, verts=16, outline=0.007)


def hay_bale(r, x, y, z=0.0, s=1.0, rot=0.0, col="hay_y"):
    box(r.nm("Bale"), (x, y, z + 0.2 * s), (0.72 * s, 0.46 * s, 0.4 * s), col, rot=(0, 0, rot), outline=0.013)
    for sg in (-1, 1):
        box(r.nm("BaleS"), (x + sg * 0.18 * s * math.cos(rot), y + sg * 0.18 * s * math.sin(rot), z + 0.2 * s), (0.05 * s, 0.48 * s, 0.42 * s), "hay_dk", rot=(0, 0, rot), outline=0.0)


def hay_roll(r, x, y, s=1.0, col="hay_y", cap=True):
    """둥글게 만 건초 (동그란 면이 앞)."""
    cyl(r.nm("Roll"), (x, y, 0.46 * s), 0.46 * s, 0.7 * s, col, verts=26, rot=(math.radians(90), 0, 0), outline=0.016)
    for k, rr in enumerate((0.33, 0.2, 0.08)):
        cyl(r.nm("RollR"), (x, y - (0.36 + 0.01 * k) * s, 0.46 * s), rr * s, 0.03 * s, "hay_dk" if k % 2 == 0 else col, verts=22, rot=(math.radians(90), 0, 0), outline=0.0)
    if cap:
        puff(r, x, y - 0.06, 0.9 * s, 0.32 * s, 1.15, 0.42)


def barn_lamp(r, x, y, z, s=1.0, lit=True):
    v5.glass_lamp(r, x, y, z, s, "lamp_on" if lit else "frost_wall")


def picket(r, p0, p1, st, rng, skip=()):
    """흰 목장 울타리 한 줄 (두 가로대 + 기둥)."""
    a, b = Vector((*p0, 0)), Vector((*p1, 0))
    d = b - a
    ang, n = math.atan2(d.y, d.x), max(1, round(d.length / 0.85))
    col = "fence" if st else "frost_wood"
    for k in range(n + 1):
        if k in skip:
            continue
        p = a + d * (k / n)
        box(r.nm("FPost"), (p.x, p.y, 0.42), (0.14, 0.14, 0.84), col, rot=(0 if st else rng.uniform(-0.25, 0.25), 0 if st else rng.uniform(-0.25, 0.25), ang), outline=0.011)
        if st:
            puff(r, p.x, p.y, 0.87, 0.12, 1.0, 0.6)
    for k in range(n):
        if k in skip or (not st and k % 3 == 1):
            continue
        m = a + d * ((k + 0.5) / n)
        for z in (0.34, 0.64):
            box(r.nm("FRail"), (m.x, m.y, z - (0 if st else 0.08)), (d.length / n, 0.07, 0.1), col, rot=(0, 0 if st else rng.uniform(-0.22, 0.22), ang), outline=0.009)


def snowman(r, x, y, s=1.0, scarf="sled_red"):
    for z, rr in ((0.26, 0.34), (0.68, 0.25), (1.0, 0.18)):
        ball(r.nm("SnowM"), (x, y, z * s), rr * s, "snow", scale=(1, 1, 0.92), outline=0.013, sub=3)
    cyl(r.nm("Scarf"), (x, y, 0.85 * s), 0.2 * s, 0.09 * s, scarf, verts=16, outline=0.008)
    box(r.nm("Scarf"), (x + 0.12 * s, y - 0.21 * s, 0.72 * s), (0.09 * s, 0.04, 0.24 * s), scarf, outline=0.006)
    for sg in (-1, 1):
        ball(r.nm("SmEye"), (x + sg * 0.065 * s, y - 0.165 * s, 1.04 * s), 0.028 * s, "choco", outline=0.0, sub=1)
        box(r.nm("SmArm"), (x + sg * 0.36 * s, y, 0.78 * s), (0.36 * s, 0.035, 0.035), "wood_dark", rot=(0, -0.5 * sg, 0), outline=0.004)
    cone(r.nm("SmNose"), (x, y - 0.24 * s, 0.99 * s), 0.045 * s, 0.0, 0.2 * s, "cone_orange", verts=8, rot=(math.radians(90), 0, 0), outline=0.004)
    cyl(r.nm("SmHat"), (x, y, 1.18 * s), 0.21 * s, 0.04 * s, "navy_roof", verts=16, outline=0.007)
    cyl(r.nm("SmHat"), (x, y, 1.29 * s), 0.13 * s, 0.2 * s, "navy_roof", verts=16, outline=0.008)


# ───────── 오브젝트 ─────────

GAM = [(-1.95, 1.75), (-1.42, 2.85), (0.0, 3.5), (1.42, 2.85), (1.95, 1.75)]  # 꺾인 외양간 지붕선


def obj_barn(loc, st, rng):
    """외양간: 꺾인 지붕의 큰 빨간 헛간, 활짝 연 흰 문 안에 건초, 오른쪽에 저장탑."""
    x, y = loc
    r = Ruin("Barn%d" % st, loc, 1.0, rng)
    fy = y - 1.25
    if st:
        box(r.nm("Base"), (x, y, 0.1), (3.9, 2.7, 0.2), "stone", outline=0.014)
        front(r, [(-1.75, 0.1), (-1.75, 1.8)] + [(a * 0.92, b - 0.05) for a, b in GAM[1:-1]] + [(1.75, 1.8), (1.75, 0.1)], x, y, 2.5, "barn_red", 0.02)
        strips(r, GAM, x, y, 2.95, 0.13, "barn_dk")
        strips(r, GAM[1:4], x, y + 0.05, 2.75, 0.14, "snow", 0.13, 0.012)
        for p0, p1 in zip(GAM[1:3], GAM[2:4]):
            snow_on_line(r, p0, p1, x, fy - 0.16, 6, 0.17, 0.12)
        for p0, p1 in zip(GAM, GAM[1:]):  # 흰 처마 테
            t = math.atan2(p1[1] - p0[1], p1[0] - p0[0])
            box(r.nm("Trim"), (x + (p0[0] + p1[0]) / 2 * 0.94, fy - 0.06, (p0[1] + p1[1]) / 2 - 0.12), (math.dist(p0, p1), 0.08, 0.15), "milk", rot=(0, -t, 0), outline=0.009)
        for k in range(8):  # 판자 줄
            xx = -1.6 + 3.2 * k / 7
            box(r.nm("PlL"), (x + xx, fy - 0.01, 1.0 + (0.3 if abs(xx) < 1.4 else 0)), (0.03, 0.03, 1.7), "barn_dk", outline=0.0)
        box(r.nm("DrIn"), (x, fy - 0.02, 0.95), (1.5, 0.06, 1.5), "wood_dark", outline=0.0)
        for dx, z, s in ((-0.36, 0.2, 0.9), (0.36, 0.2, 0.9), (0.0, 0.54, 0.85)):
            hay_bale(r, x + dx, fy - 0.16, z, s)
        box(r.nm("DrT"), (x, fy - 0.1, 1.76), (1.78, 0.1, 0.14), "milk", outline=0.01)
        for sg in (-1, 1):
            box(r.nm("DrF"), (x + sg * 0.82, fy - 0.1, 0.95), (0.13, 0.1, 1.5), "milk", outline=0.01)
            dx = x + sg * 1.28  # 연 문짝
            box(r.nm("Door"), (dx, fy - 0.16, 0.92), (0.78, 0.08, 1.42), "barn_red", outline=0.013)
            for zz in (0.28, 0.92, 1.56):
                box(r.nm("DrB"), (dx, fy - 0.22, zz), (0.78, 0.05, 0.1), "milk", outline=0.006)
            for zz, k in ((0.6, 1), (1.24, -1)):
                box(r.nm("DrX"), (dx, fy - 0.22, zz), (0.94, 0.04, 0.08), "milk", rot=(0, 0.68 * k * sg, 0), outline=0.004)
        box(r.nm("LoF"), (x, fy - 0.08, 2.44), (0.92, 0.08, 0.76), "milk", outline=0.011)  # 다락문
        box(r.nm("LoI"), (x, fy - 0.12, 2.44), (0.72, 0.06, 0.58), "hollow", outline=0.0)
        hay_bale(r, x, fy - 0.2, 2.16, 0.85)
        box(r.nm("Hoist"), (x, fy - 0.34, 3.1), (0.12, 0.66, 0.12), "wood_dark", outline=0.009)
        barn_lamp(r, x, fy - 0.5, 2.0, 1.2)
        sx, sy = x + 2.75, y + 0.45  # 저장탑
        cyl(r.nm("Silo"), (sx, sy, 1.6), 0.68, 3.2, "milk", verts=26, outline=0.018)
        for zz in (0.5, 1.3, 2.1, 2.9):
            cyl(r.nm("SiloR"), (sx, sy, zz), 0.7, 0.09, "tin", verts=26, outline=0.0)
        ball(r.nm("SiloT"), (sx, sy, 3.2), 0.72, "barn_dk", scale=(1, 1, 0.72), outline=0.016, sub=3)
        ball(r.nm("SnowC"), (sx, sy - 0.04, 3.4), 0.6, "snow", scale=(1, 1, 0.66), outline=0.012, sub=3)
        for dx, dy, s in ((-2.15, -1.5, 1.0), (-1.75, -1.85, 0.85)):
            milk_can(r, x + dx, y + dy, s * 1.15)
        hay_bale(r, x + 2.35, y - 1.2, 0.0, 1.0, 0.15)
        hay_bale(r, x + 2.4, y - 1.15, 0.4, 0.8, -0.2)
        snow(r, ((-2.4, -0.3, 0.45), (3.4, -0.5, 0.4)), x, y)
        return
    box(r.nm("Base"), (x, y, 0.1), (3.9, 2.7, 0.2), "boulder", outline=0.014)
    front(r, [(-1.75, 0.1), (-1.75, 1.7), (-1.3, 2.5), (-0.9, 2.2), (-0.5, 2.7), (-0.1, 1.9), (0.5, 2.2), (0.9, 1.3), (1.3, 1.6), (1.75, 0.8), (1.75, 0.1)], x, y + 1.0, 0.3, "frost_red", 0.02)
    front(r, [(-1.75, 0.1), (-1.75, 1.6), (-1.36, 1.9), (-1.0, 1.3), (-0.76, 1.5), (-0.76, 0.1)], x, fy, 0.24, "frost_red", 0.02)
    front(r, [(0.8, 0.1), (0.8, 0.9), (1.2, 0.7), (1.75, 1.1), (1.75, 0.1)], x, fy, 0.24, "frost_red", 0.02)
    box(r.nm("Side"), (x - 1.7, y, 0.8), (0.2, 2.2, 1.5), "frost_red", outline=0.016)
    box(r.nm("RfSl"), (x - 0.7, y - 0.1, 1.72), (2.0, 2.3, 0.13), "barn_old", rot=(0.12, 0.42, 0.06), outline=0.018)  # 내려앉은 지붕
    for dx, dy, z, rr in ((-1.2, -0.3, 1.98, 0.62), (-0.4, -0.5, 1.66, 0.56), (-0.8, 0.5, 1.9, 0.6)):
        puff(r, x + dx, y + dy, z, rr, 1.3, 0.42)
    box(r.nm("RfSl"), (x + 1.2, y - 1.75, 0.3), (1.5, 0.95, 0.1), "barn_old", rot=(0.3, 0.14, 0.4), outline=0.016)
    icicles(r, x - 1.72, x - 0.8, fy - 0.2, 1.42, 4, 1.1)
    icicles(r, x - 0.1, x + 0.36, y - 1.2, 1.3, 3, 1.1)
    box(r.nm("Door"), (x - 0.1, fy - 0.5, 0.34), (0.8, 0.08, 1.42), "frost_wood", rot=(-1.0, 0.1, 0.3), outline=0.013)
    for sg in (-1, 1):
        box(r.nm("DrX"), (x - 0.1, fy - 0.62, 0.42), (1.2, 0.05, 0.09), "frost_wall", rot=(-1.0, 0.9 * sg, 0.3), outline=0.005)
    sx, sy = x + 2.75, y + 0.45
    before = names()
    cyl(r.nm("Silo"), (sx, sy, 0.95), 0.68, 1.9, "frost_wall", verts=26, outline=0.018)
    for zz in (0.5, 1.3):
        cyl(r.nm("SiloR"), (sx, sy, zz), 0.7, 0.09, "frost_wood", verts=26, outline=0.0)
    cyl(r.nm("SiloI"), (sx, sy, 1.88), 0.58, 0.06, "hollow", verts=26, outline=0.0)
    puff(r, sx + 0.2, sy - 0.1, 1.92, 0.4, 1.1, 0.5)
    tilt(before, Vector((sx, sy, 0.0)), (0.05, 0.12, 0))
    ball(r.nm("SiloT"), (x + 3.3, y - 1.0, 0.24), 0.62, "barn_old", scale=(1, 1, 0.66), outline=0.016, sub=3)
    milk_can(r, x - 2.2, y - 1.5, 1.1, "frost_wall")
    ice_rock(r, x - 2.3, y - 0.8, 1.1)
    snow(r, ((0.3, 0.1, 0.95), (-1.0, -1.9, 0.6), (1.9, -0.9, 0.7), (-2.2, 0.4, 0.6), (0.6, -2.0, 0.42)), x, y)


def obj_windmill(loc, st, rng):
    """작은 풍차: 흰 탑에 파란 모자 지붕, 줄무늬 천을 단 날개 넷."""
    x, y = loc
    r = Ruin("Mill%d" % st, loc, 1.0, rng)
    cyl(r.nm("Pad"), (x, y, 0.08), 1.5, 0.16, "stone" if st else "boulder", verts=22, outline=0.014)
    f = y - 1.0
    if st:
        cone(r.nm("Tower"), (x, y, 1.6), 1.12, 0.76, 3.0, "milk", verts=26, outline=0.02)
        cone(r.nm("TwB"), (x, y, 0.42), 1.16, 1.1, 0.6, "stone", verts=26, outline=0.012)
        cyl(r.nm("TwR"), (x, y, 3.08), 0.88, 0.14, "wood_light", verts=26, outline=0.012)
        cone(r.nm("Cap"), (x, y, 3.62), 0.94, 0.12, 1.0, "cap_blue", verts=26, outline=0.018)
        ball(r.nm("SnowC"), (x, y, 3.92), 0.5, "snow", scale=(1, 1, 0.56), outline=0.012, sub=3)
        ball(r.nm("CapB"), (x, y, 4.42), 0.11, "gold_trim", outline=0.008, sub=2)
        box(r.nm("DrF"), (x, f - 0.08, 0.72), (0.74, 0.12, 1.16), "wood_light", outline=0.012)
        box(r.nm("Dr"), (x, f - 0.14, 0.68), (0.54, 0.1, 1.0), "cap_blue", outline=0.01)
        ball(r.nm("DrK"), (x + 0.17, f - 0.21, 0.68), 0.045, "gold_trim", outline=0.004, sub=1)
        cyl(r.nm("WiF"), (x, y - 0.94, 1.86), 0.27, 0.1, "wood_light", verts=20, rot=(math.radians(90), 0, 0), outline=0.01)
        cyl(r.nm("Wi"), (x, y - 1.0, 1.86), 0.19, 0.06, "lamp_on", verts=20, rot=(math.radians(90), 0, 0), outline=0.0)
        hz, hy = 3.0, y - 1.2
        cyl(r.nm("Hub"), (x, hy + 0.12, hz), 0.17, 0.62, "wood_dark", verts=14, rot=(math.radians(90), 0, 0), outline=0.011)
        for k in range(4):
            t = math.radians(28 + 90 * k)
            c, s = math.cos(t), math.sin(t)
            box(r.nm("Arm"), (x + c * 0.95, hy - 0.06, hz + s * 0.95), (1.9, 0.09, 0.1), "wood_dark", rot=(0, -t, 0), outline=0.009)
            for j in range(4):
                d = 0.56 + 0.36 * j
                px, pz = c * d - s * 0.2, s * d + c * 0.2
                box(r.nm("Sail"), (x + px, hy, hz + pz), (0.365, 0.05, 0.42), "milk" if j % 2 == 0 else "cap_blue", rot=(0, -t, 0), outline=0.01)
        ball(r.nm("HubB"), (x, hy - 0.2, hz), 0.15, "gold_trim", outline=0.009, sub=2)
        for sg in (-1, 1):  # 밀가루 자루
            ball(r.nm("Sack"), (x + sg * 0.86, y - 1.28, 0.3), 0.27, "sack", scale=(1, 0.85, 1.12), outline=0.012)
            cyl(r.nm("SackT"), (x + sg * 0.86, y - 1.28, 0.62), 0.1, 0.12, "sack", verts=10, outline=0.007)
        snow(r, ((1.3, 0.1, 0.36), (-1.35, -0.2, 0.32)), x, y)
        return
    before = names()
    cone(r.nm("Tower"), (x, y, 1.2), 1.12, 0.86, 2.2, "frost_wall", verts=26, outline=0.02)
    cyl(r.nm("TwI"), (x, y, 2.3), 0.74, 0.05, "hollow", verts=26, outline=0.0)
    for k in range(7):
        t = math.tau * k / 7
        box(r.nm("TwT"), (x + math.cos(t) * 0.8, y + math.sin(t) * 0.8, 2.36 + 0.14 * (k % 3)), (0.34, 0.3, 0.3 + 0.2 * (k % 2)), "frost_wall", rot=(0, 0, t), outline=0.011)
    box(r.nm("Dr"), (x, f - 0.1, 0.7), (0.6, 0.1, 1.0), "hollow", outline=0.01)
    box(r.nm("DrB"), (x, f - 0.2, 0.8), (1.0, 0.06, 0.14), "frost_wood", rot=(0, 0.5, 0), outline=0.009)
    box(r.nm("DrB"), (x, f - 0.22, 0.6), (1.0, 0.06, 0.14), "frost_wood", rot=(0, -0.3, 0), outline=0.009)
    cyl(r.nm("Wi"), (x, y - 1.0, 1.72), 0.22, 0.06, "hollow", verts=20, rot=(math.radians(90), 0, 0), outline=0.01)
    for dx, dy, z, rr in ((-0.4, -0.5, 2.42, 0.36), (0.36, -0.46, 2.36, 0.34), (0.0, 0.2, 2.5, 0.5)):
        puff(r, x + dx, y + dy, z, rr, 1.2, 0.6)
    icicles(r, x - 0.7, x + 0.7, y - 1.02, 2.14, 6, 1.1)
    tilt(before, Vector((x, y, 0.1)), (0.0, -0.06, 0))
    cone(r.nm("Cap"), (x + 1.5, y - 0.9, 0.5), 0.9, 0.12, 0.95, "cap_dk", verts=26, rot=(0.5, 1.15, 0), outline=0.018)  # 떨어진 모자 지붕
    for dx, dy, t, up in ((-1.5, -0.9, 0.35, 0.12), (0.0, -1.75, -0.12, 0.0)):  # 부러진 날개
        before = names()
        box(r.nm("Arm"), (x + dx, y + dy, 0.2), (1.9, 0.1, 0.1), "frost_wood", outline=0.009)
        for j in range(4):
            if j != 2:
                box(r.nm("Sail"), (x + dx - 0.6 + 0.36 * j, y + dy + 0.22, 0.2), (0.34, 0.4, 0.05), "frost_wall" if j % 2 else "cap_dk", outline=0.01)
        tilt(before, Vector((x + dx, y + dy, 0.2)), (0.2, up, t))
    ice_rock(r, x - 1.5, y + 0.1, 0.9)
    snow(r, ((-0.9, -1.0, 0.42), (0.9, -1.4, 0.45), (1.5, 0.3, 0.6), (-1.7, 0.5, 0.45)), x, y)


def obj_path(loc, st, rng):
    """눈길: 치운 길 양옆 눈 둑에 등불과 눈사람, 작은 깃발 줄."""
    x, y = loc
    r = Ruin("Path%d" % st, loc, 1.0, rng)
    if st:
        for sg in (-1, 1):
            for k in range(9):  # 다진 눈 둑
                dx = -2.5 + 0.62 * k
                ball(r.nm("SnowB"), (x + dx, y + sg * 1.16 + 0.05 * (k % 2), 0.1), 0.36 + 0.05 * (k % 3), "snow", scale=(1.25, 0.8, 0.85), outline=0.012, sub=3)
        for dx in (-2.1, 0.0, 2.1):  # 뒤쪽 등불과 깃발 줄
            cyl(r.nm("LP"), (x + dx, y + 1.3, 0.95), 0.06, 1.7, "wood_dark", verts=10, outline=0.01)
            barn_lamp(r, x + dx, y + 1.26, 1.9, 1.35)
            puff(r, x + dx, y + 1.26, 2.24, 0.14, 1.0, 0.6)
        for k in range(2):
            for j in range(6):
                t = (j + 0.5) / 6
                cone(r.nm("Pen"), (x - 2.1 + 2.1 * (k + t), y + 1.24, 1.62 - 0.26 * math.sin(math.pi * t)), 0.1, 0.0, 0.2, ("sled_red", "cheese", "cap_blue")[j % 3], verts=3, rot=(math.radians(180), 0, 0), outline=0.006)
        snowman(r, x - 1.2, y - 1.35, 1.0)
        snowman(r, x - 0.5, y - 1.3, 0.72, "cap_blue")
        for dx in (-2.3, 0.5, 1.4, 2.3):  # 눈 둑에 올린 작은 등
            barn_lamp(r, x + dx, y - 1.24, 0.58, 0.95)
        for k in range(7):  # 디딤돌
            cyl(r.nm("StepS"), (x - 2.2 + 0.74 * k, y + (0.2 if k % 2 else -0.22), 0.06), 0.24, 0.06, "stone", verts=10, outline=0.008)
        before = names()  # 꽂아 둔 눈삽
        cyl(r.nm("ShH"), (x + 2.7, y - 1.0, 0.8), 0.04, 1.1, "wood_light", verts=8, outline=0.007)
        box(r.nm("ShB"), (x + 2.7, y - 1.0, 0.26), (0.36, 0.07, 0.4), "cap_blue", outline=0.01)
        tilt(before, Vector((x + 2.7, y - 1.0, 0.2)), (0.0, 0.18, 0))
        return
    snow(r, ((-0.5, 0.2, 1.15), (0.9, -0.1, 1.0), (-1.8, -0.3, 0.75), (2.0, 0.3, 0.72), (0.1, -0.9, 0.62), (0.2, 0.9, 0.8)), x, y)
    cyl(r.nm("LP"), (x - 1.9, y + 0.9, 0.7), 0.06, 1.5, "frost_wood", verts=10, rot=(0.0, 0.4, 0), outline=0.01)
    barn_lamp(r, x - 1.5, y + 0.86, 1.5, 1.3, lit=False)
    before = names()  # 쓰러진 길 안내판
    cyl(r.nm("SgP"), (x + 1.5, y - 1.0, 0.6), 0.06, 1.3, "frost_wood", verts=10, outline=0.01)
    for zz, sg in ((1.0, 1), (0.66, -1)):
        box(r.nm("Sg"), (x + 1.5 + 0.16 * sg, y - 1.06, zz), (0.8, 0.07, 0.24), "frost_wood", outline=0.011)
    tilt(before, Vector((x + 1.5, y - 1.0, 0.1)), (0.15, 0.75, 0.0))
    cyl(r.nm("Log"), (x - 0.6, y - 0.6, 0.62), 0.16, 2.1, "frost_wood", verts=12, rot=(0.2, 1.35, 0.4), outline=0.013)  # 넘어온 나무
    for k in range(3):
        cyl(r.nm("LogB"), (x - 1.0 + 0.5 * k, y - 0.72 + 0.16 * k, 0.9), 0.05, 0.6, "frost_wood", verts=8, rot=(0.6, 0.4 * (k - 1), 0), outline=0.008)
    for dx, dy, s in ((2.5, -0.6, 1.1), (-2.5, -0.7, 0.9), (0.6, 0.9, 1.0)):
        ice_rock(r, x + dx, y + dy, s)


def obj_fence(loc, st, rng):
    """목장 울타리: 흰 울타리 마당과 종 달린 문, 안에 건초 시렁과 여물통."""
    x, y = loc
    r = Ruin("Fence%d" % st, loc, 1.0, rng)
    W2, B, F = 2.55, 1.35, -1.35
    pts = [(x + math.cos(t) * 2.7 * (1 + 0.03 * math.sin(5 * t)), y + math.sin(t) * 1.62) for t in [math.tau * i / 44 for i in range(44)]]
    vi.poly(r.nm("Yard"), pts, 0.04, 0.03, "track" if st else "snow_sh", outline=0.008)
    picket(r, (x - W2, y + B), (x + W2, y + B), st, rng, () if st else (2,))
    for sg in (-1, 1):
        picket(r, (x + sg * W2, y + B), (x + sg * W2, y + F), st, rng, () if st else (1,))
    picket(r, (x - W2, y + F), (x - 0.75, y + F), st, rng)
    picket(r, (x + 0.75, y + F), (x + W2, y + F), st, rng, () if st else (1, 2))
    if st:
        for sg in (-1, 1):  # 문기둥과 간판
            box(r.nm("GP"), (x + sg * 0.78, y + F, 0.95), (0.18, 0.18, 1.9), "wood", outline=0.014)
            barn_lamp(r, x + sg * 0.78, y + F - 0.18, 1.34, 1.1)
            box(r.nm("Gate"), (x + sg * 1.08, y + F - 0.34, 0.46), (0.66, 0.07, 0.64), "fence", rot=(0, 0, sg * 0.75), outline=0.012)
        box(r.nm("GT"), (x, y + F, 1.96), (2.0, 0.22, 0.2), "wood", outline=0.014)
        for k in range(7):
            puff(r, x - 0.84 + 0.28 * k, y + F, 2.1, 0.15, 1.2, 0.6)
        cone(r.nm("Bell"), (x, y + F - 0.06, 1.62), 0.22, 0.11, 0.36, "gold_trim", verts=16, outline=0.012)  # 소 종
        ball(r.nm("BellC"), (x, y + F - 0.06, 1.42), 0.07, "cheese_dk", outline=0.006, sub=2)
        box(r.nm("BellR"), (x, y + F - 0.06, 1.84), (0.16, 0.06, 0.1), "sled_red", outline=0.006)
        for sg in (-1, 1):  # 건초 시렁
            box(r.nm("RkP"), (x - 1.25 + sg * 0.62, y + 0.5, 0.5), (0.1, 0.1, 1.0), "wood", outline=0.01)
        for k in range(9):
            ball(r.nm("RkH"), (x - 1.75 + 0.25 * (k % 5), y + 0.46, 0.72 + 0.2 * (k // 5)), 0.24, "hay_y", scale=(1.2, 0.9, 0.9), outline=0.01, sub=1)
        for k in range(6):
            box(r.nm("RkB"), (x - 1.8 + 0.22 * k, y + 0.2, 0.56), (0.05, 0.05, 0.5), "wood_light", rot=(0.3, 0, 0), outline=0.006)
        box(r.nm("Tr"), (x + 1.3, y + 0.35, 0.26), (1.5, 0.58, 0.4), "wood", outline=0.014)  # 여물통
        box(r.nm("TrW"), (x + 1.3, y + 0.35, 0.47), (1.32, 0.42, 0.03), "water", outline=0.0)
        hay_bale(r, x + 1.75, y - 0.5, 0.0, 0.95, 0.2)
        milk_can(r, x - 0.2, y + 0.75, 1.05)
        for dx, c in ((-2.0, "flower_pink"), (-1.4, "flower_yellow"), (1.5, "flower_white"), (2.1, "flower_pink")):
            ball(r.nm("FLeaf"), (x + dx, y + F - 0.26, 0.12), 0.18, "leaf", scale=(1.3, 1, 0.7), outline=0.008)
            for k in range(3):
                ball(r.nm("FFl"), (x + dx - 0.12 + 0.12 * k, y + F - 0.38, 0.24), 0.07, c, outline=0.005, sub=1)
        return
    box(r.nm("GP"), (x - 0.78, y + F, 0.7), (0.18, 0.18, 1.4), "frost_wood", rot=(0.0, -0.24, 0), outline=0.014)
    box(r.nm("GT"), (x + 0.5, y + F - 0.3, 0.4), (2.0, 0.2, 0.2), "frost_wood", rot=(0.0, 0.3, 0.2), outline=0.014)
    cone(r.nm("Bell"), (x + 0.2, y + F - 0.62, 0.2), 0.22, 0.11, 0.36, "cheese_dk", verts=16, rot=(0.4, 1.2, 0), outline=0.012)
    ice_sheet(r, x + 1.2, y + 0.3, 1.0, 0.6, 3)
    box(r.nm("Tr"), (x + 1.2, y + 0.5, 0.3), (1.4, 0.5, 0.36), "frost_wood", rot=(0.4, 0.12, 0.2), outline=0.014)
    for k in range(5):
        ball(r.nm("RkH"), (x - 1.6 + 0.25 * k, y + 0.5, 0.3), 0.24, "hay_dk", scale=(1.2, 0.9, 0.8), outline=0.01, sub=1)
    ice_rock(r, x + 2.3, y - 0.6, 1.1)
    snow(r, ((-1.4, -0.1, 0.8), (0.1, 0.5, 0.7), (-2.3, 0.9, 0.55), (2.0, 0.9, 0.6), (-1.5, -1.5, 0.42), (1.9, -1.5, 0.4)), x, y)


def obj_pasture(loc, st, rng):
    """눈 덮인 목초지: 눈이 녹은 언덕에 크로커스가 피고, 초가 쉼터와 둥근 건초 더미."""
    x, y = loc
    r = Ruin("Past%d" % st, loc, 1.0, rng)

    def oval(rx, ry, seed, dx=0.0, dy=0.0):
        g = random.Random(seed)
        p = [g.uniform(0, 6) for _ in range(2)]
        return [(x + dx + math.cos(t) * rx * (1 + 0.05 * math.sin(3 * t + p[0])), y + dy + math.sin(t) * ry * (1 + 0.06 * math.cos(5 * t + p[1]))) for t in [math.tau * i / 48 for i in range(48)]]
    vi.poly(r.nm("Rim"), oval(2.95, 1.9, 4), 0.1, 0.1, "snow", outline=0.012)
    if st:
        vi.poly(r.nm("Mead"), oval(2.55, 1.55, 5), 0.16, 0.08, "meadow_n", outline=0.01)
        ball(r.nm("HillLeaf0"), (x - 0.2, y + 0.55, 0.06), 1.5, "meadow_n", scale=(1.25, 0.6, 0.3), outline=0.0, sub=3)
        sx, sy = x - 0.95, y + 0.6  # 초가 쉼터
        for dx in (-0.8, 0.8):
            for dy in (-0.45, 0.45):
                cyl(r.nm("ShP"), (sx + dx, sy + dy, 0.75), 0.07, 1.3, "wood", verts=10, outline=0.011)
        box(r.nm("ShB"), (sx, sy + 0.48, 0.62), (1.6, 0.07, 0.86), "wood_light", outline=0.011)
        strips(r, [(-1.1, 1.22), (0.0, 1.98), (1.1, 1.22)], sx, sy, 1.5, 0.2, "hay_y", 0.0, 0.016)
        strips(r, [(-0.78, 1.44), (0.0, 1.98), (0.78, 1.44)], sx, sy + 0.04, 1.36, 0.14, "snow", 0.16, 0.012)
        snow_on_line(r, (-0.78, 1.44), (0, 1.98), sx, sy - 0.7, 4, 0.15, 0.14)
        snow_on_line(r, (0, 1.98), (0.78, 1.44), sx, sy - 0.7, 4, 0.15, 0.14)
        hay_bale(r, sx - 0.3, sy + 0.05, 0.14, 0.95)
        hay_bale(r, sx + 0.42, sy - 0.02, 0.14, 0.7, 0.3)
        barn_lamp(r, sx, sy - 0.66, 1.36, 1.15)
        hay_roll(r, x + 1.1, y + 0.5, 1.12)
        hay_roll(r, x + 1.95, y + 0.05, 0.94)
        for k in range(26):  # 눈 사이로 핀 크로커스
            t, d = 2.4 * k, 0.28 + 0.14 * (k % 7)
            fx, fy = x + math.cos(t) * d * 2.35, y - 0.42 + math.sin(t) * d * 0.95
            if math.hypot(fx - sx, (fy - sy) * 1.3) < 1.0 or fx > x + 0.6 and fy > y - 0.3:
                continue
            c = ("crocus", "flower_yellow", "crocus", "flower_pink")[k % 4]
            ball(r.nm("CrLeaf"), (fx, fy, 0.19), 0.1, "leaf", scale=(1.2, 1, 0.6), outline=0.005)
            cone(r.nm("Croc"), (fx, fy - 0.02, 0.36), 0.05, 0.1, 0.2, c, verts=6, outline=0.006)
        for dx, dy, rr in ((-2.2, -0.5, 0.34), (2.3, -0.8, 0.36), (0.3, -1.45, 0.3), (-1.2, -1.3, 0.28)):
            puff(r, x + dx, y + dy, 0.14, rr, 1.6, 0.4)
        return
    ice_sheet(r, x, y - 0.1, 2.5, 1.5, 7, 0.16)
    for k in range(9):  # 갈라진 얼음 금
        box(r.nm("Crk"), (x - 1.5 + 0.38 * k, y - 0.2 + 0.4 * math.sin(2.1 * k), 0.185), (0.6, 0.04, 0.012), "ice_dk", rot=(0, 0, 0.9 * math.sin(2.1 * k)), outline=0.0)
    sx, sy = x - 0.95, y + 0.6
    for dx, dy, h, l1 in ((-0.8, 0.4, 1.2, 0.1), (0.8, 0.42, 0.8, -0.2), (-0.8, -0.45, 0.7, 0.3)):
        cyl(r.nm("ShP"), (sx + dx, sy + dy, h / 2 + 0.1), 0.07, h, "frost_wood", verts=10, rot=(0, l1, 0), outline=0.011)
    box(r.nm("ShR"), (sx - 0.1, sy, 0.94), (1.5, 1.4, 0.18), "hay_dk", rot=(0.16, 0.5, 0.06), outline=0.016)
    for dx, dy, z, rr in ((-0.5, -0.1, 1.28, 0.46), (0.1, -0.2, 0.98, 0.46), (-0.1, 0.4, 1.18, 0.42)):
        puff(r, sx + dx, sy + dy, z, rr, 1.3, 0.46)
    icicles(r, sx - 0.7, sx + 0.3, sy - 0.74, 0.96, 5, 1.0)
    hay_roll(r, x + 1.2, y + 0.4, 1.05, "hay_dk")
    ball(r.nm("IceB"), (x + 1.2, y + 0.2, 0.3), 0.66, "ice", scale=(1.1, 0.8, 0.6), outline=0.012, sub=2)
    for dx, dy, s in ((2.1, -0.4, 1.4), (-2.2, -0.5, 1.2), (0.3, -1.0, 1.0), (2.4, 0.5, 1.0)):
        ice_rock(r, x + dx, y + dy, s)
    snow(r, ((-2.0, 0.6, 0.6), (0.4, 1.0, 0.6), (-0.8, -1.2, 0.42), (1.5, -1.2, 0.4)), x, y)


def obj_stall(loc, st, rng):
    """우유 가판: 하늘색 줄무늬 천막, 지붕 위 커다란 우유병, 나란한 병과 우유통."""
    x, y = loc
    r = Ruin("Milk%d" % st, loc, 1.0, rng)
    if st:
        box(r.nm("Cnt"), (x, y, 0.5), (2.2, 0.9, 0.8), "cap_blue", outline=0.016)
        box(r.nm("CntT"), (x, y - 0.04, 0.95), (2.4, 1.08, 0.1), "wood_light", outline=0.012)
        for k in range(5):
            box(r.nm("CntS"), (x - 0.88 + 0.44 * k, y - 0.47, 0.5), (0.2, 0.03, 0.76), "milk", outline=0.0)
        for sx in (-1, 1):
            for sy in (-0.42, 0.42):
                cyl(r.nm("SP"), (x + sx * 1.05, y + sy, 1.5), 0.055, 1.2, "milk", verts=10, outline=0.009)
        for k in range(7):  # 천막
            cxx = x - 1.17 + 0.39 * k
            col = "cap_blue" if k % 2 == 0 else "milk"
            box(r.nm("Aw"), (cxx, y, 2.2), (0.395, 1.42, 0.07), col, rot=(0.34, 0, 0), outline=0.011)
            ball(r.nm("AwF"), (cxx, y - 0.68, 1.93), 0.195, col, scale=(1, 0.3, 0.9), outline=0.009, sub=2)
            puff(r, cxx, y + 0.5, 2.46, 0.24, 1.2, 0.5)
        milk_bottle(r, x, y + 0.1, 2.3, 1.5)
        puff(r, x, y + 0.1, 3.32, 0.14, 1.1, 0.6)
        for k in range(4):
            milk_bottle(r, x - 0.86 + 0.3 * k, y - 0.28, 1.0, 0.78, ("cap_blue", "sled_red", "cheese", "cap_blue")[k])
        for k in range(3):  # 거품 얹은 우유 잔
            cyl(r.nm("Cup"), (x + 0.48 + 0.24 * k, y - 0.32, 1.1), 0.095, 0.18, ("strawb", "milk", "cheese")[k], verts=14, outline=0.008)
            ball(r.nm("CupF"), (x + 0.48 + 0.24 * k, y - 0.32, 1.2), 0.085, "snow", scale=(1, 1, 0.5), outline=0.004, sub=2)
        milk_can(r, x - 1.5, y - 0.4, 1.2)
        milk_can(r, x + 1.55, y - 0.25, 1.2)
        milk_can(r, x + 1.45, y - 0.72, 0.95)
        return
    before = names()
    box(r.nm("Cnt"), (x, y, 0.42), (2.1, 0.86, 0.74), "cap_dk", outline=0.016)
    box(r.nm("CntT"), (x + 0.1, y - 0.04, 0.84), (1.9, 1.0, 0.09), "frost_wood", outline=0.012)
    for sx, h in ((-1, 1.1), (1, 0.6)):
        cyl(r.nm("SP"), (x + sx * 1.0, y + 0.4, 0.8 + h / 2), 0.055, h, "frost_wood", verts=10, outline=0.009)
    tilt(before, Vector((x, y, 0.2)), (0.05, 0.14, 0.06))
    for k in range(5):
        box(r.nm("Aw"), (x - 0.74 + 0.37 * k, y + 0.2, 1.62 - 0.2 * k), (0.385, 1.2, 0.06), "cap_dk" if k % 2 == 0 else "frost_wall", rot=(0.36, 0.48, 0.06), outline=0.011)
    for dx, z, rr in ((-0.6, 1.78, 0.4), (0.0, 1.46, 0.42), (0.6, 1.1, 0.4)):
        puff(r, x + dx, y + 0.24, z, rr, 1.3, 0.5)
    icicles(r, x - 0.9, x + 0.5, y - 0.36, 1.2, 5, 0.9)
    before = names()
    milk_bottle(r, x + 0.95, y - 1.0, 0.1, 1.6, "cap_dk")
    tilt(before, Vector((x + 0.95, y - 1.0, 0.2)), (0.2, 1.4, 0.3))
    ice_sheet(r, x - 0.1, y - 1.15, 0.9, 0.36, 9)
    milk_can(r, x - 1.5, y - 0.5, 1.1, "frost_wall")
    ice_rock(r, x + 1.6, y + 0.3, 1.0)
    snow(r, ((-1.2, 0.3, 0.55), (0.2, 0.0, 0.5), (1.3, -0.3, 0.42)), x, y)


def obj_sled(loc, st, rng):
    """썰매 창고: 통나무 벽의 앞이 트인 창고, 안에서 나온 빨간 썰매와 선물 상자, 벽에 건 스키."""
    x, y = loc
    r = Ruin("Sled%d" % st, loc, 1.0, rng)
    body = [(-0.95, 0.4), (-1.06, 0.82), (-0.7, 0.62), (0.3, 0.62), (0.55, 1.12), (0.9, 1.16), (0.82, 0.4)]
    if st:
        box(r.nm("Base"), (x, y + 0.2, 0.08), (3.3, 1.9, 0.16), "stone", outline=0.013)
        box(r.nm("Back"), (x, y + 0.95, 0.85), (3.0, 0.14, 1.5), "wall_log", outline=0.014)
        for sg in (-1, 1):
            box(r.nm("Side"), (x + sg * 1.5, y + 0.2, 0.85), (0.16, 1.6, 1.5), "wall_log", outline=0.015)
            for k in range(5):  # 통나무 마구리
                cyl(r.nm("LogE"), (x + sg * 1.5, y - 0.64, 0.28 + 0.29 * k), 0.145, 0.16, "wood_light", verts=14, rot=(math.radians(90), 0, 0), outline=0.01)
        front(r, [(-1.6, 1.5), (0.0, 2.5), (1.6, 1.5)], x, y - 0.52, 0.16, "wall_log", 0.014)
        box(r.nm("In"), (x, y + 0.86, 0.84), (2.8, 0.05, 1.4), "wood_dark", outline=0.0)
        strips(r, [(-1.85, 1.42), (0.0, 2.62), (1.85, 1.42)], x, y + 0.1, 1.95, 0.13, "berry_dk")
        strips(r, [(-1.35, 1.75), (0.0, 2.62), (1.35, 1.75)], x, y + 0.14, 1.8, 0.14, "snow", 0.13, 0.012)
        snow_on_line(r, (-1.35, 1.75), (0, 2.62), x, y - 0.82, 6, 0.16, 0.12)
        snow_on_line(r, (0, 2.62), (1.35, 1.75), x, y - 0.82, 6, 0.16, 0.12)
        cyl(r.nm("SgD"), (x, y - 0.66, 1.96), 0.3, 0.08, "milk", verts=22, rot=(math.radians(90), 0, 0), outline=0.012)  # 눈꽃 간판
        for k in range(3):
            box(r.nm("Flk"), (x, y - 0.72, 1.96), (0.46, 0.03, 0.06), "cap_blue", rot=(0, math.radians(60 * k + 30), 0), outline=0.0)
        barn_lamp(r, x - 1.0, y - 0.74, 1.36, 1.15)
        barn_lamp(r, x + 1.0, y - 0.74, 1.36, 1.15)
        sx, sy = x - 0.1, y - 0.85  # 썰매
        for dy in (-0.36, 0.36):
            box(r.nm("Run"), (sx, sy + dy, 0.13), (2.0, 0.07, 0.07), "gold_trim", outline=0.008)
            for k in range(6):
                t = math.radians(-90 + 30 * k)
                ball(r.nm("RunC"), (sx - 1.0 - 0.26 * math.cos(t), sy + dy, 0.39 + 0.26 * math.sin(t)), 0.05, "gold_trim", outline=0.006, sub=2)
            for dx in (-0.55, 0.55):
                box(r.nm("RunP"), (sx + dx, sy + dy, 0.26), (0.08, 0.07, 0.24), "gold_trim", outline=0.006)
        front(r, body, sx, sy, 0.84, "sled_red", 0.016)
        box(r.nm("SlT"), (sx - 0.2, sy - 0.44, 0.52), (1.3, 0.03, 0.07), "gold_trim", outline=0.0)
        for dx, dy, z, s, c, q in ((-0.28, 0.06, 0.62, 0.42, "cap_blue", "milk"), (0.12, -0.12, 0.62, 0.36, "cheese", "sled_red"), (-0.1, 0.0, 1.02, 0.3, "strawb", "milk")):
            box(r.nm("Gift"), (sx + dx, sy + dy, z + s / 2), (s, s, s), c, rot=(0, 0, 0.2), outline=0.011)
            box(r.nm("GiftR"), (sx + dx, sy + dy, z + s / 2), (s * 0.24, s * 1.03, s * 1.03), q, rot=(0, 0, 0.2), outline=0.0)
        for k in range(2):  # 벽에 기댄 스키
            before = names()
            box(r.nm("Ski"), (x + 1.78 + 0.16 * k, y - 0.5, 0.78), (0.12, 0.05, 1.46), ("cheese", "cap_blue")[k], outline=0.009)
            tilt(before, Vector((x + 1.78 + 0.16 * k, y - 0.5, 0)), (-0.1, -0.12, 0))
        snow(r, ((-1.9, -0.4, 0.36),), x, y)
        return
    box(r.nm("Base"), (x, y + 0.2, 0.08), (3.3, 1.9, 0.16), "boulder", outline=0.013)
    front(r, [(-1.5, 0.1), (-1.5, 1.4), (-0.9, 1.5), (-0.6, 1.0), (0.0, 1.2), (0.5, 0.7), (1.5, 0.9), (1.5, 0.1)], x, y + 0.95, 0.16, "frost_wood", 0.015)
    box(r.nm("Side"), (x - 1.5, y + 0.2, 0.7), (0.16, 1.6, 1.2), "frost_wood", outline=0.015)
    box(r.nm("Side"), (x + 1.5, y + 0.5, 0.4), (0.16, 1.0, 0.7), "frost_wood", outline=0.015)
    box(r.nm("RfSl"), (x - 0.6, y + 0.1, 1.24), (2.1, 1.75, 0.13), "berry_dk", rot=(0.08, 0.44, 0.05), outline=0.018)
    for dx, dy, z, rr in ((-1.1, -0.2, 1.62, 0.5), (-0.5, -0.1, 1.36, 0.5), (0.0, -0.3, 1.1, 0.42)):
        puff(r, x + dx, y + dy, z, rr, 1.3, 0.5)
    icicles(r, x - 1.4, x - 0.2, y - 0.8, 1.26, 5, 1.0)
    before = names()
    sx, sy = x + 0.7, y - 0.8  # 파묻힌 썰매
    front(r, body, sx, sy, 0.84, "frost_red", 0.016)
    box(r.nm("Run"), (sx, sy - 0.36, 0.2), (2.0, 0.07, 0.07), "rust", outline=0.008)
    tilt(before, Vector((sx, sy, 0.2)), (0.1, -0.34, 0.1))
    for dx, t in ((-1.5, 0.5), (-1.1, 0.2)):
        box(r.nm("Ski"), (x + dx, y - 1.1, 0.1), (1.3, 0.12, 0.05), "frost_wall", rot=(0, 0, t), outline=0.009)
    ice_rock(r, x - 1.9, y - 0.4, 1.0)
    snow(r, ((0.2, -0.6, 0.6), (1.6, -0.4, 0.6), (-0.6, 0.2, 0.55), (0.4, -1.3, 0.34)), x, y)


# ───────── 집 3채 ─────────

def wall_caps(r, spots):
    """벽·선반 윗선에 쌓인 눈."""
    for lx, ly, z, rr in spots:
        puff(r, *r.q(lx, ly, z), rr, 1.2, 0.6)


def obj_dairy(loc, st, rng):
    """치즈 공방: 초콜릿빛 지붕 위 큰 치즈 조각, 옆 선반에 둥근 치즈."""
    s = SIZE["dairy"]
    if st:
        h = Home("DairyNew", loc, s, "wall_butter", "cocoa_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("boulder")
        roof_snow(h)
        p = q(-0.2, -0.42, h.top + 0.3)  # 치즈 조각 간판
        before = names()
        front(r, [(-0.66, 0.0), (-0.66, 0.5), (0.72, 0.16), (0.72, 0.0)], p[0], p[1], 0.62, "cheese", 0.02)
        for o in v5.since(before):
            o.location.z += p[2]
        for dx, dz, rr in ((-0.42, 0.26, 0.1), (-0.12, 0.14, 0.075), (0.14, 0.17, 0.06), (-0.22, 0.34, 0.05)):
            cyl(r.nm("ChH"), (p[0] + dx, p[1] - 0.31, p[2] + dz), rr, 0.04, "cheese_dk", verts=16, rot=(math.radians(90), 0, 0), outline=0.0)
        tilt(before, Vector(p), (0, 0, math.radians(20)))
        for sy in (-0.46, 0.42):  # 치즈 선반
            b("RkP", 0.84, sy, 0.3, (0.07, 0.07, 0.86), "wood_dark", outline=0.009)
        for z in (0.02, 0.38, 0.74):
            b("RkS", 0.84, -0.02, z, (0.34, 1.06, 0.05), "wood_light", outline=0.009)
        for j, z in enumerate((0.13, 0.49)):
            for k in range(3):
                cyl(r.nm("Whl"), q(0.85, -0.34 + 0.32 * k, z), 0.15 * s, 0.17 * s, ("cheese", "sled_red", "milk")[(k + j) % 3], verts=20, outline=0.011)
        wall_caps(r, ((0.84, -0.3, 0.8, 0.22), (0.84, 0.0, 0.8, 0.24), (0.84, 0.3, 0.8, 0.22)))
        p = q(0.4, -0.95, 0)  # 우유 젓는 통
        cyl(r.nm("Chn"), (p[0], p[1], 0.36), 0.25, 0.66, "wood", verts=16, outline=0.013)
        for zz in (0.16, 0.56):
            cyl(r.nm("ChnR"), (p[0], p[1], zz), 0.262, 0.06, "tin", verts=16, outline=0.0)
        cyl(r.nm("ChnP"), (p[0], p[1], 0.9), 0.035, 0.6, "wood_light", verts=8, outline=0.006)
        p = q(0.68, -0.82, 0)
        milk_can(r, p[0], p[1], 1.1)
        h.pots(("flower_yellow", "flower_white", "flower_yellow"))
        return
    r = Ruin("DairyOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.9), (-0.2, 1.0), (0.1, 0.66), (0.5, 0.94)], color="frost_wall")
    r.wall("left", [(-0.5, 0.3), (0.0, 0.6), (0.5, 0.9)], color="frost_wall")
    r.wall("right", [(-0.5, 0.4), (0.0, 0.5), (0.5, 0.94)], color="frost_wall")
    r.wall("front", [(0.16, 0.4), (0.5, 0.5)], color="frost_wall")
    r.hole_back(0.0, 0.5)
    r.b("RoofSlab", -0.1, 0.24, 0.98, (0.9, 0.6, 0.07), "cocoa_dk", rot=(0.46, -0.2, 0.05), outline=0.018)
    r.b("RoofSlab", 0.84, -0.2, 0.12, (0.6, 0.5, 0.06), "cocoa_dk", rot=(0.14, 0.5, 0.2), outline=0.016)
    wall_caps(r, ((-0.2, 0.2, 1.12, 0.42), (0.1, 0.36, 1.1, 0.4), (-0.5, 0.2, 0.8, 0.24), (0.5, -0.1, 0.52, 0.2), (0.5, 0.3, 0.8, 0.22), (0.34, -0.5, 0.5, 0.2)))
    for lx, ly, c in ((-0.55, -0.95, "cheese_dk"), (0.5, -1.0, "frost_wall")):
        p = r.q(lx, ly, 0)
        cyl(r.nm("Whl"), (p[0], p[1], 0.2), 0.24, 0.24, c, verts=20, rot=(0.6, 0.3, 0), outline=0.012)
    icicles(r, loc[0] - 0.6, loc[0] + 0.4, loc[1] - 0.2, r.z0 + 0.95 * s, 5, 1.1)
    r.beam((-0.46, 0.3, 0.8), (0.3, -0.4, 0.14), thick=0.08, color="frost_wood")
    r.rubble(6, 4, 4)
    p = r.q(0.8, 0.4, 0)
    ice_rock(r, p[0], p[1], 1.1)
    house_snow(r, ((0.05, -0.1, 0.62), (-0.7, -0.3, 0.5), (0.2, -0.86, 0.4), (0.8, -0.5, 0.42)))


def obj_parlor(loc, st, rng):
    """아이스크림 가게: 분홍 벽에 민트 지붕, 지붕 위 세 덩이 아이스크림콘, 바깥 탁자."""
    s = SIZE["parlor"]
    if st:
        h = Home("ParlNew", loc, s, "wall_pink", "mintice_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        roof_snow(h, 0.34)
        p = q(-0.22, -0.4, h.top + 0.34)  # 큰 콘
        cone(r.nm("Cone"), (p[0], p[1], p[2] + 0.34), 0.07, 0.36, 0.86, "waffle", verts=18, outline=0.016)
        for k in range(3):
            cyl(r.nm("ConeL"), (p[0], p[1], p[2] + 0.2 + 0.2 * k), 0.14 + 0.085 * k, 0.035, "cheese_dk", verts=18, outline=0.0)
        for dx, dy, z, rr, c in ((-0.24, -0.1, 0.94, 0.36, "strawb"), (0.24, -0.06, 0.94, 0.36, "vanilla"), (0.0, -0.06, 1.36, 0.36, "mintice_roof")):
            ball(r.nm("Scoop"), (p[0] + dx, p[1] + dy, p[2] + z), rr, c, outline=0.016, sub=3)
        ball(r.nm("Cherry"), (p[0], p[1] - 0.06, p[2] + 1.78), 0.12, "sled_red", outline=0.01, sub=2)
        for k in range(9):  # 알록달록 가루
            t = 2.4 * k
            ball(r.nm("Spr"), (p[0] + 0.28 * math.cos(t) * (0.4 + 0.07 * k), p[1] - 0.36, p[2] + 1.36 + 0.24 * math.sin(t)), 0.03, ("cheese", "cap_blue", "strawb")[k % 3], outline=0.0, sub=1)
        for k in range(5):  # 차양
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "strawb" if k % 2 == 0 else "milk", rot=(math.radians(-25), 0, 0), outline=0.01)
        p = q(0.98, -0.3, 0)  # 탁자와 선디
        cyl(r.nm("TbL"), (p[0], p[1], 0.28), 0.06, 0.54, "tin", verts=10, outline=0.008)
        cyl(r.nm("TbT"), (p[0], p[1], 0.57), 0.46, 0.07, "milk", verts=24, outline=0.013)
        for k in range(3):
            t = 0.5 + 2.1 * k
            cyl(r.nm("Stl"), (p[0] + math.cos(t) * 0.76, p[1] + math.sin(t) * 0.76, 0.2), 0.17, 0.36, ("strawb", "mintice_roof", "cheese")[k], verts=14, outline=0.011)
        for dx, dy, c in ((-0.18, -0.12, "strawb"), (0.2, -0.04, "choco")):
            cone(r.nm("Gls"), (p[0] + dx, p[1] + dy, 0.73), 0.06, 0.12, 0.24, "glass", verts=14, outline=0.008)
            ball(r.nm("Scoop"), (p[0] + dx, p[1] + dy, 0.9), 0.13, c, outline=0.008, sub=2)
        h.pots(("flower_pink", "flower_white", "flower_pink"))
        return
    r = Ruin("ParlOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.7), (-0.1, 0.96), (0.2, 0.8), (0.5, 1.0)], color="frost_wall")
    r.wall("left", [(-0.5, 0.5), (0.1, 0.4), (0.5, 0.7)], color="frost_wall")
    r.wall("right", [(-0.5, 0.3), (0.0, 0.6), (0.5, 1.0)], color="frost_wall")
    r.wall("front", [(0.2, 0.5), (0.5, 0.36)], color="frost_wall")
    r.hole_back(0.2, 0.5)
    r.b("RoofSlab", -0.3, 0.2, 0.86, (0.9, 0.62, 0.07), "mintice_dk", rot=(0.42, 0.3, 0.08), outline=0.018)
    r.b("RoofSlab", -0.3, -0.84, 0.04, (0.66, 0.44, 0.06), "mintice_dk", rot=(0.18, -0.1, 0.4), outline=0.016)
    wall_caps(r, ((-0.4, 0.14, 1.06, 0.42), (-0.1, 0.36, 1.0, 0.4), (0.4, 0.48, 1.0, 0.26), (0.5, 0.0, 0.64, 0.2), (0.34, -0.5, 0.46, 0.2)))
    p = r.q(0.56, -0.92, 0)  # 떨어진 콘
    before = names()
    cone(r.nm("Cone"), (p[0], p[1], 0.4), 0.07, 0.36, 0.86, "waffle", verts=18, outline=0.016)
    for dx, z, c in ((-0.2, 0.98, "frost_wall"), (0.22, 0.96, "ice")):
        ball(r.nm("Scoop"), (p[0] + dx, p[1] - 0.05, z), 0.34, c, outline=0.016, sub=3)
    tilt(before, Vector((p[0], p[1], 0.3)), (0.5, 1.25, 0.2))
    icicles(r, loc[0] - 0.7, loc[0] + 0.3, loc[1] - 0.25, r.z0 + 0.86 * s, 5, 1.1)
    r.post(-0.46, -0.46, 0.8, 0.14)
    r.rubble(6, 4, 4)
    p = r.q(-0.82, 0.1, 0)
    ice_rock(r, p[0], p[1], 1.1)
    house_snow(r, ((0.0, -0.05, 0.6), (0.82, 0.1, 0.52), (-0.2, -0.9, 0.36), (-0.7, -0.5, 0.42)))


def obj_chief(loc, st, rng):
    """목장 촌장 집: 산딸기빛 지붕 위 큰 종탑, 만국기, 전구 두른 전나무 (마을에서 가장 크다)."""
    s = SIZE["chief"]
    if st:
        h = Home("ChiefNew7", loc, s, "wall_hall", "berry_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("stone")
        roof_snow(h, 0.36)
        tx, ty = 0.02, -0.16
        for dx in (-0.19, 0.19):
            for dy in (-0.2, 0.2):
                b("TwP", tx + dx, ty + dy, h.top + 0.62, (0.09, 0.09, 1.1), "milk", outline=0.012)
        b("TwB", tx, ty, h.top + 0.26, (0.62, 0.62, 0.34), "wall_hall", outline=0.015)
        b("TwT", tx, ty, h.top + 1.18, (0.68, 0.68, 0.1), "milk", outline=0.013)
        p = q(tx, ty, h.top + 0.8)  # 큰 종
        cone(r.nm("Bell"), p, 0.27 * s, 0.14 * s, 0.42 * s, "gold_trim", verts=20, outline=0.014)
        ball(r.nm("BellC"), (p[0], p[1], p[2] - 0.24 * s), 0.08 * s, "cheese_dk", outline=0.007, sub=2)
        p = q(tx, ty, h.top + 1.46)
        cone(r.nm("TwR"), p, 0.56 * s, 0.0, 0.5 * s, "berry_roof", verts=4, rot=(0, 0, math.radians(45)), outline=0.016)
        ball(r.nm("SnowC"), (p[0], p[1], p[2] + 0.1 * s), 0.23 * s, "snow", scale=(1, 1, 0.6), outline=0.011, sub=3)
        ball(r.nm("TwS"), (p[0], p[1], p[2] + 0.36 * s), 0.07 * s, "gold_trim", outline=0.008, sub=2)
        for k in range(2):
            b("Stair", -0.09, -0.68 - k * 0.12, -0.03 - k * 0.05, (0.84 + k * 0.14, 0.16, 0.09), "stone", outline=0.01)
        h.bunting(("sled_red", "cheese", "cap_blue", "milk"))
        p = q(0.94, -0.3, 0)  # 전구 두른 전나무
        cyl(r.nm("XTr"), (p[0], p[1], 0.22), 0.11, 0.44, "wood_dark", verts=10, outline=0.01)
        for k, (zz, rr) in enumerate(((0.72, 0.66), (1.2, 0.52), (1.62, 0.36))):
            cone(r.nm("XPine"), (p[0], p[1], zz), rr, 0.05, 0.72, "pine", verts=14, outline=0.015)
            for j in range(5):
                t = math.radians(-150 + 30 * j + 14 * k)
                ball(r.nm("XBal"), (p[0] + math.cos(t) * rr * 0.86, p[1] + math.sin(t) * rr * 0.86, zz - 0.28), 0.075, ("cheese", "sled_red", "lamp_on", "cap_blue")[(j + k) % 4], outline=0.006, sub=2)
        ball(r.nm("XStar"), (p[0], p[1], 2.06), 0.13, "gold_trim", outline=0.009, sub=1)
        for lx in (-0.44, 0.28):
            barn_lamp(r, *q(lx, -0.66, 0.56), 1.25)
        return
    r = Ruin("ChiefOld7", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.8), (-0.24, 1.1), (0.0, 0.9), (0.24, 1.12), (0.5, 0.9)], color="frost_wall")
    r.wall("left", [(-0.5, 0.5), (-0.1, 0.7), (0.5, 0.94)], color="frost_wall")
    r.wall("right", [(-0.5, 0.4), (0.1, 0.72), (0.5, 1.0)], color="frost_wall")
    r.wall("front", [(0.16, 0.6), (0.34, 0.4), (0.5, 0.52)], color="frost_wall")
    r.hole_back(0.06, 0.56)
    r.b("RoofSlab", -0.2, 0.2, 1.06, (0.9, 0.62, 0.07), "berry_dk", rot=(0.46, -0.14, 0.05), outline=0.018)
    r.b("RoofSlab", 0.84, -0.1, 0.14, (0.64, 0.54, 0.06), "berry_dk", rot=(0.14, 0.52, 0.2), outline=0.016)
    wall_caps(r, ((-0.36, 0.16, 1.22, 0.46), (0.02, 0.3, 1.2, 0.46), (-0.5, 0.3, 0.9, 0.26), (0.5, 0.3, 0.9, 0.26), (0.5, -0.2, 0.6, 0.22), (0.24, -0.5, 0.6, 0.22)))
    p = r.q(0.34, -0.98, 0)  # 떨어진 종
    cone(r.nm("Bell"), (p[0], p[1], 0.34), 0.42, 0.2, 0.62, "cheese_dk", verts=20, rot=(0.5, 1.0, 0), outline=0.015)
    icicles(r, loc[0] - 0.8, loc[0] + 0.4, loc[1] - 0.3, r.z0 + 1.0 * s, 6, 1.2)
    r.beam((-0.46, 0.3, 0.86), (0.34, -0.4, 0.14), thick=0.09, color="frost_wood")
    r.post(0.46, -0.46, 0.8, 0.14)
    r.rubble(8, 5, 5)
    for lx, ly, f in ((-0.76, -0.2, 1.3), (0.94, 0.4, 1.1)):
        p = r.q(lx, ly, 0)
        ice_rock(r, p[0], p[1], f)
    house_snow(r, ((0.0, -0.1, 0.72), (0.84, -0.5, 0.5), (-0.5, -0.85, 0.46), (-0.8, 0.3, 0.5)))


OBJ_FUNCS = {"barn": turned(obj_barn), "windmill": turned(obj_windmill), "path": turned(obj_path), "fence": turned(obj_fence), "pasture": turned(obj_pasture),
             "stall": turned(obj_stall), "sled": turned(obj_sled), "dairy": obj_dairy, "parlor": obj_parlor, "chief": obj_chief}


# ───────── 마을 자리 갈아 끼우기 ─────────

def plan(iso, center):
    s = v3.Site()
    s.c = center
    s.at = {k: (center[0] + a, center[1] + b) for k, (a, b) in SPOT.items()}
    near = [l for l in iso.ROADS if min(math.dist(p, center) for p in l) < 4]
    s.at["path"] = v3.nearest_on_roads(near, s.at["path"])[1]
    print("V07 눈길", round(s.at["path"][0] - center[0], 2), round(s.at["path"][1] - center[1], 2), flush=True)
    return s


def quest_point(s, key, P2V):
    return P2V(*s.at[key], QUEST_Z[key])


def resident_points(s, P2V):
    return {rid: P2V(s.at[k][0] + da, s.at[k][1] + db) for rid, (k, da, db) in RESIDENT.items()}


def camera_points(s, P2V):
    a, b = s.c
    return [P2V(a + da, b + db, z) for da in (-7.6, 14.4) for db, z in ((-13.2, 0.0), (9.6, 3.2))]


def snow_pine():
    cyl("PTrunk", (0, 0, 0.35), 0.11, 0.7, "trunk", verts=8, outline=0.01)
    for k, (h, r) in enumerate([(1.0, 0.75), (1.55, 0.58), (2.0, 0.38)]):
        cone(f"PPine{k}", (0, 0, h), r, 0.05, 0.75, "pine", verts=10, outline=0.016)
        cone(f"PSnow{k}", (0, 0, h + 0.17), r * 0.74, 0.04, 0.6, "snow", verts=10, outline=0.009)


def snow_tree():
    cyl("PTrunk", (0, 0, 0.6), 0.13, 1.1, "trunk", verts=10, outline=0.012)
    ball("SLtop", (0, 0, 1.45), 0.72, "leaf_dark", outline=0.02)
    ball("SLside", (0.3, -0.3, 1.2), 0.48, "leaf_mid", outline=0.016)
    ball("SnowC0", (0.02, -0.04, 1.86), 0.58, "snow", scale=(1.08, 1.08, 0.64), outline=0.012, sub=3)
    ball("SnowC1", (0.36, -0.36, 1.5), 0.32, "snow", scale=(1.1, 1.1, 0.6), outline=0.01, sub=3)


def snow_bush():
    ball("Bush", (0, 0, 0.3), 0.38, "leaf", scale=(1.25, 1.0, 0.75), outline=0.014)
    ball("SnowC0", (0.0, -0.02, 0.5), 0.3, "snow", scale=(1.25, 1.0, 0.5), outline=0.01, sub=3)


def rebuild(iso, center):
    """섬에서 마을 7 자리만 새로 짓는다 (v6.rebuild 와 같은 흐름)."""
    P2W, W2P, inst = iso.P2W, iso.W2P, iso.inst
    before = names()
    rng = random.Random(707)
    s = plan(iso, center)
    ca, cb = center

    def north(a):
        return min(iso.RIVERS[1], key=lambda q: abs(q[0] - a))[1]

    def south(a):
        return min(iso.RIVERS[0], key=lambda q: abs(q[0] - a))[1]

    def mine(a, b):
        return -6.4 < a - ca < 14.6 and south(a) + 1.2 < b < north(a) - 1.2

    bpy.context.view_layer.update()
    fields = []
    for o in list(bpy.data.objects):  # 밭은 어느 마을 것이든 이 자리에 걸치면 걷는다
        if o.type == "MESH" and "Field" in o.name[:9]:
            pts = [W2P(*(o.matrix_world @ Vector(v)).xy) for v in o.bound_box]
            x0, x1, y0, y1 = min(p[0] for p in pts), max(p[0] for p in pts), min(p[1] for p in pts), max(p[1] for p in pts)
            if mine((x0 + x1) / 2, (y0 + y1) / 2):
                fields.append((x0, x1, y0, y1))
                print("V07 밭 걷음", o.name, round(x0 - ca, 1), round(y0 - cb, 1), flush=True)
                if not o.name.startswith("V07"):
                    bpy.data.objects.remove(o)
    for o in list(bpy.data.objects):
        if o.name.startswith("V07") and not o.name.startswith(("V07Plaza", "V07Stone")):
            bpy.data.objects.remove(o)
    ponds = set()
    for o in list(bpy.data.objects):
        if o.name.startswith("Pond") and o.name.endswith("Bank"):
            c = o.matrix_world @ (sum((Vector(v) for v in o.bound_box), Vector()) / 8)
            if mine(*W2P(c.x, c.y)):
                ponds.add(o.name[:-4])
                print("V07 연못 걷음", o.name, flush=True)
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
    for key in ("chief", "parlor", "dairy"):
        x, y = P2W(*s.at[key])
        door = W2P(x - 0.12 * SIZE[key], y - 1.15 * SIZE[key])
        edge = {"chief": (ca - 1.6, cb + 1.9), "parlor": (ca - 0.9, cb - 2.2), "dairy": (ca - 0.7, cb - 8.1)}[key]
        mid = ((door[0] + edge[0]) / 2 + 0.3, (door[1] + edge[1]) / 2 - (0.9 if key == "parlor" else 0.0))
        if key == "dairy":
            mid = (s.at[key][0] + 2.0, s.at[key][1] - 0.6)
        walks.append((key, [door, mid, edge], 0.85))
    for key, pts in {"barn": [(0.0, -1.7), (-0.9, -3.4), (-2.2, -5.0)], "windmill": [(0.0, -1.5), (-0.7, -3.2), (-0.6, -5.2)], "fence": [(0.0, -1.6), (-2.6, -2.2), (-4.6, -1.6)], "pasture": [(-2.6, 0.0), (-4.2, 1.0), (-5.6, 1.0)],
                     "stall": [(0.2, -0.4), (0.9, 1.4), (0.6, 3.0)], "sled": [(0.0, -1.6), (2.6, -1.2), (3.6, 0.4)]}.items():
        x, y = s.at[key]
        walks.append((key, [(x + a, y + b) for a, b in pts], 0.8))
    tx, ty = s.at["sled"]
    walks.append(("south", [(tx - 2.4, ty + 2.2), (tx + 0.2, ty + 2.6), (tx + 2.0, ty + 2.2)], 0.8))

    def on_walk(a, b, d):
        return any(iso.dist_to_polyline((a, b), p) < d for _, p, _ in walks)

    def snow_r(t):
        """눈밭 가장자리: 마을 땅 모양 (강가와 마을 6 쪽에서 멈춘다)."""
        c_, s_ = math.cos(t), math.sin(t)
        r_ = 1.0 / ((abs(c_ / 10.0) ** 3 + abs(s_ / 11.2) ** 3) ** (1 / 3))
        r_ *= 1 + 0.045 * math.sin(5 * t + 1.0) + 0.035 * math.sin(9 * t + 2.0)
        while r_ > 2:
            a, b = ca + 3.9 + c_ * r_, cb - 1.6 + s_ * r_
            if south(a) + 2.0 < b < north(a) - 2.0 and a - ca > -6.1 + 0.3 * math.sin(2.2 * b):
                break
            r_ -= 0.12
        return r_
    ring = [(math.tau * i / 150, snow_r(math.tau * i / 150)) for i in range(150)]
    iso.use_collection("BG")
    for name, grow, z, col in (("W7SnowRim", 0.16, 0.016, "snow_sh"), ("W7SnowTop", 0.0, 0.024, "snow_g")):  # 길·광장보다 낮게 깐다
        vi.poly(name, [P2W(ca + 3.9 + math.cos(t) * (q + grow), cb - 1.6 + math.sin(t) * (q + grow)) for t, q in ring], z, 0.02, col)

    def in_snow(a, b):
        da, db = a - ca - 3.9, b - cb + 1.6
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
        thin = tall and rng.random() < 0.45
        if kind in old_props or blocked(a, b, kind) or near < 3.6 or in_field or thin or on_walk(a, b, 1.2 if tall else 0.9) or (not tall and in_snow(a, b)):
            bpy.data.objects.remove(o)

    for name, pts, w in walks:
        iso.ribbon_plan(f"W7Walk{name}", iso.smooth(pts, 5), w, 0.034, "cobble")

    r = Ruin("W7Mid", P2W(ca, cb), 1.0, rng)  # 광장 가운데: 얼음 눈꽃 돌상

    def statue(loc, st, g):
        x, y = loc
        for rad, z, col in ((0.95, 0.16, "stone"), (0.62, 0.42, "boulder")):
            cyl(r.nm("Ring"), (x, y, z / 2 + 0.02), rad, z, col, verts=22, outline=0.014)
        cz = 1.42
        for k in range(6):
            t = math.radians(30 + 60 * k)
            c_, s_ = math.cos(t), math.sin(t)
            box(r.nm("FlA"), (x + c_ * 0.46, y, cz + s_ * 0.46), (0.92, 0.16, 0.15), "ice", rot=(0, -t, 0), outline=0.013)
            for sg in (-1, 1):
                u = t + sg * 0.9
                box(r.nm("FlB"), (x + c_ * 0.56 + math.cos(u) * 0.14, y, cz + s_ * 0.56 + math.sin(u) * 0.14), (0.34, 0.13, 0.1), "ice", rot=(0, -u, 0), outline=0.01)
            ball(r.nm("FlT"), (x + c_ * 0.94, y, cz + s_ * 0.94), 0.1, "snow", outline=0.008, sub=2)
        ball(r.nm("FlC"), (x, y - 0.06, cz), 0.2, "cap_blue", outline=0.012, sub=2)
        for dx, dy, rr in ((-0.5, -0.5, 0.2), (0.46, -0.52, 0.22), (0.0, -0.66, 0.18)):
            puff(r, x + dx, y + dy, 0.2, rr, 1.4, 0.6)
    v3.facing(statue)(P2W(ca, cb + 0.9), 1, rng)
    for t in (0.75, 2.4, 5.5):
        inst("lamp", ca + math.cos(t) * 3.1, cb + math.sin(t) * 3.0)
    inst("bench", ca - 1.5, cb - 2.8, rotz=math.pi / 4)

    iso.proto("snowpine", snow_pine)
    iso.proto("snowtree", snow_tree)
    iso.proto("snowbush", snow_bush)
    iso.use_collection("BG")
    placed = []
    for o in list(bpy.data.objects):  # 눈밭 안 나무는 눈 쌓인 나무로
        if o.name.startswith(("I_tree", "I_pine")):
            a, b = W2P(o.location.x, o.location.y)
            if mine(a, b):
                if 1.5 < a - ca < 13 and b - cb > 6.5:  # 저장탑·풍차 뒤로 겹쳐 보이는 나무
                    bpy.data.objects.remove(o)
                    continue
                placed.append((a, b))
                if in_snow(a, b):
                    o.instance_collection = iso.PROTO["snowpine" if rng.random() < 0.6 else "snowtree"]
    for da, db, f in ((-6.0, 1.6, 1.0), (1.9, 7.2, 1.05), (2.7, 4.6, 0.8), (13.2, 1.0, 1.0), (13.4, -7.4, 1.05), (12.9, -8.3, 0.8), (6.0, -8.0, 0.9), (4.6, -6.0, 0.8), (-6.1, -7.6, 1.0), (-0.6, -13.2, 0.85)):
        if not iso.near_road(ca + da, cb + db, 1.2):
            inst("snowpine", ca + da, cb + db, rotz=da, s=f)
            placed.append((ca + da, cb + db))
    for _ in range(1500):
        a, b = ca + rng.uniform(-6.2, 14.4), cb + rng.uniform(-13.5, 10.5)
        if not mine(a, b) or iso.near_road(a, b, 1.15) or iso.near_river(a, b, 2.0) or blocked(a, b, "fl", 0.05) or on_walk(a, b, 0.9) or math.hypot(a - ca, (b - cb) * 0.8) < 3.8:
            continue
        if any(math.dist((a, b), q) < 1.35 for q in placed):
            continue
        placed.append((a, b))
        u = rng.random()
        if not in_snow(a, b):
            inst(rng.choice(["fl_white", "fl_pink", "bush_white", "bush"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.75, 1.0))
        elif u < 0.2 and not blocked(a, b, "pine") and not iso.near_road(a, b, 1.7):
            inst("snowpine", a, b, rotz=rng.uniform(0, 6), s=rng.uniform(0.8, 1.1))
        elif u < 0.48:
            inst("snowbush", a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.75, 1.0))
        elif u < 0.66:
            x, y = P2W(a, b)
            snow(r, ((0, 0, rng.uniform(0.2, 0.34)),), x, y)
        elif u < 0.8:
            inst(rng.choice(["rock0", "rock1"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.6, 0.95))
        else:  # 눈이 녹아 드러난 풀 한 조각에 꽃
            pts = [P2W(a + math.cos(t) * 0.62 * (1 + 0.14 * math.sin(3 * t + a)), b + math.sin(t) * 0.74 * (1 + 0.12 * math.cos(4 * t))) for t in [math.tau * i / 20 for i in range(20)]]
            vi.poly(r.nm("Thaw"), pts, 0.03, 0.02, "meadow_n")
            inst(rng.choice(["fl_white", "fl_pink", "fl_yellow"]), a, b, rotz=rng.uniform(0, 3), s=0.72)

    for key in OBJECTS:
        for st in (0, 1):
            iso.use_collection(f"OBJ7_{key}_{st}")
            OBJ_FUNCS[key](P2W(*s.at[key]), st, random.Random(zlib.crc32(("V07" + key).encode())))
    iso.use_collection("BG")

    frng = random.Random(71)
    for name in sorted(names() - before):
        o = bpy.data.objects[name]
        if o.type != "MESH":
            continue
        if "Leaf" in name:
            if len(o.data.vertices) >= 42:
                ic.fluff(o, frng)
            for p in o.data.polygons:
                p.use_smooth = True
        elif any(t in name for t in ("SnowC", "SnowP", "SnowB", "SnowM", "Mist", "Scoop", "SiloT", "Cherry", "IceB")) and len(o.data.vertices) > 30:
            for p in o.data.polygons:
                p.use_smooth = True
    return s
