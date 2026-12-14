# 마을 10 소복 눈꽃 마을 — 복구 오브젝트 10개 (12-14). 마을 7·8 과 같은 방식. 소프트 런칭 마지막 마을.
# 설정: 눈과 털실·코코아의 겨울 마을. 눈사태가 덮쳐 집이 큰 눈더미에 파묻혔다 (마을 7 눈보라는 얼음·고드름, 여기는 쏟아진 눈더미와 부러진 나무).
# 고친 모습은 깨끗한 눈밭에 따뜻한 불빛과 오로라 빛 장식. 자리: 섬 세 번째 띠의 가운데 서쪽 (마을 9 동쪽).
import math
import random
import zlib

import bpy
import village01_iso as vi
import village03_iso as v3
import village04_iso as v4
import village05_iso as v5
import village07_iso as v7
import village08_iso as v8
from mathutils import Vector

ic, C = vi.ic, vi.C
box, cyl, ball, cone = v3.box, v3.cyl, v3.ball, v3.cone
Ruin, Home = vi.Ruin, vi.Home
turned, names, tilt = v4.turned, v5.names, v5.tilt
front, strips, canopy = v8.front, v8.strips, v8.canopy
snow, puff, icicles, ice_rock, ice_sheet, snowman = v7.snow, v7.puff, v7.icicles, v7.ice_rock, v7.ice_sheet, v7.snowman
roof_snow, house_snow, snow_on_line, barn_lamp, wall_caps = v7.roof_snow, v7.house_snow, v7.snow_on_line, v7.barn_lamp, v7.wall_caps

for _k, _v in {"aur_g": (0.56, 0.92, 0.74), "aur_v": (0.74, 0.62, 0.96), "aur_b": (0.56, 0.80, 0.98), "aur_p": (0.98, 0.70, 0.86),
               "yarn_r": (0.90, 0.36, 0.34), "yarn_c": (1.0, 0.92, 0.80), "yarn_g": (0.50, 0.74, 0.56), "yarn_m": (0.98, 0.78, 0.38),
               "plaid_r": (0.80, 0.30, 0.28), "chestnut": (0.56, 0.34, 0.22), "sweet_p": (0.70, 0.40, 0.50), "ember": (1.0, 0.56, 0.24),
               "lodge_roof": (0.36, 0.46, 0.58), "lodge_dk": (0.30, 0.36, 0.44), "dome": (0.86, 0.90, 0.96), "slate_b": (0.46, 0.56, 0.70),
               "dead_pine": (0.46, 0.52, 0.44), "snow_dirty": (0.86, 0.88, 0.90)}.items():
    C.setdefault(_k, _v)

OBJECTS = ["yard", "bridge", "stall", "cafe", "workshop", "lodge", "cabin", "tower", "rink", "chief"]
SPOT = {"chief": (-1.4, 7.4), "tower": (5.6, 8.0), "lodge": (-6.6, 3.8), "rink": (6.6, 1.8), "workshop": (-6.8, -2.6),
        "cafe": (3.0, -4.4), "cabin": (-3.4, -5.4), "yard": (8.0, -5.0), "stall": (0.4, -7.2), "bridge": (-6.6, -7.2)}
SIZE = {"cafe": 1.4, "lodge": 1.6, "cabin": 1.2}
CLEAR = {"chief": 3.0, "tower": 2.2, "lodge": 2.9, "rink": 3.0, "workshop": 2.6, "cafe": 2.6, "cabin": 2.3, "yard": 2.6, "stall": 2.0, "bridge": 2.4}
QUEST_Z = {"chief": 6.2, "tower": 5.6, "lodge": 4.6, "rink": 1.8, "workshop": 3.6, "cafe": 4.0, "cabin": 3.6, "yard": 2.6, "stall": 3.0, "bridge": 2.0}
RESIDENT = {"N74": ("yard", -2.4, -0.8), "N75": ("cafe", -1.6, -2.4), "N76": ("lodge", 1.6, -2.8), "N77": ("chief", 1.4, -3.4), "N78": ("bridge", 2.4, 0.4),
            "N79": ("stall", -1.8, 0.4), "N80": ("workshop", 2.4, -0.4), "N81": ("cabin", 1.4, -2.0)}


# ───────── 공통 부품 ─────────

def heap(r, x, y, rr=1.0, seed=1, dirty=False):
    """눈사태 눈더미: 크고 울퉁불퉁한 눈 덩이 + 박힌 부러진 가지."""
    g = random.Random(seed)
    for k in range(5):
        dx, dy = g.uniform(-0.6, 0.6) * rr, g.uniform(-0.4, 0.4) * rr
        ball(r.nm("SnowP"), (x + dx, y + dy, 0.0), rr * g.uniform(0.55, 0.85), "snow_dirty" if dirty and k % 2 else "snow", scale=(1.3, 1.1, 0.75), outline=0.013, sub=3)
    for k in range(2):
        t = g.uniform(0, math.tau)
        cyl(r.nm("Twig"), (x + math.cos(t) * rr * 0.5, y - rr * 0.3, rr * 0.45), 0.04, 0.6 * rr, "dead_pine", verts=6, rot=(g.uniform(-0.8, 0.8), g.uniform(0.4, 1.2), t), outline=0.006)


def heaps(r, x, y, spots, seed=3):
    for k, (dx, dy, rr) in enumerate(spots):
        heap(r, x + dx, y + dy, rr, seed + k, k % 3 == 1)


def house_heaps(r, spots, seed=5):
    for k, (lx, ly, rr) in enumerate(spots):
        p = r.q(lx, ly, 0)
        heap(r, p[0], p[1], rr, seed + k)


def yarn_ball(r, x, y, z, s=1.0, col="yarn_r"):
    ball(r.nm("Yarn"), (x, y, z + 0.18 * s), 0.18 * s, col, outline=0.009, sub=2)
    for k in range(3):
        cyl(r.nm("YarnL"), (x, y, z + 0.18 * s), 0.185 * s, 0.015 * s, "yarn_c" if col != "yarn_c" else "yarn_r", verts=16, rot=(0.5 * k, 0.9 * k, 0), outline=0.0)


def aurora_ribbon(r, x, y, z, w=2.0, cols=("aur_g", "aur_b", "aur_v")):
    """오로라 빛 줄 장식 (물결진 천 조각)."""
    n = 10
    for k in range(n):
        t = k / (n - 1)
        box(r.nm("Aur"), (x - w / 2 + w * t, y, z + 0.12 * math.sin(t * math.tau * 1.5)), (w / n + 0.04, 0.03, 0.22), cols[k % len(cols)], rot=(0, 0.3 * math.cos(t * math.tau * 1.5), 0), outline=0.004)


def string_lights(r, p0, p1, n=8, sag=0.2, z0=0.0):
    a, b = Vector(p0), Vector(p1)
    for k in range(n):
        t = (k + 0.5) / n
        p = a + (b - a) * t
        p.z -= sag * math.sin(math.pi * t)
        ball(r.nm("Bulb"), tuple(p), 0.055, ("lamp_on", "aur_g", "aur_p", "aur_b")[k % 4], outline=0.003, sub=1)


def stove_glow(r, x, y, z, rr=0.2):
    ball(r.nm("Fire"), (x, y, z), rr, "ember", scale=(1.3, 1, 0.8), outline=0.006, sub=2)


