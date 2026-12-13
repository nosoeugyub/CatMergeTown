# 마을 3 들꽃 골짜기 — 복구 오브젝트 10개 (12-13). 마을 2(village02_iso.py)와 같은 방식: 파손(0)/복구(1)를 같은 카메라로 따로 렌더해 게임이 바꿔 끼운다.
# 설정: 긴 가뭄과 센 바람. 흙이 갈라지고 꽃이 말랐으며, 가벼운 것은 다 쓰러졌다 (마을 1 = 태풍, 마을 2 = 산사태).
# island_iso.py 가 섬을 다 만든 "뒤에" rebuild() 로 마을 3 자리만 갈아 끼운다.
#   → 나머지 섬의 나무·꽃 배치(난수 순서)가 그대로라 마을 1·2 그림을 다시 만들지 않아도 지도와 이어진다.
import math
import random
import zlib

import bpy
import village01_iso as vi
import village02_iso  # noqa: F401  (돌벽·천 등 마을 2 색을 같이 쓴다)
from mathutils import Matrix, Vector

ic, C = vi.ic, vi.C


# island_iso 가 vi 의 도형 함수를 빠른 판으로 바꿔 끼운다 → 부를 때마다 vi 것을 찾는다
def box(*a, **k): return vi.box(*a, **k)
def cyl(*a, **k): return vi.cyl(*a, **k)
def ball(*a, **k): return vi.ball(*a, **k)
def cone(*a, **k): return vi.cone(*a, **k)


Ruin, Home = vi.Ruin, vi.Home

for _k, _v in {"wall_butter": (0.99, 0.91, 0.66), "wall_blush": (0.99, 0.88, 0.86), "honey_roof": (0.94, 0.66, 0.28), "rose_roof": (0.93, 0.52, 0.62),
               "lagoon_roof": (0.36, 0.66, 0.66), "dry_soil": (0.76, 0.62, 0.42), "dry_crack": (0.52, 0.39, 0.25), "dry_stem": (0.74, 0.60, 0.34),
               "dry_leaf": (0.66, 0.56, 0.32), "honey": (0.97, 0.72, 0.22), "hive_white": (0.98, 0.95, 0.86), "hive_blue": (0.62, 0.80, 0.90),
               "petal_violet": (0.72, 0.60, 0.88), "petal_coral": (0.98, 0.56, 0.44), "petal_sky": (0.60, 0.78, 0.95), "sun_petal": (0.99, 0.78, 0.20),
               "sun_core": (0.46, 0.28, 0.14), "sack": (0.88, 0.76, 0.54), "curtain": (0.88, 0.36, 0.46), "curtain_old": (0.66, 0.46, 0.46),
               "blossom": (0.98, 0.74, 0.80), "blossom_lt": (0.99, 0.84, 0.87)}.items():
    C.setdefault(_k, _v)

PETALS = ("flower_pink", "flower_yellow", "flower_white", "petal_violet", "petal_coral")

OBJECTS = ["seed", "path", "bench", "press", "bee", "fair", "field", "bridge", "mill", "mayor"]
# 광장 중심(SITES V03)에서 평면 거리: a = 화면 오른쪽, b = 화면 위쪽 땅
SPOT = {"seed": (-5.6, 6.0), "press": (3.0, -8.2), "mayor": (2.6, 9.6), "mill": (7.5, 6.4), "bench": (5.9, -1.4),
        "fair": (-2.4, -8.6), "field": (-11.4, -10.0), "bee": (-12.0, 3.2), "bridge": (-8.2, -2.6), "path": (-4.6, 11.8)}
SIZE = {"seed": 1.4, "press": 1.4, "mayor": 1.62}
CLEAR = {"seed": 2.5, "press": 2.5, "mayor": 3.0, "mill": 2.3, "bench": 2.0, "fair": 3.0, "field": 3.9, "bee": 2.4, "bridge": 2.2, "path": 2.0}
QUEST_Z = {"seed": 3.0, "press": 3.0, "mayor": 3.8, "mill": 4.4, "bench": 2.2, "fair": 3.0, "field": 1.3, "bee": 1.6, "bridge": 1.5, "path": 2.4}
# 주민 자리 (건물 중심에서 평면 거리)
RESIDENT = {"N18": ("seed", -0.9, -2.6), "N19": ("press", -0.9, -2.6), "N20": ("fair", 0.4, -3.0), "N21": ("mayor", -1.0, -3.2), "N22": ("path", 1.9, -1.6),
            "N23": ("bench", -0.4, -2.1), "N24": ("bee", 1.4, -2.2), "N25": ("field", 3.4, 1.6)}
BROOK = [(-12.6, 9.8), (-9.6, 8.2), (-8.6, 4.6), (-8.4, 1.0), (-8.1, -2.6), (-7.0, -6.6), (-6.9, -10.6), (-7.6, -15.0), (-7.9, -19.0)]


# ───────── 공통 부품 ─────────

def flower(r, x, y, z, col, s=1.0, stem=0.2):
    """줄기 + 잎 + 동그란 꽃 (월드 좌표)."""
    box(r.nm("Stem"), (x, y, z + stem / 2), (0.025, 0.025, stem), "leaf_dark", outline=0.0)
    ball(r.nm("FlLf"), (x + 0.03, y - 0.02, z + 0.05), 0.07 * s, "leaf", scale=(1.3, 1, 0.6), outline=0.0, sub=1)
    ball(r.nm("Petal"), (x, y, z + stem), 0.085 * s, col, outline=0.005, sub=1)


def sunflower(r, x, y, z, h=1.1, s=1.0):
    """해바라기: 카메라(+x, -y)를 보는 얼굴."""
    box(r.nm("SunStem"), (x, y, z + h / 2), (0.05, 0.05, h), "leaf_dark", outline=0.006)
    for sg in (-1, 1):
        ball(r.nm("SunLf"), (x + sg * 0.12, y + sg * 0.06, z + h * 0.45), 0.12 * s, "leaf", scale=(1.3, 0.8, 0.4), outline=0.006, sub=1)
    f = Vector((0.6, -0.6, 0.45)).normalized()
    u = Vector((0.7071, 0.7071, 0))
    w = f.cross(u)
    c = Vector((x, y, z + h))
    for k in range(10):
        t = math.tau * k / 10
        ball(r.nm("SunPt"), tuple(c + (u * math.cos(t) + w * math.sin(t)) * 0.17 * s), 0.08 * s, "sun_petal", outline=0.006, sub=1)
    ball(r.nm("SunC"), tuple(c + f * 0.05), 0.13 * s, "sun_core", outline=0.006)


def crack_patch(r, x, y, rx, ry, n=9):
    """말라 갈라진 땅."""
    pts = [(x + math.cos(t) * rx * r.rng.uniform(0.85, 1.1), y + math.sin(t) * ry * r.rng.uniform(0.85, 1.1)) for t in [math.tau * i / 18 for i in range(18)]]
    vi.poly(r.nm("DrySoil"), pts, 0.055, 0.03, "dry_soil", outline=0.006)
    for _ in range(n):
        t, d = r.rng.uniform(0, math.tau), r.rng.uniform(0.0, 0.62)
        px, py = x + math.cos(t) * rx * d, y + math.sin(t) * ry * d
        a = r.rng.uniform(0, 3.1)
        ln = r.rng.uniform(0.3, 0.6) * min(rx, ry)
        box(r.nm("Crack"), (px, py, 0.06), (ln, 0.035, 0.012), "dry_crack", rot=(0, 0, a), outline=0.0)
        box(r.nm("Crack"), (px + math.cos(a) * ln * 0.45, py + math.sin(a) * ln * 0.45, 0.06), (ln * 0.6, 0.03, 0.012), "dry_crack", rot=(0, 0, a + 0.9), outline=0.0)


def withered(r, x, y, z=0.04, s=1.0):
    """고개 숙인 마른 꽃."""
    a = r.rng.uniform(0, math.tau)
    h = 0.26 * s
    box(r.nm("DryStem"), (x, y, z + h / 2), (0.03, 0.03, h), "dry_stem", rot=(0.25 * math.cos(a), 0.25 * math.sin(a), 0), outline=0.004)
    ball(r.nm("DryHead"), (x + 0.07 * math.cos(a), y + 0.07 * math.sin(a), z + h * 0.86), 0.06 * s, "dry_leaf", outline=0.004, sub=1)


def withered_ring(r, x, y, rx, ry, n):
    for k in range(n):
        t = math.tau * k / n + r.rng.uniform(-0.2, 0.2)
        withered(r, x + math.cos(t) * rx, y + math.sin(t) * ry, s=r.rng.uniform(0.8, 1.2))


