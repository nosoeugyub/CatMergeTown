# 마을 2 과수원 언덕 — 복구 오브젝트 10개 (12-03). 마을 1(village01_iso.py)과 같은 방식: 파손(0)/복구(1) 를 같은 카메라로 따로 렌더해 게임이 바꿔 끼운다.
# 설정: 산사태. 폐허마다 진흙과 바위가 덮였고, 무너진 모양도 완성된 모양도 집마다 다르다.
# island_iso.py 가 build(v) 를 부른다 (자리는 island_iso 의 마을 계획을 따른다).
import math
import random
import zlib

import bpy
import village01_iso as vi
from mathutils import Euler, Matrix, Vector

ic, C = vi.ic, vi.C
box, cyl, ball, cone, finish = vi.box, vi.cyl, vi.ball, vi.cone, vi.finish
Ruin, Home = vi.Ruin, vi.Home

for _k, _v in {"mud": (0.58, 0.42, 0.27), "mud_dk": (0.46, 0.33, 0.21), "boulder": (0.70, 0.67, 0.60), "wall_cream": (0.99, 0.92, 0.74),
               "wall_mint": (0.84, 0.95, 0.88), "wall_sky": (0.82, 0.91, 0.98), "wall_stone": (0.82, 0.79, 0.72), "purple_roof": (0.66, 0.54, 0.80),
               "apple_red": (0.90, 0.26, 0.24), "straw": (0.95, 0.82, 0.45), "letter": (0.99, 0.97, 0.90), "post_red": (0.88, 0.28, 0.26),
               "cloth_pink": (0.97, 0.66, 0.74), "cloth_blue": (0.56, 0.72, 0.90), "jam": (0.80, 0.26, 0.32)}.items():
    C.setdefault(_k, _v)

# 순서 = 과제 순서와 같을 필요는 없다 (게임은 이름으로 찾는다)
OBJECTS = ["apple", "sew", "post", "chief", "barn", "well", "cart", "scare", "tree", "rock"]
HOUSE_OF = {"apple": 0, "sew": 1, "post": 2, "chief": 3}          # 집 번호 = island_iso 마을 2 집 순서
RESIDENT_OF = {"N05": 0, "N06": 1, "N07": 2, "N08": 3}
SPREAD = 1.25  # 12-05 T-106: 복구 건물·과제 자리를 광장에서 이만큼 벌린다 (너무 모여 있다는 피드백)
SPOT = {k: (x * SPREAD, y * SPREAD) for k, (x, y) in {"cart": (-2.5, 0.2), "scare": (-2.2, -6.4), "tree": (7.3, -5.6), "rock": (3.9, 2.9)}.items()}  # 광장 중심에서 (평면)
QUEST_Z = {"apple": 3.0, "sew": 3.0, "post": 2.7, "chief": 3.2, "barn": 3.2, "well": 1.9, "cart": 1.5, "scare": 1.5, "tree": 2.6, "rock": 1.4}


# ───────── 산사태 부품 ─────────

def mound(r, lx, ly, rr, h, n=5):
    """진흙 더미: 납작한 덩이 여러 개 + 삐죽 나온 돌."""
    for k in range(n):
        t = math.tau * k / n + r.rng.uniform(-0.3, 0.3)
        d = 0.0 if k == 0 else rr * r.rng.uniform(0.35, 0.6)
        q = r.q(lx, ly, 0.0)
        ball(r.nm("Mud"), (q[0] + math.cos(t) * d * r.s, q[1] + math.sin(t) * d * r.s, 0.1), rr * r.s * (1.0 if k == 0 else r.rng.uniform(0.5, 0.75)),
             "mud" if k % 2 == 0 else "mud_dk", scale=(1.15, 1.0, h * (1.0 if k == 0 else 0.75)), outline=0.014)


def boulder(r, lx, ly, z, rr):
    c = Vector(r.q(lx, ly, z))
    o = ball(r.nm("Boulder"), c, rr * r.s, "boulder", scale=(1.1, 0.95, 0.85), outline=0.016, sub=1)
    turn = Euler([r.rng.uniform(0, 3) for _ in range(3)]).to_matrix().to_4x4()
    m = Matrix.Translation(c) @ turn @ Matrix.Translation(-c)  # ball 은 위치를 메시에 굽는다 → 중심을 두고 돌린다
    o.data.transform(m if o.location.length < 1e-4 else turn)


def apples(r, spots, rr=0.07, color="apple_red"):
    for lx, ly, z in spots:
        ball(r.nm("Apple"), r.q(lx, ly, z), rr * r.s, color, outline=0.006, sub=1)


# ───────── 집: 파손 ─────────