# ───────── 오브젝트 ─────────

def obj_yard(loc, st, rng):
    """눈 마당: 큰 눈사람 가족, 눈 성벽과 쌓아 둔 눈덩이, 썰매 하나. 파손 = 마당이 눈더미에 묻혔다."""
    x, y = loc
    r = Ruin("Yard%d" % st, loc, 1.0, rng)
    if st:
        snowman(r, x - 0.6, y + 0.3, 1.5, "yarn_r")
        snowman(r, x + 0.4, y + 0.1, 1.05, "yarn_g")
        snowman(r, x + 1.1, y - 0.3, 0.7, "yarn_m")
        for k in range(7):  # 눈 성벽
            t = math.radians(200 + 20 * k)
            cx, cy = x + math.cos(t) * 2.0, y + 0.4 + math.sin(t) * 1.3
            box(r.nm("SnowBk"), (cx, cy, 0.18), (0.42, 0.3, 0.32), "snow", rot=(0, 0, t + math.pi / 2), outline=0.01)
            box(r.nm("SnowBk"), (cx, cy, 0.48), (0.36, 0.28, 0.28), "snow_g", rot=(0, 0, t + math.pi / 2 + 0.2), outline=0.009)
        for k, (dx, dy, rr) in enumerate(((-1.6, -0.6, 0.18), (-1.4, -0.9, 0.15), (-1.2, -0.6, 0.16))):
            ball(r.nm("SnowM"), (x + dx, y + dy, rr), rr, "snow", outline=0.008, sub=2)
        sx, sy = x + 1.6, y - 1.1  # 작은 썰매
        for dy in (-0.2, 0.2):
            box(r.nm("Run"), (sx, sy + dy, 0.08), (1.1, 0.05, 0.05), "gold_trim", outline=0.006)
        box(r.nm("SledB"), (sx, sy, 0.24), (0.9, 0.5, 0.12), "sled_red", outline=0.01)
        yarn_ball(r, sx, sy, 0.3, 0.8, "yarn_c")
        before = names()  # 꽂아 둔 삽
        cyl(r.nm("ShH"), (x - 2.2, y + 0.6, 0.8), 0.04, 1.1, "wood_light", verts=8, outline=0.007)
        box(r.nm("ShB"), (x - 2.2, y + 0.6, 0.26), (0.36, 0.07, 0.4), "yarn_r", outline=0.01)
        tilt(before, Vector((x - 2.2, y + 0.6, 0.2)), (0.0, 0.18, 0))
        return
    heaps(r, x, y, ((-0.6, 0.2, 1.3), (0.8, -0.2, 1.1), (-1.8, -0.4, 0.8), (1.9, 0.5, 0.8), (0.2, 1.0, 0.9)))
    before = names()
    box(r.nm("SledB"), (x + 1.4, y - 1.1, 0.2), (0.9, 0.5, 0.12), "frost_red", outline=0.01)
    tilt(before, Vector((x + 1.4, y - 1.1, 0.1)), (0.6, 0.3, 0.5))
    cyl(r.nm("ShH"), (x - 1.6, y - 1.2, 0.08), 0.04, 1.1, "frost_wood", verts=8, rot=(0, math.radians(90), 0.4), outline=0.007)


def obj_bridge(loc, st, rng):
    """얼음 다리: 얼어붙은 개울 위 둥근 돌다리, 난간에 털실 장식과 등. 파손 = 무너져 눈과 얼음에 묻혔다."""
    x, y = loc
    r = Ruin("IBrg%d" % st, loc, 1.0, rng)
    pts = [(x + 0.4 * math.sin(t * 2.2) + w, y + t * 1.7) for w, t in [(-0.75, k / 8 - 0.5) for k in range(9)]]
    pts += [(x + 0.4 * math.sin(t * 2.2) + 0.75, y + t * 1.7) for t in [0.5 - k / 8 for k in range(9)]]
    vi.poly(r.nm("Creek"), pts, 0.03, 0.02, "ice", outline=0.01)
    for k in range(4):
        box(r.nm("IceL"), (x + rng.uniform(-0.4, 0.4), y + rng.uniform(-1.4, 1.4), 0.052), (0.5, 0.04, 0.01), "snow", rot=(0, 0, rng.uniform(-0.5, 0.9)), outline=0.0)
    for sg in (-1, 1):
        for k in range(5):
            puff(r, x + sg * 1.0 + 0.1 * math.sin(k), y - 1.6 + 0.8 * k, 0.04, 0.2, 1.3, 0.6)
    N = 11
    for k in range(N):
        if not st and k in (3, 4, 5, 6, 7):
            continue
        t = (k - (N - 1) / 2) * 0.3
        z = 0.2 + 0.4 * math.cos(t / 1.5 * math.pi / 2)
        ti = 0.36 * math.sin(t / 1.5 * math.pi / 2)
        box(r.nm("Stone"), (x + t, y, z if st else z * 0.7), (0.29, 1.4, 0.14), ("stone" if k % 2 else "wall_stone") if st else "boulder",
            rot=(0 if st else rng.uniform(-0.2, 0.2), ti, 0 if st else rng.uniform(-0.2, 0.2)), outline=0.011)
        if st:
            puff(r, x + t, y + 0.5, (z if st else z * 0.7) + 0.1, 0.1, 1.2, 0.5)
    if st:
        for sg in (-1, 1):
            prev = None
            for k, t in enumerate((-1.6, -0.8, 0.0, 0.8, 1.6)):
                z = 0.2 + 0.4 * math.cos(t / 1.6 * math.pi / 2)
                p = Vector((x + t, y + sg * 0.72, z))
                box(r.nm("Post"), tuple(p + Vector((0, 0, 0.3))), (0.13, 0.13, 0.62), "wall_stone", outline=0.009)
                puff(r, p.x, p.y, p.z + 0.64, 0.1, 1.0, 0.7)
                top = p + Vector((0, 0, 0.56))
                if prev is not None:
                    v = top - prev
                    o = box(r.nm("Rail"), tuple((top + prev) / 2), (v.length, 0.08, 0.08), "wood_light", outline=0.007)
                    o.rotation_euler = v.to_track_quat("X", "Z").to_euler()
                prev = top
            string_lights(r, (x - 1.6, y + sg * 0.75, 0.9), (x + 1.6, y + sg * 0.75, 0.9), 10, 0.12)
        for sx in (-1, 1):
            barn_lamp(r, x + sx * 2.0, y - 0.8, 0.8, 1.1)
            cyl(r.nm("LP"), (x + sx * 2.0, y - 0.76, 0.4), 0.05, 0.8, "wood_dark", verts=8, outline=0.007)
        return
    heaps(r, x, y, ((-1.7, 0.2, 0.8), (1.8, -0.2, 0.8), (0.0, -1.3, 0.6)))
    for k in range(4):
        box(r.nm("StoneF"), (x + rng.uniform(-0.6, 0.6), y + rng.uniform(-1.4, 1.0), 0.08), (0.28, 0.6, 0.14), "boulder", rot=(rng.uniform(-0.3, 0.3), 0.2, rng.uniform(0, 3)), outline=0.01)
    ice_rock(r, x + 0.3, y + 0.8, 0.9)


