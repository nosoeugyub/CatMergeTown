# 마을 5 등대 언덕 마을 — 복구 오브젝트 10개 (12-13). 마을 4(village04_iso.py)와 같은 방식.
# 설정: 바닷바람에 밀려온 모래에 파묻히고 등대 불이 꺼진 바닷가. 조개껍데기·해초가 붙었다 (1 태풍, 2 산사태, 3 가뭄, 4 안개와 다르게).
# 자리: 섬 서쪽 해안. 부두·고깃배·절벽은 해안선을 재서 놓는다.
import math
import random
import zlib

import bpy
import village01_iso as vi
import village03_iso as v3
import village04_iso as v4
from mathutils import Euler, Matrix, Vector

ic, C = vi.ic, vi.C
box, cyl, ball, cone = v3.box, v3.cyl, v3.ball, v3.cone
Ruin, Home = vi.Ruin, vi.Home
turned, nearest_on_roads = v4.turned, v3.nearest_on_roads

for _k, _v in {"coral_roof": (0.96, 0.56, 0.46), "coral_dk": (0.80, 0.40, 0.34), "navy_roof": (0.36, 0.50, 0.70), "navy_dk": (0.24, 0.34, 0.52),
               "aqua_roof": (0.46, 0.78, 0.78), "aqua_dk": (0.30, 0.58, 0.60), "dune": (0.96, 0.86, 0.62), "dune_dk": (0.88, 0.75, 0.50),
               "shell_w": (0.99, 0.95, 0.88), "shell_p": (0.98, 0.74, 0.70), "shell_o": (0.98, 0.78, 0.52), "kelp": (0.36, 0.48, 0.28),
               "kelp_dk": (0.26, 0.36, 0.24), "gl_mint": (0.62, 0.90, 0.80), "gl_sky": (0.60, 0.82, 0.96), "gl_rose": (0.98, 0.72, 0.78),
               "gl_amber": (1.0, 0.80, 0.44), "salt_w": (0.98, 0.98, 1.0), "brine": (0.70, 0.88, 0.92), "lamp_on": (1.0, 0.90, 0.52),
               "salt_wall": (0.72, 0.68, 0.60), "salt_roof": (0.46, 0.48, 0.50), "gray_wood": (0.56, 0.50, 0.44), "cliff_rock": (0.80, 0.70, 0.60), "cliff_side": (0.62, 0.51, 0.43),
               "sunset": (0.99, 0.62, 0.42), "sunset_p": (0.92, 0.56, 0.66), "beachgrass": (0.66, 0.74, 0.40), "fire": (1.0, 0.66, 0.24)}.items():
    C.setdefault(_k, _v)

OBJECTS = ["sand", "dune", "stall", "hut", "salt", "dock", "cliff", "boat", "lamp", "light"]
# 광장 중심(SITES V05)에서 평면 거리: a = 화면 오른쪽, b = 화면 위쪽 땅. COAST 는 a 를 해안선에서 잰다 (+ = 땅 쪽)
SPOT = {"sand": (5.4, 5.8), "hut": (-5.0, 5.8), "salt": (1.2, -8.6), "stall": (-9.6, -6.0), "dune": (-7.3, -1.7), "lamp": (7.4, -1.0)}
COAST = {"light": (4.3, 2.9), "dock": (-0.5, -2.3), "boat": (-1.75, -7.2), "cliff": (3.1, -11.2)}
SIZE = {"sand": 1.5, "hut": 1.35, "salt": 1.45}
CLEAR = {"sand": 2.9, "hut": 2.3, "salt": 2.9, "stall": 2.1, "dune": 2.6, "lamp": 2.5, "light": 2.9, "dock": 2.9, "boat": 1.8, "cliff": 2.9}
QUEST_Z = {"sand": 3.3, "hut": 3.0, "salt": 3.0, "stall": 2.5, "dune": 1.2, "lamp": 2.6, "light": 6.6, "dock": 1.5, "boat": 2.6, "cliff": 2.9}
RESIDENT = {"N34": ("sand", -1.0, -3.0), "N35": ("light", 1.6, -2.9), "N36": ("dock", 3.4, 1.3), "N37": ("lamp", -2.6, -1.9), "N38": ("dune", 0.6, 2.0),
            "N39": ("stall", 2.1, -0.4), "N40": ("salt", 1.4, -2.9), "N41": ("cliff", 2.6, -1.8)}


# ───────── 공통 부품 (turned 안: x = 화면 오른쪽, -y = 보는 쪽) ─────────

def drift(r, spots, x=0.0, y=0.0):
    """밀려온 모래 더미 (x, y 는 월드 또는 turned 좌표)."""
    for dx, dy, rr in spots:
        ball(r.nm("Drift"), (x + dx, y + dy, 0.02), rr, "dune", scale=(1.35, 1.15, 0.52), outline=0.012, sub=3)
        ball(r.nm("Drift"), (x + dx + rr * 0.7, y + dy - rr * 0.5, 0.0), rr * 0.6, "dune_dk", scale=(1.4, 1.0, 0.45), outline=0.009, sub=3)


def kelp(r, x, y, spots, z=0.05):
    for k, (dx, dy) in enumerate(spots):
        for j in range(4):
            t = 0.9 * j + k
            ball(r.nm("Kelp"), (x + dx + math.cos(t) * 0.15 * j, y + dy + math.sin(t) * 0.09 * j, z), 0.12, "kelp" if j % 2 else "kelp_dk", scale=(1.5, 0.7, 0.35), outline=0.006, sub=2)


def scallop(r, x, y, z, s, col, rib="shell_w", flat=False):
    """부채꼴 조개. flat 이면 바닥에 누웠다."""
    for k in range(5):
        t = math.radians(-56 + 28 * k)
        dx, up = math.sin(t) * 0.17 * s, math.cos(t) * 0.17 * s
        p = (x + dx, y + up * 0.8, z + 0.03 * s) if flat else (x + dx, y, z + up)
        o = ball(r.nm("Shell"), p, 0.15 * s, col if k % 2 == 0 else rib, scale=(0.52, 0.3, 1.15) if not flat else (0.52, 1.15, 0.3), outline=0.006, sub=2)
        o.rotation_euler = (0, t, 0) if not flat else (0, 0, -t)
    ball(r.nm("ShellK"), (x, y, z + (0.02 if flat else -0.01)), 0.07 * s, col, outline=0.005, sub=2)


def bottle(r, x, y, z, s, col, cork=True):
    cyl(r.nm("Bot"), (x, y, z + 0.15 * s), 0.1 * s, 0.3 * s, col, verts=14, outline=0.009)
    ball(r.nm("BotS"), (x, y, z + 0.3 * s), 0.1 * s, col, scale=(1, 1, 0.6), outline=0.006, sub=2)
    cyl(r.nm("BotN"), (x, y, z + 0.4 * s), 0.045 * s, 0.14 * s, col, verts=10, outline=0.006)
    if cork:
        cyl(r.nm("Cork"), (x, y, z + 0.49 * s), 0.05 * s, 0.07 * s, "wood_light", verts=8, outline=0.004)


def glass_lamp(r, x, y, z, s=1.0, col="lamp_on"):
    """유리 등불: 쇠테 두른 유리 통."""
    cyl(r.nm("GLb"), (x, y, z - 0.17 * s), 0.13 * s, 0.06 * s, "navy_dk", verts=8, outline=0.006)
    cyl(r.nm("GLg"), (x, y, z), 0.115 * s, 0.3 * s, col, verts=8, outline=0.008)
    cone(r.nm("GLc"), (x, y, z + 0.21 * s), 0.17 * s, 0.03 * s, 0.14 * s, "navy_dk", verts=8, outline=0.007)


def glow(r, x, y, z, rr):
    o = ball(r.nm("Mist"), (x, y, z), rr, "lamp_on", outline=0.0, sub=4)
    o.data.materials[0] = v4.mist_mat("lamp_on")
    for p in o.data.polygons:
        p.use_smooth = True


def barnacles(r, spots):
    for x, y, z, n in spots:
        for k in range(n):
            t = 2.4 * k
            cone(r.nm("Barn"), (x + math.cos(t) * 0.07 * (k % 3), y - 0.02, z + math.sin(t) * 0.07 * (k % 3)), 0.06, 0.025, 0.08, "shell_w", verts=7, rot=(math.radians(90), 0, 0), outline=0.004)


def grass_tuft(r, x, y, s=1.0):
    for k in range(6):
        t = -0.5 + 0.2 * k
        cone(r.nm("BGrass"), (x + 0.1 * (k - 2.5) * s, y, 0.24 * s), 0.04 * s, 0.0, 0.55 * s, "beachgrass" if k % 2 else "leaf", verts=4, rot=(0, t, 0), outline=0.004)


def since(before):
    return [bpy.data.objects[n] for n in set(o.name for o in bpy.data.objects) - before]


def names():
    return set(o.name for o in bpy.data.objects)


def tilt(before, c, rot):
    """before 뒤로 만든 것들을 점 c 둘레로 통째로 기울인다."""
    m = Matrix.Translation(c) @ Euler(rot).to_matrix().to_4x4() @ Matrix.Translation(c).inverted()
    for o in since(before):
        o.matrix_basis = m @ o.matrix_basis


def house_drift(r, spots):
    for lx, ly, rr in spots:
        p = r.q(lx, ly, 0)
        drift(r, ((0, 0, rr),), p[0], p[1])


# ───────── 집 3채 ─────────