def ruin_apple(loc, s, rng):
    """사과 할멈 집: 뒤에서 쏟아진 진흙에 반쯤 묻히고 지붕 한쪽만 삐죽 나왔다."""
    r = Ruin("AppleOld", loc, s, rng)
    r.floor()
    r.wall("left", [(-0.5, 0.5), (-0.2, 0.7), (0.1, 0.5), (0.5, 0.9)])
    r.wall("front", [(-0.5, 0.5), (-0.4, 0.62), (-0.32, 0.3), (-0.28, 0.1)])
    r.wall("front", [(0.1, 0.16), (0.24, 0.42), (0.5, 0.3)])
    r.wall("right", [(-0.5, 0.3), (-0.2, 0.44), (0.0, 0.2), (0.2, 0.1)])
    r.wall("back", [(-0.5, 0.9), (-0.2, 1.1), (0.0, 0.8), (0.5, 0.5)])
    r.bricks_on("front", [(0.34, 0.16, 0.2, 0.16)])
    mound(r, 0.2, 0.22, 0.62, 0.95, 6)
    mound(r, 0.62, -0.1, 0.36, 0.6, 4)
    r.b("RoofSlab", -0.2, 0.0, 0.86, (0.72, 0.8, 0.07), "old_roof", rot=(0.62, -0.14, 0.12), outline=0.018)
    r.beam((-0.55, 0.05, 1.1), (0.35, 0.1, 0.95), thick=0.09)
    boulder(r, 0.34, -0.06, 0.62, 0.2)
    boulder(r, 0.72, -0.42, 0.05, 0.17)
    r.chimney(-0.3, 0.36, 1.35, lean=-0.08)
    r.b("Crate", -0.44, -0.82, 0.02, (0.32, 0.26, 0.22), "wood", rot=(0.5, 0.2, 0.4), outline=0.012)
    apples(r, [(-0.2, -0.86, -0.06), (-0.06, -0.74, -0.06), (0.08, -0.9, -0.06), (-0.3, -1.0, -0.06), (0.2, -0.72, -0.06)])
    r.rubble(6, 6, 2)
    r.weeds(8, 1)