def obj_stall(loc, st, rng):
    """군고구마 가판: 빨간 지붕 수레에 화로 두 개, 굴뚝 김, 군밤 봉지와 고구마 바구니."""
    x, y = loc
    r = Ruin("Roast%d" % st, loc, 1.0, rng)
    if st:
        for sg in (-1, 1):  # 수레 바퀴
            cyl(r.nm("Whl"), (x + sg * 0.75, y - 0.48, 0.32), 0.32, 0.08, "wood_dark", verts=18, rot=(math.radians(90), 0, 0), outline=0.01)
            cyl(r.nm("WhlH"), (x + sg * 0.75, y - 0.53, 0.32), 0.08, 0.04, "gold_trim", verts=10, rot=(math.radians(90), 0, 0), outline=0.004)
        box(r.nm("Cart"), (x, y, 0.72), (2.1, 0.86, 0.6), "plaid_r", outline=0.015)
        for k in range(4):
            box(r.nm("CartS"), (x - 0.78 + 0.52 * k, y - 0.44, 0.72), (0.06, 0.02, 0.6), "yarn_c", outline=0.0)
        box(r.nm("CartT"), (x, y, 1.05), (2.2, 0.96, 0.08), "wood_light", outline=0.01)
        for sx in (-1, 1):
            cyl(r.nm("SP"), (x + sx * 1.0, y + 0.36, 1.65), 0.05, 1.2, "wood_dark", verts=8, outline=0.008)
        front(r, [(-1.25, 2.1), (0.0, 2.75), (1.25, 2.1)], x, y + 0.0, 1.2, "awning_red", 0.014)
        strips(r, [(-1.35, 2.05), (0.0, 2.8), (1.35, 2.05)], x, y, 1.3, 0.1, "snow", 0.08, 0.01)
        for k in range(2):  # 화로
            fx = x - 0.5 + 1.0 * k
            cyl(r.nm("Stove"), (fx, y - 0.05, 1.3), 0.26, 0.42, "iron_dk", verts=18, outline=0.012)
            stove_glow(r, fx, y - 0.3, 1.22, 0.1)
            for j in range(3):
                ball(r.nm("Sweet"), (fx - 0.12 + 0.12 * j, y - 0.05, 1.55), 0.08, ("sweet_p", "chestnut")[k], scale=(1.4, 0.9, 0.8), outline=0.006, sub=2)
        cyl(r.nm("Chim"), (x + 0.6, y + 0.3, 2.6), 0.08, 0.9, "iron", verts=10, outline=0.008)
        for k, (dz, rr) in enumerate(((3.15, 0.12), (3.35, 0.16), (3.6, 0.13))):
            ball(r.nm("Steam"), (x + 0.6 + 0.07 * k, y + 0.3, dz), rr, "smoke", scale=(1.1, 1, 0.85), outline=0.007)
        for k in range(3):  # 군밤 봉지
            cone(r.nm("Bag"), (x - 0.9 + 0.2 * k, y - 0.4, 1.23), 0.1, 0.02, 0.26, "awning_white", verts=10, rot=(math.radians(180), 0, 0), outline=0.006)
            ball(r.nm("Nut"), (x - 0.9 + 0.2 * k, y - 0.4, 1.38), 0.06, "chestnut", outline=0.004, sub=1)
        cyl(r.nm("Bsk"), (x + 1.45, y - 0.4, 0.2), 0.3, 0.38, "straw", verts=18, outline=0.011)
        for j in range(3):
            ball(r.nm("Sweet"), (x + 1.35 + 0.1 * j, y - 0.45, 0.42), 0.09, "sweet_p", scale=(1.4, 0.9, 0.8), outline=0.006, sub=2)
        barn_lamp(r, x - 1.15, y - 0.6, 1.9, 1.0)
        return
    before = names()
    box(r.nm("Cart"), (x, y, 0.42), (2.1, 0.86, 0.6), "frost_red", outline=0.015)
    cyl(r.nm("Whl"), (x - 0.75, y - 0.48, 0.32), 0.32, 0.08, "frost_wood", verts=18, rot=(math.radians(90), 0, 0), outline=0.01)
    tilt(before, Vector((x, y, 0.1)), (0.1, 0.3, 0.1))
    cyl(r.nm("Whl"), (x + 1.4, y - 0.9, 0.06), 0.32, 0.08, "frost_wood", verts=18, outline=0.01)
    before = names()
    front(r, [(-1.25, 0.1), (0.0, 0.75), (1.25, 0.1)], x - 0.6, y - 1.0, 1.2, "frost_red", 0.014)
    tilt(before, Vector((x - 0.6, y - 1.0, 0.0)), (0.5, 0.2, 0.3))
    heaps(r, x, y, ((0.2, 0.3, 1.0), (-1.3, 0.0, 0.7), (1.4, 0.4, 0.7)))