def obj_sand(loc, st, rng):
    """모래 창고: 산호색 지붕 유리 공방. 지붕 위 큰 유리 구슬, 모래 더미와 체, 유리병 선반."""
    s = SIZE["sand"]
    if st:
        h = Home("SandNew", loc, s, "wall_cream", "coral_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        p = q(-0.24, -0.4, h.top + 0.4)
        cyl(r.nm("OrbBase"), (p[0], p[1], p[2] + 0.02), 0.26, 0.14, "navy_dk", verts=14, outline=0.01)
        ball(r.nm("Orb"), (p[0], p[1], p[2] + 0.46), 0.46, "gl_sky", outline=0.016, sub=4)
        ball(r.nm("OrbHi"), (p[0] + 0.12, p[1] - 0.36, p[2] + 0.62), 0.11, "salt_w", scale=(1, 0.5, 1.2), outline=0.0, sub=2)
        for k in range(3):
            ball(r.nm("OrbIn"), (p[0] - 0.14 + 0.14 * k, p[1] - 0.36, p[2] + 0.3 + 0.05 * (k % 2)), 0.1, ("gl_mint", "gl_rose", "gl_amber")[k], outline=0.0, sub=2)
        for k in range(5):  # 문 위 천막
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "coral_dk" if k % 2 == 0 else "shell_w", rot=(math.radians(-25), 0, 0), outline=0.01)
        for k in range(2):  # 유리병 선반 (오른쪽 벽)
            b("Shelf", 0.78, 0.1, 0.1 + 0.36 * k, (0.3, 0.8, 0.04), "wood_light", outline=0.01)
            for j in range(4):
                p = q(0.78, -0.2 + 0.2 * j, 0.12 + 0.36 * k)
                bottle(r, p[0], p[1], p[2], 0.75, ("gl_mint", "gl_rose", "gl_sky", "gl_amber")[(j + k) % 4], cork=(j + k) % 2 == 0)
        for sy in (-0.3, 0.5):
            b("ShelfLeg", 0.78, sy, 0.22, (0.26, 0.05, 0.72), "wood_dark", outline=0.006)
        p = q(0.78, -0.78, 0)  # 모래 더미와 모래 체
        cone(r.nm("SandPile"), (p[0], p[1], 0.32), 0.62, 0.06, 0.6, "dune", verts=20, outline=0.013)
        cyl(r.nm("Sieve"), (p[0] - 0.1, p[1] - 0.12, 0.78), 0.4, 0.14, "wood", verts=20, rot=(0.4, -0.15, 0), outline=0.013)
        cyl(r.nm("SieveNet"), (p[0] - 0.12, p[1] - 0.15, 0.84), 0.34, 0.05, "dune_dk", verts=20, rot=(0.4, -0.15, 0), outline=0.0)
        h.pots(("flower_white", "shell_o", "flower_white"))
        return
    r = Ruin("SandOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 1.0), (-0.24, 0.84), (0.0, 1.06), (0.22, 0.7), (0.5, 0.9)], color="salt_wall")
    r.wall("left", [(-0.5, 0.36), (-0.1, 0.6), (0.2, 0.9), (0.5, 1.0)], color="salt_wall")
    r.wall("right", [(-0.5, 0.3), (0.1, 0.5), (0.5, 0.9)], color="salt_wall")
    r.wall("front", [(0.18, 0.42), (0.34, 0.3), (0.5, 0.36)], color="salt_wall")
    r.hole_back(0.0, 0.56)
    r.b("RoofSlab", -0.16, 0.22, 0.96, (0.9, 0.6, 0.07), "coral_dk", rot=(0.48, -0.16, 0.05), outline=0.018)
    r.b("RoofSlab", 0.86, -0.34, 0.12, (0.62, 0.5, 0.06), "salt_roof", rot=(0.16, 0.5, 0.3), outline=0.016)
    for lx, ly, col in ((0.1, -0.9, "gl_mint"), (0.34, -1.02, "gl_sky"), (-0.2, -1.04, "gl_rose"), (0.5, -0.84, "gl_amber")):  # 깨진 유리
        p = r.q(lx, ly, -0.1)
        cone(r.nm("Shard"), (p[0], p[1], 0.14), 0.12, 0.02, 0.3, col, verts=3, rot=(0.5, 0.6, lx * 9), outline=0.009)
    p = r.q(-0.78, -0.86, 0)
    cyl(r.nm("Sieve"), (p[0], p[1], 0.36), 0.42, 0.14, "gray_wood", verts=18, rot=(1.2, 0.4, 0.3), outline=0.013)
    r.beam((-0.46, 0.3, 0.8), (0.3, -0.4, 0.14), thick=0.08, color="gray_wood")
    r.rubble(7, 5, 4)
    r.weeds(6, 2)
    house_drift(r, ((-0.5, -0.36, 0.95), (0.1, 0.0, 0.62), (0.66, 0.1, 0.8), (-0.1, -0.78, 0.5)))


def obj_hut(loc, st, rng):
    """등대지기 오두막: 남색 지붕 흰 벽. 구명환, 닻, 망원경, 바람개비 물고기."""
    s = SIZE["hut"]
    if st:
        h = Home("HutNew", loc, s, "shell_w", "navy_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("boulder")
        for k in range(12):  # 구명환 (앞벽 위)
            t = math.tau * k / 12
            p = q(0.0, -0.64, h.top + 0.08)
            ball(r.nm("Ring"), (p[0] - 0.12 + math.cos(t) * 0.25, p[1], p[2] + math.sin(t) * 0.25), 0.095, "coral_roof" if k % 3 == 0 else "salt_w", outline=0.008, sub=2)
        p = Vector(q(-0.3, -0.36, h.top + 0.34))  # 물고기 바람개비
        cyl(r.nm("VaneP"), (p.x, p.y, p.z + 0.42), 0.035, 0.95, "navy_dk", verts=8, outline=0.006)
        ball(r.nm("Fish"), (p.x, p.y, p.z + 0.98), 0.21, "gl_amber", scale=(1.35, 0.4, 0.8), outline=0.011)
        cone(r.nm("FishT"), (p.x + 0.35, p.y, p.z + 0.98), 0.17, 0.02, 0.26, "coral_roof", verts=3, rot=(0, math.radians(-90), 0), outline=0.009)
        ball(r.nm("FishE"), (p.x - 0.17, p.y - 0.08, p.z + 1.02), 0.03, "hollow", outline=0.0, sub=1)
        p = q(0.98, -0.5, 0)  # 망원경
        for k in range(3):
            t = math.tau * k / 3
            cyl(r.nm("TriP"), (p[0] + math.cos(t) * 0.15, p[1] + math.sin(t) * 0.15, 0.42), 0.035, 0.86, "wood_dark", verts=6, rot=(math.sin(t) * 0.3, -math.cos(t) * 0.3, 0), outline=0.006)
        cyl(r.nm("Scope"), (p[0] - 0.05, p[1], 1.0), 0.11, 0.6, "navy_roof", verts=14, rot=(0, math.radians(-68), 0), outline=0.011)
        cyl(r.nm("ScopeR"), (p[0] - 0.32, p[1], 1.11), 0.14, 0.1, "gold_trim", verts=14, rot=(0, math.radians(-68), 0), outline=0.008)
        p = q(-0.52, -0.86, 0)  # 닻
        cyl(r.nm("AnP"), (p[0], p[1], 0.5), 0.05, 0.8, "navy_dk", verts=8, outline=0.008)
        box(r.nm("AnB"), (p[0], p[1], 0.74), (0.36, 0.07, 0.07), "navy_dk", outline=0.007)
        for k in range(7):
            t = math.radians(200 + 23 * k)
            ball(r.nm("AnA"), (p[0] + math.cos(t) * 0.28, p[1], 0.38 + math.sin(t) * 0.26), 0.06, "navy_dk", outline=0.006, sub=2)
        p = q(0.3, -0.78, 0.58)
        glass_lamp(r, p[0], p[1], p[2], 1.0)
        b("Chest", 0.46, -0.84, 0.0, (0.36, 0.24, 0.22), "wood", outline=0.012)
        b("ChestB", 0.46, -0.84, 0.0, (0.38, 0.26, 0.05), "gold_trim", outline=0.004)
        return
    r = Ruin("HutOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.7), (-0.2, 1.0), (0.1, 0.8), (0.5, 1.1)], color="salt_wall")
    r.wall("left", [(-0.5, 0.3), (0.0, 0.5), (0.5, 0.7)], color="salt_wall")
    r.wall("right", [(-0.5, 0.6), (0.0, 0.8), (0.5, 1.1)], color="salt_wall")
    r.wall("front", [(0.16, 0.5), (0.5, 0.62)], color="salt_wall")
    r.hole_back(-0.14, 0.5)
    r.b("RoofSlab", 0.2, 0.2, 1.02, (0.84, 0.6, 0.07), "navy_dk", rot=(0.46, 0.18, 0.05), outline=0.018)
    r.b("RoofSlab", -0.82, 0.1, 0.12, (0.6, 0.5, 0.06), "navy_dk", rot=(0.1, -0.55, 0.2), outline=0.016)
    p = r.q(0.5, -0.92, 0)  # 모래에 반쯤 묻힌 구명환
    for k in range(8):
        t = math.radians(10 + 22 * k)
        ball(r.nm("Ring"), (p[0] + math.cos(t) * 0.3, p[1], 0.1 + math.sin(t) * 0.3), 0.1, "coral_dk" if k % 3 == 0 else "salt_wall", outline=0.008, sub=2)
    cyl(r.nm("AnP"), (r.q(-0.4, -0.96, 0)[0], r.q(-0.4, -0.96, 0)[1], 0.3), 0.055, 0.9, "gray_wood", verts=8, rot=(0.5, 0.9, 0), outline=0.008)
    r.beam((-0.4, -0.4, 0.14), (0.4, 0.2, 0.7), thick=0.08, color="gray_wood")
    r.post(-0.46, -0.46, 0.8, 0.14)
    r.rubble(6, 5, 3)
    r.weeds(6, 2)
    house_drift(r, ((0.62, -0.3, 0.85), (-0.3, -0.4, 0.62), (-0.72, 0.3, 0.6)))


def salt_mound(r, x, y, s=1.0, col="salt_w"):
    cone(r.nm("Salt"), (x, y, 0.24 * s + 0.08), 0.3 * s, 0.04 * s, 0.42 * s, col, verts=16, outline=0.01)


def obj_salt(loc, st, rng):
    """소금 창고: 청록 지붕 돌집. 앞·옆에 소금밭 네모 칸과 흰 소금 더미, 소금 자루."""
    s = SIZE["salt"]
    x, y = loc
    if st:
        h = Home("SaltNew", loc, s, "wall_stone", "aqua_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("boulder")
        b("SignB", -0.2, -0.66, h.top + 0.2, (0.5, 0.06, 0.3), "wood_light", outline=0.014)  # 소금 더미 간판
        cone(r.nm("SignS"), q(-0.2, -0.7, h.top + 0.2), 0.15 * s, 0.02, 0.2 * s, "salt_w", verts=12, outline=0.008)
        for k in range(2):  # 소금밭 (오른쪽)
            p = q(1.1, -0.56 + 0.86 * k, 0)
            box(r.nm("Pan"), (p[0], p[1], 0.1), (1.25, 1.12, 0.16), "wood", outline=0.012)
            box(r.nm("PanW"), (p[0], p[1], 0.17), (1.08, 0.96, 0.05), "brine", outline=0.0)
            for dx, dy, f in ((-0.24, 0.16, 0.85), (0.24, 0.2, 0.75), (0.04, -0.22, 0.95)):
                salt_mound(r, p[0] + dx, p[1] + dy, f)
        p = q(1.5, -0.2, 0)  # 소금 긁개
        cyl(r.nm("RakeP"), (p[0] - 0.2, p[1] - 0.3, 0.75), 0.03, 1.3, "wood_light", verts=6, rot=(0.25, 0.3, 0), outline=0.006)
        for lx, ly, f in ((0.32, -0.86, 1.0), (0.52, -0.94, 0.85)):  # 소금 자루
            p = q(lx, ly, 0)
            ball(r.nm("Sack"), (p[0], p[1], 0.3), 0.26 * f, "sack", scale=(1, 0.95, 1.1), outline=0.012)
            ball(r.nm("SackTop"), (p[0], p[1], 0.55 * f), 0.17 * f, "salt_w", scale=(1, 1, 0.6), outline=0.006, sub=2)
        h.pots(("flower_white", "petal_sky", "flower_white"))
        p = q(-0.5, -0.76, 0.56)
        glass_lamp(r, p[0], p[1], p[2], 0.95)
        return
    r = Ruin("SaltOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.8), (-0.2, 0.6), (0.14, 0.98), (0.5, 0.7)], color="salt_wall")
    r.wall("left", [(-0.5, 0.6), (0.0, 0.9), (0.5, 0.8)], color="salt_wall")
    r.wall("right", [(-0.5, 0.2), (0.1, 0.44), (0.5, 0.7)], color="salt_wall")
    r.hole_back(0.2, 0.44)
    r.b("RoofSlab", -0.4, 0.1, 0.76, (0.8, 0.6, 0.07), "aqua_dk", rot=(0.36, 0.42, 0.1), outline=0.018)
    r.b("RoofSlab", 0.2, -0.74, 0.04, (0.7, 0.44, 0.06), "aqua_dk", rot=(0.2, -0.1, 0.5), outline=0.016)
    for k in range(2):  # 깨진 소금밭: 모래가 찼다
        p = r.q(1.1, -0.56 + 0.86 * k, 0)
        for sg in (-1, 1):
            box(r.nm("PanE"), (p[0] + sg * 0.58, p[1], 0.1), (0.1, 1.1, 0.16), "gray_wood", rot=(0, 0, 0.12 * sg * (k + 1)), outline=0.01)
        box(r.nm("PanE"), (p[0], p[1] - 0.52, 0.1), (1.2, 0.1, 0.16), "gray_wood", rot=(0, 0.1, 0.1), outline=0.01)
        box(r.nm("PanM"), (p[0], p[1], 0.07), (1.06, 0.98, 0.04), "mud", outline=0.0)
        ball(r.nm("Drift"), (p[0] + 0.2, p[1] + 0.1, 0.06), 0.36, "dune", scale=(1.3, 1, 0.45), outline=0.009, sub=3)
    for lx, ly in ((0.5, -0.96), (-0.6, -0.9)):
        p = r.q(lx, ly, 0)
        ball(r.nm("Sack"), (p[0], p[1], 0.14), 0.26, "salt_wall", scale=(1.3, 0.9, 0.6), outline=0.012)
    r.beam((-0.3, -0.46, 0.1), (0.46, -0.1, 0.5), thick=0.08, color="gray_wood")
    r.post(0.46, -0.46, 0.74, 0.14)
    r.rubble(7, 6, 4)
    r.weeds(6, 2)
    house_drift(r, ((-0.62, -0.2, 0.8), (0.05, -0.2, 0.55), (0.3, 0.6, 0.5)))


# ───────── 그 밖의 과제 ─────────

def obj_light(loc, st, rng):
    """언덕 등대: 바위 언덕 위 큰 등대 (구간 결말 건물이라 가장 크다)."""
    x, y = loc
    r = Ruin("Light%d" % st, loc, 1.0, rng)
    for w, d, z in ((2.7, 2.5, 0.36), (2.2, 1.95, 0.76)):
        pts = [(x + math.cos(t) * w * (1 + 0.05 * math.sin(4 * t)), y + math.sin(t) * d * (1 + 0.05 * math.cos(3 * t))) for t in [math.tau * i / 40 for i in range(40)]]
        vi.poly(r.nm("Hill"), pts, z, 0.42, "grass" if st else "dune", outline=0.016, side="cliff_side")
    for k in range(4):  # 언덕 계단
        box(r.nm("HStep"), (x + 0.5 + 0.1 * k, y - 1.62 - 0.27 * k, 0.8 - 0.2 * k), (0.8, 0.3, 0.16), "stone" if st else "boulder", rot=(0, 0 if st else 0.12 * (k % 2), 0), outline=0.011)
    ty, z0 = y + 0.35, 0.76

    def rad(t):
        return 0.98 - 0.36 * t
    H = 4.5
    if st:
        cyl(r.nm("TBase"), (x, ty, z0 + 0.16), 1.16, 0.34, "stone", verts=24, outline=0.016)
        n = 5
        for k in range(n):  # 흰·남색 띠 탑
            a, b_ = k / n, (k + 1) / n
            cone(r.nm("Tower"), (x, ty, z0 + 0.3 + H * (a + b_) / 2), rad(a), rad(b_), H / n, "navy_roof" if k % 2 else "shell_w", verts=28, outline=0.018)
        for zz, dx in ((1.5, -0.2), (3.3, 0.16)):  # 창
            rr = rad((zz - 0.3) / H)
            box(r.nm("TWin"), (x + dx, ty - rr + 0.02, z0 + zz), (0.3, 0.1, 0.42), "lantern_lt", outline=0.012)
            box(r.nm("TSill"), (x + dx, ty - rr - 0.04, z0 + zz - 0.25), (0.42, 0.16, 0.06), "wood_light", outline=0.008)
        box(r.nm("TDoor"), (x + 0.36, ty - 0.97, z0 + 0.72), (0.52, 0.14, 0.86), "coral_roof", rot=(0, 0, 0.3), outline=0.014)
        ball(r.nm("Knob"), (x + 0.5, ty - 1.03, z0 + 0.7), 0.045, "gold_trim", outline=0.004, sub=1)
        z1 = z0 + 0.3 + H
        cyl(r.nm("Gal"), (x, ty, z1 + 0.06), 0.96, 0.14, "navy_dk", verts=24, outline=0.014)  # 난간 마루
        for k in range(12):
            t = math.tau * k / 12
            cyl(r.nm("GalP"), (x + math.cos(t) * 0.86, ty + math.sin(t) * 0.86, z1 + 0.3), 0.028, 0.4, "shell_w", verts=6, outline=0.005)
            u = math.tau * (k + 0.5) / 12
            box(r.nm("GalR"), (x + math.cos(u) * 0.84, ty + math.sin(u) * 0.84, z1 + 0.5), (0.47, 0.05, 0.05), "shell_w", rot=(0, 0, u + math.pi / 2), outline=0.005)
        cyl(r.nm("Lens"), (x, ty, z1 + 0.56), 0.46, 0.84, "lamp_on", verts=16, outline=0.014)  # 등실
        for k in range(8):
            t = math.tau * (k + 0.5) / 8
            cyl(r.nm("LensP"), (x + math.cos(t) * 0.47, ty + math.sin(t) * 0.47, z1 + 0.56), 0.03, 0.86, "navy_dk", verts=6, outline=0.004)
        ball(r.nm("Bulb"), (x, ty - 0.42, z1 + 0.56), 0.2, "salt_w", scale=(1, 0.4, 1.3), outline=0.0, sub=3)
        cone(r.nm("Dome"), (x, ty, z1 + 1.22), 0.66, 0.1, 0.5, "coral_roof", verts=20, outline=0.016)
        ball(r.nm("DomeTop"), (x, ty, z1 + 1.5), 0.13, "gold_trim", outline=0.009, sub=2)
        glow(r, x, ty + 1.3, z1 + 0.2, 1.75)
        for k in range(9):  # 언덕 꽃
            t = math.radians(188 + 20 * k)
            px, py = x + math.cos(t) * 1.95, y + math.sin(t) * 1.7
            if abs(px - x - 0.6) < 0.62:
                continue
            ball(r.nm("HLeaf"), (px, py, 0.82), 0.2, "leaf", outline=0.009)
            ball(r.nm("HFl"), (px + 0.05, py - 0.14, 0.98), 0.08, ("flower_white", "shell_p", "flower_yellow")[k % 3], outline=0.005, sub=1)
        return
    cyl(r.nm("TBase"), (x, ty, z0 + 0.16), 1.16, 0.34, "boulder", verts=24, outline=0.016)
    for k in range(2):
        a, b_ = k / 5, (k + 1) / 5
        cone(r.nm("Tower"), (x, ty, z0 + 0.3 + H * (a + b_) / 2), rad(a), rad(b_), H / 5, "navy_dk" if k % 2 else "salt_wall", verts=28, outline=0.018)
    for k in range(13):  # 부러진 윗선
        t = math.tau * k / 13
        hz = (0.9, 1.2, 1.4, 1.5, 1.2, 1.0, 0.6, 0.35, 0.2, 0.3, 0.16, 0.3, 0.6)[k]
        rr = rad(0.4) - 0.05
        box(r.nm("TJag"), (x + math.cos(t) * rr, ty + math.sin(t) * rr, z0 + 0.3 + H * 0.4 + hz / 2), (0.14, 0.42, hz), "salt_wall", rot=(0, -0.06, t), outline=0.014)
    cyl(r.nm("TIn"), (x, ty, z0 + 0.32 + H * 0.4), 0.72, 0.04, "hollow", verts=20, outline=0.0)
    box(r.nm("TWin"), (x - 0.2, ty - 0.88, z0 + 1.5), (0.3, 0.1, 0.42), "hollow", outline=0.012)
    box(r.nm("TBoard"), (x - 0.2, ty - 0.95, z0 + 1.5), (0.5, 0.05, 0.09), "gray_wood", rot=(0, 0.5, 0), outline=0.008)
    box(r.nm("TDoor"), (x + 0.36, ty - 0.97, z0 + 0.66), (0.5, 0.12, 0.76), "hollow", rot=(0, 0, 0.3), outline=0.014)
    for dx, zz, t in ((0.1, 1.1, 0.5), (0.22, 0.86, -0.5), (0.04, 1.74, -0.4), (0.5, 1.6, 0.6)):  # 금
        box(r.nm("Crack"), (x + dx, ty - 0.96 + 0.1 * zz * 0.8, z0 + zz), (0.04, 0.05, 0.34), "hollow", rot=(0, t, 0), outline=0.0)
    before = names()  # 떨어진 등실과 지붕
    px, py = x - 1.35, y - 1.5
    cyl(r.nm("Gal"), (px, py, 0.5), 0.8, 0.12, "navy_dk", verts=20, outline=0.014)
    cyl(r.nm("Lens"), (px, py, 0.9), 0.44, 0.7, "glass", verts=12, outline=0.014)
    for k in range(8):
        t = math.tau * (k + 0.5) / 8
        cyl(r.nm("LensP"), (px + math.cos(t) * 0.46, py + math.sin(t) * 0.46, 0.9), 0.035, 0.74, "navy_dk", verts=6, outline=0.004)
    cone(r.nm("Dome"), (px, py, 1.46), 0.64, 0.1, 0.46, "coral_dk", verts=20, outline=0.016)
    tilt(before, Vector((px, py, 0.5)), (0.35, -0.85, 0.1))
    for k in range(10):
        box(r.nm("TBrick"), (x + rng.uniform(-0.4, 2.0), y - rng.uniform(1.4, 2.4), 0.3 + rng.uniform(0, 0.2)), (0.32, 0.22, 0.2), "salt_wall" if k % 3 else "navy_dk", rot=(rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), rng.uniform(0, 3)), outline=0.01)
    drift(r, ((1.9, 0.5, 0.95), (1.0, -1.5, 0.75), (-2.1, 0.4, 0.8), (0.0, -2.3, 0.6)), x, y)
    kelp(r, x, y, ((-0.3, -2.5), (2.2, -1.4)), 0.2)


def plank_deck(r, x0, x1, y, w, z, st, rng, skip=()):
    n = max(2, int((x1 - x0) / 0.34))
    for k in range(n):
        if k in skip:
            continue
        px = x0 + (x1 - x0) * (k + 0.5) / n
        col = ("wood_light" if k % 2 else "wood") if st else "gray_wood"
        wob = 0 if st else 1
        box(r.nm("Plank"), (px, y, z), (0.3, w, 0.08), col, rot=(wob * rng.uniform(-0.1, 0.1), wob * rng.uniform(-0.12, 0.12), wob * rng.uniform(-0.1, 0.1)), outline=0.01)
    return n


def obj_dock(loc, st, rng):
    """부두: 모래밭에서 바다(화면 왼쪽)로 뻗은 나무 부두, 끝에 넓은 마루와 등."""
    x, y = loc
    r = Ruin("Dock%d" % st, loc, 1.0, rng)
    z = 0.46
    xs = (-2.5, -1.2, 0.1, 1.4, 2.5)
    for k, dx in enumerate(xs):
        for sg in (-1, 1):
            if not st and (k, sg) in ((1, -1), (2, 1)):
                continue
            lean = 0 if st else rng.uniform(-0.24, 0.24)
            cyl(r.nm("DPost"), (x + dx, y + sg * 0.72, 0.36), 0.11, 1.15 if st else rng.uniform(0.8, 1.2), "wood_dark" if st else "gray_wood", verts=10, rot=(lean, lean, 0), outline=0.012)
    if st:
        plank_deck(r, x - 2.7, x + 2.7, y, 1.36, z, 1, rng)
        for sg in (-1, 1):
            box(r.nm("DEdge"), (x, y + sg * 0.7, z - 0.06), (5.4, 0.09, 0.14), "wood_dark", outline=0.009)
        box(r.nm("DEnd"), (x - 1.95, y, z + 0.05), (1.6, 2.5, 0.1), "wood", outline=0.014)  # 끝 마루
        for k in range(4):
            box(r.nm("DLine"), (x - 2.6 + 0.4 * k, y, z + 0.105), (0.04, 2.46, 0.01), "wood_dark", outline=0.0)
        for sg in (-1, 1):
            cyl(r.nm("DPost"), (x - 2.62, y + sg * 1.14, 0.4), 0.11, 1.2, "wood_dark", verts=10, outline=0.012)
        for k in range(4):  # 밧줄 난간 (뒤쪽)
            a, b_ = xs[k] if k else -1.2, xs[k + 1]
            if b_ <= a:
                continue
            for j in range(4):
                t0, t1 = j / 4, (j + 1) / 4
                p0, p1 = (Vector((x + a + (b_ - a) * t, y + 0.74, 0.88 - 0.16 * math.sin(math.pi * t))) for t in (t0, t1))
                o = box(r.nm("Rope"), tuple((p0 + p1) / 2), ((p1 - p0).length + 0.02, 0.05, 0.05), "rope", outline=0.006)
                o.rotation_euler = (p1 - p0).to_track_quat("X", "Z").to_euler()
        cyl(r.nm("LP"), (x - 1.4, y + 1.05, 1.15), 0.06, 1.4, "navy_dk", verts=8, outline=0.009)  # 부두 등
        glass_lamp(r, x - 1.4, y + 1.05, 2.0, 1.35)
        box(r.nm("Crate"), (x - 2.2, y + 0.75, z + 0.32), (0.46, 0.46, 0.44), "wood_light", rot=(0, 0, 0.2), outline=0.012)
        for k in range(4):
            ball(r.nm("CFish"), (x - 2.32 + 0.09 * k, y + 0.7 + 0.05 * (k % 2), z + 0.6), 0.12, "petal_sky" if k % 2 else "shell_p", scale=(1.4, 0.6, 0.6), outline=0.007, sub=2)
        cyl(r.nm("Barrel"), (x - 1.35, y - 0.95, z + 0.32), 0.21, 0.5, "wood", verts=14, outline=0.011)
        cyl(r.nm("BarB"), (x - 1.35, y - 0.95, z + 0.34), 0.22, 0.06, "navy_dk", verts=14, outline=0.0)
        for k in range(10):  # 사려 놓은 밧줄
            t = math.tau * k / 10
            ball(r.nm("Coil"), (x - 2.25 + math.cos(t) * 0.2, y - 0.7 + math.sin(t) * 0.2, z + 0.14), 0.06, "rope", outline=0.005, sub=1)
        for sg, col in ((-1, "coral_roof"), (1, "gl_amber")):  # 부표
            ball(r.nm("Buoy"), (x + 0.8 * sg - 0.6, y - 0.92, 0.36), 0.17, col, outline=0.01)
        return
    plank_deck(r, x - 2.7, x + 2.7, y, 1.36, z - 0.06, 0, rng, skip=(2, 3, 5, 6, 7, 10))
    box(r.nm("DEdge"), (x + 1.4, y - 0.7, z - 0.1), (2.2, 0.09, 0.13), "gray_wood", rot=(0, 0.08, 0), outline=0.009)
    box(r.nm("DEdge"), (x - 1.9, y + 0.7, z - 0.1), (1.5, 0.09, 0.13), "gray_wood", rot=(0, -0.2, 0), outline=0.009)
    for dx, dy, t in ((-0.8, -1.15, 0.5), (-1.7, -1.3, 1.9), (0.1, 1.2, 2.6), (-0.4, -0.2, 1.2)):  # 물에 뜬 널
        box(r.nm("Float"), (x + dx, y + dy, 0.04), (1.1, 0.26, 0.08), "gray_wood", rot=(0.06, 0.04, t), outline=0.01)
    cyl(r.nm("LP"), (x + 1.9, y - 1.15, 0.34), 0.06, 1.5, "navy_dk", verts=8, rot=(1.45, 0, 0.9), outline=0.009)
    cyl(r.nm("Barrel"), (x + 2.2, y + 1.15, 0.22), 0.22, 0.56, "gray_wood", verts=14, rot=(1.5, 0, 0.6), outline=0.011)
    drift(r, ((2.5, 0.3, 0.75), (2.2, -1.0, 0.5)), x, y)
    kelp(r, x, y, ((-2.2, 0.8), (0.5, -0.8), (-1.2, 0.4), (1.3, 0.9)), 0.12)
    barnacles(r, ((x - 2.5, y - 0.84, 0.3, 5), (x + 0.1, y - 0.84, 0.34, 4)))


def hull(r, x, y, L, w, z, depth, col, n=24):
    """위에서 본 배 모양(왼쪽이 뱃머리)을 아래로 민 판."""
    pts = []
    for i in range(n):
        t = math.tau * i / n
        c, s = math.cos(t), math.sin(t)
        px = c * L if c > 0 else c * L * 1.08
        sharp = 1.0 if c > 0 else 1 - 0.75 * (-c) ** 2.6
        pts.append((x + px, y + (abs(s) ** 0.7) * math.copysign(1, s) * w * sharp))
    return vi.poly(r.nm("Hull"), pts, z, depth, col, outline=0.016)


def obj_boat(loc, st, rng):
    """고깃배: 남색 선체, 크림 조타실, 돛대와 그물. 파손은 기울어 모래톱에 걸렸다."""
    x, y = loc
    r = Ruin("Boat%d" % st, loc, 1.0, rng)
    navy, trim, cab, roof = ("navy_roof", "shell_w", "wall_cream", "coral_roof") if st else ("navy_dk", "salt_wall", "salt_wall", "coral_dk")
    before = names()
    hull(r, x, y, 1.25, 0.56, 0.24, 0.3, navy)
    hull(r, x, y, 1.38, 0.64, 0.46, 0.24, navy)
    hull(r, x, y, 1.44, 0.69, 0.54, 0.1, trim)
    hull(r, x, y, 1.26, 0.54, 0.56, 0.04, "wood_light" if st else "gray_wood")
    box(r.nm("Cab"), (x + 0.45, y, 0.96), (0.78, 0.74, 0.8), cab, outline=0.016)
    if st:
        for dx in (0.28, 0.63):
            box(r.nm("CWin"), (x + dx, y - 0.38, 1.06), (0.25, 0.05, 0.28), "glass", outline=0.011)
        box(r.nm("CWinS"), (x + 0.05, y, 1.06), (0.05, 0.4, 0.28), "glass", outline=0.011)
        box(r.nm("CRoof"), (x + 0.45, y, 1.42), (1.0, 0.96, 0.13), roof, outline=0.015)
        cyl(r.nm("CStack"), (x + 0.68, y + 0.16, 1.66), 0.11, 0.4, "shell_w", verts=12, outline=0.011)
        cyl(r.nm("CStackB"), (x + 0.68, y + 0.16, 1.78), 0.115, 0.1, roof, verts=12, outline=0.0)
        cyl(r.nm("Mast"), (x - 0.28, y, 1.52), 0.05, 1.96, "wood", verts=8, outline=0.01)
        box(r.nm("Boom"), (x - 0.62, y, 1.84), (0.78, 0.05, 0.05), "wood", rot=(0, 0.35, 0), outline=0.008)
        cone(r.nm("Flag"), (x - 0.06, y, 2.34), 0.19, 0.0, 0.4, "gl_amber", verts=3, rot=(0, math.radians(90), 0), outline=0.009)
        for k in range(6):  # 줄에 매단 작은 깃발
            t = k / 5
            cone(r.nm("Pen"), (x - 0.3 - 0.9 * t, y - 0.02, 2.2 - 1.4 * t), 0.09, 0.0, 0.17, ("coral_roof", "shell_w", "gl_mint")[k % 3], verts=3, rot=(math.radians(180), 0, 0), outline=0.005)
        for k in range(7):  # 그물과 물고기
            ball(r.nm("Net"), (x - 0.62 + 0.13 * (k % 4), y - 0.16 + 0.22 * (k // 4), 0.68), 0.16, "aqua_dk" if k % 2 else "aqua_roof", scale=(1, 1, 0.7), outline=0.007, sub=2)
        for k, dx in enumerate((-0.55, 0.0, 0.55)):  # 뱃전 튜브
            ball(r.nm("Fend"), (x + dx, y - 0.7, 0.34), 0.13, "salt_w" if k % 2 else "coral_roof", scale=(0.8, 0.6, 1.1), outline=0.008)
        for k in range(8):  # 뱃전 물결
            t = math.radians(196 + 21 * k)
            ball(r.nm("Foam"), (x + math.cos(t) * 1.5, y + math.sin(t) * 0.82, 0.0), 0.15, "sea_light", scale=(1.5, 0.8, 0.3), outline=0.0, sub=2)
        return
    box(r.nm("CWin"), (x + 0.5, y - 0.38, 1.04), (0.34, 0.05, 0.3), "hollow", outline=0.011)
    box(r.nm("CBoard"), (x + 0.5, y - 0.43, 1.04), (0.52, 0.04, 0.08), "gray_wood", rot=(0, 0.5, 0), outline=0.007)
    box(r.nm("CRoof"), (x + 0.62, y, 1.38), (0.9, 0.9, 0.11), roof, rot=(0.1, 0.34, 0), outline=0.015)
    cyl(r.nm("Mast"), (x - 0.28, y, 0.98), 0.05, 0.9, "gray_wood", verts=8, outline=0.01)
    box(r.nm("Hole"), (x - 0.5, y - 0.6, 0.36), (0.36, 0.12, 0.24), "hollow", rot=(0, 0.2, 0), outline=0.01)
    tilt(before, Vector((x, y, 0.1)), (0.36, -0.2, 0.12))
    cyl(r.nm("MastB"), (x - 0.5, y - 1.0, 0.08), 0.05, 1.5, "gray_wood", verts=8, rot=(0, 1.5, 0.3), outline=0.01)
    ball(r.nm("Drift"), (x + 0.5, y + 0.5, -0.06), 0.9, "dune", scale=(1.5, 0.9, 0.3), outline=0.01, sub=3)
    kelp(r, x, y, ((-0.9, -0.7), (0.6, -0.9), (1.3, 0.1)), 0.06)
    barnacles(r, ((x + 0.1, y - 0.66, 0.2, 6), (x + 0.75, y - 0.6, 0.24, 5)))


def obj_cliff(loc, st, rng):
    """노을 절벽: 층층 바위 위 전망 마루. 노을 그리는 이젤, 벤치, 분홍 꽃."""
    x, y = loc
    r = Ruin("Cliff%d" % st, loc, 1.0, rng)
    tiers = ((2.6, 2.1, 0.5, 0.0), (2.15, 1.65, 1.0, 0.3), (1.75, 1.25, 1.5, 0.55))
    for k, (w, d, z, off) in enumerate(tiers):
        pts = [(x + math.cos(t) * w * (1 + 0.07 * math.sin(5 * t + k)), y + off + math.sin(t) * d * (1 + 0.06 * math.cos(4 * t + k))) for t in [math.tau * i / 36 for i in range(36)]]
        vi.poly(r.nm("Rock"), pts, z, 0.54, "grass" if (st and k == 2) else "dune" if k == 0 else "cliff_rock", outline=0.018, side="cliff_side")
    for k in range(6):  # 오르는 돌계단 (오른쪽 앞)
        if not st and k in (1, 4):
            continue
        box(r.nm("CStep"), (x + 1.95 - 0.2 * k, y - 1.5 + 0.2 * k, 0.16 + 0.26 * k), (0.62, 0.42, 0.18), "stone" if st else "boulder", rot=(0, 0 if st else rng.uniform(-0.2, 0.2), -0.6), outline=0.011)
    for k in range(11):  # 바위 결
        t = math.radians(205 + 13 * k)
        w, d, zt, off = tiers[1 + k % 2]
        ball(r.nm("Ledge"), (x + math.cos(t) * w * 1.02, y + off + math.sin(t) * d * 1.02, zt - 0.3), 0.24, "cliff_rock" if k % 3 else "boulder", scale=(1.2, 0.8, 0.9), outline=0.011, sub=1)
    cy, z = y + 0.55, 1.5
    if st:
        box(r.nm("Deck"), (x - 0.35, cy - 0.1, z + 0.07), (2.2, 1.5, 0.1), "wood_light", outline=0.014)
        for k in range(5):
            box(r.nm("DLine"), (x - 1.2 + 0.43 * k, cy - 0.1, z + 0.125), (0.03, 1.48, 0.01), "wood_dark", outline=0.0)
        for k in range(5):  # 난간 (왼쪽·뒤)
            cyl(r.nm("RP"), (x - 1.4 + 0.52 * k, cy + 0.62, z + 0.4), 0.045, 0.62, "shell_w", verts=8, outline=0.008)
        for k in range(3):
            cyl(r.nm("RP"), (x - 1.4, cy - 0.78 + 0.5 * k, z + 0.4), 0.045, 0.62, "shell_w", verts=8, outline=0.008)
        box(r.nm("RR"), (x - 0.36, cy + 0.62, z + 0.68), (2.16, 0.07, 0.07), "shell_w", outline=0.008)
        box(r.nm("RR"), (x - 1.4, cy - 0.1, z + 0.68), (0.07, 1.46, 0.07), "shell_w", outline=0.008)
        ex, ey = x + 0.2, cy - 0.15  # 이젤과 노을 그림
        for sg in (-1, 1):
            cyl(r.nm("EzL"), (ex + sg * 0.2, ey - 0.02, z + 0.62), 0.035, 1.15, "wood", verts=6, rot=(0, -sg * 0.16, 0), outline=0.007)
        cyl(r.nm("EzB"), (ex, ey + 0.2, z + 0.6), 0.035, 1.1, "wood", verts=6, rot=(0.3, 0, 0), outline=0.006)
        box(r.nm("Canvas"), (ex, ey - 0.1, z + 0.86), (1.12, 0.05, 0.84), "salt_w", outline=0.013)
        for zz, hh, col in ((1.12, 0.26, "sunset"), (0.9, 0.18, "gl_amber"), (0.67, 0.28, "sunset_p")):
            box(r.nm("Paint"), (ex, ey - 0.14, z + zz), (1.0, 0.02, hh), col, outline=0.0)
        cyl(r.nm("PSun"), (ex + 0.08, ey - 0.16, z + 0.95), 0.14, 0.02, "lamp_on", verts=16, rot=(math.radians(90), 0, 0), outline=0.0)
        box(r.nm("Bench"), (x - 0.85, cy - 0.3, z + 0.36), (0.8, 0.28, 0.06), "coral_roof", outline=0.01)
        for sg in (-1, 1):
            box(r.nm("BLeg"), (x - 0.85 + sg * 0.3, cy - 0.3, z + 0.23), (0.06, 0.26, 0.24), "wood_dark", outline=0.006)
        for dx, dy in ((1.1, 0.1), (1.3, 0.5), (0.95, -0.5), (-1.0, -1.0), (-0.4, -1.1)):
            ball(r.nm("CLeaf"), (x + dx, cy + dy, z + 0.08), 0.2, "leaf", outline=0.009)
            for k in range(3):
                ball(r.nm("CFl"), (x + dx - 0.1 + 0.1 * k, cy + dy - 0.14, z + 0.2 + 0.04 * (k % 2)), 0.08, ("shell_p", "flower_white", "flower_pink")[k], outline=0.005, sub=1)
        glass_lamp(r, x - 1.4, cy + 0.62, z + 0.94, 1.0)
        return
    box(r.nm("Deck"), (x - 0.4, cy - 0.1, z + 0.12), (1.5, 1.3, 0.1), "gray_wood", rot=(0.18, -0.16, 0.1), outline=0.014)
    for dx, dy, l1 in ((-1.4, 0.6, 0.3), (-0.4, 0.62, -0.3), (0.6, 0.6, 0.2), (-1.4, -0.4, -0.5)):
        cyl(r.nm("RP"), (x + dx, cy + dy, z + 0.34), 0.05, 0.6, "salt_wall", verts=8, rot=(l1, l1, 0), outline=0.008)
    box(r.nm("RR"), (x - 0.9, cy + 0.6, z + 0.5), (1.1, 0.07, 0.07), "salt_wall", rot=(0, 0.3, 0), outline=0.008)
    box(r.nm("Canvas"), (x + 0.7, cy - 0.9, z + 0.06), (0.8, 0.6, 0.05), "salt_wall", rot=(0.2, 0.1, 0.5), outline=0.012)
    box(r.nm("Paint"), (x + 0.7, cy - 0.9, z + 0.1), (0.6, 0.3, 0.02), "curtain_old", rot=(0.2, 0.1, 0.5), outline=0.0)
    for k in (1, 3):  # 갈라진 틈
        dx = -1.3 + 0.62 * k
        for j in range(3):
            box(r.nm("Crack"), (x + dx + 0.09 * (j % 2), y - 0.5 - 0.42 * j, 1.52 if j == 0 else 1.02 if j == 1 else 0.52), (0.06, 0.46, 0.02), "hollow", rot=(0, 0, 0.5 * (1 if (j + k) % 2 else -1)), outline=0.0)
    for k in range(9):  # 굴러떨어진 바위
        ball(r.nm("Fall"), (x + rng.uniform(-2.2, 1.6), y - rng.uniform(1.9, 2.8), 0.16), rng.uniform(0.2, 0.36), "cliff_rock" if k % 2 else "boulder", scale=(1.2, 1, 0.8), outline=0.012, sub=1)
    for dx, zz, t in ((-0.9, 0.8, 0.4), (-0.2, 1.1, -0.5), (0.6, 0.7, 0.5)):
        box(r.nm("Crack"), (x + dx, y - 1.45, zz), (0.05, 0.1, 0.5), "hollow", rot=(0, t, 0), outline=0.0)
    drift(r, ((-1.9, -1.4, 0.7), (1.0, -1.7, 0.6)), x, y)
    kelp(r, x, y, ((-0.6, -2.5), (1.9, -2.0)), 0.06)


def obj_stall(loc, st, rng):
    """조개 노점: 민트·흰 줄무늬 천막, 조개 간판, 진주와 조개 바구니."""
    x, y = loc
    r = Ruin("Stall%d" % st, loc, 1.0, rng)
    cyl(r.nm("Mat"), (x, y, 0.04), 1.7, 0.05, "dune", verts=26, outline=0.01)
    if st:
        box(r.nm("Counter"), (x, y - 0.1, 0.42), (2.1, 0.7, 0.72), "wood_light", outline=0.016)
        for k in range(6):
            box(r.nm("CLine"), (x - 0.9 + 0.36 * k, y - 0.46, 0.4), (0.03, 0.02, 0.66), "wood", outline=0.0)
        box(r.nm("CTop"), (x, y - 0.12, 0.82), (2.3, 0.86, 0.09), "wood", outline=0.012)
        for sx in (-1, 1):
            for sy in (-0.42, 0.5):
                cyl(r.nm("SP"), (x + sx * 1.1, y + sy, 1.05), 0.06, 2.0, "shell_w", verts=8, outline=0.01)
        for k in range(7):  # 줄무늬 천막
            cxx = x - 1.14 + 0.38 * k
            col = "aqua_roof" if k % 2 == 0 else "shell_w"
            box(r.nm("Aw"), (cxx, y - 0.1, 2.12), (0.385, 1.45, 0.07), col, rot=(0.34, 0, 0), outline=0.011)
            ball(r.nm("AwF"), (cxx, y - 0.79, 1.84), 0.19, col, scale=(1, 0.3, 0.9), outline=0.009, sub=2)
        scallop(r, x, y - 0.66, 2.36, 2.3, "shell_p")  # 간판 조개
        for k, (dx, col) in enumerate(((-0.8, "shell_p"), (-0.35, "shell_o"), (0.1, "gl_mint"), (0.52, "shell_p"))):  # 진열한 조개
            scallop(r, x + dx, y - 0.34, 0.9, 1.25, col)
        cone(r.nm("Conch"), (x + 0.9, y - 0.26, 1.04), 0.16, 0.02, 0.4, "shell_o", verts=10, rot=(0.3, 0.9, 0), outline=0.01)
        for dx, col in ((-0.95, "shell_o"), (0.95, "shell_p")):  # 앞 바구니
            cone(r.nm("SBk"), (x + dx, y - 0.92, 0.2), 0.24, 0.34, 0.3, "wood", verts=16, outline=0.012)
            for k in range(5):
                t = math.tau * k / 5
                ball(r.nm("SIn"), (x + dx + math.cos(t) * 0.17, y - 0.92 + math.sin(t) * 0.15, 0.38), 0.12, col if k % 2 else "shell_w", scale=(1, 1, 0.7), outline=0.006, sub=2)
        for sg in (-1, 1):
            glass_lamp(r, x + sg * 1.18, y - 0.72, 1.48, 0.9)
        return
    box(r.nm("Counter"), (x - 0.2, y, 0.3), (1.5, 0.6, 0.56), "gray_wood", rot=(0.1, 0.16, 0.12), outline=0.016)
    for sx, sy, l1 in ((-1.1, -0.4, 0.3), (1.1, 0.5, -0.4), (-1.1, 0.5, 0.1)):
        cyl(r.nm("SP"), (x + sx, y + sy, 0.7), 0.06, 1.35, "gray_wood", verts=8, rot=(0.15, l1, 0), outline=0.01)
    for k in range(5):  # 찢어져 내려앉은 천막
        box(r.nm("Aw"), (x - 0.7 + 0.38 * k, y + 0.12, 1.02 - 0.16 * k), (0.385, 1.2, 0.06), "aqua_dk" if k % 2 == 0 else "salt_wall", rot=(0.36, 0.38, 0.06), outline=0.011)
    for k, (dx, dy) in enumerate(((-0.8, -0.9), (-0.3, -1.15), (0.3, -0.95), (0.8, -1.2), (1.2, -0.6))):
        scallop(r, x + dx, y + dy, 0.12, 1.0, ("shell_p", "shell_o", "salt_wall")[k % 3], flat=True)
    cone(r.nm("SBk"), (x + 1.0, y - 0.2, 0.26), 0.24, 0.34, 0.3, "gray_wood", verts=16, rot=(1.3, 0, 0.5), outline=0.012)
    drift(r, ((-1.2, -0.5, 0.65), (1.1, 0.5, 0.6), (0.1, -0.6, 0.34)), x, y)
    kelp(r, x, y, ((0.2, -1.35), (-1.4, 0.5)), 0.08)


def obj_dune(loc, st, rng):
    """모래 언덕 길: 모래 언덕 사이로 난 널길. 파손은 모래에 파묻혀 널 끝만 보인다."""
    x, y = loc
    r = Ruin("Dune%d" % st, loc, 1.0, rng)
    if st:
        for dx, dy, rr in ((-1.7, 1.25, 0.8), (0.2, 1.35, 0.95), (1.9, 1.2, 0.7), (-0.7, -1.2, 0.62), (1.3, -1.25, 0.7), (-2.2, -1.1, 0.5)):  # 길 양옆으로 물러난 언덕
            ball(r.nm("Drift"), (x + dx, y + dy, 0.0), rr, "dune", scale=(1.4, 0.8, 0.5), outline=0.012, sub=3)
            grass_tuft(r, x + dx + 0.25 * rr, y + dy - 0.3 * rr, 0.95)
        plank_deck(r, x - 2.6, x + 2.6, y, 1.3, 0.16, 1, rng)
        for sg in (-1, 1):
            for k in range(5):
                px = x - 2.4 + 1.2 * k
                cyl(r.nm("PP"), (px, y + sg * 0.76, 0.4), 0.07, 0.8, "wood", verts=8, outline=0.01)
                ball(r.nm("PPc"), (px, y + sg * 0.76, 0.82), 0.09, "shell_w", outline=0.007, sub=2)
                if k < 4:
                    for j in range(3):
                        t0, t1 = j / 3, (j + 1) / 3
                        p0, p1 = (Vector((px + 1.2 * t, y + sg * 0.76, 0.66 - 0.14 * math.sin(math.pi * t))) for t in (t0, t1))
                        o = box(r.nm("Rope"), tuple((p0 + p1) / 2), ((p1 - p0).length + 0.02, 0.05, 0.05), "rope", outline=0.005)
                        o.rotation_euler = (p1 - p0).to_track_quat("X", "Z").to_euler()
        scallop(r, x - 2.5, y - 1.0, 0.14, 1.3, "shell_p", flat=True)
        scallop(r, x + 0.4, y - 1.3, 0.12, 1.1, "shell_o", flat=True)
        for dx, dy, col in ((2.3, -1.0, "shell_p"), (-1.4, -1.35, "flower_white"), (2.5, 0.9, "flower_white")):  # 갯메꽃
            ball(r.nm("DLeaf"), (x + dx, y + dy, 0.12), 0.2, "leaf", scale=(1.3, 1, 0.6), outline=0.008)
            for k in range(3):
                ball(r.nm("DFl"), (x + dx - 0.14 + 0.14 * k, y + dy - 0.1, 0.24), 0.085, col, outline=0.005, sub=1)
        return
    plank_deck(r, x - 2.6, x + 2.6, y, 1.3, 0.13, 0, rng, skip=(1, 4, 5, 8, 9, 13))
    drift(r, ((-1.6, 0.3, 0.95), (0.3, -0.3, 1.05), (1.9, 0.5, 0.9), (-0.5, 1.2, 0.8), (-2.2, -0.9, 0.6), (1.5, -1.1, 0.55)), x, y)
    for dx, sg, l1 in ((-2.4, 1, 0.4), (-0.6, -1, -0.5), (1.1, 1, 0.3), (2.4, -1, -0.3)):
        cyl(r.nm("PP"), (x + dx, y + sg * 0.8, 0.42), 0.07, 0.8, "gray_wood", verts=8, rot=(0.2, l1, 0), outline=0.01)
    box(r.nm("SignOld"), (x + 0.9, y - 0.9, 0.5), (0.7, 0.07, 0.3), "gray_wood", rot=(0.2, 0.4, 0.2), outline=0.012)
    kelp(r, x, y, ((-1.0, -1.2), (2.3, -0.5)), 0.14)
    grass_tuft(r, x - 0.4, y + 1.0, 0.7)


def obj_lamp(loc, st, rng):
    """등불 거리: 길 양옆 유리 등 여섯 개와 줄에 매단 색유리 구슬."""
    x, y = loc
    r = Ruin("Lamps%d" % st, loc, 1.0, rng)
    xs = (-2.0, 0.0, 2.0)
    for k in range(26):  # 길돌
        box(r.nm("Pave"), (x - 2.5 + (k % 9) * 0.62 + 0.2 * (k // 9 % 2), y - 0.42 + 0.42 * (k // 9), 0.055), (0.5, 0.34, 0.05), ("stone", "cobble", "shell_w")[k % 3] if st else "boulder", rot=(0, 0, 0 if st else rng.uniform(-0.4, 0.4)), outline=0.006)
    if st:
        tops = {}
        for sg in (1, -1):
            for dx in xs:
                px, py = x + dx, y + sg * 1.0
                cyl(r.nm("LB"), (px, py, 0.12), 0.18, 0.2, "stone", verts=10, outline=0.01)
                cyl(r.nm("LP"), (px, py, 1.0), 0.06, 1.75, "navy_dk", verts=10, outline=0.01)
                cyl(r.nm("LRg"), (px, py, 0.62), 0.09, 0.08, "gold_trim", verts=10, outline=0.005)
                glass_lamp(r, px, py, 2.06, 1.55)
                glow(r, px, py + 0.5, 1.85, 0.5)
                tops[(dx, sg)] = Vector((px, py, 1.78))
                for k in range(3):  # 등 아래 꽃
                    ball(r.nm("LLeaf"), (px - 0.2 + 0.2 * k, py - 0.14, 0.14), 0.14, "leaf", outline=0.007)
                    ball(r.nm("LFl"), (px - 0.18 + 0.2 * k, py - 0.24, 0.26), 0.065, ("shell_p", "flower_white", "flower_yellow")[k], outline=0.004, sub=1)
        cols = ("gl_mint", "gl_amber", "gl_rose", "gl_sky")
        for sg in (1, -1):
            for i in range(2):
                a, b_ = tops[(xs[i], sg)], tops[(xs[i + 1], sg)]
                n, prev = 8, None
                for k in range(n + 1):
                    t = k / n
                    p = a.lerp(b_, t) - Vector((0, 0, 0.36 * math.sin(math.pi * t)))
                    if prev is not None:
                        v = p - prev
                        o = box(r.nm("Wire"), tuple((p + prev) / 2), (v.length + 0.01, 0.025, 0.025), "navy_dk", outline=0.0)
                        o.rotation_euler = v.to_track_quat("X", "Z").to_euler()
                    if 0 < k < n and k % 2:
                        ball(r.nm("GBall"), (p.x, p.y, p.z - 0.11), 0.105, cols[(k // 2 + i) % 4], outline=0.007, sub=2)
                    prev = p
        return
    for k, (dx, sg) in enumerate([(dx, sg) for sg in (1, -1) for dx in xs]):
        px, py = x + dx, y + sg * 1.0
        cyl(r.nm("LB"), (px, py, 0.1), 0.18, 0.18, "boulder", verts=10, outline=0.01)
        if k in (1, 3):  # 쓰러진 등
            cyl(r.nm("LP"), (px + 0.5, py - 0.3, 0.16), 0.06, 1.5, "navy_dk", verts=10, rot=(1.45, 0, 1.0 + k), outline=0.01)
            cyl(r.nm("GLg"), (px + 1.1, py - 0.55, 0.16), 0.17, 0.4, "glass", verts=8, rot=(1.4, 0, 0.8), outline=0.01)
        elif k == 5:
            cyl(r.nm("LP"), (px, py, 0.5), 0.06, 0.7, "navy_dk", verts=10, rot=(0, 0.2, 0), outline=0.01)
        else:
            lean = (0.2, 0, -0.16, 0, 0.14)[k]
            cyl(r.nm("LP"), (px + lean * 0.8, py, 0.94), 0.06, 1.65, "navy_dk", verts=10, rot=(0, lean, 0), outline=0.01)
            cyl(r.nm("GLg"), (px + lean * 1.9, py, 1.88), 0.17, 0.38, "salt_wall", verts=8, rot=(0, lean, 0), outline=0.01)
            cone(r.nm("GLc"), (px + lean * 2.2, py, 2.14), 0.25, 0.05, 0.2, "navy_dk", verts=8, rot=(0, lean, 0), outline=0.008)
    for k in range(9):
        cone(r.nm("Shard"), (x + rng.uniform(-2.2, 2.4), y - rng.uniform(0.2, 1.4), 0.12), 0.09, 0.01, 0.2, ("gl_mint", "gl_amber", "gl_rose", "gl_sky")[k % 4], verts=3, rot=(rng.uniform(0.2, 1), 0.4, k), outline=0.007)
    drift(r, ((-1.4, 0.2, 0.62), (1.2, 0.4, 0.7), (0.3, -0.9, 0.45), (2.4, -0.7, 0.5)), x, y)


OBJ_FUNCS = {"sand": obj_sand, "hut": obj_hut, "salt": obj_salt, "light": turned(obj_light), "dock": turned(obj_dock), "boat": turned(obj_boat), "cliff": turned(obj_cliff),
             "stall": turned(obj_stall), "dune": turned(obj_dune), "lamp": turned(obj_lamp)}


# ───────── 마을 자리 갈아 끼우기 ─────────

def shore_a(iso, b):
    """b 높이에서 섬 서쪽 해안선의 a."""
    xs = []
    n = len(iso.OUTLINE)
    for i in range(n):
        (ax, ay), (bx, by) = iso.OUTLINE[i], iso.OUTLINE[(i + 1) % n]
        if (ay > b) != (by > b):
            xs.append(ax + (bx - ax) * (b - ay) / (by - ay))
    return min(xs)


def plan(iso, center):
    s = v3.Site()
    s.c = center
    ca, cb = center
    s.at = {k: (ca + a, cb + b) for k, (a, b) in SPOT.items()}
    for k, (off, db) in COAST.items():
        s.at[k] = (shore_a(iso, cb + db) + off, cb + db)
    near = [l for l in iso.ROADS if min(math.dist(p, center) for p in l) < 4]
    s.at["lamp"] = nearest_on_roads(near, s.at["lamp"])[1]
    print("V05 자리", {k: (round(a - ca, 2), round(b - cb, 2)) for k, (a, b) in s.at.items()}, flush=True)
    return s


def quest_point(s, key, P2V):
    return P2V(*s.at[key], QUEST_Z[key])


def resident_points(s, P2V):
    return {rid: P2V(s.at[k][0] + da, s.at[k][1] + db) for rid, (k, da, db) in RESIDENT.items()}


def camera_points(s, P2V):
    a, b = s.c
    return [P2V(a + da, b + db, z) for da in (-19.9, 10.4) for db, z in ((-14.6, 0.0), (12.6, 2.8))]


def palm():
    """바닷가 야자나무: 휜 줄기 + 늘어진 긴 잎 8장."""
    top = Vector((0, 0, 0))
    for k in range(8):
        top = Vector((0.012 * k * k, 0, 0.16 + 0.29 * k))
        cyl(f"Palm{k}", tuple(top), 0.125 - 0.007 * k, 0.32, "trunk" if k % 2 else "wood", verts=10, outline=0.01)
    for k in range(9):
        t = math.tau * k / 9 + 0.2
        prev = top + Vector((0, 0, 0.16))
        for j in range(4):
            drop = (0.16, -0.02, -0.2, -0.32)[j]
            p = prev + Vector((math.cos(t) * 0.27, math.sin(t) * 0.27, drop))
            v = p - prev
            o = ball(f"PFrond{k}_{j}", (0, 0, 0), 0.21, "leaf" if k % 2 else "leaf_mid", scale=(1.05, (0.62, 0.78, 0.66, 0.4)[j], 0.2), outline=0.012, sub=2)
            o.location, o.rotation_euler = (p + prev) / 2, v.to_track_quat("X", "Z").to_euler()
            prev = p
    for k in range(3):
        ball(f"PalmN{k}", (top.x + 0.13 * math.cos(2.1 * k), 0.13 * math.sin(2.1 * k) - 0.05, top.z - 0.02), 0.1, "wood_dark", outline=0.006, sub=2)


def beach_grass():
    rng = random.Random(5)
    for k in range(11):
        cone(f"BG{k}", (rng.uniform(-0.35, 0.35), rng.uniform(-0.22, 0.22), 0.22), 0.045, 0.0, rng.uniform(0.4, 0.62), "beachgrass" if k % 2 else "leaf", verts=4, rot=(rng.uniform(-0.25, 0.25), rng.uniform(-0.4, 0.4), 0), outline=0.004)


def rebuild(iso, center):
    """섬에서 마을 5 자리만 새로 짓는다 (v4.rebuild 와 같은 흐름)."""
    P2W, W2P, inst = iso.P2W, iso.W2P, iso.inst
    before = names()
    rng = random.Random(505)
    s = plan(iso, center)
    ca, cb = center
    fields = []
    for o in list(bpy.data.objects):  # 옛 밭 자리 (밭 나무도 같이 걷는다)
        if o.name.startswith("V05Field") and o.type == "MESH":
            pts = [W2P(*(o.matrix_world @ Vector(v)).xy) for v in o.bound_box]
            fields.append((min(p[0] for p in pts), max(p[0] for p in pts), min(p[1] for p in pts), max(p[1] for p in pts)))

    def mine(a, b):
        da, db = a - ca, b - cb
        return -21 < da < 11.0 and -15.2 < db < 13.0

    for o in list(bpy.data.objects):
        if o.name.startswith("V05") and not o.name.startswith(("V05Plaza", "V05Stone")):
            bpy.data.objects.remove(o)
    bpy.context.view_layer.update()

    def blocked(a, b, kind, pad=0.0):
        tall = kind.startswith(("tree", "pine", "palm"))
        for k, (x, y) in s.at.items():
            rr = CLEAR[k] + pad
            if math.hypot(a - x, (b - y) * 0.8) < rr + (0.5 if tall else 0.0):
                return True
            if tall and abs(a - x) < rr and 0 < y - b < rr + 3.4:
                return True
        return False

    walks = []
    pa, pb = s.at["dune"]
    da_, db_ = s.at["dock"]
    walks.append(("shore", [(da_ + 2.0, db_), (pa - 3.6, (db_ + pb) / 2), (pa - 2.2, pb), (pa + 2.2, pb), (ca - 2.4, cb - 0.6)], 0.95))
    for key in ("sand", "hut", "salt"):
        x, y = P2W(*s.at[key])
        door = W2P(x - 0.12 * SIZE[key], y - 1.15 * SIZE[key])
        edge = (ca + (door[0] - ca) * 0.36, cb + (door[1] - cb) * 0.2 + (1.0 if door[1] > cb else -1.0))
        walks.append((key, [door, ((door[0] + edge[0]) / 2 + 0.3, (door[1] + edge[1]) / 2), edge], 0.85))
    la, lb = s.at["light"]
    walks.append(("light", [(la + 1.0, lb - 2.7), (la + 2.4, lb - 3.6), (pa - 2.4, pb + 0.2)], 0.75))
    ta, tb = s.at["stall"]
    walks.append(("stall", [(ta + 0.2, tb + 0.2), (ta + 0.9, tb + 2.2), (pa - 1.4, pb - 0.2)], 0.75))
    qa, qb = s.at["cliff"]
    walks.append(("cliff", [(qa + 2.4, qb - 1.2), (qa + 3.6, qb + 1.0), (ta + 0.6, tb - 1.4)], 0.75))

    def on_walk(a, b, d):
        return any(iso.dist_to_polyline((a, b), p) < d for _, p, _ in walks)

    old_props = ("debris", "tape", "weeds", "barrel", "crates", "planter", "lamp", "cart", "logs", "stump", "haystack", "boat")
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
        thin = tall and b - cb > -11 and rng.random() < 0.35  # 숲을 성기게
        if (kind in old_props and near < 16) or blocked(a, b, kind) or near < 3.6 or in_field or thin or on_walk(a, b, 1.2 if tall else 0.9):
            bpy.data.objects.remove(o)

    iso.use_collection("BG")
    for name, pts, w in walks:
        iso.ribbon_plan(f"W5Walk{name}", iso.smooth(pts, 5), w, 0.034, "cobble" if name in ("sand", "hut", "salt") else "dune")
    # 광장 가운데: 닻 돌상
    r = Ruin("W5Mid", P2W(ca, cb), 1.0, rng)
    cx, cy = P2W(ca, cb)

    def anchor(loc, st, g):
        x, y = loc
        for rad, z, col in ((0.95, 0.16, "stone"), (0.62, 0.42, "boulder")):
            cyl(r.nm("Ring"), (x, y, z / 2 + 0.02), rad, z, col, verts=22, outline=0.014)
        cyl(r.nm("AncS"), (x, y, 1.22), 0.1, 1.5, "navy_roof", verts=10, outline=0.014)
        box(r.nm("AncB"), (x, y, 1.66), (0.84, 0.13, 0.13), "wood", outline=0.012)
        for k in range(10):
            t = math.tau * k / 10
            ball(r.nm("AncR"), (x + math.cos(t) * 0.17, y, 2.12 + math.sin(t) * 0.17), 0.065, "gold_trim", outline=0.006, sub=2)
        for k in range(15):
            t = math.radians(197 + 10.4 * k)
            ball(r.nm("AncA"), (x + math.cos(t) * 0.66, y, 1.16 + math.sin(t) * 0.62), 0.11 if 1 < k < 13 else 0.15, "navy_roof", outline=0.01, sub=2)
        for k, (dx, dy) in enumerate(((-0.72, -0.3), (0.72, -0.3), (0.0, -0.8))):
            scallop(r, x + dx, y + dy, 0.2, 0.9, ("shell_p", "shell_o", "gl_mint")[k], flat=True)
    v3.facing(anchor)((cx, cy), 1, rng)
    for t in (0.75, 2.5, 5.3):
        inst("lamp", ca + math.cos(t) * 3.1, cb + math.sin(t) * 3.0)
    inst("bench", ca + 1.2, cb - 2.9, rotz=math.pi / 4)

    iso.proto("palm", palm)
    iso.proto("beachgrass", beach_grass)
    iso.use_collection("BG")
    placed = []
    for o in list(bpy.data.objects):  # 바닷가 쪽 나무는 야자수로
        if o.name.startswith(("I_tree", "I_pine")):
            a, b = W2P(o.location.x, o.location.y)
            if mine(a, b):
                placed.append((a, b))
                if a - ca < -5 and rng.random() < 0.6 or rng.random() < 0.12:
                    o.instance_collection = iso.PROTO["palm"]
    for _ in range(1700):
        a, b = ca + rng.uniform(-18, 10.6), cb + rng.uniform(-14.8, 12.4)
        if not iso.inside_island(a, b, 0.5) or iso.near_road(a, b, 1.15) or iso.near_river(a, b, 2.2) or blocked(a, b, "fl", 0.1) or on_walk(a, b, 0.9) or math.hypot(a - ca, (b - cb) * 0.8) < 3.8:
            continue
        if any(math.dist((a, b), q) < 1.45 for q in placed):
            continue
        placed.append((a, b))
        sandy = not iso.inside_island(a, b, 2.0)
        u = rng.random()
        if sandy:
            if u < 0.4:
                inst(rng.choice(["beachgrass", "beachgrass", "rock0", "rock1"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.7, 1.0))
        elif u < 0.08 and not blocked(a, b, "palm") and not iso.near_road(a, b, 1.8):
            inst("palm", a, b, rotz=rng.uniform(0, 6), s=rng.uniform(0.9, 1.15))
        elif u < 0.42:
            inst("beachgrass", a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.8, 1.15))
        elif u < 0.74:
            inst(rng.choice(["fl_white", "fl_pink", "fl_yellow"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.8, 1.15))
        elif u < 0.92:
            inst(rng.choice(["bush", "bush_white", "bush_pink"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.7, 0.95))
        else:
            inst(rng.choice(["rock0", "rock1"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.6, 0.9))

    for key in OBJECTS:
        for st in (0, 1):
            iso.use_collection(f"OBJ5_{key}_{st}")
            OBJ_FUNCS[key](P2W(*s.at[key]), st, random.Random(zlib.crc32(("V05" + key).encode())))
    iso.use_collection("BG")

    frng = random.Random(51)
    for name in sorted(names() - before):
        o = bpy.data.objects[name]
        if o.type == "MESH" and (name.startswith("SL5") or "Leaf" in name):
            if len(o.data.vertices) >= 42:
                ic.fluff(o, frng)
            for p in o.data.polygons:
                p.use_smooth = True
        elif o.type == "MESH" and any(t in name for t in ("Drift", "Orb", "Lens")):
            for p in o.data.polygons:
                p.use_smooth = True
    for name in ("palm", "beachgrass"):
        bpy.context.scene.collection.children.unlink(iso.PROTO[name])
    return s