def vine(r, a, b_, n, sag=0.0, s=0.1, cols=PETALS):
    """두 점 사이 잎과 꽃 줄 (월드 좌표)."""
    a, b_ = Vector(a), Vector(b_)
    for k in range(n):
        t = k / max(1, n - 1)
        p = a.lerp(b_, t)
        p.z -= sag * math.sin(math.pi * t)
        ball(r.nm("VineLf"), tuple(p), s, "leaf" if k % 3 else "leaf_dark", outline=0.007, sub=2)
        if k % 2 == 0:
            ball(r.nm("VinePt"), tuple(p + Vector((0.05, -0.07, 0.04)) * (s / 0.1)), s * 0.62, cols[(k // 2) % len(cols)], outline=0.005, sub=1)


def sack(r, lx, ly, z, color="sack", s=1.0, fill=None, lie=False):
    q = r.q(lx, ly, z)
    ball(r.nm("Sack"), q, 0.17 * r.s * s, color, scale=(1.0, 0.85, 1.15) if not lie else (1.35, 0.9, 0.7), outline=0.012)
    if fill:
        cyl(r.nm("SackRim"), (q[0], q[1], q[2] + 0.17 * r.s * s), 0.12 * r.s * s, 0.06 * r.s * s, color, verts=12, outline=0.008)
        ball(r.nm("SackFill"), (q[0], q[1], q[2] + 0.19 * r.s * s), 0.11 * r.s * s, fill, scale=(1, 1, 0.6), outline=0.006)


# ───────── 집 3채 ─────────

def obj_seed(loc, st, rng):
    """씨앗 가게: 버터색 벽·꿀색 지붕, 지붕 위 큰 해바라기, 씨앗 자루와 서랍장."""
    s = SIZE["seed"]
    x, y = loc
    if st:
        h = Home("SeedNew", loc, s, "wall_butter", "honey_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.dormer(0.22, "wall_butter", 0.34)
        c = Vector(q(-0.24, -0.46, h.top + 0.62))
        f, u = Vector((0.6, -0.6, 0.45)).normalized(), Vector((0.7071, 0.7071, 0))
        w = f.cross(u)
        for k in range(12):
            t = math.tau * k / 12
            ball(r.nm("SignPt"), tuple(c + (u * math.cos(t) + w * math.sin(t)) * 0.36), 0.15, "sun_petal", outline=0.012, sub=2)
        ball(r.nm("SignC"), tuple(c + f * 0.08), 0.27, "sun_core", outline=0.014)
        for k in range(5):  # 문 위 천막
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "leaf_roof" if k % 2 == 0 else "flower_white", rot=(math.radians(-25), 0, 0), outline=0.01)
        for lx, fill in ((0.28, "flower_yellow"), (0.46, "petal_coral"), (0.64, "leaf")):  # 씨앗 자루
            sack(r, lx, -0.82, 0.04, fill=fill)
        b("SeedShelf", 0.63, -0.1, 0.12, (0.2, 0.78, 0.3), "wood", outline=0.012)  # 씨앗 서랍장
        for k in range(4):
            for j in range(2):
                b("Drawer", 0.72, -0.38 + k * 0.19, 0.05 + j * 0.14, (0.03, 0.15, 0.11), "wood_light", outline=0.006)
                ball(r.nm("Knob"), q(0.74, -0.38 + k * 0.19, 0.05 + j * 0.14), 0.02 * s, "gold_trim", outline=0.0, sub=1)
        for k, dx in enumerate((-0.98, -0.78)):
            p = q(dx, -0.35 + k * 0.4, 0)
            sunflower(r, p[0], p[1], 0.0, 1.25 - 0.25 * k, 1.1)
        h.pots(("flower_yellow", "flower_white", "flower_yellow"))
        return
    r = Ruin("SeedOld", loc, s, rng)
    crack_patch(r, x - 0.1, y - 1.2, 1.5, 0.75)
    r.floor()
    r.wall("back", [(-0.5, 1.0), (-0.24, 1.1), (0.0, 0.94), (0.2, 0.6), (0.5, 0.8)])
    r.wall("left", [(-0.5, 0.6), (-0.1, 0.9), (0.2, 0.74), (0.5, 1.0)])
    r.wall("front", [(0.1, 0.4), (0.22, 0.6), (0.36, 0.5), (0.5, 0.72)])
    r.wall("right", [(-0.5, 0.72), (-0.2, 0.5), (0.1, 0.3), (0.5, 0.8)])
    r.bricks_on("back", [(-0.28, 0.6, 0.2, 0.2)])
    r.hole_back(0.18, 0.4)
    r.b("RoofSlab", -0.16, 0.26, 0.92, (0.86, 0.56, 0.07), "old_roof", rot=(0.5, 0.08, 0.05), outline=0.018)  # 한쪽만 남은 지붕
    r.b("RoofSlab", 0.8, -0.5, 0.06, (0.7, 0.46, 0.06), "old_roof", rot=(0.1, 0.35, 0.5), outline=0.016)  # 날아간 지붕
    r.b("Drawers", -0.12, 0.2, 0.28, (0.6, 0.24, 0.5), "wood", rot=(0, 0.1, 0.1), outline=0.014)  # 텅 빈 씨앗 서랍
    for k in range(3):
        for j in range(2):
            r.b("Hole", -0.28 + k * 0.17, 0.07, 0.18 + j * 0.22, (0.15, 0.03, 0.15), "hollow" if (k + j) % 2 else "wood_light", rot=(0, 0.1, 0.1), outline=0.006)
    c = Vector(r.q(-0.36, -1.0, -0.02))  # 떨어진 해바라기 간판 (문 앞)
    for k in range(12):
        if k in (2, 3, 8):
            continue
        t = math.tau * k / 12
        ball(r.nm("SignPt"), (c.x + math.cos(t) * 0.36, c.y + math.sin(t) * 0.36, c.z + 0.06), 0.14, "sun_petal", scale=(1, 1, 0.5), outline=0.01)
    ball(r.nm("SignC"), (c.x, c.y, c.z + 0.08), 0.27, "sun_core", scale=(1, 1, 0.45), outline=0.014)
    sack(r, 0.3, -0.84, -0.02, lie=True)
    sack(r, 0.1, -0.16, 0.12, lie=True)
    for k in range(16):  # 쏟아진 씨앗
        ball(r.nm("Seed"), r.q(0.46 + rng.uniform(-0.1, 0.24), -0.9 + rng.uniform(-0.14, 0.14), -0.12), 0.035 * s, rng.choice(["sun_core", "flower_yellow", "wood_light"]), outline=0.0, sub=1)
    r.beam((-0.5, -0.46, 0.5), (-0.1, -0.9, -0.06), thick=0.07)
    r.rubble(7, 6, 3)
    r.weeds(10, 3)
    for lx, ly in ((-0.95, -0.4), (-0.85, 0.1), (0.95, 0.1)):
        p = r.q(lx, ly, 0)
        withered(r, p[0], p[1], s=1.8)


def obj_press(loc, st, rng):
    """꽃잎 공방: 장미색 지붕, 큰 꽃 간판, 꽃잎 말리는 선반과 향수 병."""
    s = SIZE["press"]
    x, y = loc
    if st:
        h = Home("PressNew", loc, s, "wall_blush", "rose_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        c = Vector(q(0.06, -0.7, 1.12))
        for k in range(6):  # 벽 간판 꽃 (정면 = -y)
            t = math.tau * k / 6 + 0.5
            ball(r.nm("SignPt"), (c.x + math.cos(t) * 0.24, c.y, c.z + math.sin(t) * 0.24), 0.17, "petal_violet", scale=(1, 0.5, 1), outline=0.012)
        ball(r.nm("SignC"), (c.x, c.y - 0.08, c.z), 0.14, "flower_yellow", outline=0.01)
        b("Loft", -0.24, 0.0, h.top + 0.7, (0.34, 0.34, 0.46), "wall_blush", outline=0.014)  # 향기 나오는 작은 탑
        cone(r.nm("LoftCap"), q(-0.24, 0.0, h.top + 1.1), 0.34 * s, 0.0, 0.36 * s, "petal_violet", verts=4, rot=(0, 0, math.radians(45)), outline=0.014)
        cyl(r.nm("LoftWin"), q(-0.24, -0.16, h.top + 0.74), 0.09 * s, 0.04 * s, "glass", verts=14, rot=(math.radians(90), 0, 0), outline=0.01)
        for k in range(3):  # 꽃잎 말리는 채반 (오른쪽)
            b("Rack", 0.94, -0.1, 0.0 + k * 0.24, (0.5, 0.86, 0.04), "wood_light", outline=0.01)
            for j in range(9):
                ball(r.nm("DryPt"), q(0.94 + (j % 3 - 1) * 0.12, -0.36 + (j // 3) * 0.24, 0.05 + k * 0.24), 0.06 * s, PETALS[(k * 2 + j) % 5], scale=(1, 1, 0.5), outline=0.004, sub=1)
        for sx in (-1, 1):
            for sy in (-1, 1):
                b("RackLeg", 0.94 + sx * 0.18, -0.1 + sy * 0.38, 0.2, (0.05, 0.05, 0.72), "wood_dark", outline=0.006)
        for k, col in enumerate(("petal_violet", "flower_pink", "petal_sky")):  # 향수 병
            cyl(r.nm("Bottle"), q(0.3 + k * 0.15, -0.86, 0.0), 0.07 * s, 0.2 * s, col, verts=12, outline=0.008)
            ball(r.nm("Stopper"), q(0.3 + k * 0.15, -0.86, 0.14), 0.045 * s, "flower_white", outline=0.005, sub=1)
        h.bunting(("flower_pink", "flower_white", "petal_violet"))
        h.pots(("petal_violet", "flower_white", "flower_pink"))
        return
    r = Ruin("PressOld", loc, s, rng)
    crack_patch(r, x + 0.2, y - 1.2, 1.4, 0.7)
    r.floor()
    r.wall("back", [(-0.5, 0.7), (-0.3, 0.5), (0.0, 0.66), (0.2, 1.1), (0.5, 1.2)])
    r.wall("left", [(-0.5, 0.3), (0.0, 0.5), (0.5, 0.7)])
    r.wall("right", [(-0.5, 0.36), (-0.2, 0.7), (0.2, 0.94), (0.5, 1.2)])
    r.bricks_on("right", [(0.2, 0.4, 0.2, 0.2)])
    r.post(-0.48, -0.48, 0.9, 0.16)
    r.beam((-0.48, -0.46, 0.86), (0.4, 0.4, 1.06), thick=0.08)
    for sx in (-1, 1):  # 꽃잎 누르는 기계 (나사 프레스)
        r.b("PressPost", -0.08 + sx * 0.2, 0.04, 0.4, (0.08, 0.08, 0.76), "wood", outline=0.01)
    r.b("PressTop", -0.08, 0.04, 0.78, (0.62, 0.14, 0.1), "wood", rot=(0, 0.08, 0), outline=0.012)
    cyl(r.nm("Screw"), r.q(-0.08, 0.04, 0.58), 0.05 * s, 0.4 * s, "stone", verts=10, outline=0.008)
    r.b("PressPlate", -0.08, 0.04, 0.36, (0.4, 0.3, 0.06), "wood_light", outline=0.01)
    r.b("PressBed", -0.08, 0.04, 0.12, (0.5, 0.4, 0.14), "wood_dark", outline=0.01)
    p = r.q(0.4, -0.94, -0.06)
    for k in range(6):  # 떨어진 꽃 간판
        if k == 2:
            continue
        t = math.tau * k / 6
        ball(r.nm("SignPt"), (p[0] + math.cos(t) * 0.24, p[1] + math.sin(t) * 0.24, p[2] + 0.05), 0.16, "petal_violet", scale=(1, 1, 0.45), outline=0.01)
    ball(r.nm("SignC"), (p[0], p[1], p[2] + 0.1), 0.12, "flower_yellow", scale=(1, 1, 0.6), outline=0.008)
    r.b("Rack", 0.86, 0.1, 0.0, (0.5, 0.8, 0.04), "wood_light", rot=(0.1, 0.5, 0.2), outline=0.01)
    r.b("Rack", 0.94, -0.36, -0.06, (0.46, 0.7, 0.04), "wood_light", rot=(0, 0.1, 0.8), outline=0.01)
    r.b("RoofSlab", -0.7, -0.5, 0.1, (0.6, 0.44, 0.06), "roof_old", rot=(0.15, -0.5, 0.3), outline=0.016)
    r.rubble(7, 8, 3)
    r.weeds(12, 3)


def obj_mayor(loc, st, rng):
    """골짜기 시장 집: 마을에서 가장 큰 집. 물빛 지붕, 꽃시계 탑, 발코니 꽃바구니."""
    s = SIZE["mayor"]
    x, y = loc
    if st:
        h = Home("MayorNew", loc, s, "wall_cream", "lagoon_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("boulder")
        b("Tower", 0.0, -0.1, h.top + 0.62, (0.5, 0.5, 0.96), "wall_cream", outline=0.018)  # 꽃시계 탑
        for sx in (-1, 1):
            b("TowerPost", sx * 0.19, -0.34, h.top + 0.62, (0.06, 0.05, 0.96), "wood_dark", outline=0.008)
        cone(r.nm("TowerCap"), q(0.0, -0.1, h.top + 1.34), 0.48 * s, 0.0, 0.56 * s, "lagoon_roof", verts=4, rot=(0, 0, math.radians(45)), outline=0.018)
        ball(r.nm("TowerTop"), q(0.0, -0.1, h.top + 1.66), 0.07 * s, "gold_trim", outline=0.008)
        c = Vector(q(0.0, -0.35, h.top + 0.76))
        for k in range(10):
            t = math.tau * k / 10
            ball(r.nm("ClockPt"), (c.x + math.cos(t) * 0.3, c.y - 0.02, c.z + math.sin(t) * 0.3), 0.11, ("flower_pink", "flower_yellow")[k % 2], scale=(1, 0.5, 1), outline=0.008, sub=2)
        cyl(r.nm("ClockFace"), (c.x, c.y - 0.05, c.z), 0.25, 0.06, "flower_white", verts=20, rot=(math.radians(90), 0, 0), outline=0.01)
        box(r.nm("HandA"), (c.x, c.y - 0.1, c.z + 0.07), (0.035, 0.02, 0.15), "wood_dark", outline=0.0)
        box(r.nm("HandB"), (c.x + 0.06, c.y - 0.1, c.z), (0.12, 0.02, 0.035), "wood_dark", outline=0.0)
        b("Balcony", 0.28, -0.66, 0.5, (0.46, 0.26, 0.05), "wood_light", outline=0.012)  # 꽃 발코니
        vine(r, q(0.1, -0.76, 0.58), q(0.48, -0.76, 0.58), 6, s=0.12)
        for lx in (-0.5, 0.5):  # 처마 밑 꽃바구니
            p = q(lx, -0.72, 0.6)
            cone(r.nm("Basket"), p, 0.06, 0.16, 0.2, "wood", verts=12, outline=0.01)
            for k in range(5):
                t = math.tau * k / 5
                ball(r.nm("BasketPt"), (p[0] + math.cos(t) * 0.11, p[1] + math.sin(t) * 0.11, p[2] + 0.15), 0.085, PETALS[k], outline=0.006, sub=1)
        for k in range(2):  # 현관 계단
            b("Stair", -0.1, -0.74 - 0.12 * k, -0.08 - 0.06 * k, (0.56 + 0.1 * k, 0.2, 0.1), "stone", outline=0.01)
        h.pots(("petal_coral", "flower_white", "petal_coral"))
        h.side_flowers(("petal_violet", "flower_white", "flower_pink"))
        return
    r = Ruin("MayorOld", loc, s, rng)
    crack_patch(r, x, y - 1.5, 1.7, 0.8)
    r.floor()
    r.wall("back", [(-0.5, 1.2), (-0.2, 1.36), (0.1, 1.1), (0.3, 1.24), (0.5, 0.9)], color="wall_stone")
    r.wall("left", [(-0.5, 0.9), (-0.2, 0.7), (0.1, 1.1), (0.5, 1.2)], color="wall_stone")
    r.wall("right", [(-0.5, 0.8), (-0.3, 0.95), (0.0, 0.5), (0.3, 0.8), (0.5, 0.9)], color="wall_stone")
    r.wall("front", [(-0.5, 0.9), (-0.38, 0.84), (-0.3, 0.3)], color="wall_stone")
    r.wall("front", [(0.12, 0.3), (0.3, 0.7), (0.5, 0.8)], color="wall_stone")
    r.hole_back(-0.2, 0.7)
    r.b("RoofSlab", -0.12, 0.24, 1.2, (1.0, 0.6, 0.07), "old_roof", rot=(0.46, -0.06, 0.04), outline=0.018)
    r.b("TowerOld", 0.5, -1.0, 0.04, (0.8, 0.44, 0.44), "old_wall", rot=(0.1, 0.1, 0.35), outline=0.018)  # 쓰러진 시계탑
    p = r.q(0.06, -1.36, -0.08)
    cyl(r.nm("ClockOld"), p, 0.3, 0.08, "flower_white", verts=20, rot=(0.25, 0.1, 0), outline=0.014)
    box(r.nm("HandOld"), (p[0] + 0.05, p[1], p[2] + 0.06), (0.2, 0.04, 0.02), "wood_dark", rot=(0.25, 0.1, 0.6), outline=0.0)
    for k in range(6):
        t = math.tau * k / 10 + 0.4
        ball(r.nm("ClockPt"), (p[0] + math.cos(t) * 0.34, p[1] + math.sin(t) * 0.34, p[2] + 0.03), 0.1, ("flower_pink", "flower_yellow")[k % 2], scale=(1, 1, 0.5), outline=0.008)
    cone(r.nm("CapOld"), r.q(-0.5, -0.94, 0.0), 0.5 * s, 0.0, 0.5 * s, "ruin_roof", verts=4, rot=(0.5, 0.3, 0.3), outline=0.018)
    r.post(0.46, -0.46, 1.1, 0.08)
    r.beam((0.46, -0.46, 1.06), (-0.2, 0.1, 1.1), thick=0.09)
    r.rubble(8, 12, 3)
    r.weeds(14, 4)


# ───────── 그 밖의 과제 ─────────

def obj_mill(loc, st, rng):
    """풍차: 크림 탑·장미색 지붕, 끝이 분홍인 흰 날개 넷."""
    x, y = loc
    r = Ruin("Mill%d" % st, loc, 1.0, rng)
    f, u = Vector((0.7071, -0.7071, 0)), Vector((0.7071, 0.7071, 0))
    cyl(r.nm("MillBase"), (x, y, 0.2), 1.12, 0.4, "boulder", verts=18, outline=0.018)
    if st:
        cone(r.nm("MillTower"), (x, y, 1.85), 1.0, 0.68, 3.0, "mill_wall", verts=18, outline=0.02)
        cone(r.nm("MillCap"), (x, y, 3.8), 0.86, 0.06, 1.0, "rose_roof", verts=18, outline=0.018)
        ball(r.nm("MillTip"), (x, y, 4.34), 0.1, "gold_trim", outline=0.01)
        p = Vector((x, y, 1.5)) + f * 0.9
        box(r.nm("MillWin"), tuple(p), (0.32, 0.08, 0.36), "glass", rot=(0, 0, math.radians(45)), outline=0.016)
        box(r.nm("MillDoor"), (x - 0.1, y - 0.98, 0.72), (0.46, 0.08, 0.84), "wood_dark", rot=(0.1, 0, 0), outline=0.012)
        hub = Vector((x, y, 3.15)) + f * 0.92
        cyl(r.nm("MillHub"), tuple(hub), 0.17, 0.34, "wood_dark", verts=12, rot=(math.radians(90), 0, math.radians(45)), outline=0.01)
        for k in range(4):
            t = math.radians(25 + 90 * k)
            d = u * math.cos(t) + Vector((0, 0, math.sin(t)))
            n_ = -u * math.sin(t) + Vector((0, 0, math.cos(t)))
            q = hub + f * 0.16 + d * 0.98
            rot = (0, -t, math.radians(45))
            box(r.nm("MillArm"), tuple(q), (1.8, 0.07, 0.07), "wood_dark", rot=rot, outline=0.008)
            box(r.nm("MillSail"), tuple(q + n_ * 0.2 + d * 0.14), (1.4, 0.04, 0.38), "flower_white", rot=rot, outline=0.012)
            box(r.nm("MillSailTip"), tuple(q + n_ * 0.2 + d * 0.7), (0.28, 0.05, 0.38), "flower_pink", rot=rot, outline=0.01)
        for k in range(10):
            t = math.tau * k / 10
            px, py = x + math.cos(t) * 1.3, y + math.sin(t) * 1.3
            ball(r.nm("MillLeaf"), (px, py, 0.12), 0.17, "leaf", outline=0.008)
            ball(r.nm("MillFl"), (px + 0.05, py - 0.05, 0.28), 0.08, PETALS[k % 5], outline=0.005, sub=1)
        sack(r, 1.2, -0.95, 0.0, s=1.4)
        sack(r, 0.9, -1.25, 0.0, s=1.2)
        return
    crack_patch(r, x, y - 1.0, 1.7, 1.0)
    cone(r.nm("MillTower"), (x, y, 1.3), 1.0, 0.8, 1.9, "ruin_wall", verts=18, outline=0.02)
    cyl(r.nm("MillHole"), (x, y, 2.25), 0.72, 0.04, "hollow", verts=18, outline=0.0)
    for k in range(8):  # 들쭉날쭉 무너진 윗단
        t = math.tau * k / 8
        hz = (0.5, 0.2, 0.7, 0.36, 0.14, 0.56, 0.3, 0.8)[k]
        box(r.nm("MillEdge"), (x + math.cos(t) * 0.76, y + math.sin(t) * 0.76, 2.2 + hz / 2), (0.1, 0.56, hz), "ruin_wall", rot=(0, 0, t), outline=0.014)
    for dx, dz in ((0.2, 0.9), (-0.34, 1.5)):
        p = Vector((x, y, dz)) + f * 0.97 + u * dx
        box(r.nm("Peel"), tuple(p), (0.36, 0.06, 0.22), "brick", rot=(0, 0, math.radians(45)), outline=0.008)
    box(r.nm("MillDoor"), (x - 0.1, y - 0.96, 0.72), (0.46, 0.08, 0.84), "hollow", outline=0.012)
    cone(r.nm("CapOld"), (x - 1.35, y - 0.7, 0.4), 0.78, 0.06, 0.8, "ruin_roof", verts=18, rot=(0.6, -0.7, 0), outline=0.018)
    for dx, dy, a, tilt in ((1.0, -1.3, 0.5, 0.05), (0.2, -1.75, 2.3, 0.12), (1.45, 0.1, 1.5, -0.4)):  # 떨어진 날개
        box(r.nm("ArmOld"), (x + dx, y + dy, 0.14 + abs(tilt) * 0.6), (1.7, 0.07, 0.07), "wood_dark", rot=(0, tilt, a), outline=0.008)
        box(r.nm("SailOld"), (x + dx + 0.1, y + dy - 0.16, 0.12 + abs(tilt) * 0.6), (1.1, 0.34, 0.03), "sack", rot=(0.05, tilt, a + 0.06), outline=0.01)
    r.weeds(12, 0)


def obj_bench(loc, st, rng):
    """꽃 벤치: 장미 덩굴 정자 아래 벤치."""
    x, y = loc
    r = Ruin("Bench%d" % st, loc, 1.0, rng)
    cyl(r.nm("Pad"), (x, y, 0.05), 1.3, 0.08, "cobble" if st else "dry_soil", verts=26, outline=0.012)
    if st:
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(r.nm("Pole"), (x + sx * 0.82, y + 0.1 + sy * 0.5, 0.95), (0.1, 0.1, 1.8), "fence", outline=0.012)
            box(r.nm("Side"), (x + sx * 0.82, y + 0.1, 1.88), (0.1, 1.3, 0.1), "fence", outline=0.01)
        for k in range(5):
            box(r.nm("Slat"), (x, y - 0.42 + k * 0.26, 1.98), (2.0, 0.08, 0.07), "fence", outline=0.008)
        vine(r, (x - 1.0, y - 0.42, 2.06), (x + 1.0, y - 0.42, 2.06), 11, s=0.15, cols=("flower_pink", "flower_white", "petal_coral"))
        vine(r, (x + 0.9, y - 0.5, 2.06), (x + 0.9, y + 0.62, 2.06), 7, s=0.14, cols=("flower_pink", "petal_coral"))
        vine(r, (x - 0.84, y - 0.46, 0.2), (x - 0.84, y - 0.46, 1.9), 8, s=0.11, cols=("flower_pink", "flower_white"))
        vine(r, (x + 0.86, y - 0.46, 0.2), (x + 0.86, y - 0.46, 1.9), 8, s=0.11, cols=("petal_coral", "flower_white"))
        for k in range(3):
            box(r.nm("Seat"), (x, y - 0.1 + k * 0.13, 0.5), (1.25, 0.11, 0.06), "wood_light", outline=0.01)
        for k in range(2):
            box(r.nm("Back"), (x, y + 0.34, 0.7 + k * 0.18), (1.25, 0.06, 0.13), "wood_light", outline=0.01)
        for sx in (-1, 1):
            box(r.nm("Leg"), (x + sx * 0.5, y + 0.08, 0.28), (0.09, 0.44, 0.4), "wood_dark", outline=0.01)
        ball(r.nm("Cushion"), (x - 0.3, y + 0.04, 0.6), 0.17, "flower_pink", scale=(1.1, 1, 0.5), outline=0.01)
        for dx, dy in ((-1.15, -0.75), (1.15, -0.75)):
            cyl(r.nm("Pot"), (x + dx, y + dy, 0.2), 0.2, 0.32, "pot", verts=14, outline=0.01)
            ball(r.nm("PotLeaf"), (x + dx, y + dy, 0.46), 0.24, "leaf", outline=0.01)
            for k in range(4):
                t = math.tau * k / 4 + 0.4
                ball(r.nm("PotPt"), (x + dx + math.cos(t) * 0.14, y + dy + math.sin(t) * 0.14 - 0.04, 0.62), 0.08, PETALS[k], outline=0.005, sub=1)
        return
    for k in range(7):
        box(r.nm("Crack"), (x + rng.uniform(-0.8, 0.8), y + rng.uniform(-0.8, 0.8), 0.095), (rng.uniform(0.3, 0.6), 0.035, 0.01), "dry_crack", rot=(0, 0, rng.uniform(0, 3)), outline=0.0)
    box(r.nm("Pole"), (x - 0.82, y + 0.6, 0.8), (0.1, 0.1, 1.5), "old_wall", rot=(0, 0.12, 0), outline=0.012)
    box(r.nm("Pole"), (x + 0.82, y + 0.6, 0.5), (0.1, 0.1, 0.9), "old_wall", rot=(0.1, -0.2, 0), outline=0.012)
    r.beam((-0.64, 0.5, 1.28), (0.8, -0.3, -0.1), thick=0.09, color="old_wall")
    box(r.nm("Pole"), (x - 0.5, y - 0.95, 0.16), (1.5, 0.1, 0.1), "old_wall", rot=(0, 0, 0.4), outline=0.012)
    for k in range(3):  # 반으로 꺾인 벤치
        box(r.nm("SeatA"), (x - 0.34, y - 0.06 + k * 0.13, 0.36), (0.66, 0.11, 0.06), "old_wood", rot=(0, 0.42, 0), outline=0.01)
        if k != 1:
            box(r.nm("SeatB"), (x + 0.3, y - 0.06 + k * 0.13, 0.3), (0.62, 0.11, 0.06), "old_wood", rot=(0, -0.34, 0.1), outline=0.01)
    box(r.nm("Leg"), (x - 0.56, y + 0.08, 0.28), (0.09, 0.44, 0.4), "wood_dark", outline=0.01)
    box(r.nm("Leg"), (x + 0.56, y + 0.08, 0.24), (0.09, 0.44, 0.34), "wood_dark", rot=(0, 0.2, 0), outline=0.01)
    cyl(r.nm("PotOld"), (x + 1.05, y - 0.7, 0.2), 0.2, 0.32, "pot", verts=14, rot=(1.4, 0.2, 0.5), outline=0.01)
    ball(r.nm("SoilOld"), (x + 0.85, y - 0.95, 0.1), 0.16, "soil", scale=(1.2, 1, 0.5), outline=0.008)
    withered_ring(r, x, y, 1.2, 1.2, 11)


def hive(r, x, y, rot, cols, tip=0.0):
    """상자 벌통 (tip 이 있으면 넘어진 것)."""
    if tip:
        box(r.nm("Hive"), (x, y, 0.28), (0.62, 0.56, 0.5), cols[0], rot=(tip, 0.1, rot), outline=0.014)
        box(r.nm("HiveLid"), (x + 0.5, y - 0.45, 0.1), (0.72, 0.64, 0.08), "old_wood", rot=(0.15, 0.1, rot + 0.5), outline=0.012)
        return
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(r.nm("HiveLeg"), (x + sx * 0.22, y + sy * 0.2, 0.12), (0.08, 0.08, 0.24), "wood_dark", outline=0.008)
    for k in range(2):
        box(r.nm("Hive"), (x, y, 0.42 + k * 0.36), (0.62, 0.56, 0.34), cols[k % len(cols)], rot=(0, 0, rot), outline=0.014)
    box(r.nm("HiveLid"), (x, y, 1.0), (0.74, 0.68, 0.1), "honey_roof", rot=(0, 0, rot), outline=0.014)
    box(r.nm("HiveSlot"), (x, y - 0.29, 0.34), (0.28, 0.03, 0.06), "hollow", outline=0.0)


def bee(r, x, y, z):
    ball(r.nm("Bee"), (x, y, z), 0.075, "flower_yellow", scale=(1.35, 1, 1), outline=0.008)
    box(r.nm("BeeStr"), (x, y, z), (0.04, 0.16, 0.16), "wood_dark", outline=0.0)
    for sg in (-1, 1):
        ball(r.nm("BeeWing"), (x, y + sg * 0.05, z + 0.09), 0.055, "flower_white", scale=(0.8, 1.1, 0.6), outline=0.005, sub=1)


def obj_bee(loc, st, rng):
    """벌통: 상자 벌통 셋 + 짚 벌집 + 꿀병, 둘레에 꽃."""
    x, y = loc
    r = Ruin("Bee%d" % st, loc, 1.0, rng)
    if st:
        vi.poly(r.nm("BeeBed"), [(x + math.cos(t) * 1.75, y + math.sin(t) * 1.45) for t in [math.tau * i / 26 for i in range(26)]], 0.06, 0.04, "soil", outline=0.012)
        hive(r, x - 0.85, y + 0.1, 0.0, ("hive_white", "hive_blue"))
        hive(r, x + 0.05, y + 0.45, 0.0, ("flower_yellow", "hive_white"))
        hive(r, x + 0.95, y + 0.1, 0.0, ("hive_blue", "hive_white"))
        for k in range(4):  # 짚 벌집 (앞)
            cyl(r.nm("Skep"), (x + 0.1, y - 0.62, 0.2 + k * 0.14), 0.34 - 0.07 * k, 0.15, "straw", verts=18, outline=0.01)
        ball(r.nm("SkepTop"), (x + 0.1, y - 0.62, 0.74), 0.12, "straw", outline=0.01)
        ball(r.nm("SkepHole"), (x + 0.1, y - 0.95, 0.2), 0.09, "hollow", scale=(1, 0.4, 1), outline=0.0)
        for dx in (-0.75, -0.5):  # 꿀병
            cyl(r.nm("Honey"), (x + dx, y - 0.85, 0.17), 0.1, 0.22, "honey", verts=14, outline=0.01)
            cyl(r.nm("HoneyLid"), (x + dx, y - 0.85, 0.3), 0.11, 0.05, "flower_white", verts=14, outline=0.006)
        for k in range(26):
            t = math.tau * k / 26
            flower(r, x + math.cos(t) * 1.6, y + math.sin(t) * 1.3, 0.05, PETALS[k % 5], 1.15, 0.22)
        for dx, dy, z in ((-0.4, -0.5, 1.2), (0.55, -0.5, 1.05), (1.3, -0.3, 1.3), (-1.2, 0.3, 1.45)):
            bee(r, x + dx, y + dy, z)
        return
    crack_patch(r, x, y, 1.75, 1.4, 14)
    hive(r, x - 0.85, y + 0.2, 0.3, ("old_wall",), tip=1.3)
    hive(r, x + 0.7, y + 0.35, -0.5, ("ruin_wall",), tip=-0.9)
    for k in range(2):
        box(r.nm("HiveStand"), (x + 0.3 * k, y + 0.7, 0.16), (0.08, 0.08, 0.3), "wood_dark", rot=(0.2, 0.2 * k, 0), outline=0.008)
    for k in range(4):  # 쏟아진 벌집 틀
        box(r.nm("Frame"), (x - 0.2 + k * 0.28, y - 0.7 + 0.12 * (k % 2), 0.1), (0.42, 0.3, 0.05), "wood_light", rot=(0.1, 0.1, 0.5 * k), outline=0.01)
        box(r.nm("Comb"), (x - 0.2 + k * 0.28, y - 0.7 + 0.12 * (k % 2), 0.13), (0.32, 0.2, 0.03), "honey" if k == 1 else "dry_leaf", rot=(0.1, 0.1, 0.5 * k), outline=0.0)
    withered_ring(r, x, y, 1.6, 1.3, 15)


def obj_fair(loc, st, rng):
    """축제 무대: 둥근 나무 무대 + 꽃 아치 + 커튼 + 깃발 줄."""
    x, y = loc
    r = Ruin("Fair%d" % st, loc, 1.0, rng)
    R = 1.75
    if st:
        cyl(r.nm("Stage"), (x, y, 0.22), R, 0.44, "wood", verts=30, outline=0.02)
        cyl(r.nm("StageTop"), (x, y, 0.46), R * 0.97, 0.05, "wood_light", verts=30, outline=0.012)
        for k in range(9):
            ln = 2 * math.sqrt(max(0.05, (R * 0.93) ** 2 - (-1.4 + k * 0.35) ** 2))
            box(r.nm("Plank"), (x - 1.4 + k * 0.35, y, 0.49), (0.02, ln, 0.01), "wood", outline=0.0)
        for k in range(2):
            box(r.nm("Step"), (x, y - R - 0.1 - 0.22 * k, 0.28 - 0.14 * k), (1.0, 0.3, 0.14), "wood_dark", outline=0.012)
        for k in range(9):  # 뒤 커튼 (무대 뒤쪽 반원)
            t = math.radians(35 + 110 * k / 8)
            box(r.nm("Curtain"), (x + math.cos(t) * 1.5, y + math.sin(t) * 1.5, 1.3), (0.56, 0.1, 1.66), "curtain" if k % 2 else "flower_pink", rot=(0, 0, t - math.pi / 2), outline=0.014)
            ball(r.nm("Scallop"), (x + math.cos(t) * 1.5, y + math.sin(t) * 1.5 - 0.06, 2.14), 0.24, "flower_white", scale=(1, 0.7, 0.7), outline=0.012)
        for k in range(15):  # 앞 꽃 아치
            t = math.pi * k / 14
            p = (x + math.cos(t) * 1.55, y - 0.75, 0.5 + math.sin(t) * 2.0)
            ball(r.nm("ArchLeaf"), p, 0.19, "leaf" if k % 2 else "leaf_dark", outline=0.01)
            ball(r.nm("ArchPt"), (p[0] + 0.07, p[1] - 0.16, p[2] + 0.04), 0.12, PETALS[k % 5], outline=0.008, sub=2)
        for sx in (-1, 1):  # 등과 깃발 줄
            cyl(r.nm("LampPole"), (x + sx * 2.1, y - 1.0, 0.8), 0.05, 1.6, "lamp", verts=8, outline=0.008)
            ball(r.nm("LampGlow"), (x + sx * 2.1, y - 1.0, 1.68), 0.17, "lamp_light", outline=0.01)
            for k in range(6):
                t = (k + 0.5) / 6
                p = (x + sx * (2.1 - 0.55 * t), y - 1.0 + 0.2 * t, 1.6 + 0.7 * t - 0.2 * math.sin(math.pi * t))
                cone(r.nm("Flag"), p, 0.1, 0.0, 0.2, PETALS[k % 5], verts=3, rot=(math.radians(180), 0, 0), outline=0.006)
        cyl(r.nm("Drum"), (x - 0.5, y - 0.1, 0.68), 0.26, 0.36, "petal_coral", verts=16, outline=0.012)
        cyl(r.nm("DrumTop"), (x - 0.5, y - 0.1, 0.87), 0.265, 0.04, "flower_white", verts=16, outline=0.008)
        box(r.nm("Stool"), (x + 0.5, y + 0.1, 0.66), (0.34, 0.34, 0.34), "petal_violet", rot=(0, 0, 0.4), outline=0.012)
        return
    crack_patch(r, x, y, 2.1, 1.9, 14)
    cyl(r.nm("Stage"), (x, y, 0.16), R, 0.3, "old_wood", verts=30, outline=0.02)
    cyl(r.nm("StageTop"), (x, y, 0.32), R * 0.95, 0.04, "old_wall_dk", verts=30, outline=0.01)
    cyl(r.nm("StageHole"), (x + 0.4, y - 0.35, 0.35), 0.62, 0.02, "hollow", verts=9, outline=0.01)
    for k in range(7):
        a = rng.uniform(-0.5, 0.5)
        box(r.nm("PlankOld"), (x + rng.uniform(-1.0, 1.1), y + rng.uniform(-1.2, 0.6), 0.42 + 0.03 * k), (rng.uniform(0.6, 1.1), 0.17, 0.05), rng.choice(["old_wood", "wood", "wood_light"]), rot=(0.05, a * 0.4, a + 0.8), outline=0.01)
    for k, deg in enumerate((50, 90, 135)):  # 남은 커튼 기둥과 찢어진 천
        t = math.radians(deg)
        px, py = x + math.cos(t) * 1.5, y + math.sin(t) * 1.5
        box(r.nm("Pole"), (px, py, 1.1), (0.1, 0.1, 1.6 - 0.3 * k), "wood_dark", rot=(0.1 * k, 0.12, 0), outline=0.01)
        if k < 2:
            box(r.nm("Rag"), (px - 0.26, py - 0.04, 1.2), (0.5, 0.05, 0.95 - 0.3 * k), "curtain_old", rot=(0, 0.2 - 0.3 * k, t - math.pi / 2), outline=0.012)
    box(r.nm("RagFloor"), (x - 0.75, y - 0.6, 0.4), (1.0, 0.62, 0.06), "curtain_old", rot=(0.05, 0.05, 0.5), outline=0.012)
    for k in range(7):  # 떨어진 아치 조각
        t = math.pi * k / 12
        ball(r.nm("ArchOld"), (x + 0.9 + math.cos(t) * 0.9, y - 1.75 + math.sin(t) * 0.5, 0.16), 0.15, "dry_leaf", outline=0.01, sub=1)
    cyl(r.nm("Drum"), (x - 1.5, y - 1.55, 0.28), 0.26, 0.36, "petal_coral", verts=16, rot=(1.5, 0, 0.6), outline=0.012)
    withered_ring(r, x, y, 2.15, 1.95, 12)


def obj_field(loc, st, rng):
    """꽃밭 언덕: 색 띠로 핀 꽃밭 3단. 줄은 화면 가로(평면 a)로 달린다."""
    x, y = loc
    r = Ruin("Field%d" % st, loc, 1.0, rng)
    A, B = Vector((0.7071, 0.7071, 0)), Vector((-0.7071, 0.7071, 0))  # 평면 a·b 축

    def P(a, b, z):
        return Vector((x, y, z)) + A * a + B * b

    for k, (w, d, z) in enumerate(((3.2, 3.5, 0.14), (2.75, 2.45, 0.56), (2.1, 1.35, 0.98))):  # 계단 언덕 (뒤로 갈수록 높다)
        off = (0.0, 0.95, 1.95)[k]
        pts = [P(math.cos(t) * w, off + math.sin(t) * d, 0) for t in [math.tau * i / 34 for i in range(34)]]
        vi.poly(r.nm("Terrace"), [(p.x, p.y) for p in pts], z, 0.42, "soil" if st else "dry_soil", outline=0.016, side="boulder")
    rows = [(-2.95, 0.14, 1.4), (-2.4, 0.14, 2.0), (-1.85, 0.14, 2.45), (-1.05, 0.56, 1.5), (-0.55, 0.56, 2.0), (-0.02, 0.56, 2.3), (0.95, 0.98, 1.2), (1.45, 0.98, 1.65), (1.95, 0.98, 1.8), (2.45, 0.98, 1.6), (2.9, 0.98, 1.1)]
    cols = ("flower_pink", "flower_white", "flower_yellow", "petal_violet", "petal_sky", "flower_white", "petal_coral", "flower_yellow", "flower_pink", "petal_violet", "flower_white")
    for j, (b, z, half) in enumerate(rows):
        n = int(half * 2 / (0.27 if st else 0.5))
        for k in range(n + 1):
            p = P(-half + 2 * half * k / n, b + rng.uniform(-0.05, 0.05), z)
            if st:
                flower(r, p.x, p.y, p.z, cols[j], 1.5, 0.26)
            elif rng.random() < 0.8:
                withered(r, p.x, p.y, p.z, rng.uniform(0.9, 1.3))
    if st:
        for a in (-2.75, 2.75):  # 양쪽 해바라기
            p = P(a, -0.6, 0.1)
            sunflower(r, p.x, p.y, 0.14, 1.1, 1.2)
        p = P(0.0, 3.1, 0.5)  # 언덕 위 바람개비
        box(r.nm("PinPole"), (p.x, p.y, 1.55), (0.07, 0.07, 1.4), "fence", outline=0.008)
        f = Vector((0.7071, -0.7071, 0.1))
        for k in range(4):
            t = math.radians(45 + 90 * k)
            q = Vector((p.x, p.y, 2.25)) + f * 0.08 + (A * math.cos(t) + Vector((0, 0, math.sin(t)))) * 0.25
            ball(r.nm("Pin"), tuple(q), 0.2, ("petal_coral", "flower_white")[k % 2], scale=(0.9, 0.9, 0.9), outline=0.012)
        ball(r.nm("PinC"), tuple(Vector((p.x, p.y, 2.25)) + f * 0.28), 0.09, "flower_yellow", outline=0.008)
        return
    for _ in range(16):
        t, d = rng.uniform(0, math.tau), rng.uniform(0.1, 0.85)
        p = P(math.cos(t) * 2.6 * d, -1.0 + math.sin(t) * 2.0 * d, 0)
        z = 0.15 if (p - Vector((x, y, 0))).dot(B) < -1.6 else 0.57
        box(r.nm("Crack"), (p.x, p.y, z), (rng.uniform(0.4, 0.8), 0.04, 0.012), "dry_crack", rot=(0, 0, rng.uniform(0, 3)), outline=0.0)
    p = P(1.2, -2.2, 0.2)  # 엎어진 물뿌리개와 팻말
    cyl(r.nm("Can"), (p.x, p.y, 0.3), 0.2, 0.34, "hive_blue", verts=14, rot=(1.3, 0, 0.5), outline=0.012)
    q = P(-1.0, -2.4, 0)
    box(r.nm("SignP"), (q.x, q.y, 0.35), (0.07, 0.07, 0.6), "wood_dark", rot=(0.3, 0.2, 0), outline=0.008)
    box(r.nm("SignB"), (q.x - 0.06, q.y - 0.12, 0.66), (0.6, 0.06, 0.28), "wood_light", rot=(0.3, 0.25, math.radians(45)), outline=0.012)


def obj_bridge(loc, st, rng, ang):
    """무너진 다리: 개울 위 길. ang = 길 방향(월드)."""
    x, y = loc
    r = Ruin("Brg%d" % st, loc, 1.0, rng)
    d, n_ = Vector((math.cos(ang), math.sin(ang), 0)), Vector((-math.sin(ang), math.cos(ang), 0))
    N = 11
    for k in range(N):
        if not st and k in (4, 5, 6, 7):
            continue
        t = (k - (N - 1) / 2) * 0.3
        z = 0.2 + 0.3 * math.cos(t / 1.5 * math.pi / 2)
        tilt = 0.3 * math.sin(t / 1.5 * math.pi / 2)
        p = Vector((x, y, z if st else z * 0.8)) + d * t
        box(r.nm("Plank"), tuple(p), (0.28, 1.5, 0.08), ("wood_light" if k % 2 else "wood") if st else "old_wood",
            rot=(0 if st else rng.uniform(-0.15, 0.15), tilt, ang + (0 if st else rng.uniform(-0.15, 0.15))), outline=0.01)
    for sg in (-1, 1):
        pts = []
        for k, t in enumerate((-1.6, -0.8, 0.0, 0.8, 1.6)):
            z = 0.2 + 0.3 * math.cos(t / 1.6 * math.pi / 2)
            base = Vector((x, y, z)) + d * t + n_ * sg * 0.78
            if st or k in (0, 1, 4):
                box(r.nm("Post"), tuple(base + Vector((0, 0, 0.28))), (0.11, 0.11, 0.62), "fence" if st else "old_wood", rot=(0 if st else 0.25 * sg, 0 if st else 0.2, ang), outline=0.01)
            pts.append(base + Vector((0, 0, 0.56)))
        if st:
            for a, b in zip(pts, pts[1:]):
                v = b - a
                o = box(r.nm("Rail"), tuple((a + b) / 2), (v.length, 0.08, 0.08), "fence", outline=0.008)
                o.rotation_euler = v.to_track_quat("X", "Z").to_euler()
            vine(r, pts[0], pts[2], 6, 0.05, 0.1)
            vine(r, pts[2], pts[4], 6, 0.05, 0.1)
    if st:
        for sx in (-1, 1):
            for sg in (-1, 1):
                p = Vector((x, y, 0)) + d * sx * 2.0 + n_ * sg * 1.0
                ball(r.nm("EndLeaf"), (p.x, p.y, 0.14), 0.22, "leaf", outline=0.01)
                for k in range(3):
                    ball(r.nm("EndPt"), (p.x + (k - 1) * 0.12, p.y - 0.08, 0.34), 0.085, PETALS[(k + sx + sg) % 5], outline=0.006, sub=1)
        return
    for k in range(4):  # 물에 빠진 널
        p = Vector((x, y, 0.1)) + d * rng.uniform(-0.6, 0.6) + n_ * rng.uniform(-1.4, 1.0)
        box(r.nm("PlankFall"), tuple(p), (0.26, 1.2, 0.07), "old_wood", rot=(rng.uniform(-0.2, 0.2), 0.1, rng.uniform(0, 3)), outline=0.01)
    e = Vector((x, y, 0)) + d * 2.1
    for sg in (-1, 1):
        cone(r.nm("ConeSig"), tuple(e + n_ * sg * 0.7 + Vector((0, 0, 0.26))), 0.17, 0.02, 0.5, "cone_orange", verts=10, outline=0.008)
    box(r.nm("TapeSig"), tuple(e + Vector((0, 0, 0.42))), (0.04, 1.4, 0.08), "tape", rot=(0, 0, ang), outline=0.0)


def obj_path(loc, st, rng, ang):
    """들꽃 길: 길 위 꽃 아치와 양옆 꽃 띠. ang = 길 방향(월드)."""
    x, y = loc
    r = Ruin("Path%d" % st, loc, 1.0, rng)
    d, n_ = Vector((math.cos(ang), math.sin(ang), 0)), Vector((-math.sin(ang), math.cos(ang), 0))
    if st:
        for sg in (-1, 1):
            for k in range(13):
                p = Vector((x, y, 0.1)) + d * (k - 6) * 0.36 + n_ * sg * (0.98 + 0.06 * (k % 2))
                ball(r.nm("SideLeaf"), tuple(p), 0.2, "leaf" if k % 2 else "leaf_dark", outline=0.009)
                for j in range(2):
                    ball(r.nm("SidePt"), (p.x + 0.07 - 0.14 * j, p.y - 0.08 + 0.1 * j, 0.3), 0.09, PETALS[(k + j * 2) % 5], outline=0.006, sub=1)
            box(r.nm("ArchPost"), tuple(Vector((x, y, 0.8)) + n_ * sg * 1.0), (0.11, 0.11, 1.5), "fence", rot=(0, 0, ang), outline=0.01)
        for k in range(17):
            t = math.pi * k / 16
            p = Vector((x, y, 1.2 + math.sin(t) * 1.05)) + n_ * math.cos(t) * 1.04
            ball(r.nm("ArchLeaf"), tuple(p), 0.18, "leaf" if k % 2 else "leaf_dark", outline=0.01)
            ball(r.nm("ArchPt"), (p.x + 0.1, p.y - 0.12, p.z + 0.06), 0.11, PETALS[k % 5], outline=0.007, sub=2)
        for k in range(5):  # 디딤돌
            p = Vector((x, y, 0.06)) + d * (k - 2) * 0.75 + n_ * (0.16 if k % 2 else -0.16)
            cyl(r.nm("StepSt"), tuple(p), 0.24, 0.06, "stone", verts=9, outline=0.008)
        return
    crack_patch(r, x, y, 1.6, 1.5, 12)
    r.beam((-1.1, -0.2, 0.1), (1.0, 0.35, 0.25), thick=0.34, color="trunk")  # 길을 막은 마른 나무
    for k, (a, b) in enumerate((((0.2, 0.1, 0.2), (0.5, -0.8, 0.7)), ((0.5, 0.2, 0.2), (1.0, 1.0, 0.8)), ((-0.4, 0.0, 0.2), (-0.7, 0.7, 0.8)), ((0.85, 0.3, 0.2), (1.5, 0.2, 0.75)))):
        r.beam(a, b, thick=0.13 - 0.01 * k, color="trunk")
    for sg in (-1, 1):  # 꺾인 아치 기둥
        p = Vector((x, y, 0.4)) + n_ * sg * 1.05 - d * 1.0
        box(r.nm("ArchOld"), tuple(p), (0.11, 0.11, 0.8), "old_wall", rot=(0.3 * sg, 0.2, ang), outline=0.01)
    for dx, dy in ((-0.9, -0.95), (0.55, -1.15), (1.35, -0.6)):  # 바람에 굴러온 마른 덤불
        ball(r.nm("Tumble"), (x + dx, y + dy, 0.26), 0.28, "dry_leaf", outline=0.014, sub=1)
        for j in range(5):
            box(r.nm("Twig"), (x + dx, y + dy, 0.27), (0.66, 0.025, 0.025), "dry_stem", rot=(rng.uniform(0, 3), rng.uniform(0, 3), rng.uniform(0, 3)), outline=0.0)
    for sg in (-1, 1):
        for k in range(7):
            p = Vector((x, y, 0.04)) + d * (k - 3) * 0.6 + n_ * sg * 1.1
            withered(r, p.x, p.y, s=1.1)


def facing(fn):
    """다 만든 뒤 화면(카메라 = +x, -y 쪽)을 정면으로 보게 45도 돌린다."""
    def f(loc, st, rng):
        before = set(o.name for o in bpy.data.objects)
        fn(loc, st, rng)
        c = Matrix.Translation((loc[0], loc[1], 0))
        m = c @ Matrix.Rotation(math.radians(45), 4, "Z") @ c.inverted()
        for name in set(o.name for o in bpy.data.objects) - before:
            o = bpy.data.objects[name]
            o.matrix_basis = m @ o.matrix_basis
    return f


OBJ_FUNCS = {"seed": obj_seed, "press": obj_press, "mayor": obj_mayor, "mill": obj_mill, "bench": facing(obj_bench), "bee": obj_bee, "fair": facing(obj_fair),
             "field": obj_field, "bridge": obj_bridge, "path": obj_path}


# ───────── 마을 자리 갈아 끼우기 ─────────

def nearest_on_roads(roads, p):
    """길 위에서 p 에 가장 가까운 점과 방향 (평면)."""
    best = None
    for line in roads:
        for i in range(len(line) - 1):
            (ax, ay), (bx, by) = line[i], line[i + 1]
            for k in range(6):
                t = k / 6
                q = (ax + (bx - ax) * t, ay + (by - ay) * t)
                dd = math.dist(p, q)
                if best is None or dd < best[0]:
                    best = (dd, q, (bx - ax, by - ay))
    return best


class Site:
    """자리 계산 결과 (평면)."""


def plan(center, roads, smooth, inside):
    s = Site()
    s.c = center
    s.at = {k: (center[0] + a, center[1] + b) for k, (a, b) in SPOT.items()}
    s.brook = smooth([(center[0] + a, center[1] + b) for a, b in BROOK], 7)
    s.brook = s.brook[:sum(1 for q in s.brook if inside(*q)) + 2]  # 바다에 막 닿은 데서 멈춘다
    s.ang = {}
    near = [l for l in roads if min(math.dist(p, center) for p in l) < 4]
    _, s.at["path"], s.ang["path"] = nearest_on_roads(near, s.at["path"])
    # 개울과 길이 만나는 점
    _, s.at["bridge"], s.ang["bridge"] = min((nearest_on_roads(near, q) for q in s.brook if q[1] < center[1] + 2), key=lambda v: v[0])
    return s


def quest_point(s, key, P2V):
    return P2V(*s.at[key], QUEST_Z[key])


def resident_points(s, P2V):
    return {rid: P2V(s.at[k][0] + da, s.at[k][1] + db) for rid, (k, da, db) in RESIDENT.items()}


def camera_points(s, P2V):
    """마을 그림이 담을 범위."""
    a, b = s.c
    return [P2V(a + da, b + db, z) for da in (-15.0, 10.2) for db, z in ((-16.0, 0.0), (15.2, 2.0))]


def blossom_tree():
    cyl("PTrunk3", (0, 0, 0.6), 0.14, 1.1, "trunk", verts=10, outline=0.012)
    ball("SL3top", (0, 0, 1.5), 0.74, "blossom", outline=0.02)
    ball("SL3side", (0.34, -0.3, 1.22), 0.5, "blossom_lt", outline=0.016)
    ball("SL3side2", (-0.36, 0.1, 1.25), 0.48, "blossom", outline=0.016)


def rebuild(iso, center):
    """island_iso 모듈(iso)의 섬에서 마을 3 자리만 새로 짓는다. 섬 나머지는 건드리지 않는다."""
    P2W, W2P, inst = iso.P2W, iso.W2P, iso.inst
    before = set(o.name for o in bpy.data.objects)
    rng = random.Random(303)
    s = plan(center, iso.ROADS, iso.smooth, iso.inside_island)
    ca, cb = center

    # 1) 예전 마을 3 집·창고·잔해를 치운다 (광장 돌은 남긴다)
    for o in list(bpy.data.objects):
        if o.name.startswith("V03") and not o.name.startswith(("V03Plaza", "V03Stone")):
            bpy.data.objects.remove(o)

    def blocked(a, b, kind, pad=0.0):
        tall = kind.startswith(("tree", "pine"))
        for k, (x, y) in s.at.items():
            rr = CLEAR[k] + pad
            if math.hypot(a - x, (b - y) * 0.8) < rr + (0.5 if tall else 0.0):
                return True
            if tall and abs(a - x) < rr and 0 < y - b < rr + 3.4:  # 바로 앞 나무가 건물을 가리지 않게
                return True
        return iso.dist_to_polyline((a, b), s.brook) < (1.7 if tall else 1.15)

    old_props = ("debris", "tape", "weeds", "barrel", "crates", "planter", "lamp", "cart")
    for o in list(bpy.data.objects):
        if not o.name.startswith("I_"):
            continue
        a, b = W2P(o.location.x, o.location.y)
        if not (ca - 18 < a < ca + 13 and cb - 22 < b < cb + 19):
            continue
        kind = o.name[2:].split(".")[0]
        near = math.hypot(a - ca, (b - cb) * 0.8)
        if (kind in old_props and near < 13) or blocked(a, b, kind) or near < 3.6:
            bpy.data.objects.remove(o)

    # 2) 바닥: 개울, 문 앞 길, 광장 꽃 화단
    iso.use_collection("BG")
    iso.ribbon_plan("W3Bank", [q for q in s.brook if iso.inside_island(*q, 1.4)], 2.5, 0.036, "beach")
    iso.ribbon_plan("W3Brook", s.brook, 1.65, 0.046, "water")
    for k, q in enumerate(s.brook[2:-8:3]):  # 개울가 돌과 갈대
        side = 1 if k % 2 else -1
        if math.dist(q, s.at["bridge"]) < 2.4:
            continue
        inst("rock0" if k % 3 else "reeds", q[0] + side * 1.15, q[1] + rng.uniform(-0.3, 0.3), rotz=rng.uniform(0, 3), s=rng.uniform(0.55, 0.8))
    for key in ("seed", "press", "mayor"):
        x, y = P2W(*s.at[key])
        door = W2P(x - 0.12 * SIZE[key], y - 1.15 * SIZE[key])
        edge = (ca + (door[0] - ca) * 0.42, cb + (door[1] - cb) * 0.42)
        iso.ribbon_plan(f"W3Walk{key}", iso.smooth([door, ((door[0] + edge[0]) / 2 + 0.3, (door[1] + edge[1]) / 2), edge], 4), 0.85, 0.034, "cobble")
    for key in ("bench", "fair"):
        a, b = s.at[key]
        edge = (ca + (a - ca) * 0.35, cb + (b - cb) * 0.35)
        iso.ribbon_plan(f"W3Walk{key}", iso.smooth([(a, b + (1.4 if key == "fair" else 0)), edge], 4), 0.85, 0.034, "cobble")
    r = Ruin("W3Bed", P2W(ca, cb), 1.0, rng)
    cx, cy = P2W(ca, cb)
    for k, (rad, z, col) in enumerate(((0.95, 0.16, "stone"), (0.8, 0.2, "soil"))):  # 광장 가운데 둥근 화단
        cyl(r.nm("Ring"), (cx, cy, z / 2 + 0.02), rad, z, col, verts=22, outline=0.014 if k == 0 else 0.0)
    ball(r.nm("BedLeaf"), (cx, cy, 0.5), 0.5, "leaf", scale=(1.2, 1.2, 0.8), outline=0.014)
    for k in range(9):
        t = math.tau * k / 9
        ball(r.nm("BedFl"), (cx + math.cos(t) * 0.62, cy + math.sin(t) * 0.62, 0.32), 0.1, ("flower_white", "flower_pink", "flower_yellow")[k % 3], outline=0.006, sub=1)
    for t in (0.35, 2.6, 5.0):  # 광장 가로등
        inst("lamp", ca + math.cos(t) * 3.1, cb + math.sin(t) * 3.0)
    inst("bench", ca - 1.2, cb - 2.9, rotz=math.pi / 4)

    # 3) 꽃나무·들꽃 (골짜기 느낌). 꽃나무 원형은 장면에서 뺀다
    iso.proto("tree_blossom", blossom_tree)
    iso.use_collection("BG")
    ponds = []  # 섬 전체를 만들 때 놓인 연못 (평면 중심·반지름)
    for o in bpy.data.objects:
        if o.name.startswith("Pond") and o.name.endswith("Bank"):
            pts = [W2P(v.co.x, v.co.y) for v in o.data.vertices]
            xs, ys = [q[0] for q in pts], [q[1] for q in pts]
            ponds.append(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, (max(xs) - min(xs)) / 2 + 0.5, (max(ys) - min(ys)) / 2 + 0.5))
    placed = []
    for o in list(bpy.data.objects):  # 마을 안 나무 일부를 꽃나무로
        if o.name.startswith("I_tree"):
            a, b = W2P(o.location.x, o.location.y)
            if ca - 16 < a < ca + 12 and cb - 18 < b < cb + 17:
                placed.append((a, b))
                if rng.random() < 0.34:
                    o.instance_collection = iso.PROTO["tree_blossom"]
    for _ in range(1500):
        a, b = ca + rng.uniform(-15, 10), cb + rng.uniform(-16, 15)
        if not iso.inside_island(a, b, 2.4) or iso.near_road(a, b, 1.15) or blocked(a, b, "fl", 0.1) or math.hypot(a - ca, (b - cb) * 0.8) < 3.8:
            continue
        if any(((a - x) / rx) ** 2 + ((b - y) / ry) ** 2 < 1 for x, y, rx, ry in ponds):
            continue
        if any(math.dist((a, b), q) < 1.35 for q in placed):
            continue
        placed.append((a, b))
        if rng.random() < 0.82:
            inst(rng.choice(["fl_pink", "fl_white", "fl_yellow"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.8, 1.15))
        else:
            inst(rng.choice(["bush_pink", "bush_white", "bush_yellow"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.7, 0.95))

    # 4) 과제 10개 × 파손/복구
    for key in OBJECTS:
        for st in (0, 1):
            iso.use_collection(f"OBJ3_{key}_{st}")
            org = random.Random(zlib.crc32(("V03" + key).encode()))
            loc = P2W(*s.at[key])
            if key in s.ang:
                wx, wy = P2W(*s.ang[key])
                OBJ_FUNCS[key](loc, st, org, math.atan2(wy, wx))
            else:
                OBJ_FUNCS[key](loc, st, org)
    iso.use_collection("BG")

    # 5) 새로 만든 나무·덤불만 손그림 잎 뭉치로 (섬의 다른 나무는 이미 끝났다)
    frng = random.Random(31)
    for name in sorted(set(o.name for o in bpy.data.objects) - before):
        o = bpy.data.objects[name]
        if o.type == "MESH" and (name.startswith("SL3") or "Leaf" in name):
            if len(o.data.vertices) >= 42:
                ic.fluff(o, frng)
            for p in o.data.polygons:
                p.use_smooth = True
    bpy.context.scene.collection.children.unlink(iso.PROTO["tree_blossom"])
    return s