def obj_workshop(loc, st, rng):
    """썰매 공방: 통나무 작업장, 앞에 새 썰매 두 대와 스키, 지붕 위 썰매 간판, 굴뚝 연기."""
    x, y = loc
    r = Ruin("Work%d" % st, loc, 1.0, rng)
    if st:
        box(r.nm("Base"), (x, y + 0.2, 0.08), (3.2, 2.0, 0.16), "stone", outline=0.013)
        box(r.nm("Body"), (x, y + 0.4, 0.8), (2.7, 1.5, 1.34), "wall_log", outline=0.016)
        for k in range(5):
            for sg in (-1, 1):
                cyl(r.nm("LogE"), (x + sg * 1.35, y - 0.37, 0.22 + 0.28 * k), 0.14, 0.12, "wood_light", verts=14, rot=(math.radians(90), 0, 0), outline=0.009)
        front(r, [(-1.5, 1.4), (0.0, 2.4), (1.5, 1.4)], x, y - 0.37, 0.12, "wall_log", 0.014)
        strips(r, [(-1.75, 1.25), (0.0, 2.52), (1.75, 1.25)], x, y + 0.4, 1.95, 0.13, "lodge_roof")
        strips(r, [(-1.3, 1.62), (0.0, 2.52), (1.3, 1.62)], x, y + 0.44, 1.8, 0.14, "snow", 0.13, 0.012)
        snow_on_line(r, (-1.3, 1.62), (0, 2.52), x, y - 0.52, 6, 0.15, 0.12)
        snow_on_line(r, (0, 2.52), (1.3, 1.62), x, y - 0.52, 6, 0.15, 0.12)
        box(r.nm("Door"), (x - 0.3, y - 0.39, 0.62), (1.0, 0.06, 1.0), "wood_dark", outline=0.011)
        box(r.nm("DoorI"), (x - 0.3, y - 0.41, 0.62), (0.86, 0.04, 0.86), "warm_in", outline=0.0)
        box(r.nm("Sign"), (x, y - 0.44, 1.78), (0.9, 0.06, 0.32), "wood_light", outline=0.01)
        box(r.nm("SignS"), (x, y - 0.48, 1.74), (0.6, 0.03, 0.1), "sled_red", outline=0.004)
        cx, cy = x + 0.85, y + 0.6
        box(r.nm("Chim"), (cx, cy, 2.4), (0.34, 0.34, 1.0), "wall_stone", outline=0.012)
        puff(r, cx, cy, 2.94, 0.18, 1.2, 0.5)
        for k, (dx, dy) in enumerate(((-0.6, -1.25), (0.9, -1.15))):  # 새 썰매
            sx, sy = x + dx, y + dy
            for d in (-0.22, 0.22):
                box(r.nm("Run"), (sx, sy + d, 0.08), (1.2, 0.05, 0.05), "gold_trim", outline=0.006)
                ball(r.nm("RunC"), (sx - 0.62, sy + d, 0.18), 0.08, "gold_trim", outline=0.005, sub=1)
            box(r.nm("SledB"), (sx, sy, 0.26), (1.0, 0.54, 0.12), ("sled_red", "yarn_g")[k], outline=0.01)
            box(r.nm("SledBk"), (sx + 0.42, sy, 0.46), (0.12, 0.54, 0.36), ("sled_red", "yarn_g")[k], outline=0.009)
        for k in range(2):
            before = names()
            box(r.nm("Ski"), (x + 1.7 + 0.16 * k, y - 0.4, 0.78), (0.12, 0.05, 1.46), ("yarn_m", "aur_b")[k], outline=0.009)
            tilt(before, Vector((x + 1.7 + 0.16 * k, y - 0.4, 0)), (-0.1, -0.12, 0))
        barn_lamp(r, x - 1.1, y - 0.5, 1.4, 1.1)
        return
    box(r.nm("Base"), (x, y + 0.2, 0.08), (3.2, 2.0, 0.16), "boulder", outline=0.013)
    front(r, [(-1.35, 0.1), (-1.35, 1.2), (-0.8, 1.4), (-0.2, 0.9), (0.5, 1.1), (1.35, 0.7), (1.35, 0.1)], x, y + 1.1, 0.18, "frost_wood", 0.015)
    box(r.nm("Side"), (x - 1.35, y + 0.4, 0.6), (0.18, 1.4, 1.0), "frost_wood", outline=0.015)
    box(r.nm("RfSl"), (x - 0.3, y + 0.2, 1.1), (2.0, 1.7, 0.13), "lodge_dk", rot=(0.1, 0.4, 0.05), outline=0.018)
    for k in range(3):
        box(r.nm("RunF"), (x - 0.8 + 0.6 * k, y - 1.3, 0.06), (1.1, 0.05, 0.05), "rust", rot=(0, 0, 0.6 * k), outline=0.006)
    heaps(r, x, y, ((-0.4, 0.0, 1.3), (1.0, -0.5, 1.0), (-1.6, -0.6, 0.8), (0.6, 0.9, 0.9)))


def obj_tower(loc, st, rng):
    """종탑: 높은 돌탑 위 지붕 아래 큰 종, 털실 깃발 줄. 파손 = 꼭대기가 부러지고 종이 눈에 떨어졌다."""
    x, y = loc
    r = Ruin("Bell%d" % st, loc, 1.0, rng)
    box(r.nm("Base"), (x, y, 0.1), (1.6, 1.6, 0.2), "stone" if st else "boulder", outline=0.013)
    H = 3.2 if st else 1.6
    box(r.nm("Tower"), (x, y, H / 2 + 0.2), (1.1, 1.1, H), "wall_stone", outline=0.018)
    if st:
        for k in range(3):
            box(r.nm("TwB"), (x, y - 0.56, 0.9 + 0.9 * k), (1.14, 0.04, 0.06), "stone", outline=0.0)
        box(r.nm("Door"), (x, y - 0.56, 0.6), (0.4, 0.04, 0.7), "wood_dark", outline=0.008)
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(r.nm("Pil"), (x + sx * 0.45, y + sy * 0.45, H + 0.6), (0.14, 0.14, 0.8), "wall_stone", outline=0.01)
        box(r.nm("TopB"), (x, y, H + 1.04), (1.24, 1.24, 0.12), "stone", outline=0.012)
        cone(r.nm("Roof"), (x, y, H + 1.5), 0.95, 0.0, 0.9, "lodge_roof", verts=4, rot=(0, 0, math.radians(45)), outline=0.016)
        ball(r.nm("SnowC"), (x, y - 0.04, H + 1.62), 0.4, "snow", scale=(1, 1, 0.6), outline=0.011, sub=3)
        ball(r.nm("TopS"), (x, y, H + 2.0), 0.08, "gold_trim", outline=0.006, sub=2)
        cone(r.nm("BellB"), (x, y, H + 0.64), 0.32, 0.16, 0.46, "gold_trim", verts=20, outline=0.013)
        ball(r.nm("BellC"), (x, y, H + 0.36), 0.07, "chestnut", outline=0.005, sub=2)
        for k in range(4):
            puff(r, x - 0.4 + 0.27 * k, y - 0.6, H + 0.2, 0.12, 1.3, 0.6)
        for k in range(9):  # 털실 깃발 줄 (탑에서 아래로)
            t = (k + 0.5) / 9
            cone(r.nm("Pen"), (x + 0.55 + 1.3 * t, y - 0.3, H + 0.2 - 2.4 * t + 0.25 * math.sin(math.pi * t)), 0.1, 0.0, 0.2, ("yarn_r", "yarn_m", "yarn_g", "aur_b")[k % 4], verts=3, rot=(math.radians(180), 0, 0), outline=0.005)
        return
    for k in range(3):
        box(r.nm("TowF"), (x + 0.6 + 0.3 * k, y - 0.9 - 0.2 * k, 0.15), (0.5, 0.4, 0.3), "wall_stone", rot=(0.3, 0.2, 0.5 * k), outline=0.01)
    before = names()
    cone(r.nm("BellB"), (x - 1.0, y - 0.9, 0.3), 0.32, 0.16, 0.46, "cheese_dk", verts=20, outline=0.013)
    tilt(before, Vector((x - 1.0, y - 0.9, 0.1)), (1.0, 0.4, 0))
    heaps(r, x, y, ((0.0, 0.2, 1.0), (1.0, -0.6, 0.7), (-1.1, 0.4, 0.7)))