def ruin_sew(loc, s, rng):
    """재봉소: 앞벽이 통째로 뜯겨 베틀과 찢어진 천이 드러났다."""
    r = Ruin("SewOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 1.0), (-0.3, 0.95), (-0.1, 1.2), (0.12, 1.34), (0.3, 1.0), (0.5, 0.95)])
    r.wall("left", [(-0.5, 0.2), (-0.3, 0.6), (-0.1, 0.5), (0.2, 0.9), (0.5, 1.0)])
    r.wall("right", [(0.1, 0.1), (0.3, 0.5), (0.5, 0.95)])
    r.bricks_on("back", [(0.3, 0.4, 0.24, 0.26), (-0.4, 0.7, 0.16, 0.2)])
    r.hole_back(0.04, 0.66)
    r.post(0.48, -0.48, 0.7, 0.14)
    r.beam((-0.5, 0.4, 1.0), (0.46, -0.46, 0.68), thick=0.08)
    # 베틀
    for lx in (-0.3, 0.06):
        r.b("LoomPost", lx, -0.02, 0.36, (0.06, 0.06, 0.7), "wood", rot=(0.05, 0.08, 0), outline=0.01)
    r.b("LoomTop", -0.12, -0.02, 0.7, (0.56, 0.07, 0.07), "wood", rot=(0, 0.08, 0), outline=0.01)
    r.b("LoomBar", -0.12, -0.02, 0.2, (0.52, 0.06, 0.06), "wood", outline=0.01)
    r.b("LoomCloth", -0.14, -0.05, 0.44, (0.34, 0.02, 0.44), "cloth_pink", rot=(0, 0.06, 0), outline=0.008)
    for k, (lx, col) in enumerate(((-0.4, "cloth_blue"), (-0.2, "straw"), (0.2, "cloth_pink"))):  # 들보에 걸린 찢긴 천
        r.b("Rag", lx, 0.2 - k * 0.12, 0.72, (0.2, 0.02, 0.34 - 0.06 * k), col, rot=(0.1, 0.25 - 0.2 * k, 0.4), outline=0.008)
    for k, (lx, ly, col) in enumerate(((0.3, -0.2, "cloth_blue"), (0.2, -0.76, "cloth_pink"), (-0.4, -0.8, "straw"))):  # 굴러다니는 실타래
        ball(r.nm("Yarn"), r.q(lx, ly, 0.08 if k == 0 else -0.04), 0.1 * s, col, outline=0.01)
    mound(r, 0.62, 0.3, 0.42, 0.7, 4)
    boulder(r, 0.6, 0.0, 0.1, 0.18)
    r.rubble(8, 6, 3)
    r.weeds(10, 2)


def ruin_post(loc, s, rng):
    """우체국: 집터만 남았다. 접수대와 기울어진 우체통, 흩어진 편지."""
    r = Ruin("PostOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.3), (-0.2, 0.2), (0.1, 0.36), (0.3, 0.14), (0.5, 0.2)], color="old_wall_dk")
    r.wall("left", [(-0.5, 0.08), (0.0, 0.24), (0.5, 0.3)], color="old_wall_dk")
    r.b("Counter", 0.04, 0.06, 0.2, (0.74, 0.2, 0.34), "wood", rot=(0, 0.06, 0.06), outline=0.014)
    r.b("CounterTop", 0.04, 0.06, 0.4, (0.84, 0.28, 0.05), "wood_light", rot=(0, 0.06, 0.06), outline=0.01)
    for k in range(3):  # 편지 칸 선반 뼈대
        r.b("Shelf", -0.1, 0.4, 0.26 + k * 0.22, (0.7, 0.14, 0.04), "old_wood", rot=(0, 0.05, 0), outline=0.008)
    for lx in (-0.37, 0.17):
        r.b("ShelfSide", lx, 0.4, 0.44, (0.05, 0.16, 0.74), "old_wood", rot=(0, 0.05, 0), outline=0.01)
    for k in range(18):
        lx, ly = rng.uniform(-0.6, 0.75), rng.uniform(-1.0, 0.3)
        inside = abs(lx) < 0.5 and abs(ly) < 0.5
        r.b("Letter", lx, ly, 0.06 if inside else -0.1, (0.15, 0.1, 0.015), "letter" if k % 4 else "cloth_blue", rot=(0, rng.uniform(-0.1, 0.1), rng.uniform(0, 3)), outline=0.006)
    q = r.q(0.62, -0.66, 0.16)
    cyl(r.nm("Mail"), q, 0.13 * s, 0.5 * s, "post_red", verts=16, rot=(0.3, 0.35, 0), outline=0.014)
    r.b("MailSlot", 0.66, -0.74, 0.3, (0.14, 0.03, 0.03), "hollow", rot=(0.3, 0.35, 0), outline=0.0)
    mound(r, -0.5, 0.44, 0.4, 0.6, 4)
    boulder(r, -0.3, 0.5, 0.36, 0.2)
    boulder(r, 0.42, 0.34, 0.12, 0.14)
    r.rubble(4, 8, 2)
    r.weeds(14, 4)


def ruin_chief(loc, s, rng):
    """촌장 집: 집채만 한 바위가 한가운데 떨어져 돌벽과 기둥만 둘러서 있다."""
    r = Ruin("ChiefOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 1.2), (-0.3, 1.3), (-0.2, 0.9), (0.2, 0.7), (0.36, 1.0), (0.5, 0.7)], color="wall_stone")
    r.wall("left", [(-0.5, 0.6), (-0.3, 0.9), (0.0, 0.8), (0.5, 1.2)], color="wall_stone")
    r.wall("right", [(-0.5, 0.5), (-0.36, 0.3), (0.1, 0.2), (0.3, 0.5), (0.5, 0.7)], color="wall_stone")
    r.wall("front", [(0.26, 0.2), (0.38, 0.44), (0.5, 0.5)], color="wall_stone")
    boulder(r, 0.06, 0.02, 0.36, 0.44)
    boulder(r, -0.28, -0.34, 0.1, 0.16)
    boulder(r, 0.78, 0.2, 0.0, 0.2)
    for lx, ly, hz in ((-0.46, -0.46, 1.15), (0.46, 0.46, 1.1)):
        r.post(lx, ly, hz, 0.1)
    r.beam((-0.46, -0.46, 1.1), (0.14, -0.2, 0.72), thick=0.1)
    r.beam((0.46, 0.46, 1.05), (0.1, 0.1, 0.78), thick=0.1)
    r.b("RoofSlab", -0.3, 0.32, 0.9, (0.5, 0.44, 0.07), "old_roof", rot=(-0.4, 0.5, 0.2), outline=0.016)
    r.b("OldPlate", -0.2, -0.78, 0.0, (0.4, 0.2, 0.05), "wood_light", rot=(0.2, 0.1, -0.3), outline=0.01)
    r.beam((-0.62, -0.7, -0.1), (-0.5, -0.62, 0.7), thick=0.05, color="wood")  # 꽂힌 지팡이
    mound(r, 0.36, 0.5, 0.4, 0.7, 4)
    r.rubble(6, 10, 1)
    r.weeds(12, 2)


# ───────── 집: 복구 ─────────

def home_apple(loc, s, rng):
    """사과 할멈 집: 크림 벽·빨간 지붕, 지붕 위 큰 사과, 잼 병과 사과 상자."""
    h = Home("AppleNew", loc, s, "wall_cream", "roof", rng)
    b, q = h.r.b, h.r.q
    h.dormer(0.2, "wall_cream", 0.34)
    ball(h.r.nm("BigApple"), q(-0.24, -0.3, h.top + 0.62), 0.24 * s, "apple_red", scale=(1.1, 1.1, 0.95), outline=0.016)
    b("Stem", -0.24, -0.3, h.top + 0.9, (0.04, 0.04, 0.14), "wood_dark", rot=(0, 0.2, 0), outline=0.006)
    ball(h.r.nm("AppleLeaf"), q(-0.16, -0.3, h.top + 0.9), 0.08 * s, "leaf", scale=(1.4, 0.6, 0.5), outline=0.006)
    for k, lx in enumerate((0.3, 0.52)):
        b("Crate", lx, -0.8, 0.0, (0.26, 0.24, 0.2), "wood", outline=0.012)
        apples(h.r, [(lx + dx, -0.8 + dy, 0.14) for dx, dy in ((-0.06, -0.05), (0.06, -0.05), (0.0, 0.06))], 0.075, "apple_red" if k == 0 else "flower_yellow")
    b("JamShelf", 0.62, -0.1, 0.2, (0.14, 0.7, 0.05), "wood_light", outline=0.01)
    for k in range(4):
        cyl(h.r.nm("Jam"), q(0.62, -0.36 + k * 0.17, 0.3), 0.055 * s, 0.14 * s, ("jam", "flower_yellow")[k % 2], verts=12, outline=0.008)
        cyl(h.r.nm("JamLid"), q(0.62, -0.36 + k * 0.17, 0.39), 0.06 * s, 0.03 * s, "flower_white", verts=12, outline=0.006)
    h.bunting(("apple_red", "flower_white", "leaf"))
    h.pots(("flower_white", "flower_pink", "flower_white"))


def home_sew(loc, s, rng):
    """재봉소: 민트 벽·보라 지붕, 커다란 단추와 바늘 간판, 색색 빨랫줄."""
    h = Home("SewNew", loc, s, "wall_mint", "purple_roof", rng)
    b, q = h.r.b, h.r.q
    cyl(h.r.nm("Button"), q(0.06, -0.66, 1.06), 0.22 * s, 0.06 * s, "cloth_pink", verts=24, rot=(math.radians(90), 0, 0), outline=0.014)
    for dx, dz in ((-0.05, -0.05), (0.05, -0.05), (-0.05, 0.05), (0.05, 0.05)):
        cyl(h.r.nm("Hole"), q(0.06 + dx, -0.7, 1.06 + dz * 1.2), 0.025 * s, 0.04 * s, "wood_dark", verts=8, rot=(math.radians(90), 0, 0), outline=0.0)
    h.r.beam((0.28, -0.72, 0.82), (-0.2, -0.72, 1.36), thick=0.035, color="stone")
    for k in range(5):  # 문 위 줄무늬 천막
        b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "cloth_pink" if k % 2 == 0 else "flower_white", rot=(math.radians(-25), 0, 0), outline=0.01)
    for ly in (-0.62, 0.5):
        b("LinePost", 1.0, ly, 0.3, (0.05, 0.05, 0.84), "wood_dark", outline=0.008)
    h.r.beam((1.0, -0.62, 0.68), (1.0, 0.5, 0.68), thick=0.02, color="rope")
    for k in range(4):
        b("Cloth", 1.0, -0.42 + k * 0.27, 0.5, (0.02, 0.24, 0.32), ("cloth_blue", "cloth_pink", "straw", "flower_white")[k], outline=0.008)
    for k, col in enumerate(("cloth_blue", "cloth_pink", "straw")):
        ball(h.r.nm("Yarn"), q(0.22 + k * 0.14, -0.8, -0.03 + (0.12 if k == 1 else 0)), 0.1 * s, col, outline=0.01)
    h.side_flowers(("cloth_pink", "flower_white", "cloth_blue"))


def home_post(loc, s, rng):
    """우체국: 하늘색 벽·파란 지붕, 편지봉투 간판, 빨간 우체통, 비둘기집."""
    h = Home("PostNew", loc, s, "wall_sky", "blue_roof", rng)
    b, q = h.r.b, h.r.q
    b("Envelope", 0.04, -0.66, 1.06, (0.52, 0.05, 0.34), "letter", outline=0.016)
    h.r.beam((-0.16, -0.71, 1.22), (0.04, -0.71, 1.06), thick=0.025, color="wood_dark")
    h.r.beam((0.24, -0.71, 1.22), (0.04, -0.71, 1.06), thick=0.025, color="wood_dark")
    ball(h.r.nm("Seal"), q(0.04, -0.72, 1.06), 0.05 * s, "post_red", outline=0.006, sub=1)
    cyl(h.r.nm("Mail"), q(0.4, -0.86, 0.14), 0.15 * s, 0.5 * s, "post_red", verts=18, outline=0.014)
    ball(h.r.nm("MailTop"), q(0.4, -0.86, 0.39), 0.155 * s, "post_red", scale=(1, 1, 0.6), outline=0.012)
    b("MailSlot", 0.4, -1.0, 0.3, (0.16, 0.03, 0.035), "hollow", outline=0.0)
    # 지붕 위 비둘기집
    b("Dove", -0.26, -0.1, h.top + 0.72, (0.3, 0.28, 0.42), "flower_white", outline=0.014)
    for dz in (0.64, 0.82):
        cyl(h.r.nm("DoveHole"), q(-0.26, -0.24, h.top + dz), 0.05 * s, 0.04 * s, "hollow", verts=12, rot=(math.radians(90), 0, 0), outline=0.0)
    cone(h.r.nm("DoveRoof"), q(-0.26, -0.1, h.top + 1.04), 0.3 * s, 0.0, 0.26 * s, "post_red", verts=4, rot=(0, 0, math.radians(45)), outline=0.014)
    for k, (lx, ly, z) in enumerate(((0.1, -0.02, h.top + 0.74), (0.26, -0.02, h.top + 0.74))):
        ball(h.r.nm("Bird"), q(lx, ly, z), 0.07 * s, "flower_white", scale=(1.3, 0.8, 0.9), outline=0.008)
        ball(h.r.nm("BirdHead"), q(lx - 0.06, ly, z + 0.07), 0.04 * s, "flower_white", outline=0.006)
    b("Parcel", 0.66, -0.3, 0.02, (0.26, 0.26, 0.22), "wood_light", outline=0.012)
    b("Parcel", 0.66, -0.3, 0.2, (0.18, 0.18, 0.14), "straw", rot=(0, 0, 0.4), outline=0.01)
    h.bunting(("cloth_blue", "letter", "post_red"))
    h.pots(("flower_yellow", "flower_white", "flower_yellow"))


def home_chief(loc, s, rng):
    """촌장 집: 돌벽 아랫단, 초록 지붕, 망루 다락과 풍향계, 담쟁이."""
    h = Home("ChiefNew", loc, s, "wall_stone", "leaf_roof", rng)
    b, q = h.r.b, h.r.q
    h.brick_base("boulder")
    b("Loft", 0.04, -0.12, h.top + 0.56, (0.6, 0.5, 0.74), "wall_cream", outline=0.018)
    for sx in (-1, 1):
        b("LoftPost", 0.04 + sx * 0.225, -0.35, h.top + 0.56, (0.06, 0.05, 0.74), "wood_dark", outline=0.008)
    b("LoftWin", 0.04, -0.37, h.top + 0.6, (0.26, 0.04, 0.26), "glass", outline=0.012)
    b("LoftRail", 0.04, -0.5, h.top + 0.36, (0.66, 0.05, 0.06), "wood", outline=0.01)
    x, y, _ = q(0.04, -0.12, 0)
    z = h.r.z0 + (h.top + 0.92) * s
    ic._prism(h.r.nm("LoftRoof"), [(-0.42 * s, z), (0.42 * s, z), (0, z + 0.4 * s)], 0.66 * s, "leaf_roof", (x, y, 0), math.radians(90), outline=0.016)
    b("Vane", 0.04, -0.12, h.top + 1.46, (0.03, 0.03, 0.34), "wood_dark", outline=0.006)
    b("VaneArm", 0.04, -0.12, h.top + 1.6, (0.34, 0.03, 0.04), "gold_trim", rot=(0, 0, 0.5), outline=0.008)
    ball(h.r.nm("VaneTop"), q(0.04, -0.12, h.top + 1.68), 0.05 * s, "gold_trim", outline=0.006)
    for k in range(12):
        t = k / 11
        ball(h.r.nm("Ivy"), q(0.53, -0.42 + 0.16 * math.sin(k * 1.7), 0.04 + t * 0.86), 0.08 * s, "leaf" if k % 3 else "leaf_dark", outline=0.007)
    b("Bench", 0.34, -0.86, 0.06, (0.5, 0.16, 0.05), "wood_light", outline=0.01)
    for sx in (-1, 1):
        b("BenchLeg", 0.34 + sx * 0.15, -0.86, -0.04, (0.06, 0.14, 0.18), "wood_dark", outline=0.008)
    h.pots(("flower_pink", "flower_white", "flower_pink"))
    h.side_flowers(("flower_white", "flower_yellow", "flower_white"))


# ───────── 그 밖의 과제 ─────────

def obj_barn(loc, st, rng):
    r = Ruin("Barn%d" % st, loc, 1.75, rng)
    x, y = loc
    if st:
        box("BarnWall", (x, y, 0.95), (2.4, 1.8, 1.6), "barn", outline=0.02, bevel=0.03)
        ic._prism("BarnGable", [(-0.9, 1.75), (0.9, 1.75), (0, 2.65)], 2.4, "barn", (x, y, 0), 0.0, outline=0.016)
        for sg in (-1, 1):
            box(f"BarnRoof{sg}", (x, y + sg * 0.55, 2.25), (2.7, 1.4, 0.1), "flower_white" if sg > 0 else "blue_roof", rot=(-sg * 0.76, 0, 0), outline=0.016)
        box("BarnDoor", (x, y - 0.92, 0.75), (1.0, 0.05, 1.2), "flower_white", outline=0.012)
        for sg in (-1, 1):
            box(f"BarnX{sg}", (x, y - 0.95, 0.75), (1.45, 0.04, 0.08), "barn", rot=(0, sg * 0.87, 0), outline=0.0)
        for dx in (-0.85, 0.85):
            box(f"BarnWin{dx}", (x + dx, y - 0.92, 1.05), (0.34, 0.04, 0.34), "glass", outline=0.012)
        cyl("Silo", (x + 1.75, y + 0.3, 1.5), 0.6, 3.0, "silo", verts=18, outline=0.018)
        ball("SiloTop", (x + 1.75, y + 0.3, 3.0), 0.6, "blue_roof", scale=(1, 1, 0.6), outline=0.016)
        for k, (dx, dy, dz) in enumerate(((-1.7, -0.5, 0.3), (-1.2, -0.95, 0.3), (-1.45, -0.7, 0.82))):
            cyl(f"Hay{k}", (x + dx, y + dy, dz), 0.3, 0.5, "straw", verts=16, rot=(math.radians(90), 0, 0.3), outline=0.014)
        for k in range(3):
            box(f"BarnCrate{k}", (x + 0.75 + k * 0.42, y - 1.25, 0.2), (0.36, 0.36, 0.3), "wood", outline=0.012)
            for j in range(3):
                ball(f"BarnFruit{k}{j}", (x + 0.67 + k * 0.42 + j * 0.08, y - 1.25 - 0.06 * (j % 2), 0.4), 0.08, ("apple_red", "flower_yellow", "cone_orange")[k], outline=0.006, sub=1)
        return
    box("BarnFloor", (x, y, 0.06), (2.5, 1.9, 0.12), "stone", outline=0.012)
    r.wall("back", [(-0.5, 0.8), (-0.3, 0.6), (0.0, 0.9), (0.2, 0.5), (0.5, 0.7)], color="ruin_roof")
    for lx, ly, hz in ((-0.5, -0.5, 0.7), (-0.5, 0.5, 0.95), (0.5, 0.5, 0.9), (0.5, -0.5, 0.4), (0.0, -0.5, 0.75)):
        r.post(lx, ly, hz, 0.14)
    r.b("Slab", -0.2, 0.04, 0.46, (0.8, 0.74, 0.06), "roof_old", rot=(0.5, 0.2, 0.1), outline=0.018)
    r.b("Slab", 0.3, -0.2, 0.24, (0.6, 0.5, 0.06), "roof_old", rot=(-0.2, 0.3, -0.3), outline=0.016)
    r.beam((-0.5, 0.5, 0.9), (0.2, -0.5, 0.2), thick=0.07)
    r.b("OldDoor", 0.0, -0.84, 0.0, (0.5, 0.6, 0.04), "flower_white", rot=(0.1, 0.06, 0.3), outline=0.014)
    cyl("SiloOld", (x + 1.75, y + 0.2, 0.62), 0.6, 1.2, "silo", verts=18, outline=0.018)
    cyl("SiloHole", (x + 1.75, y + 0.2, 1.2), 0.52, 0.06, "hollow", verts=18, outline=0.0)
    cyl("SiloFall", (x + 2.0, y - 0.95, 0.4), 0.42, 1.1, "silo", verts=16, rot=(math.radians(90), 0, 0.9), outline=0.018)
    mound(r, 0.1, 0.5, 0.5, 0.6, 5)
    mound(r, -0.62, 0.1, 0.34, 0.5, 4)
    boulder(r, 0.2, 0.3, 0.4, 0.16)
    r.rubble(10, 4, 3)
    r.weeds(12, 2)


def obj_well(loc, st, rng):
    x, y = loc
    r = Ruin("Well%d" % st, loc, 1.0, rng)
    if st:
        cyl("WellRing", (x, y, 0.32), 0.55, 0.6, "boulder", verts=18, outline=0.014)
        cyl("WellWater", (x, y, 0.6), 0.44, 0.04, "water", verts=18, outline=0.0)
        for sg in (-1, 1):
            box(f"WellPost{sg}", (x + sg * 0.46, y, 1.0), (0.09, 0.09, 1.2), "wood_dark", outline=0.01)
        ic._prism("WellRoof", [(-0.62, 1.5), (0.62, 1.5), (0, 2.0)], 1.25, "roof", (x, y, 0), math.radians(90), outline=0.014)
        box("WellBar", (x, y, 1.28), (1.0, 0.07, 0.07), "wood", outline=0.008)
        cyl("Bucket", (x + 0.1, y - 0.1, 0.94), 0.12, 0.2, "wood_light", verts=12, outline=0.01)
        for k in range(10):
            t = math.tau * k / 10
            ball(f"WellLeaf{k}", (x + math.cos(t) * 0.78, y + math.sin(t) * 0.78, 0.12), 0.14, "leaf", outline=0.007)
            ball(f"WellFl{k}", (x + math.cos(t) * 0.82, y + math.sin(t) * 0.82 - 0.04, 0.24), 0.06, ("flower_pink", "flower_white", "flower_yellow")[k % 3], outline=0.004, sub=1)
        for sg, (dx, dy) in enumerate(((-1.7, 0.5), (1.5, 0.9))):  # 광장 가로등
            cyl(f"LampPole{sg}", (x + dx, y + dy, 0.9), 0.05, 1.8, "lamp", verts=8, outline=0.008)
            ball(f"LampGlow{sg}", (x + dx, y + dy, 1.85), 0.15, "lamp_light", outline=0.008)
            cone(f"LampCap{sg}", (x + dx, y + dy, 2.05), 0.22, 0.0, 0.2, "flag1", verts=8, outline=0.008)
        return
    for k in range(9):
        t = math.tau * k / 9
        if k in (2, 6):
            continue
        box(f"WellSeg{k}", (x + math.cos(t) * 0.5, y + math.sin(t) * 0.5, 0.14 + 0.1 * (k % 3)), (0.2, 0.36, 0.26 + 0.2 * (k % 3)), "boulder",
            rot=(rng.uniform(-0.2, 0.2), rng.uniform(-0.2, 0.2), t), outline=0.01)
    cyl("WellMud", (x, y, 0.16), 0.42, 0.2, "mud_dk", verts=16, outline=0.0)
    r.b("WellBeam", 0.2, -0.2, 0.2, (1.1, 0.09, 0.09), "old_wood", rot=(0.1, -0.5, 0.5), outline=0.01)
    r.b("WellSlab", -0.6, -0.5, -0.1, (0.8, 0.5, 0.06), "roof_old", rot=(0.15, 0.2, 0.4), outline=0.014)
    mound(r, 0.55, 0.5, 0.45, 0.5, 4)
    boulder(r, -0.5, 0.5, 0.0, 0.2)


def obj_cart(loc, st, rng):
    r = Ruin("Cart%d" % st, loc, 1.0, rng)
    x, y = loc
    if st:
        box("CartBody", (x, y, 0.55), (1.2, 0.7, 0.3), "wood", outline=0.014)
        for sg in (-1, 1):
            cyl(f"CartWheel{sg}", (x + sg * 0.42, y - 0.4, 0.3), 0.28, 0.07, "wood_dark", verts=16, rot=(math.radians(90), 0, 0), outline=0.012)
            for sy in (-1, 1):
                box(f"CartPole{sg}{sy}", (x + sg * 0.55, y + sy * 0.3, 1.0), (0.05, 0.05, 0.9), "wood_light", outline=0.008)
        for k in range(6):
            box(f"CartAwn{k}", (x - 0.6 + k * 0.24, y, 1.5), (0.25, 0.95, 0.06), "apple_red" if k % 2 == 0 else "flower_white", rot=(0.12, 0, 0), outline=0.01)
        cyl("JuiceKeg", (x - 0.3, y - 0.05, 0.9), 0.2, 0.4, "wood_light", verts=14, rot=(math.radians(90), 0, 0), outline=0.012)
        for k in range(3):
            cyl(f"Glass{k}", (x + 0.08 + k * 0.18, y - 0.2, 0.8), 0.055, 0.16, "flower_yellow", verts=12, outline=0.008)
        apples(r, [(0.1 + k * 0.1, 0.12, 0.52) for k in range(4)], 0.08)
        return
    r.b("Body", 0, 0, 0.16, (1.1, 0.64, 0.28), "wood", rot=(1.1, 0.2, 0.3), outline=0.014)
    cyl("CartWheelA", (x + 0.75, y - 0.5, 0.06), 0.28, 0.07, "wood_dark", verts=16, rot=(0.1, 0.1, 0), outline=0.012)
    cyl("CartWheelB", (x - 0.2, y + 0.3, 0.6), 0.28, 0.07, "wood_dark", verts=16, rot=(0.6, 0.3, 0), outline=0.012)
    cyl("KegOld", (x - 0.7, y - 0.4, 0.16), 0.2, 0.4, "old_wood", verts=14, rot=(math.radians(90), 0, 0.6), outline=0.012)
    cyl("Puddle", (x - 0.5, y - 0.75, 0.065), 0.36, 0.02, "flower_yellow", verts=18, outline=0.0)
    apples(r, [(0.5, -0.6, -0.14), (0.2, -0.8, -0.14), (0.7, 0.2, -0.14), (-0.1, -0.9, -0.14)], 0.08)
    mound(r, 0.7, 0.6, 0.3, 0.45, 3)


def obj_scare(loc, st, rng):
    r = Ruin("Scare%d" % st, loc, 1.0, rng)
    x, y = loc
    cyl("Patch%d" % st, (x, y, 0.05), 1.35, 0.08, "soil" if st else "mud_dk", verts=28, outline=0.014)
    if st:
        for row in range(3):
            for k in range(5):
                px, py = x - 0.8 + k * 0.4, y - 0.6 + row * 0.5
                if row == 1 and k == 2:
                    continue
                ball(f"Berry{row}{k}", (px, py, 0.18), 0.16, "leaf", scale=(1, 1, 0.8), outline=0.008)
                for j in range(2):
                    ball(f"BerryR{row}{k}{j}", (px - 0.06 + j * 0.12, py - 0.13, 0.16), 0.05, "apple_red", outline=0.004, sub=1)
        box("ScarePole", (x, y, 0.8), (0.07, 0.07, 1.5), "wood_dark", outline=0.008)
        box("ScareArm", (x, y, 1.05), (1.1, 0.07, 0.07), "wood_dark", outline=0.008)
        box("ScareBody", (x, y - 0.03, 0.95), (0.4, 0.2, 0.5), "cloth_blue", outline=0.014)
        for sg in (-1, 1):
            box(f"ScareSleeve{sg}", (x + sg * 0.32, y - 0.03, 1.06), (0.3, 0.16, 0.16), "cloth_blue", outline=0.012)
            ball(f"ScareHand{sg}", (x + sg * 0.52, y - 0.03, 1.05), 0.09, "straw", outline=0.008)
        box("ScareScarf", (x, y - 0.05, 1.22), (0.3, 0.22, 0.09), "cloth_pink", outline=0.008)
        ball("ScareHead", (x, y, 1.42), 0.2, "straw", outline=0.012)
        cyl("ScareBrim", (x, y, 1.55), 0.3, 0.04, "wood_light", verts=18, outline=0.01)
        cone("ScareHat", (x, y, 1.7), 0.18, 0.06, 0.28, "wood_light", verts=14, outline=0.01)
        for k in range(9):
            t = math.tau * k / 9 + 0.2
            box(f"ScareFence{k}", (x + math.cos(t) * 1.4, y + math.sin(t) * 1.4, 0.26), (0.1, 0.06, 0.46), "fence", rot=(0, 0, t + 1.57), outline=0.008)
        return
    r.beam((-0.5, -0.3, 0.0), (0.5, 0.1, 0.3), thick=0.07)
    r.b("Rag", 0.06, -0.16, 0.06, (0.46, 0.34, 0.1), "cloth_blue", rot=(0.1, -0.2, 0.5), outline=0.012)
    ball("ScareHeadOld", (x + 0.6, y - 0.35, 0.2), 0.19, "straw", outline=0.012)
    cyl("ScareHatOld", (x - 0.7, y - 0.5, 0.12), 0.28, 0.05, "wood_light", verts=18, rot=(0.3, 0.2, 0), outline=0.01)
    for k in range(5):
        t = math.tau * k / 9 + 0.2
        box(f"FenceOld{k}", (x + math.cos(t) * 1.4, y + math.sin(t) * 1.4, 0.2), (0.1, 0.06, 0.44), "old_wall", rot=(rng.uniform(-0.8, 0.8), 0.3, t), outline=0.008)
    mound(r, -0.5, 0.5, 0.5, 0.45, 5)
    boulder(r, 0.5, 0.6, 0.0, 0.2)
    r.weeds(12, 6)


def obj_tree(loc, st, rng):
    r = Ruin("Tree%d" % st, loc, 1.0, rng)
    x, y = loc
    if st:
        cone("BigTrunk", (x, y, 0.8), 0.36, 0.2, 1.6, "trunk", verts=14, outline=0.018)
        for k, (dx, dy, dz, rr) in enumerate(((0, 0, 2.3, 0.95), (-0.7, -0.15, 1.95, 0.66), (0.72, -0.1, 2.0, 0.7), (0.1, -0.5, 1.9, 0.6), (0.05, 0.4, 2.6, 0.7))):
            ball(f"BigLeaf{k}", (x + dx, y + dy, dz), rr, "leaf" if k % 2 == 0 else "leaf_dark", outline=0.02)
        for k, (dx, dy, dz, rr) in enumerate(((0, 0, 2.3, 0.95), (-0.7, -0.15, 1.95, 0.66), (0.72, -0.1, 2.0, 0.7), (0.1, -0.5, 1.9, 0.6), (0.05, 0.4, 2.6, 0.7))):
            for j in range(4):  # 카메라(+x, -y, 위)를 보는 잎 표면에 박는다
                d = Vector((0.55, -0.55, 0.62)) + Vector([rng.uniform(-0.55, 0.55) for _ in range(3)])
                q = Vector((x + dx, y + dy, dz)) + d.normalized() * rr
                ball(f"BigApple{k}{j}", q, 0.11, "apple_red", outline=0.008, sub=2)
        for dx in (-0.95, -0.6):
            box(f"Rope{dx}", (x + dx, y - 0.45, 1.0), (0.025, 0.025, 1.1), "rope", outline=0.004)
        box("Swing", (x - 0.78, y - 0.45, 0.46), (0.5, 0.2, 0.05), "wood_light", outline=0.01)
        box("Heart", (x + 0.08, y - 0.3, 0.8), (0.2, 0.06, 0.2), "cloth_pink", rot=(0, math.radians(45), 0), outline=0.01)
        for k in range(8):
            t = math.tau * k / 8
            ball(f"TreeFl{k}", (x + math.cos(t) * 0.7, y + math.sin(t) * 0.6, 0.12), 0.08, ("flower_white", "flower_pink")[k % 2], outline=0.005, sub=1)
        return
    cyl("Stump", (x - 0.7, y + 0.1, 0.2), 0.36, 0.4, "trunk", verts=14, rot=(0.15, 0.3, 0), outline=0.016)
    for k in range(6):  # 드러난 뿌리
        t = math.tau * k / 6
        r.beam((-0.55, 0.1, 0.1), (-0.55 + 0.05 + math.cos(t) * 0.5, 0.1 + math.sin(t) * 0.5, -0.05 + 0.35 * max(0, -math.cos(t))), thick=0.1, color="trunk")
    r.beam((-0.4, 0.05, 0.1), (1.05, -0.35, 0.2), thick=0.42, color="trunk")
    for k, (dx, dy, dz) in enumerate(((1.35, -0.5, 0.35), (1.6, -0.1, 0.4), (1.1, -0.75, 0.3))):
        ball(f"DeadLeaf{k}", (x + dx, y + dy, dz), 0.4, "weed" if k % 2 else "moss", scale=(1, 1, 0.8), outline=0.016)
    r.b("SwingOld", 0.1, -0.8, -0.1, (0.5, 0.2, 0.05), "old_wood", rot=(0.1, 0.1, 0.7), outline=0.01)
    apples(r, [(0.8, -1.0, -0.12), (1.2, -0.95, -0.12), (0.5, -0.9, -0.12)], 0.08)
    mound(r, -0.5, 0.5, 0.45, 0.5, 4)


def obj_rock(loc, st, rng):
    """빵집 마을로 이어지는 길: 바위와 진흙으로 막힘 → 이정표와 꽃길."""
    r = Ruin("Rock%d" % st, loc, 1.0, rng)
    x, y = loc
    if st:
        k45 = math.radians(45)  # 화면을 바라보는 각도 (카메라는 +x, -y 쪽에 있다)
        sx, sy = x - 0.75, y + 0.35  # 길 위쪽 가장자리
        cyl("SignPost", (sx, sy, 0.85), 0.09, 1.7, "wood", verts=10, outline=0.012)
        box("SignA", (sx + 0.12, sy + 0.02, 1.42), (1.15, 0.08, 0.32), "wood_light", rot=(0, 0.06, k45), outline=0.014)
        box("SignB", (sx + 0.02, sy - 0.08, 1.02), (0.95, 0.08, 0.28), "flower_white", rot=(0, -0.08, k45), outline=0.014)
        ball("SignApple", (sx, sy, 1.84), 0.19, "apple_red", outline=0.012)
        ball("SignLeaf", (sx + 0.06, sy + 0.06, 2.04), 0.07, "leaf", scale=(1.4, 0.8, 0.5), outline=0.006)
        for side in (-1, 1):  # 치운 길 양쪽 꽃길 (길 방향 = 평면 37도 → 월드 82도)
            for k in range(6):
                t, w = (k - 2.5) * 0.42, side * 0.98
                a = math.radians(82)
                px, py = x + math.cos(a) * t - math.sin(a) * w, y + math.sin(a) * t + math.cos(a) * w
                ball(f"PathLeaf{side}{k}", (px, py, 0.12), 0.17, "leaf" if k % 2 else "leaf_dark", outline=0.008)
                ball(f"PathFl{side}{k}", (px + 0.06, py - 0.06, 0.28), 0.085, ("flower_pink", "flower_yellow", "flower_white")[k % 3], outline=0.005, sub=1)
        return
    mound(r, 0, 0, 0.95, 0.5, 7)
    for lx, ly, z, rr in ((-0.35, -0.3, 0.3, 0.4), (0.4, 0.05, 0.36, 0.46), (0.05, 0.4, 0.3, 0.32), (0.1, -0.6, 0.12, 0.24), (-0.7, 0.2, 0.08, 0.22), (0.85, -0.45, 0.0, 0.2)):
        boulder(r, lx, ly, z, rr)
    r.beam((-0.8, -0.5, 0.0), (0.3, 0.5, 0.9), thick=0.14, color="trunk")
    box("Tape2", (x - 0.1, y - 0.95, 0.5), (1.9, 0.04, 0.08), "tape", rot=(0, 0, 0.2), outline=0.0)
    for dx in (-1.0, 0.85):
        cone(f"Cone2{dx}", (x + dx, y - 0.95 + dx * 0.2, 0.25), 0.17, 0.02, 0.48, "cone_orange", verts=10, outline=0.008)


RUINS = {"apple": ruin_apple, "sew": ruin_sew, "post": ruin_post, "chief": ruin_chief}
HOMES = {"apple": home_apple, "sew": home_sew, "post": home_post, "chief": home_chief}
OTHERS = {"barn": obj_barn, "well": obj_well, "cart": obj_cart, "scare": obj_scare, "tree": obj_tree, "rock": obj_rock}


def plan_of(v, key):
    """과제 자리 (평면 좌표)."""
    if key in HOUSE_OF:
        return v.houses[HOUSE_OF[key]][:2]
    if key == "barn":
        return v.land
    if key == "well":
        return v.c
    dx, dy = SPOT[key]
    return v.c[0] + dx, v.c[1] + dy


def build(v, P2W, use_collection):
    for key in OBJECTS:
        for st in (0, 1):
            use_collection(f"OBJ2_{key}_{st}")
            rng = random.Random(zlib.crc32(("V02" + key).encode()))
            loc = P2W(*plan_of(v, key))
            if key in HOUSE_OF:
                (HOMES if st else RUINS)[key](loc, v.houses[HOUSE_OF[key]][2], rng)
            else:
                OTHERS[key](loc, st, rng)