def obj_rink(loc, st, rng):
    """얼음 호수: 반들반들한 얼음판에 스케이트 자국, 둘레 통나무 의자와 등, 털모자 쓴 눈사람. 파손 = 울퉁불퉁 갈라지고 눈더미."""
    x, y = loc
    r = Ruin("Rink%d" % st, loc, 1.0, rng)
    rx, ry = 2.5, 1.7
    pts = [(x + math.cos(t) * rx * (1 + 0.05 * math.sin(3 * t)), y + math.sin(t) * ry * (1 + 0.05 * math.cos(4 * t))) for t in [math.tau * i / 30 for i in range(30)]]
    vi.poly(r.nm("RinkB"), [(x + (px - x) * 1.08, y + (py - y) * 1.1) for px, py in pts], 0.03, 0.03, "snow_sh", outline=0.01)
    vi.poly(r.nm("RinkI"), pts, 0.05, 0.03, "ice" if st else "ice_dk", outline=0.012)
    if st:
        for k in range(3):  # 스케이트 자국
            for j in range(14):
                t = math.tau * j / 14 + k
                box(r.nm("Trk"), (x + math.cos(t) * (1.0 + 0.4 * k), y + math.sin(t) * (0.6 + 0.3 * k), 0.082), (0.3, 0.025, 0.004), "snow", rot=(0, 0, t + math.pi / 2), outline=0.0)
        for k in range(5):
            box(r.nm("Glint"), (x - 1.2 + 0.5 * k, y + 0.3 * math.sin(k), 0.083), (0.35, 0.05, 0.004), "awning_white", rot=(0, 0, 0.5), outline=0.0)
        for k in range(10):  # 둘레 눈 둑
            t = math.tau * k / 10
            puff(r, x + math.cos(t) * rx * 1.15, y + math.sin(t) * ry * 1.18, 0.04, 0.24, 1.3, 0.6)
        for dx, dy, rot in ((-2.6, -1.0, 0.5), (2.5, -1.1, -0.5)):  # 통나무 의자
            cyl(r.nm("Log"), (x + dx, y + dy, 0.2), 0.18, 1.0, "wood_light", verts=12, rot=(0, math.radians(90), rot), outline=0.011)
            puff(r, x + dx, y + dy, 0.36, 0.14, 1.6, 0.4)
        for sx in (-1, 1):
            cyl(r.nm("LP"), (x + sx * 2.9, y + 0.5, 0.75), 0.05, 1.5, "wood_dark", verts=8, outline=0.008)
            barn_lamp(r, x + sx * 2.9, y + 0.5, 1.6, 1.1)
        snowman(r, x + 0.4, y + 1.9, 0.9, "aur_v")
        for k, c in enumerate(("yarn_r", "aur_b")):  # 걸어 둔 스케이트
            box(r.nm("Skate"), (x - 2.4 + 0.2 * k, y - 1.35, 0.44), (0.1, 0.24, 0.14), c, outline=0.006)
            box(r.nm("Blade"), (x - 2.4 + 0.2 * k, y - 1.35, 0.35), (0.02, 0.3, 0.03), "tin", outline=0.0)
        return
    for k in range(6):  # 갈라진 금
        t = rng.uniform(0, math.tau)
        box(r.nm("Crack"), (x + math.cos(t) * 0.8, y + math.sin(t) * 0.5, 0.082), (1.2, 0.04, 0.004), "slate_b", rot=(0, 0, t), outline=0.0)
    ice_rock(r, x - 0.6, y + 0.2, 1.1)
    ice_rock(r, x + 1.0, y - 0.3, 0.9)
    heaps(r, x, y, ((1.8, 0.6, 0.8), (-1.9, -0.4, 0.8), (0.2, -1.4, 0.6)))
    cyl(r.nm("Log"), (x + 2.4, y - 1.2, 0.12), 0.16, 1.0, "frost_wood", verts=12, rot=(0, math.radians(90), 1.2), outline=0.011)


def obj_chief(loc, st, rng):
    """오로라 전망대: 높은 돌탑 위 둥근 하늘 지붕과 망원경, 둘레 발코니, 오로라 빛 천 장식 (마을에서 가장 크다)."""
    x, y = loc
    r = Ruin("Obs%d" % st, loc, 1.0, rng)
    box(r.nm("Base"), (x, y + 0.2, 0.1), (3.6, 2.8, 0.2), "stone" if st else "boulder", outline=0.014)
    if st:
        box(r.nm("Hall"), (x - 0.4, y + 0.4, 0.8), (2.6, 1.8, 1.3), "wall_hall", outline=0.016)
        front(r, [(-1.6, 1.4), (0.0, 2.1), (1.6, 1.4)], x - 0.4, y - 0.5, 0.12, "wall_hall", 0.014)
        strips(r, [(-1.75, 1.3), (0.0, 2.2), (1.75, 1.3)], x - 0.4, y + 0.4, 2.1, 0.12, "lodge_roof")
        strips(r, [(-1.3, 1.58), (0.0, 2.2), (1.3, 1.58)], x - 0.4, y + 0.44, 1.95, 0.13, "snow", 0.12, 0.012)
        box(r.nm("Door"), (x - 0.4, y - 0.52, 0.6), (0.6, 0.06, 1.0), "wood_dark", outline=0.011)
        for sg in (-1, 1):
            box(r.nm("Win"), (x - 0.4 + sg * 0.85, y - 0.52, 0.85), (0.42, 0.06, 0.5), "warm_in", outline=0.01)
        tx, ty = x + 1.15, y + 0.5  # 전망 탑
        cyl(r.nm("Tow"), (tx, ty, 2.0), 0.72, 3.8, "wall_stone", verts=20, outline=0.018)
        for k in range(3):
            cyl(r.nm("TowB"), (tx, ty, 0.9 + 1.1 * k), 0.73, 0.06, "stone", verts=20, outline=0.0)
        cyl(r.nm("TowW"), (tx, ty - 0.7, 2.2), 0.15, 0.05, "warm_in", verts=14, rot=(math.radians(90), 0, 0), outline=0.008)
        cyl(r.nm("Balc"), (tx, ty, 3.95), 1.05, 0.12, "stone", verts=24, outline=0.014)
        for k in range(16):
            t = math.tau * k / 16
            box(r.nm("BalP"), (tx + math.cos(t) * 1.0, ty + math.sin(t) * 1.0, 4.18), (0.06, 0.06, 0.36), "wood_light", outline=0.004)
        cyl(r.nm("BalR"), (tx, ty, 4.36), 1.02, 0.05, "wood_light", verts=24, outline=0.006)
        ball(r.nm("Dome"), (tx, ty, 4.2), 0.68, "dome", scale=(1, 1, 0.9), outline=0.016, sub=3)
        box(r.nm("DomeS"), (tx + 0.06, ty - 0.2, 4.6), (0.22, 0.6, 0.5), "slate_b", rot=(0.5, 0, 0), outline=0.006)
        before = names()  # 망원경
        cyl(r.nm("Tel"), (tx + 0.1, ty - 0.55, 4.86), 0.1, 1.0, "gold_trim", verts=12, outline=0.01)
        cyl(r.nm("TelE"), (tx + 0.1, ty - 0.55, 5.38), 0.13, 0.08, "iron_dk", verts=12, outline=0.006)
        tilt(before, Vector((tx + 0.1, ty - 0.55, 4.5)), (0.7, -0.4, 0))
        aurora_ribbon(r, x - 0.4, y - 0.62, 1.55, 2.4)
        string_lights(r, (tx - 0.6, ty - 0.7, 3.8), (x - 1.8, y - 0.6, 1.5), 10, 0.25)
        for sg in (-1, 1):
            barn_lamp(r, x - 0.4 + sg * 1.3, y - 0.7, 0.9, 1.15)
        for k, c in enumerate(("aur_g", "aur_v", "aur_b")):  # 오로라 빛 깃발
            box(r.nm("Flag"), (tx + 0.35, ty + 0.1, 5.25 + 0.12 * k), (0.4, 0.03, 0.1), c, rot=(0, 0.2 * k, 0), outline=0.004)
        cyl(r.nm("FlagP"), (tx + 0.15, ty + 0.1, 5.2), 0.025, 0.7, "wood_dark", verts=6, outline=0.004)
        snow(r, ((-2.3, -0.6, 0.4), (2.4, -0.8, 0.36)), x, y)
        return
    front(r, [(-1.7, 0.1), (-1.7, 1.2), (-1.2, 1.5), (-0.7, 0.9), (0.0, 1.3), (0.6, 0.8), (0.9, 0.1)], x - 0.4, y + 1.2, 0.2, "frost_wall", 0.016)
    box(r.nm("Side"), (x - 2.0, y + 0.4, 0.6), (0.2, 1.6, 1.0), "frost_wall", outline=0.015)
    tx, ty = x + 1.15, y + 0.5
    cyl(r.nm("Tow"), (tx, ty, 0.9), 0.72, 1.6, "frost_wall", verts=20, outline=0.018)
    cyl(r.nm("TowI"), (tx, ty, 1.71), 0.62, 0.04, "hollow", verts=20, outline=0.0)
    before = names()
    ball(r.nm("Dome"), (x - 0.6, y - 1.1, 0.3), 0.6, "frost_wall", scale=(1, 1, 0.6), outline=0.016, sub=3)
    tilt(before, Vector((x - 0.6, y - 1.1, 0.0)), (0.7, 0.4, 0))
    cyl(r.nm("Tel"), (x + 0.6, y - 1.3, 0.1), 0.1, 1.0, "rust", verts=12, rot=(0, math.radians(90), 0.4), outline=0.01)
    heaps(r, x, y, ((-0.6, 0.0, 1.4), (1.4, -0.8, 1.1), (-1.8, -0.8, 0.9), (0.4, -1.4, 0.7), (1.8, 0.8, 0.8)))


# ───────── 집 3채 ─────────

def obj_cafe(loc, st, rng):
    """코코아 카페: 크림 벽에 초콜릿빛 지붕, 지붕 위 마시멜로 띄운 큰 코코아 잔, 창가 털실 화분."""
    s = SIZE["cafe"]
    if st:
        h = Home("CocoaNew10", loc, s, "wall_cream", "cocoa_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("brick")
        roof_snow(h, 0.34)
        p = q(-0.2, -0.36, h.top + 0.38)
        v8.mug(r, p[0], p[1], p[2], 1.2, "yarn_r")
        cyl(r.nm("MugB"), (p[0], p[1], p[2] + 0.3 * 1.2), 0.305 * 1.2, 0.08, "yarn_c", verts=22, outline=0.0)
        for k, (dx, dz, rr) in enumerate(((0.0, 0.9, 0.12), (0.08, 1.06, 0.15), (-0.04, 1.26, 0.12))):
            ball(r.nm("Steam"), (p[0] + dx, p[1], p[2] + dz), rr, "smoke", scale=(1.1, 1, 0.85), outline=0.008)
        for k in range(5):
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "yarn_r" if k % 2 == 0 else "yarn_c", rot=(math.radians(-25), 0, 0), outline=0.01)
        p = q(0.98, -0.3, 0)  # 바깥 탁자
        cyl(r.nm("TbL"), (p[0], p[1], 0.28), 0.06, 0.54, "iron_dk", verts=10, outline=0.008)
        cyl(r.nm("TbT"), (p[0], p[1], 0.57), 0.44, 0.07, "wood_light", verts=24, outline=0.013)
        puff(r, p[0] + 0.15, p[1] + 0.15, 0.62, 0.14, 1.3, 0.4)
        for dx, dy in ((-0.18, -0.12), (0.18, -0.06)):
            v8.mug(r, p[0] + dx, p[1] + dy, 0.6, 0.3, ("aur_b", "yarn_m")[dx > 0])
        for k in range(3):
            t = 0.5 + 2.1 * k
            cyl(r.nm("Stl"), (p[0] + math.cos(t) * 0.76, p[1] + math.sin(t) * 0.76, 0.2), 0.17, 0.36, ("yarn_r", "yarn_g", "yarn_m")[k], verts=14, outline=0.011)
        h.pots(("yarn_r", "flower_white", "yarn_r"))
        return
    r = Ruin("CocoaOld10", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.9), (-0.2, 1.0), (0.1, 0.66), (0.5, 0.94)], color="frost_wall")
    r.wall("left", [(-0.5, 0.3), (0.0, 0.6), (0.5, 0.9)], color="frost_wall")
    r.wall("right", [(-0.5, 0.4), (0.0, 0.5), (0.5, 0.94)], color="frost_wall")
    r.wall("front", [(0.16, 0.4), (0.5, 0.5)], color="frost_wall")
    r.hole_back(0.0, 0.5)
    r.b("RoofSlab", -0.1, 0.24, 0.98, (0.9, 0.6, 0.07), "cocoa_dk", rot=(0.46, -0.2, 0.05), outline=0.018)
    r.beam((-0.46, 0.3, 0.8), (0.3, -0.4, 0.14), thick=0.08, color="frost_wood")
    r.rubble(6, 4, 4)
    p = r.q(0.56, -0.92, 0)
    before = names()
    v8.mug(r, p[0], p[1], 0.0, 1.0, "frost_wall", False)
    tilt(before, Vector((p[0], p[1], 0.3)), (1.4, 0.0, 0.6))
    house_heaps(r, ((0.0, 0.0, 0.8), (-0.7, -0.4, 0.6), (0.6, -0.9, 0.5), (0.9, 0.3, 0.6)), 11)


def obj_lodge(loc, st, rng):
    """벽난로 산장: 통나무 벽에 푸른 슬레이트 지붕, 큰 돌 굴뚝과 연기, 문 앞 장작더미와 창가 불빛."""
    s = SIZE["lodge"]
    if st:
        h = Home("LodgeNew10", loc, s, "wall_log", "lodge_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("stone")
        roof_snow(h, 0.4)
        b("BigChim", 0.3, -0.05, h.top + 0.6, (0.36, 0.34, 0.9), "wall_stone", outline=0.014)
        b("BigChimCap", 0.3, -0.05, h.top + 1.08, (0.46, 0.44, 0.08), "stone", outline=0.012)
        for k, (dx, dz, rr) in enumerate(((0.0, 1.22, 0.08), (0.06, 1.34, 0.1), (0.15, 1.44, 0.13), (0.27, 1.52, 0.1))):
            ball(r.nm("Smoke"), q(0.3 + dx, -0.05, h.top + dz), rr * s, "smoke", scale=(1.1, 1, 0.85), outline=0.01)
        h.dormer(-0.24, "wall_log")
        p = q(0.95, -0.25, 0)  # 장작더미
        for row in range(3):
            for k in range(4 - row):
                cyl(r.nm("Wood"), (p[0], p[1] - 0.36 + 0.2 * k + 0.1 * row, 0.12 + 0.2 * row), 0.1, 0.7, "trunk", verts=10, rot=(0, math.radians(90), 0), outline=0.008)
                cyl(r.nm("WoodE"), (p[0] - 0.36, p[1] - 0.36 + 0.2 * k + 0.1 * row, 0.12 + 0.2 * row), 0.085, 0.02, "wood_light", verts=10, rot=(0, math.radians(90), 0), outline=0.0)
        puff(r, p[0], p[1] - 0.1, 0.78, 0.2, 1.5, 0.45)
        cyl(r.nm("Axe"), (p[0] - 0.1, p[1] - 0.75, 0.3), 0.025, 0.6, "wood_light", verts=6, rot=(0.3, 0.2, 0), outline=0.004)
        for lx in (-0.44, 0.28):
            barn_lamp(r, *q(lx, -0.66, 0.56), 1.25)
        h.bunting(("plaid_r", "yarn_c", "yarn_g", "yarn_m"))
        return
    r = Ruin("LodgeOld10", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.8), (-0.24, 1.1), (0.0, 0.9), (0.24, 1.12), (0.5, 0.9)], color="frost_wood")
    r.wall("left", [(-0.5, 0.5), (-0.1, 0.7), (0.5, 0.94)], color="frost_wood")
    r.wall("right", [(-0.5, 0.4), (0.1, 0.72), (0.5, 1.0)], color="frost_wood")
    r.wall("front", [(0.16, 0.6), (0.34, 0.4), (0.5, 0.52)], color="frost_wood")
    r.hole_back(0.06, 0.56)
    r.b("RoofSlab", -0.2, 0.2, 1.06, (0.9, 0.62, 0.07), "lodge_dk", rot=(0.46, -0.14, 0.05), outline=0.018)
    for k in range(4):  # 무너진 굴뚝 돌
        r.b("ChimF", 0.6 + 0.12 * k, -0.7 - 0.08 * (k % 2), 0.0, (0.2, 0.18, 0.16), "wall_stone", rot=(0.3, 0.2, 0.7 * k), outline=0.008)
    r.beam((-0.46, 0.3, 0.86), (0.34, -0.4, 0.14), thick=0.09, color="frost_wood")
    r.rubble(8, 5, 5)
    house_heaps(r, ((0.0, -0.1, 0.9), (0.84, -0.5, 0.6), (-0.5, -0.85, 0.55), (-0.8, 0.3, 0.6), (0.6, 0.5, 0.6)), 21)


def obj_cabin(loc, st, rng):
    """눈꽃 오두막: 작은 흰 오두막에 민트 지붕, 창가에 털실 바구니, 처마에 눈꽃 장식."""
    s = SIZE["cabin"]
    if st:
        h = Home("CabinNew10", loc, s, "wall_mint", "aqua_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        roof_snow(h, 0.36)
        for k in range(3):  # 처마 눈꽃
            p = q(-0.36 + 0.36 * k, -0.6, 0.72)
            for j in range(3):
                box(r.nm("Flk"), p, (0.22 * s, 0.02, 0.04 * s), "awning_white", rot=(0, math.radians(60 * j), 0), outline=0.0)
        p = q(0.95, -0.3, 0)  # 털실 바구니
        cyl(r.nm("Bsk"), (p[0], p[1], 0.2), 0.32, 0.36, "straw", verts=18, outline=0.011)
        for k, c in enumerate(("yarn_r", "yarn_g", "yarn_m", "aur_v")):
            yarn_ball(r, p[0] - 0.15 + 0.1 * k, p[1] - 0.05 * (k % 2), 0.3, 0.75, c)
        for k in range(2):
            cyl(r.nm("Ndl"), (p[0] + 0.1 * k, p[1] - 0.1, 0.62), 0.015, 0.5, "wood_light", verts=6, rot=(0.3, 0.3 - 0.6 * k, 0), outline=0.002)
        h.pots(("yarn_m", "flower_white", "yarn_m"))
        return
    r = Ruin("CabinOld10", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.7), (-0.1, 0.96), (0.2, 0.8), (0.5, 1.0)], color="frost_wall")
    r.wall("left", [(-0.5, 0.5), (0.1, 0.4), (0.5, 0.7)], color="frost_wall")
    r.wall("right", [(-0.5, 0.3), (0.0, 0.6), (0.5, 1.0)], color="frost_wall")
    r.wall("front", [(0.2, 0.5), (0.5, 0.36)], color="frost_wall")
    r.hole_back(0.2, 0.5)
    r.b("RoofSlab", -0.3, 0.2, 0.86, (0.9, 0.62, 0.07), "aqua_dk", rot=(0.42, 0.3, 0.08), outline=0.018)
    r.post(-0.46, -0.46, 0.8, 0.14)
    r.rubble(6, 4, 4)
    for k, c in enumerate(("yarn_r", "yarn_g")):
        p = r.q(0.5 + 0.3 * k, -1.0, 0)
        yarn_ball(r, p[0], p[1], 0.0, 0.8, c)
    house_heaps(r, ((0.0, -0.05, 0.75), (0.82, 0.1, 0.6), (-0.7, -0.5, 0.55)), 31)


OBJ_FUNCS = {"yard": turned(obj_yard), "bridge": turned(obj_bridge), "stall": turned(obj_stall), "workshop": turned(obj_workshop), "tower": turned(obj_tower),
             "rink": turned(obj_rink), "chief": turned(obj_chief), "cafe": obj_cafe, "lodge": obj_lodge, "cabin": obj_cabin}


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
    return [P2V(a + da, b + db, z) for da in (-10.2, 10.8) for db, z in ((-10.0, 0.0), (11.6, 5.4))]


def rebuild(iso, center):
    """섬에서 마을 10 자리만 새로 짓는다 (v7.rebuild 와 같은 흐름: 눈밭을 깔고 눈 쌓인 나무로 바꾼다)."""
    P2W, W2P, inst = iso.P2W, iso.W2P, iso.inst
    before = names()
    rng = random.Random(1010)
    s = plan(iso, center)
    ca, cb = center

    def north(a):
        return min(iso.RIVERS[2], key=lambda q: abs(q[0] - a))[1]

    def south(a):
        return min(iso.RIVERS[1], key=lambda q: abs(q[0] - a))[1]

    def mine(a, b):
        return -10.6 < a - ca < 11.2 and south(a) + 1.2 < b < north(a) - 1.2

    bpy.context.view_layer.update()
    fields = []
    for o in list(bpy.data.objects):
        if o.type == "MESH" and "Field" in o.name[:9]:
            pts = [W2P(*(o.matrix_world @ Vector(v)).xy) for v in o.bound_box]
            x0, x1, y0, y1 = min(p[0] for p in pts), max(p[0] for p in pts), min(p[1] for p in pts), max(p[1] for p in pts)
            if mine((x0 + x1) / 2, (y0 + y1) / 2):
                fields.append((x0, x1, y0, y1))
                if not o.name.startswith("V10"):
                    bpy.data.objects.remove(o)
    for o in list(bpy.data.objects):
        if o.name.startswith("V10") and not o.name.startswith(("V10Plaza", "V10Stone")):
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
    for key in ("lodge", "cafe", "cabin"):
        x, y = P2W(*s.at[key])
        door = W2P(x - 0.12 * SIZE[key], y - 1.15 * SIZE[key])
        edge = {"lodge": (ca - 2.2, cb + 0.8), "cafe": (ca + 1.2, cb - 2.2), "cabin": (ca - 1.2, cb - 2.2)}[key]
        mid = ((door[0] + edge[0]) / 2 + 0.3, (door[1] + edge[1]) / 2)
        walks.append((key, [door, mid, edge], 0.85))
    for key, pts in {"chief": [(-0.4, -2.2), (0.2, -3.6), (1.0, -5.0)], "tower": [(-0.8, -1.4), (-2.4, -3.0), (-4.0, -4.8)], "rink": [(-2.8, -0.4), (-4.4, -0.8), (-5.6, -1.2)],
                     "workshop": [(1.6, 0.2), (3.4, 1.0), (5.0, 1.8)], "yard": [(-2.0, 0.8), (-4.0, 2.0), (-5.6, 3.0)], "stall": [(0.0, 1.2), (0.0, 3.0), (-0.2, 4.6)],
                     "bridge": [(1.8, 0.8), (3.2, 2.0), (4.4, 3.4)]}.items():
        x, y = s.at[key]
        walks.append((key, [(x + a, y + b) for a, b in pts], 0.8))

    def on_walk(a, b, d):
        return any(iso.dist_to_polyline((a, b), p) < d for _, p, _ in walks)

    def snow_r(t):
        c_, s_ = math.cos(t), math.sin(t)
        r_ = 1.0 / ((abs(c_ / 10.6) ** 3 + abs(s_ / 11.2) ** 3) ** (1 / 3))
        r_ *= 1 + 0.045 * math.sin(5 * t + 1.0) + 0.035 * math.sin(9 * t + 2.0)
        while r_ > 2:
            a, b = ca + 0.2 + c_ * r_, cb + 0.6 + s_ * r_
            if south(a) + 2.0 < b < north(a) - 2.0 and -10.2 < a - ca < 10.8:
                break
            r_ -= 0.12
        return r_
    ring = [(math.tau * i / 150, snow_r(math.tau * i / 150)) for i in range(150)]
    iso.use_collection("BG")
    for name, grow, z, col in (("W10SnowRim", 0.16, 0.016, "snow_sh"), ("W10SnowTop", 0.0, 0.024, "snow_g")):
        vi.poly(name, [P2W(ca + 0.2 + math.cos(t) * (q + grow), cb + 0.6 + math.sin(t) * (q + grow)) for t, q in ring], z, 0.02, col)

    def in_snow(a, b):
        da, db = a - ca - 0.2, b - cb - 0.6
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
        thin = tall and rng.random() < 0.4
        if kind in old_props or blocked(a, b, kind) or near < 3.6 or in_field or thin or on_walk(a, b, 1.2 if tall else 0.9) or (not tall and in_snow(a, b)):
            bpy.data.objects.remove(o)

    for name, pts, w in walks:
        iso.ribbon_plan(f"W10Walk{name}", iso.smooth(pts, 5), w, 0.034, "cobble")

    r = Ruin("W10Mid", P2W(ca, cb), 1.0, rng)  # 광장 가운데: 털실 공·선물 상자를 두른 눈 쌓인 큰 나무

    def statue(loc, st, g):
        x, y = loc
        for rad, z, col in ((0.95, 0.16, "stone"), (0.62, 0.42, "boulder")):
            cyl(r.nm("Ring"), (x, y, z / 2 + 0.02), rad, z, col, verts=22, outline=0.014)
        cyl(r.nm("Trunk"), (x, y, 0.62), 0.1, 0.4, "trunk", verts=10, outline=0.009)
        for k, (zz, rr) in enumerate(((1.0, 0.66), (1.48, 0.52), (1.9, 0.36))):
            cone(r.nm("XPine"), (x, y, zz), rr, 0.05, 0.72, "pine", verts=14, outline=0.015)
            cone(r.nm("XSnow"), (x, y, zz + 0.17), rr * 0.72, 0.04, 0.56, "snow", verts=14, outline=0.008)
            for j in range(5):
                t = math.radians(-150 + 30 * j + 14 * k)
                ball(r.nm("XBal"), (x + math.cos(t) * rr * 0.86, y + math.sin(t) * rr * 0.86, zz - 0.28), 0.075, ("yarn_r", "aur_g", "lamp_on", "aur_v")[(j + k) % 4], outline=0.006, sub=2)
        ball(r.nm("XStar"), (x, y, 2.36), 0.13, "gold_trim", outline=0.009, sub=1)
        for k in range(4):
            t = math.tau * k / 4 + 0.6
            box(r.nm("Gift"), (x + math.cos(t) * 0.7, y + math.sin(t) * 0.6, 0.55), (0.22, 0.22, 0.22), ("yarn_r", "aur_b", "yarn_g", "yarn_m")[k], rot=(0, 0, t), outline=0.008)
    v3.facing(statue)(P2W(ca, cb + 0.9), 1, rng)
    for t in (0.75, 2.4, 5.5):
        inst("lamp", ca + math.cos(t) * 3.1, cb + math.sin(t) * 3.0)
    inst("bench", ca - 1.5, cb - 2.8, rotz=math.pi / 4)

    iso.proto("snowpine", v7.snow_pine)
    iso.proto("snowtree", v7.snow_tree)
    iso.proto("snowbush", v7.snow_bush)
    iso.use_collection("BG")
    placed = []
    for o in list(bpy.data.objects):
        if o.name.startswith(("I_tree", "I_pine")):
            a, b = W2P(o.location.x, o.location.y)
            if mine(a, b):
                if -4 < a - ca < 9 and b - cb > 10.5:
                    bpy.data.objects.remove(o)
                    continue
                placed.append((a, b))
                if in_snow(a, b):
                    o.instance_collection = iso.PROTO["snowpine" if rng.random() < 0.6 else "snowtree"]
    for _ in range(1500):
        a, b = ca + rng.uniform(-10.4, 11.0), cb + rng.uniform(-11.4, 13.0)
        if not mine(a, b) or iso.near_road(a, b, 1.15) or iso.near_river(a, b, 2.0) or blocked(a, b, "fl", 0.05) or on_walk(a, b, 0.9) or math.hypot(a - ca, (b - cb) * 0.8) < 3.8:
            continue
        if any(math.dist((a, b), q) < 1.35 for q in placed):
            continue
        placed.append((a, b))
        u = rng.random()
        if not in_snow(a, b):
            inst(rng.choice(["fl_white", "bush_white", "bush"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.75, 1.0))
        elif u < 0.24 and not blocked(a, b, "pine") and not iso.near_road(a, b, 1.7):
            inst("snowpine", a, b, rotz=rng.uniform(0, 6), s=rng.uniform(0.8, 1.1))
        elif u < 0.5:
            inst("snowbush", a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.75, 1.0))
        elif u < 0.7:
            x, y = P2W(a, b)
            snow(r, ((0, 0, rng.uniform(0.2, 0.34)),), x, y)
        else:
            inst(rng.choice(["rock0", "rock1"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.6, 0.95))

    for key in OBJECTS:
        for st in (0, 1):
            iso.use_collection(f"OBJ10_{key}_{st}")
            OBJ_FUNCS[key](P2W(*s.at[key]), st, random.Random(zlib.crc32(("V10" + key).encode())))
    iso.use_collection("BG")

    frng = random.Random(101)
    for name in sorted(names() - before):
        o = bpy.data.objects[name]
        if o.type != "MESH":
            continue
        if "Leaf" in name:
            if len(o.data.vertices) >= 42:
                ic.fluff(o, frng)
            for p in o.data.polygons:
                p.use_smooth = True
        elif any(t in name for t in ("SnowC", "SnowP", "SnowB", "SnowM", "Dome", "Yarn", "Mug", "Steam", "Smoke", "Sweet")) and len(o.data.vertices) > 30:
            for p in o.data.polygons:
                p.use_smooth = True
    return s
