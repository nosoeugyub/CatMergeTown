# V01 빵집 항구 — 가십하버식 아이소메트릭 마을 (1안 광장 항구형)
# 배경 1장 + 복구 오브젝트 6개(파손/복구 각 1장)를 같은 카메라로 따로 렌더한다.
#   - 배경: 땅·바다·길·광장·주민 집 4채·나무 (복구 오브젝트는 뺀다)
#   - 오브젝트: 그 오브젝트만 보이게, 배경은 홀드아웃(앞을 가리는 배경은 투명으로 뚫린다) → 알파 영역으로 잘라 저장
#   - layout.json: 각 스프라이트의 위치(배경 기준 0~1, 왼쪽 아래 0,0), 퀘스트 말풍선 자리, 주민 생활 지점
# 실행: blender -b --factory-startup --python Tools/Blender/village01_iso.py -- <out_dir> [preview]
import bpy
import json
import math
import os
import random
import sys
import zlib

import numpy as np
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

TOOLS = os.path.dirname(os.path.abspath(__file__))
ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = os.path.abspath(ARGV[0]) if ARGV else os.path.abspath("village01_iso_render")
PREVIEW = len(ARGV) > 1 and ARGV[1] == "preview"
sys.path.insert(0, TOOLS)
sys.argv = sys.argv[:sys.argv.index("--") + 1] + [OUT_DIR] if "--" in sys.argv else sys.argv
import island_crayon as ic  # noqa: E402

ib = ic.ib
v1 = ib.v1
box, cyl, ball, cone, finish = v1.box, v1.cyl, v1.ball, v1.cone, v1.finish
C = v1.C

RES_X = 2048
K = 0.025     # 시안(680x560) 1칸 → 월드 (0.03 은 풀밭이 비고 0.02 는 집이 겹친다)
YS = 2.1      # 세로로 늘려 화면(세로형)을 채운다
CENTER = (340, 290)

# 복구 오브젝트 = V01 의 6개 퀘스트 (LobbyLayout task id)
OBJECTS = ["roof", "hall", "carp", "moka", "capt", "plaza", "crates", "garden", "pier", "boat"]

for k, v in {
    "blue_roof": (0.45, 0.58, 0.80), "barn": (0.88, 0.45, 0.34), "pink_roof": (0.95, 0.62, 0.62),
    "teal_roof": (0.40, 0.70, 0.66), "ruin_wall": (0.90, 0.82, 0.66), "ruin_roof": (0.72, 0.50, 0.38),
    "tape": (0.98, 0.84, 0.25), "cone_orange": (0.98, 0.55, 0.20), "sea": (0.40, 0.72, 0.84),
    "beach": (0.95, 0.82, 0.55), "rope": (0.85, 0.72, 0.50), "buoy_red": (0.92, 0.30, 0.28),
    "soil": (0.62, 0.42, 0.26), "weed": (0.58, 0.55, 0.25), "dry": (0.80, 0.70, 0.45),
    "foam": (0.95, 0.98, 1.0), "leaf_mid": (0.47, 0.585, 0.18),
}.items():
    C.setdefault(k, v)


# ───────── 좌표 ─────────

OFFSET = [0.0, 0.0]  # 월드 이동 (섬 전체 지도 island_iso.py 가 V01 을 해안 자리에 놓을 때)


def W(sx, sy):
    """시안 평면 좌표 → 월드 xy. 화면 오른쪽 = 월드(1,1), 화면 위(땅) = 월드(-1,1)."""
    px = (sx - CENTER[0]) * K
    py = -(sy - CENTER[1]) * K * YS
    return (0.7071 * (px - py) + OFFSET[0], 0.7071 * (px + py) + OFFSET[1])


def WV(sx, sy, z=0.0):
    x, y = W(sx, sy)
    return Vector((x, y, z))


SCREEN_ROT = math.radians(-45)  # 시안에서 '가로'로 그린 것을 화면 가로로 보이게 하는 회전


# ───────── 컬렉션 ─────────

def use_collection(name):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(col)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection.children[name]
    return col


# ───────── 기본 도형 ─────────

def poly(name, pts, z, depth, color, outline=0.0, side=None):
    """평면 다각형(월드 xy)을 z 에서 depth 만큼 아래로 민 판."""
    me = bpy.data.meshes.new(name)
    n = len(pts)
    vs = [(x, y, z) for x, y in pts] + [(x, y, z - depth) for x, y in pts]
    faces = [list(range(n)), list(range(n, 2 * n))[::-1]] + [[i, n + i, n + (i + 1) % n, (i + 1) % n] for i in range(n)]
    me.from_pydata(vs, [], faces)
    me.update()
    me.validate()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    # 바깥으로 향하게
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    o.select_set(False)
    finish(o, color, outline)
    if side:
        o.data.materials.append(v1.mat(side))
        idx = len(o.data.materials) - 1
        for p in o.data.polygons:
            if abs(p.normal.z) < 0.5:
                p.material_index = idx
    return o


def blob(cx, cy, rx, ry, n=72, wob=0.04, seed=1):
    rng = random.Random(seed)
    ph = [rng.uniform(0, math.tau) for _ in range(3)]
    out = []
    for i in range(n):
        a = math.tau * i / n
        r = 1 + wob * (math.sin(3 * a + ph[0]) + 0.6 * math.sin(5 * a + ph[1]) + 0.4 * math.sin(9 * a + ph[2]))
        out.append((cx + math.cos(a) * rx * r, cy + math.sin(a) * ry * r))
    return out


def plan_poly(name, plan_pts, z, depth, color, outline=0.0, side=None):
    return poly(name, [W(x, y) for x, y in plan_pts], z, depth, color, outline, side)


def ribbon(name, plan_pts, width, z, color):
    """시안 좌표 꺾은선 → 폭 width(시안 단위) 흙길 (마디마다 원판으로 둥글게)."""
    for i in range(len(plan_pts) - 1):
        a, b = WV(*plan_pts[i]), WV(*plan_pts[i + 1])
        d = b - a
        L = d.length
        ang = math.atan2(d.y, d.x)
        box(f"{name}{i}", ((a.x + b.x) / 2, (a.y + b.y) / 2, z), (L, width * K * 1.2, 0.02), color, rot=(0, 0, ang), outline=0.0)
    for i, p in enumerate(plan_pts):
        q = WV(*p)
        cyl(f"{name}J{i}", (q.x, q.y, z), width * K * 0.6, 0.02, color, verts=16, outline=0.0)


def tree(name, sx, sy, s=1.0, kind=0):
    p = WV(sx, sy)
    cyl(f"{name}Trunk", (p.x, p.y, 0.6 * s), 0.13 * s, 1.1 * s, "trunk", verts=10, outline=0.012)
    if kind == 0:
        ball(f"SL{name}", (p.x, p.y, 1.45 * s), 0.72 * s, "leaf", outline=0.02)
        ball(f"SL{name}b", (p.x + 0.3 * s, p.y - 0.3 * s, 1.2 * s), 0.48 * s, "leaf_mid", outline=0.016)
    else:
        for k, (h, r) in enumerate([(1.0, 0.75), (1.55, 0.58), (2.0, 0.38)]):
            cone(f"{name}Pine{k}", (p.x, p.y, h * s), r * s, 0.05 * s, 0.75 * s, "pine", verts=10, outline=0.016)


def bush(name, sx, sy, s=1.0, flowers=True, rng=None):
    p = WV(sx, sy)
    ball(f"Bush{name}", (p.x, p.y, 0.3 * s), 0.38 * s, "leaf", scale=(1.25, 1.0, 0.75), outline=0.014)
    if flowers and rng:
        for k in range(4):
            ball(f"BushFl{name}{k}", (p.x + rng.uniform(-0.3, 0.3) * s, p.y + rng.uniform(-0.25, 0.25) * s, 0.52 * s), 0.07 * s,
                 rng.choice(["flower_pink", "flower_yellow", "flower_white"]), outline=0.005, sub=1)


def lamp(name, sx, sy):
    p = WV(sx, sy)
    cyl(f"{name}Post", (p.x, p.y, 0.9), 0.05, 1.6, "lamp", verts=8, outline=0.008)
    box(f"{name}Cap", (p.x, p.y, 1.82), (0.24, 0.24, 0.06), "lamp", outline=0.006)
    ball(f"{name}Glow", (p.x, p.y, 1.7), 0.14, "lamp_light", outline=0.006)


def bench(name, sx, sy, rot=0.0):
    p = WV(sx, sy)
    box(f"{name}Seat", (p.x, p.y, 0.42), (0.9, 0.3, 0.06), "wood_light", rot=(0, 0, rot), outline=0.008)
    box(f"{name}Back", (p.x - 0.13 * math.sin(-rot), p.y + 0.13 * math.cos(rot), 0.62), (0.9, 0.05, 0.3), "wood_light", rot=(0, 0, rot), outline=0.008)
    for s in (-1, 1):
        box(f"{name}Leg{s}", (p.x + s * 0.38 * math.cos(rot), p.y + s * 0.38 * math.sin(rot), 0.25), (0.06, 0.28, 0.3), "wood_dark", rot=(0, 0, rot), outline=0.006)


def fence_line(name, pts, broken=(), rng=None):
    for i in range(len(pts) - 1):
        a, b = WV(*pts[i]), WV(*pts[i + 1])
        n = max(2, int((b - a).length / 0.45))
        for k in range(n):
            q = a.lerp(b, k / n)
            if i * 100 + k in broken:
                continue
            box(f"{name}{i}_{k}", (q.x, q.y, 0.42), (0.1, 0.1, 0.55), "fence", outline=0.008)
        d = b - a
        box(f"{name}Rail{i}", ((a.x + b.x) / 2, (a.y + b.y) / 2, 0.52), (d.length, 0.05, 0.06), "fence",
            rot=(0, 0, math.atan2(d.y, d.x)), outline=0.006)


# ───────── 배경 ─────────

# 12-02 4차 (레퍼런스: 가십하버·트래블타운 = 한 장소를 가까이, 캐릭터 ≈ 문 높이, 빈 풀밭 없이 빽빽하게)
# → 섬을 작게(K 축소) 하고 집·가게·창고·등대·소품을 촘촘히. 주민은 자기 집 문 앞에 가만히 선다.
ISLAND_RX, ISLAND_RY = 300, 225
ISLAND = blob(340, 290, ISLAND_RX, ISLAND_RY, n=96, wob=0.035, seed=4)

# 시안 좌표 (평면) — 1안 광장 항구형
P = {
    # 12-05 T-106: 복구 집을 광장에서 바깥으로 벌린다 (너무 모여 있다는 피드백, 광장 둘레 마을 구성은 유지)
    "bakery": (340, 145), "hall": (145, 200), "carp": (535, 200), "moka": (165, 342), "capt": (512, 338),
    "fountain": (340, 280), "stall": (272, 282), "garden": (618, 300),
    "pier0": (340, 388), "pier1": (340, 492), "boat": (425, 458),
    "bg_house1": (225, 86), "bg_house2": (460, 82), "bg_house3": (95, 270), "bg_house4": (95, 142),
    "warehouse": (618, 405), "lighthouse": (105, 405), "moored": (258, 470), "well": (95, 262),
}
HOUSE = {  # 이름: (시안 위치 키, 크기, 지붕색)
    "Hall": ("hall", 1.8, "blue_roof"), "Carpentry": ("carp", 1.7, "barn"), "Moka": ("moka", 1.5, "pink_roof"),
    "Captain": ("capt", 1.55, "teal_roof"), "BgHouse1": ("bg_house1", 1.25, "leaf_roof"), "BgHouse2": ("bg_house2", 1.25, "blue_roof"),
    "BgHouse4": ("bg_house4", 1.2, "pink_roof"),
}
BAKERY_SIZE = 1.9
C.setdefault("leaf_roof", (0.55, 0.66, 0.36))
C.setdefault("cobble", (0.86, 0.78, 0.62))
for _k, _v in {"old_wall": (0.66, 0.60, 0.50), "old_wall_dk": (0.50, 0.44, 0.36), "old_roof": (0.50, 0.42, 0.37), "old_wood": (0.48, 0.38, 0.29),
               "hollow": (0.16, 0.12, 0.10), "moss": (0.42, 0.50, 0.24), "brick": (0.74, 0.46, 0.36), "gold_trim": (0.98, 0.80, 0.34),
               "tarp": (0.42, 0.56, 0.66), "wall_brick": (0.90, 0.66, 0.52), "wall_log": (0.84, 0.62, 0.38), "wall_pink": (0.99, 0.87, 0.84),
               "wall_sea": (0.86, 0.94, 0.95), "wall_hall": (0.99, 0.95, 0.82), "navy": (0.26, 0.38, 0.56), "smoke": (0.96, 0.95, 0.92),
               "faded_roof": (0.62, 0.54, 0.46)}.items():
    C.setdefault(_k, _v)


def WINV(x, y):
    """월드 xy → 시안 평면 좌표 (W 의 역)."""
    x, y = x - OFFSET[0], y - OFFSET[1]
    px = 0.7071 * (x + y)
    py = 0.7071 * (y - x)
    return (px / K + CENTER[0], -py / (K * YS) + CENTER[1])


def door_front(key, size, out=0.55):
    """집 문 앞 (월드). cozy_house: 문은 -y 면, 로컬 x = -0.12·s."""
    x, y = W(*P[key])
    d = 1.1 * size
    return Vector((x - 0.12 * size, y - (d / 2 + out * size), 0.0))


def door_plan(key, size, out=0.55):
    q = door_front(key, size, out)
    return WINV(q.x, q.y)


def shore_y(sx):
    return 392 + 8 * math.sin(sx / 55.0) + 4 * math.sin(sx / 23.0 + 1)


def inside(sx, sy, margin=0.0):
    dx, dy = (sx - 340) / (ISLAND_RX - margin), (sy - 290) / (ISLAND_RY - margin)
    return dx * dx + dy * dy < 0.9


def ground(rng):
    plan_poly("GroundGrass", ISLAND, 0.0, 1.1, "grass", outline=0.03, side="cliff")
    pts = [(x, y) for x, y in ISLAND if y > shore_y(x) - 2]
    pts.sort(key=lambda p: -p[0])
    xs_r, xs_l = pts[0][0], pts[-1][0]
    shore = [(xs_l + (xs_r - xs_l) * i / 40, shore_y(xs_l + (xs_r - xs_l) * i / 40)) for i in range(41)]
    plan_poly("Beach", [(x, y - 26) for x, y in shore] + pts, 0.05, 0.04, "beach")
    plan_poly("Sea", shore + pts, 0.08, 0.04, "sea", outline=0.0)
    for i in range(16):
        sx = rng.uniform(70, 610)
        sy = rng.uniform(shore_y(sx) + 18, 520)
        if not inside(sx, sy, margin=14):
            continue
        p = WV(sx, sy)
        box(f"Wave{i}", (p.x, p.y, 0.1), (0.45, 0.05, 0.01), "foam", rot=(0, 0, SCREEN_ROT + math.radians(90)), outline=0.0)
    # 광장: 돌길 바탕 + 촘촘한 돌
    plan_poly("Plaza", blob(340, 280, 112, 62, n=48, wob=0.03, seed=8), 0.04, 0.02, "cobble")
    for i in range(110):
        a = rng.uniform(0, math.tau)
        rr = math.sqrt(rng.uniform(0.02, 0.92))
        sx, sy = 340 + math.cos(a) * 106 * rr, 280 + math.sin(a) * 57 * rr
        p = WV(sx, sy)
        box(f"PlazaStone{i}", (p.x, p.y, 0.052), (rng.uniform(0.2, 0.3), rng.uniform(0.15, 0.22), 0.02),
            rng.choice(["path", "stone", "path"]), rot=(0, 0, rng.uniform(0, 1)), outline=0.0)
    # 길: 집 문 앞 → 광장 (돌길), 광장 → 부두
    for name, (key, size, _) in HOUSE.items():
        if not name.startswith("Bg"):
            dp = door_plan(key, size, 0.3)
            ribbon(f"Path{name}", [dp, (340 + (dp[0] - 340) * 0.55, 280 + (dp[1] - 280) * 0.55)], 20, 0.035, "cobble")
    ribbon("PathBakery", [door_plan("bakery", BAKERY_SIZE, 0.3), (330, 235)], 22, 0.035, "cobble")
    ribbon("PathPier", [(340, 335), (340, 382)], 24, 0.035, "cobble")
    ribbon("PathWare", [(400, 320), (520, 380)], 16, 0.035, "path")
    ribbon("PathLight", [(280, 320), (150, 395)], 14, 0.035, "path")
    for k in range(4):
        p = WV(340, 376 + k * 6)
        box(f"Stair{k}", (p.x, p.y, 0.16 - k * 0.03), (1.0, 0.28, 0.12), "stone", rot=(0, 0, SCREEN_ROT), outline=0.01)


def barrel(name, sx, sy, z=0.0):
    p = WV(sx, sy)
    cyl(f"{name}", (p.x, p.y, z + 0.3), 0.22, 0.6, "wood", verts=14, outline=0.01)
    for k, h in enumerate((0.12, 0.48)):
        cyl(f"{name}Band{k}", (p.x, p.y, z + h), 0.225, 0.05, "lamp", verts=14, outline=0.0)


def crate(name, sx, sy, z=0.0, s=1.0, rot=0.0):
    p = WV(sx, sy)
    box(name, (p.x, p.y, z + 0.22 * s), (0.45 * s, 0.45 * s, 0.42 * s), "wood", rot=(0, 0, rot), outline=0.01)


def static_houses(rng):
    # 창고 (부두 옆)
    wx, wy = W(*P["warehouse"])
    box("WareWall", (wx, wy, 0.75), (2.0, 1.4, 1.2), "wood_light", outline=0.02, bevel=0.03)
    ic._prism("WareGable", [(-0.75, 1.35), (0.75, 1.35), (0, 2.1)], 2.0, "wood_light", (wx, wy, 0), 0.0, outline=0.015)
    for sgn in (-1, 1):
        box(f"WareRoof{sgn}", (wx, wy + sgn * 0.45, 1.75), (2.25, 1.15, 0.08), "barn", rot=(-sgn * 0.78, 0, 0), outline=0.015)
    box("WareDoor", (wx - 0.1, wy - 0.72, 0.6), (0.9, 0.05, 0.95), "wood_dark", outline=0.01)
    for k in range(3):
        crate(f"WareCrate{k}", P["warehouse"][0] - 50 + k * 14, P["warehouse"][1] + 28, s=0.9, rot=k * 0.3)
    barrel("WareBarrel0", P["warehouse"][0] + 30, P["warehouse"][1] + 30)
    barrel("WareBarrel1", P["warehouse"][0] + 42, P["warehouse"][1] + 22)
    # 등대
    lx, ly = W(*P["lighthouse"])
    cyl("LightBase", (lx, ly, 0.3), 0.75, 0.5, "stone", verts=20, outline=0.015)
    cone("LightTower", (lx, ly, 1.9), 0.55, 0.38, 2.8, "flower_white", verts=20, outline=0.016)
    for k, z in enumerate((1.0, 2.0, 2.9)):
        cyl(f"LightStripe{k}", (lx, ly, z), 0.53 - k * 0.055, 0.3, "flag1", verts=20, outline=0.0)
    cyl("LightRoom", (lx, ly, 3.55), 0.42, 0.5, "glass", verts=16, outline=0.012)
    ball("LightLamp", (lx, ly, 3.55), 0.2, "lamp_light", outline=0.0)
    cone("LightCap", (lx, ly, 4.0), 0.52, 0.0, 0.5, "flag1", verts=16, outline=0.012)
    # 우물
    ux, uy = W(*P["well"])
    cyl("Well", (ux, uy, 0.3), 0.42, 0.6, "stone", verts=16, outline=0.012)
    cyl("WellWater", (ux, uy, 0.58), 0.33, 0.04, "water", verts=16, outline=0.0)
    for s in (-1, 1):
        box(f"WellPost{s}", (ux + s * 0.36, uy, 0.95), (0.07, 0.07, 1.1), "wood_dark", outline=0.006)
    ic._prism("WellRoof", [(-0.5, 1.45), (0.5, 1.45), (0, 1.8)], 1.0, "roof", (ux, uy, 0), math.radians(90), outline=0.01)
    # 정박한 배 (배경)
    mx, my = W(*P["moored"])
    box("MooredHull", (mx, my, 0.2), (1.2, 0.5, 0.26), "blue_roof", rot=(0, 0, SCREEN_ROT - 0.2), outline=0.014, bevel=0.07)
    box("MooredRim", (mx, my, 0.36), (1.25, 0.55, 0.05), "wood_light", rot=(0, 0, SCREEN_ROT - 0.2), outline=0.008)


def scenery(rng):
    # 뒤쪽·가장자리 나무 숲 (화면 테두리를 채운다)
    trees = [(60, 160, 0), (60, 300, 1), (165, 70, 0), (215, 60, 1), (320, 55, 0), (360, 62, 1), (300, 85, 0), (530, 85, 1),
             (590, 120, 0), (630, 200, 1), (640, 300, 0), (40, 360, 0), (620, 350, 1), (45, 235, 1), (175, 130, 0), (515, 135, 0)]
    for i, (x, y, kind) in enumerate(trees):
        if inside(x, y, margin=8):
            tree(f"T{i}", x, y, s=rng.uniform(0.85, 1.1), kind=kind)
    bushes = [(140, 245), (245, 235), (430, 238), (540, 250), (150, 365), (250, 360), (430, 360), (540, 362), (300, 205), (385, 205),
              (85, 210), (610, 245), (30, 300), (650, 260)]
    for i, (x, y) in enumerate(bushes):
        if inside(x, y, margin=10):
            bush(f"B{i}", x, y, s=rng.uniform(0.7, 0.95), rng=rng)
    # 광장 가장자리 화분·가로등·벤치
    for i in range(10):
        a = math.tau * i / 10 + 0.15
        sx, sy = 340 + math.cos(a) * 118, 280 + math.sin(a) * 66
        if (255 < sx < 425 and sy > 320) or (300 < sx < 380 and sy < 240):
            continue
        p = WV(sx, sy)
        cyl(f"Planter{i}", (p.x, p.y, 0.18), 0.2, 0.3, "pot", verts=12, outline=0.008)
        ball(f"PlanterLeaf{i}", (p.x, p.y, 0.4), 0.2, "leaf", outline=0.008)
        ball(f"PlanterFl{i}", (p.x, p.y + 0.05, 0.55), 0.07, ["flower_pink", "flower_yellow", "flower_white"][i % 3], outline=0.004, sub=1)
    for i, (x, y) in enumerate([(240, 248), (440, 248), (262, 330), (418, 330)]):
        lamp(f"Lamp{i}", x, y)
    bench("Bench0", 395, 312, SCREEN_ROT)
    bench("Bench1", 285, 245, SCREEN_ROT)
    a, b = WV(240, 248, 1.75), WV(440, 248, 1.75)
    for i in range(11):
        t = i / 10
        q = a.lerp(b, t)
        q.z -= 0.35 * math.sin(math.pi * t)
        cone(f"Flag{i}", (q.x, q.y, q.z), 0.13, 0.0, 0.26, "flag1" if i % 2 == 0 else "flag2", verts=3, rot=(math.radians(180), 0, SCREEN_ROT), outline=0.005)
    fence_line("FenceL", [(165, 372), (225, 380), (285, 378)])
    fence_line("FenceR", [(400, 378), (455, 380), (505, 372)])
    for k in range(4):
        barrel(f"PlazaBarrel{k}", 232 + (k % 2) * 10, 300 + (k // 2) * 8)
    crate("PierCrate0", 372, 380)
    crate("PierCrate1", 380, 386, s=0.8, rot=0.4)


# ───────── 복구 오브젝트 (파손 0 / 복구 1) ─────────

# 낡은 집 5종: 집마다 무너진 정도·모양이 다르다 (사연에 맞춤). 카메라는 앞(-y)·오른쪽(+x) 위에서 보므로
# 앞벽·오른쪽 벽은 낮게 무너뜨리고, 뒤벽(+y)·왼쪽 벽(-x)의 안쪽이 들여다보이게 한다.

class Ruin:
    """한 집의 폐허 부품 (cozy_house 와 같은 자리·크기)."""

    def __init__(self, name, loc, s, rng):
        self.n, self.s, self.rng = name, s, rng
        self.x0, self.y0 = loc
        self.w, self.d, self.h = 1.3 * s, 1.1 * s, 0.95 * s
        self.z0 = 0.15 + 0.12 * s
        self.k = 0

    def q(self, lx, ly, z):
        """집 안 비율 좌표 (-0.5~0.5) → 월드. z 는 바닥 위 높이(집 크기 비율)."""
        return (self.x0 + lx * self.w, self.y0 + ly * self.d, self.z0 + z * self.s)

    def nm(self, t):
        self.k += 1
        return f"{self.n}{t}{self.k}"

    def b(self, t, lx, ly, z, size, color, rot=(0, 0, 0), outline=0.01):
        return box(self.nm(t), self.q(lx, ly, z), tuple(v * self.s for v in size), color, rot=rot, outline=outline)

    def floor(self, broken=True):
        box(self.nm("Found"), (self.x0, self.y0, 0.15 + 0.06 * self.s), (self.w + 0.14 * self.s, self.d + 0.14 * self.s, 0.12 * self.s), "stone", outline=0.014, bevel=0.02)
        box(self.nm("Dirt"), (self.x0, self.y0, self.z0 + 0.005), (self.w * 0.96, self.d * 0.96, 0.02), "soil", outline=0.0)
        n = 8
        for a in range(n):
            if broken and self.rng.random() < 0.35:
                continue
            ln = self.rng.uniform(0.5, 0.92)
            self.b("FloorPlank", (a + 0.5) / n - 0.5, self.rng.uniform(-0.04, 0.04) + (ln - 0.92) * self.rng.choice((-0.5, 0.5)), 0.03,
                   (1.2 / n, 1.1 * ln, 0.03), self.rng.choice(["old_wood", "old_wall_dk", "old_wood"]), rot=(0, 0, self.rng.uniform(-0.05, 0.05)), outline=0.007)
        self.b("Step", -0.09, -0.65, -0.06, (0.5, 0.24, 0.1), "stone", rot=(0, 0.05, 0.12))

    def wall(self, side, tops, color="old_wall", thick=0.09):
        """side: back/front(가로) left/right(세로). tops = [(위치 -0.5~0.5, 높이)] 들쭉날쭉한 윗선."""
        s = self.s
        if side in ("back", "front"):
            L, y = self.w, (0.5 if side == "back" else -0.5) * self.d
            pts = [(-t * L, 0.0 + self.z0 + z * s) for t, z in tops]  # 90도 돌리면 로컬 y = 월드 -x
            pts = [(-tops[0][0] * L, self.z0)] + pts + [(-tops[-1][0] * L, self.z0)]
            ic._prism(self.nm("Wall"), pts, thick * s, color, (self.x0, self.y0 + y, 0), math.radians(90), outline=0.016)
        else:
            L, x = self.d, (0.5 if side == "right" else -0.5) * self.w
            pts = [(tops[0][0] * L, self.z0)] + [(t * L, self.z0 + z * s) for t, z in tops] + [(tops[-1][0] * L, self.z0)]
            ic._prism(self.nm("Wall"), pts, thick * s, color, (self.x0 + x, self.y0, 0), 0.0, outline=0.016)

    def bricks_on(self, side, spots):
        """벽 안쪽/바깥쪽 벗겨진 벽돌 자국."""
        for t, z, ww, hh in spots:
            if side == "back":
                self.b("Peel", t, 0.5 - 0.055, z, (ww, 0.02, hh), "brick", rot=(0, self.rng.uniform(-0.1, 0.1), 0), outline=0.008)
            elif side == "left":
                self.b("Peel", -0.5 + 0.045, t, z, (0.02, ww, hh), "brick", rot=(self.rng.uniform(-0.1, 0.1), 0, 0), outline=0.008)
            elif side == "front":
                self.b("Peel", t, -0.5 - 0.05, z, (ww, 0.02, hh), "brick", rot=(0, self.rng.uniform(-0.1, 0.1), 0), outline=0.008)
            else:
                self.b("Peel", 0.5 + 0.045, t, z, (0.02, ww, hh), "brick", rot=(self.rng.uniform(-0.1, 0.1), 0, 0), outline=0.008)

    def hole_back(self, t, z, ww=0.26, hh=0.28):
        """뒤벽의 깨진 창 (안쪽에서 본 모습) + 기울어진 판자."""
        self.b("Frame", t, 0.5 - 0.06, z, (ww + 0.1, 0.03, hh + 0.1), "old_wood", outline=0.008)
        self.b("Hole", t, 0.5 - 0.08, z, (ww, 0.03, hh), "hollow", outline=0.0)
        self.b("Board", t, 0.5 - 0.12, z, (ww + 0.18, 0.03, 0.06), "wood", rot=(0, 0.45, 0), outline=0.008)

    def post(self, lx, ly, hz, lean=0.06):
        self.b("Post", lx, ly, hz / 2, (0.09, 0.09, hz), "old_wood", rot=(self.rng.uniform(-lean, lean), self.rng.uniform(-lean, lean), 0), outline=0.012)

    def beam(self, a, b_, thick=0.08, color="old_wood"):
        """두 점 사이 기둥 (비율 좌표)."""
        pa, pb = Vector(self.q(*a)), Vector(self.q(*b_))
        v = pb - pa
        o = box(self.nm("Beam"), tuple((pa + pb) / 2), (v.length, thick * self.s, thick * self.s), color, outline=0.012)
        o.rotation_euler = v.to_track_quat("X", "Z").to_euler()
        return o

    def chimney(self, lx, ly, height, lean=0.0):
        n = max(2, int(height / 0.18))
        for a in range(n):
            t = a / n
            self.b("Chim", lx + lean * t * t, ly, height * (a + 0.5) / n, (0.24 - 0.06 * t, 0.23 - 0.05 * t, height / n), "stone" if a == n - 2 else "brick",
                   rot=(0, lean * t, self.rng.uniform(-0.08, 0.08)), outline=0.01)
        self.b("ChimTop", lx + lean - 0.03, ly, height + 0.03, (0.12, 0.2, 0.08), "brick", rot=(0, 0, 0.3), outline=0.008)

    def rubble(self, n_wood=8, n_brick=10, inside=4):
        r, s = self.rng, self.s
        for a in range(n_wood):
            on = a < inside
            self.b("DebW", r.uniform(-0.35, 0.35) if on else r.uniform(-0.6, 0.6), r.uniform(-0.3, 0.3) if on else -0.5 - r.uniform(0.22, 0.5), 0.07 if on else -0.08 + 0.03 * (a % 3),
                   (r.uniform(0.25, 0.55), 0.08, 0.04), r.choice(["old_wood", "wood", "old_roof"]), rot=(0, r.uniform(-0.15, 0.15), r.uniform(0, 3.1)), outline=0.008)
        for a in range(n_brick):
            lx, ly = r.choice([(0.5 + r.uniform(0.08, 0.3), r.uniform(-0.5, 0.45)), (r.uniform(-0.6, 0.6), -0.5 - r.uniform(0.15, 0.45)), (r.uniform(-0.4, 0.4), r.uniform(-0.4, 0.4))])
            inside_ = abs(lx) < 0.5 and abs(ly) < 0.5
            self.b("DebB", lx, ly, 0.06 if inside_ else -0.08, (r.uniform(0.09, 0.17), r.uniform(0.08, 0.12), 0.08), r.choice(["brick", "stone", "brick"]),
                   rot=(r.uniform(-0.3, 0.3), 0, r.uniform(0, 3)), outline=0.007)

    def weeds(self, n=14, inside=4):
        r = self.rng
        for a in range(n):
            if a < inside:
                lx, ly, z = r.uniform(-0.42, 0.42), r.uniform(-0.4, 0.4), 0.1
            elif a % 2:
                lx, ly, z = r.uniform(-0.6, 0.55), -0.5 - r.uniform(0.08, 0.5), -0.02
            else:
                lx, ly, z = 0.5 + r.uniform(0.08, 0.28), r.uniform(-0.55, 0.5), -0.02
            hz = r.uniform(0.18, 0.36)
            cone(self.nm("Weed"), self.q(lx, ly, z + hz * 0.3), 0.07 * self.s, 0.0, hz * self.s, r.choice(["weed", "dry", "moss"]), verts=4, outline=0.006)


def ruin_bakery(name, loc, s, rng):
    """빵집: 뒤벽·왼벽만 서 있고 꺼지지 않던 벽돌 오븐과 굴뚝이 남았다. 간판은 바닥에."""
    r = Ruin(name, loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.95), (-0.34, 1.2), (-0.2, 1.02), (-0.06, 1.12), (0.1, 0.78), (0.24, 0.86), (0.36, 0.5), (0.5, 0.36)])
    r.wall("left", [(-0.5, 0.3), (-0.3, 0.46), (-0.12, 0.4), (0.08, 0.8), (0.28, 0.7), (0.5, 0.95)])
    r.wall("front", [(-0.5, 0.3), (-0.4, 0.36), (-0.32, 0.12), (-0.28, 0.06)])
    r.wall("front", [(0.1, 0.1), (0.2, 0.3), (0.34, 0.22), (0.5, 0.4)])
    r.wall("right", [(-0.5, 0.4), (-0.32, 0.26), (-0.1, 0.34), (0.12, 0.14), (0.5, 0.3)])
    r.bricks_on("back", [(-0.36, 0.3, 0.26, 0.26), (0.04, 0.5, 0.2, 0.22)])
    r.bricks_on("right", [(-0.2, 0.14, 0.26, 0.16)])
    r.hole_back(-0.16, 0.62)
    # 벽돌 오븐 (아치 입구) + 굴뚝
    ox, oy = 0.22, 0.2
    r.b("Oven", ox, oy, 0.24, (0.56, 0.5, 0.46), "brick", outline=0.016)
    ball(r.nm("OvenDome"), r.q(ox, oy, 0.46), 0.27 * s, "brick", scale=(1.0, 0.9, 0.6), outline=0.014)
    r.b("OvenMouth", ox, oy - 0.235, 0.22, (0.26, 0.03, 0.22), "hollow", outline=0.01)
    r.b("OvenSill", ox, oy - 0.27, 0.09, (0.4, 0.1, 0.05), "stone", outline=0.008)
    r.chimney(0.3, 0.34, 1.5, lean=0.04)
    r.beam((-0.45, 0.45, 1.0), (0.05, -0.55, 0.0))
    r.beam((-0.2, 0.45, 0.95), (-0.35, -0.45, 0.05), thick=0.06)
    # 떨어진 간판
    r.b("Sign", -0.26, -0.78, -0.02, (0.6, 0.3, 0.05), "wood_light", rot=(0.25, 0.08, 0.35), outline=0.012)
    ball(r.nm("SignBread"), r.q(-0.26, -0.78, 0.05), 0.08 * s, "bread", scale=(1.6, 1, 0.5), outline=0.006, sub=1)
    r.rubble(9, 14, 3)
    r.weeds(14, 3)


def ruin_hall(name, loc, s, rng):
    """마을 회관: 큰 벽이 들쭉날쭉 무너지고 대들보가 안으로 쓰러졌다. 빛바랜 깃발."""
    r = Ruin(name, loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.6), (-0.38, 0.9), (-0.22, 0.72), (-0.1, 0.35), (0.02, 0.3), (0.12, 0.66), (0.28, 1.05), (0.4, 1.28), (0.5, 1.1)])
    r.wall("left", [(-0.5, 0.2), (-0.34, 0.5), (-0.16, 0.34), (0.1, 0.22), (0.3, 0.5), (0.5, 0.6)])
    r.wall("right", [(-0.5, 0.75), (-0.38, 0.62), (-0.26, 0.2), (-0.05, 0.12), (0.14, 0.3), (0.3, 0.8), (0.5, 1.1)])
    r.wall("front", [(0.16, 0.2), (0.28, 0.5), (0.4, 0.66), (0.5, 0.75)])
    r.wall("front", [(-0.5, 0.2), (-0.4, 0.28), (-0.3, 0.1)])
    r.bricks_on("back", [(0.34, 0.5, 0.22, 0.4), (-0.36, 0.4, 0.2, 0.24)])
    r.bricks_on("front", [(0.36, 0.3, 0.2, 0.24)])
    r.bricks_on("right", [(0.36, 0.5, 0.22, 0.3), (-0.42, 0.3, 0.14, 0.2)])
    r.post(-0.47, -0.47, 1.0, 0.12)
    r.post(0.47, 0.47, 1.35, 0.04)
    r.beam((0.42, 0.4, 1.2), (-0.42, -0.2, 0.1), thick=0.12)
    r.beam((0.2, 0.46, 0.85), (0.32, -0.62, 0.0), thick=0.09)
    r.beam((-0.4, 0.4, 0.72), (0.12, -0.3, 0.1), thick=0.09)
    # 무너진 지붕판 한 장이 안에 비스듬히
    r.b("RoofSlab", -0.12, 0.1, 0.3, (0.6, 0.46, 0.06), "old_roof", rot=(0.5, 0.18, 0.2), outline=0.014)
    r.b("RoofSlab", 0.2, -0.2, 0.16, (0.42, 0.34, 0.06), "old_roof", rot=(-0.2, 0.22, -0.4), outline=0.014)
    # 부러진 깃대와 빛바랜 깃발
    r.beam((0.62, -0.5, -0.1), (0.72, -0.42, 1.0), thick=0.05)
    r.b("OldFlag", 0.84, -0.42, 0.84, (0.36, 0.03, 0.22), "tarp", rot=(0, 0.35, 0.1), outline=0.008)
    # 잔치용 긴 의자
    r.b("BenchTop", -0.28, -0.8, 0.02, (0.6, 0.14, 0.05), "old_wood", rot=(0, 0.28, 0.3), outline=0.01)
    r.rubble(8, 18, 3)
    r.weeds(14, 4)


def ruin_carp(name, loc, s, rng):
    """목공소: 벽이 다 뜯기고 기둥·서까래 뼈대만 기울어 서 있다. 톱과 통나무가 흩어졌다."""
    r = Ruin(name, loc, s, rng)
    r.floor()
    for lx, ly, hz in ((-0.48, -0.48, 1.0), (0.48, -0.48, 0.55), (0.48, 0.48, 1.0), (-0.48, 0.48, 1.0), (0.0, 0.48, 1.0), (-0.1, -0.48, 0.96)):
        r.post(lx, ly, hz, 0.07)
    r.beam((-0.5, 0.48, 1.0), (0.5, 0.48, 1.0), thick=0.09)
    r.beam((-0.5, -0.48, 1.02), (0.0, -0.48, 0.95), thick=0.09)
    r.beam((-0.48, -0.5, 1.0), (-0.48, 0.5, 1.0), thick=0.09)
    r.beam((0.48, 0.5, 1.0), (0.52, -0.62, 0.05), thick=0.09)
    # 남은 지붕틀 (삼각형 둘) + 용마루 반쪽
    for lx in (-0.48, -0.02):
        r.beam((lx, 0.5, 1.0), (lx, 0.0, 1.62), thick=0.07)
        r.beam((lx, -0.5, 1.0), (lx, 0.0, 1.62), thick=0.07)
    r.beam((-0.56, 0.0, 1.62), (0.1, 0.0, 1.6), thick=0.08)
    r.beam((0.44, 0.5, 1.0), (0.4, 0.12, 1.4), thick=0.06)
    for a, lx in enumerate((-0.4, -0.3)):   # 지붕 널 몇 장
        r.beam((lx, -0.52, 0.99 + a * 0.02), (lx, -0.02, 1.64), thick=0.1, color="old_roof")
    # 뒤쪽에 남은 널빤지 벽
    for a in range(6):
        hz = (0.8, 0.5, 0.9, 0.3, 0.62, 0.2)[a]
        r.b("Slat", -0.42 + a * 0.12, 0.5, hz / 2, (0.12, 0.04, hz), "old_wood" if a % 2 else "old_wall_dk", rot=(0, rng.uniform(-0.06, 0.06), 0), outline=0.01)
    for a in range(4):
        hz = (0.36, 0.7, 0.24, 0.5)[a]
        r.b("SlatL", -0.5, -0.3 + a * 0.2, hz / 2, (0.04, 0.15, hz), "old_wall_dk" if a % 2 else "old_wood", rot=(rng.uniform(-0.06, 0.06), 0, 0), outline=0.01)
    # 작업대 + 톱 + 통나무
    r.b("Bench", 0.14, 0.08, 0.3, (0.56, 0.28, 0.06), "wood", rot=(0, 0.24, 0.15), outline=0.012)
    r.b("BenchLeg", -0.06, 0.08, 0.15, (0.07, 0.22, 0.3), "old_wood", outline=0.008)
    r.b("Saw", 0.1, 0.04, 0.4, (0.34, 0.02, 0.1), "stone", rot=(0, 0.24, 0.5), outline=0.008)
    for a, (lx, ly, ro) in enumerate(((0.75, -0.3, 0.3), (0.78, 0.1, -0.2), (0.66, -0.72, 1.0))):
        cyl(r.nm("Log"), r.q(lx, ly, -0.04), 0.1 * s, 0.6 * s, "wood_dark" if a % 2 else "wood", verts=10, rot=(math.radians(90), 0, ro), outline=0.01)
    r.rubble(14, 3, 5)
    r.weeds(12, 3)


def ruin_moka(name, loc, s, rng):
    """모카네: 집터만 남았다. 주춧돌·무릎 높이 벽·홀로 선 문틀과 굴뚝, 할머니 문패."""
    r = Ruin(name, loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.2), (-0.3, 0.3), (-0.1, 0.14), (0.16, 0.2), (0.34, 0.1), (0.5, 0.16)], color="old_wall_dk")
    r.wall("left", [(-0.5, 0.1), (-0.2, 0.2), (0.1, 0.08), (0.3, 0.22), (0.5, 0.2)], color="old_wall_dk")
    r.wall("right", [(0.0, 0.06), (0.2, 0.18), (0.5, 0.16)], color="old_wall_dk")
    for a in range(7):  # 흩어진 주춧돌
        t = -0.5 + a / 6
        if a != 2:
            r.b("Stone", t, -0.5, 0.04 + 0.02 * (a % 2), (0.17, 0.13, 0.12), "stone", rot=(rng.uniform(-0.2, 0.2), 0, rng.uniform(-0.4, 0.4)), outline=0.01)
    # 홀로 선 문틀 + 문패
    for lx in (-0.24, 0.04):
        r.b("DoorPost", lx, -0.46, 0.42, (0.08, 0.08, 0.84), "old_wood", rot=(0, 0.04, 0), outline=0.014)
    r.b("DoorTop", -0.1, -0.46, 0.86, (0.5, 0.09, 0.09), "old_wood", rot=(0, 0.07, 0), outline=0.014)
    r.b("Plate", -0.1, -0.54, 0.72, (0.26, 0.03, 0.12), "wood_light", rot=(0, -0.2, 0), outline=0.01)
    r.chimney(0.3, 0.26, 1.15, lean=0.1)
    r.b("Hearth", 0.3, 0.12, 0.08, (0.36, 0.14, 0.14), "stone", outline=0.01)
    r.b("HearthIn", 0.3, 0.08, 0.16, (0.18, 0.05, 0.16), "hollow", outline=0.0)
    # 남겨진 흔들의자 + 들꽃
    r.b("ChairSeat", -0.24, 0.1, 0.16, (0.22, 0.2, 0.04), "wood", rot=(0.1, 0, 0.5), outline=0.008)
    r.b("ChairBack", -0.28, 0.2, 0.32, (0.22, 0.03, 0.32), "wood", rot=(-0.25, 0, 0.5), outline=0.008)
    for a in range(9):
        lx, ly = rng.uniform(-0.45, 0.45), rng.uniform(-0.42, 0.42)
        ball(r.nm("WildFl"), r.q(lx, ly, 0.14), 0.045 * s, rng.choice(["flower_white", "flower_yellow"]), outline=0.004, sub=1)
        cone(r.nm("WildStem"), r.q(lx, ly, 0.07), 0.04 * s, 0.0, 0.16 * s, "moss", verts=4, outline=0.004)
    r.rubble(5, 12, 2)
    r.weeds(20, 8)


def ruin_capt(name, loc, s, rng):
    """선장집: 지붕이 통째로 주저앉아 낮은 벽 위에 걸쳤다. 찢어진 천막·그물·부러진 돛대."""
    r = Ruin(name, loc, s, rng)
    r.floor(broken=False)
    r.wall("back", [(-0.5, 0.5), (-0.2, 0.56), (0.1, 0.4), (0.5, 0.5)])
    r.wall("left", [(-0.5, 0.36), (0.0, 0.5), (0.5, 0.5)])
    r.wall("right", [(-0.5, 0.2), (-0.2, 0.42), (0.1, 0.36), (0.3, 0.52), (0.5, 0.5)])
    r.wall("front", [(-0.5, 0.36), (-0.36, 0.3), (-0.28, 0.1)])
    r.wall("front", [(0.12, 0.12), (0.3, 0.3), (0.5, 0.2)])
    r.bricks_on("right", [(0.05, 0.2, 0.28, 0.2)])
    # 주저앉은 지붕 두 판 (꺾인 용마루)
    r.b("RoofA", -0.2, -0.2, 0.52, (0.74, 0.84, 0.07), "old_roof", rot=(0.5, 0.2, 0.1), outline=0.018)
    r.b("RoofB", 0.28, -0.26, 0.36, (0.6, 0.76, 0.07), "old_roof", rot=(0.42, 0.34, -0.22), outline=0.018)
    r.b("RoofC", 0.0, 0.32, 0.66, (1.3, 0.5, 0.07), "old_roof", rot=(-0.55, 0.1, 0.04), outline=0.018)
    r.beam((-0.55, 0.08, 0.86), (0.1, 0.06, 0.78), thick=0.09)
    r.beam((0.1, 0.06, 0.78), (0.6, -0.02, 0.45), thick=0.09)
    for a, (lx, ly) in enumerate(((-0.35, -0.1), (-0.1, -0.3), (0.3, -0.1))):
        r.b("Moss", lx, ly, 0.62 - 0.3 * max(0, lx), (0.2, 0.16, 0.03), "moss", rot=(0.48, 0.24, 0.1), outline=0.0)
    r.b("Hole", -0.3, -0.34, 0.5, (0.22, 0.24, 0.03), "hollow", rot=(0.5, 0.2, 0.3), outline=0.008)
    # 찢어진 천막
    r.b("Tarp", 0.36, 0.02, 0.6, (0.5, 0.5, 0.03), "tarp", rot=(0.36, 0.36, 0.2), outline=0.012)
    r.b("TarpHang", 0.58, -0.2, 0.28, (0.03, 0.34, 0.36), "tarp", rot=(0.1, 0.12, 0.1), outline=0.012)
    # 부러진 돛대 + 구명환 + 그물 + 닻
    r.beam((-0.62, -0.66, -0.1), (-0.5, -0.1, 1.35), thick=0.07, color="wood")
    r.beam((-0.72, -0.2, 0.98), (-0.3, -0.5, 1.02), thick=0.05, color="wood")
    bpy.ops.mesh.primitive_torus_add(major_radius=0.17 * s, minor_radius=0.05 * s, location=r.q(0.2, -0.82, -0.04), rotation=(0.3, 0.1, 0))
    finish(bpy.context.active_object, "buoy_red", outline=0.01)
    for a in range(5):
        r.b("Net", -0.2 + a * 0.07, -0.74, 0.0, (0.02, 0.42, 0.02), "rope", rot=(0, 0, 0.3), outline=0.004)
        r.b("Net", -0.06, -0.88 + a * 0.07, 0.01, (0.42, 0.02, 0.02), "rope", rot=(0, 0, 0.3), outline=0.004)
    r.rubble(8, 8, 0)
    r.weeds(12, 0)


RUINS = {"roof": ruin_bakery, "hall": ruin_hall, "carp": ruin_carp, "moka": ruin_moka, "capt": ruin_capt}


class Home:
    """새로 고친 집의 부품 (cozy_house 위에 얹는다). 좌표는 Ruin 과 같은 집 안 비율."""

    def __init__(self, name, loc, s, wall, roof, rng):
        ic.cozy_house(name, loc, s, (wall, roof), rot=0.0, door_side=-1)
        self.r = Ruin(name + "X", loc, s, rng)
        self.s, self.rng, self.roof = s, rng, roof
        self.top, self.rh = 0.95, 0.62

    def pots(self, colors=("flower_pink", "flower_yellow", "flower_white")):
        for sg in (-1, 1):
            lx = -0.09 + sg * 0.33
            cyl(self.r.nm("Pot"), self.r.q(lx, -0.78, 0.02), 0.12 * self.s, 0.24 * self.s, "pot", verts=12, outline=0.008)
            ball(self.r.nm("PotLeaf"), self.r.q(lx, -0.78, 0.2), 0.16 * self.s, "leaf", outline=0.008)
            for k in range(3):
                ball(self.r.nm("PotFl"), self.r.q(lx + (k - 1) * 0.06, -0.86, 0.27), 0.05 * self.s, colors[k], outline=0.004, sub=1)

    def side_flowers(self, colors=("flower_pink", "flower_yellow", "flower_white")):
        for k in range(5):
            ly = -0.4 + k * 0.2
            ball(self.r.nm("SideLeaf"), self.r.q(0.64, ly, 0.0), 0.12 * self.s, "leaf", outline=0.007)
            ball(self.r.nm("SideFl"), self.r.q(0.69, ly - 0.03, 0.1), 0.055 * self.s, colors[k % 3], outline=0.004, sub=1)

    def bunting(self, colors):
        for k in range(7):
            t = k / 6
            cone(self.r.nm("Bunt"), self.r.q((t - 0.5) * 1.08, -0.74, 0.79 - 0.1 * math.sin(math.pi * t)), 0.07 * self.s, 0.0, 0.15 * self.s,
                 colors[k % len(colors)], verts=3, rot=(math.radians(180), 0, 0), outline=0.004)

    def dormer(self, lx, wall, size=0.36):
        """앞지붕의 다락창."""
        b = self.r.b
        b("DormWall", lx, -0.36, self.top + 0.24, (size, 0.34, 0.34), wall, outline=0.014)
        b("DormWin", lx, -0.36 - 0.17, self.top + 0.25, (size * 0.5, 0.04, 0.2), "glass", outline=0.01)
        x, y, _ = self.r.q(lx, -0.36, 0)
        z = self.r.z0 + (self.top + 0.4) * self.s
        ic._prism(self.r.nm("DormRoof"), [(-size * 0.68 * self.s, z), (size * 0.68 * self.s, z), (0, z + 0.24 * self.s)], 0.46 * self.s, self.roof, (x, y, 0), math.radians(90), outline=0.014)

    def brick_base(self, color="brick"):
        self.r.b("BaseF", 0.3, -0.5, 0.1, (0.44, 0.05, 0.2), color, outline=0.01)
        self.r.b("BaseF", -0.4, -0.5, 0.1, (0.24, 0.05, 0.2), color, outline=0.01)
        self.r.b("BaseR", 0.5, 0.0, 0.1, (0.05, 1.06, 0.2), color, outline=0.01)


def home_bakery(name, loc, s, rng):
    """빵집: 벽돌빛 벽 + 굵은 오븐 굴뚝과 연기 + 다락창."""
    h = Home(name, loc, s, "wall_brick", "roof", rng)
    h.brick_base("brick")
    h.r.b("BigChim", 0.28, -0.1, h.top + 0.62, (0.34, 0.32, 0.8), "brick", outline=0.014)
    h.r.b("BigChimCap", 0.28, -0.1, h.top + 1.04, (0.44, 0.42, 0.08), "stone", outline=0.012)
    for k, (dx, dz, rr) in enumerate(((0.0, 1.17, 0.08), (0.06, 1.28, 0.1), (0.14, 1.37, 0.13), (0.25, 1.44, 0.1))):
        ball(h.r.nm("Smoke"), h.r.q(0.28 + dx, -0.1, h.top + dz), rr * s, "smoke", scale=(1.1, 1, 0.85), outline=0.01)
    h.dormer(-0.22, "wall_brick")
    h.pots(("flower_yellow", "flower_white", "flower_yellow"))
    h.side_flowers()


def home_hall(name, loc, s, rng):
    """마을 회관: 앞쪽 종탑 + 시계 + 넓은 계단 + 만국기."""
    h = Home(name, loc, s, "wall_hall", "blue_roof", rng)
    b = h.r.b
    tx, ty = 0.1, -0.16
    b("Tower", tx, ty, h.top + 0.5, (0.46, 0.46, 1.0), "wall_hall", outline=0.018)
    for sx in (-1, 1):
        b("TowerPost", tx + sx * 0.175, ty - 0.21, h.top + 0.5, (0.06, 0.06, 1.0), "wood_dark", outline=0.008)
    cyl(h.r.nm("Clock"), h.r.q(tx, ty - 0.27, h.top + 0.62), 0.14 * s, 0.05 * s, "flower_white", verts=20, rot=(math.radians(90), 0, 0), outline=0.012)
    b("Hand", tx, ty - 0.31, h.top + 0.66, (0.02, 0.02, 0.1), "wood_dark", outline=0.0)
    b("Hand", tx + 0.025, ty - 0.31, h.top + 0.62, (0.08, 0.02, 0.02), "wood_dark", outline=0.0)
    cone(h.r.nm("TowerRoof"), h.r.q(tx, ty, h.top + 1.26), 0.44 * s, 0.0, 0.56 * s, "blue_roof", verts=4, rot=(0, 0, math.radians(45)), outline=0.016)
    ball(h.r.nm("TowerBall"), h.r.q(tx, ty, h.top + 1.56), 0.06 * s, "gold_trim", outline=0.008)
    for k in range(2):
        b("Stair", -0.09, -0.66 - k * 0.12, -0.03 - k * 0.05, (0.8 + k * 0.14, 0.16, 0.09), "stone", outline=0.01)
    h.bunting(("flag1", "gold_trim", "flower_white"))
    h.pots(("flower_white", "flower_pink", "flower_white"))
    h.side_flowers(("flower_white", "flower_yellow", "flower_white"))


def home_carp(name, loc, s, rng):
    """목공소: 통나무 벽 + 옆으로 낸 작업장 지붕 + 톱니 간판."""
    h = Home(name, loc, s, "wall_log", "barn", rng)
    b = h.r.b
    for k in range(5):
        z = 0.1 + k * 0.19
        b("LogF", 0.02, -0.505, z, (1.28, 0.03, 0.03), "wood_dark", outline=0.0)
        b("LogR", 0.505, 0.0, z, (0.03, 1.08, 0.03), "wood_dark", outline=0.0)
    # 오른쪽 작업장 (기둥 둘 + 기운 지붕)
    b("Lean", 0.78, -0.02, 0.74, (0.66, 1.1, 0.06), "wood", rot=(0, 0.32, 0), outline=0.016)
    for ly in (-0.45, 0.42):
        b("LeanPost", 1.0, ly, 0.26, (0.07, 0.07, 0.72), "wood_dark", outline=0.01)
    b("WorkTop", 0.78, -0.12, 0.2, (0.3, 0.62, 0.06), "wood_light", outline=0.01)
    b("WorkLeg", 0.78, -0.36, 0.08, (0.24, 0.06, 0.24), "wood_dark", outline=0.008)
    b("Chair", 0.78, 0.02, 0.32, (0.18, 0.18, 0.16), "wood", outline=0.008)
    # 톱니 간판
    for k in range(8):
        t = math.tau * k / 8
        b("Tooth", 0.02 + math.cos(t) * 0.17, -0.62, 1.02 + math.sin(t) * 0.2, (0.1, 0.05, 0.1), "gold_trim", rot=(0, -t, 0), outline=0.008)
    cyl(h.r.nm("Gear"), h.r.q(0.02, -0.63, 1.02), 0.19 * s, 0.06 * s, "gold_trim", verts=18, rot=(math.radians(90), 0, 0), outline=0.012)
    cyl(h.r.nm("GearHole"), h.r.q(0.02, -0.67, 1.02), 0.07 * s, 0.04 * s, "wood_dark", verts=12, rot=(math.radians(90), 0, 0), outline=0.0)
    h.pots(("flower_yellow", "flower_yellow", "flower_white"))


def home_moka(name, loc, s, rng):
    """모카네: 분홍 벽 + 다락창 + 문 앞 꽃 아치 + 덩굴꽃 (할머니의 정원)."""
    h = Home(name, loc, s, "wall_pink", "pink_roof", rng)
    b = h.r.b
    h.dormer(0.16, "wall_pink", 0.42)
    for sg in (-1, 1):
        b("ArchPost", -0.09 + sg * 0.27, -0.98, 0.28, (0.06, 0.06, 0.82), "fence", outline=0.01)
    for k in range(11):
        t = math.pi * k / 10
        q = h.r.q(-0.09 + math.cos(t) * 0.28, -0.98, 0.66 + math.sin(t) * 0.26)
        ball(h.r.nm("ArchLeaf"), q, 0.1 * s, "leaf", outline=0.008)
        ball(h.r.nm("ArchFl"), (q[0], q[1] - 0.09 * s, q[2] + 0.02), 0.055 * s, ("flower_pink", "flower_white", "flower_yellow")[k % 3], outline=0.004, sub=1)
    for k in range(9):  # 오른쪽 벽 덩굴
        z = 0.06 + k * 0.1
        ly = -0.36 + 0.1 * math.sin(k * 1.3)
        ball(h.r.nm("Vine"), h.r.q(0.52, ly, z), 0.085 * s, "leaf", outline=0.007)
        if k % 2:
            ball(h.r.nm("VineFl"), h.r.q(0.58, ly - 0.02, z + 0.02), 0.05 * s, "flower_pink", outline=0.004, sub=1)
    for k in range(6):
        lx = 0.16 + (k % 3) * 0.16
        ball(h.r.nm("Gard"), h.r.q(lx, -0.72 - 0.16 * (k // 3), -0.02), 0.1 * s, "leaf", outline=0.007)
        ball(h.r.nm("GardFl"), h.r.q(lx, -0.76 - 0.16 * (k // 3), 0.08), 0.055 * s, ("flower_pink", "flower_yellow", "flower_white")[k % 3], outline=0.004, sub=1)
    h.side_flowers()


def home_capt(name, loc, s, rng):
    """선장집: 하늘빛 벽 + 지붕 위 전망탑 + 문 위 조타륜 + 닻."""
    h = Home(name, loc, s, "wall_sea", "teal_roof", rng)
    b = h.r.b
    tx, ty = -0.18, -0.06
    cyl(h.r.nm("Look"), h.r.q(tx, ty, h.top + 0.62), 0.25 * s, 0.62 * s, "flower_white", verts=20, outline=0.016)
    cyl(h.r.nm("LookBand"), h.r.q(tx, ty, h.top + 0.56), 0.257 * s, 0.14 * s, "navy", verts=20, outline=0.0)
    cyl(h.r.nm("LookDeck"), h.r.q(tx, ty, h.top + 0.94), 0.33 * s, 0.06 * s, "wood", verts=20, outline=0.012)
    cyl(h.r.nm("LookGlass"), h.r.q(tx, ty, h.top + 1.1), 0.2 * s, 0.26 * s, "lamp_light", verts=16, outline=0.012)
    cone(h.r.nm("LookRoof"), h.r.q(tx, ty, h.top + 1.36), 0.32 * s, 0.0, 0.28 * s, "flag1", verts=16, outline=0.014)
    # 조타륜
    wz, wx, wy = 1.0, 0.06, -0.64
    bpy.ops.mesh.primitive_torus_add(major_radius=0.16 * s, minor_radius=0.03 * s, location=h.r.q(wx, wy, wz), rotation=(math.radians(90), 0, 0))
    finish(bpy.context.active_object, "wood", outline=0.01)
    for k in range(4):
        b("Spoke", wx, wy, wz, (0.48, 0.04, 0.035), "wood", rot=(0, math.pi * k / 4, 0), outline=0.006)
    # 닻 (오른쪽 벽 앞)
    b("AnchorS", 0.6, -0.1, 0.3, (0.05, 0.06, 0.5), "navy", outline=0.01)
    b("AnchorB", 0.6, -0.1, 0.46, (0.05, 0.26, 0.05), "navy", outline=0.01)
    for sg in (-1, 1):
        b("AnchorA", 0.6, -0.1 + sg * 0.11, 0.1, (0.05, 0.24, 0.06), "navy", rot=(sg * 0.6, 0, 0), outline=0.01)
    h.bunting(("navy", "flower_white", "flag1"))
    h.pots(("flower_white", "flower_yellow", "flower_white"))


HOMES = {"hall": home_hall, "carp": home_carp, "moka": home_moka, "capt": home_capt}


def neighbor(house, st):
    """뒤쪽 이웃집: 앞집을 고칠 때 같이 고쳐진다 (낡은 상태 = 빛바랜 지붕·판자 덧댄 자국)."""
    key, size, roof = HOUSE[house]
    if st:
        ic.cozy_house(house, W(*P[key]), size, ("wall", roof), rot=0.0, door_side=-1)
        return
    rng = random.Random(zlib.crc32(house.encode()))
    ic.cozy_house(house + "Old", W(*P[key]), size, ("old_wall", "faded_roof"), rot=0.0, door_side=-1)
    r = Ruin(house + "Patch", W(*P[key]), size, rng)
    for k, (lx, z, ly) in enumerate(((-0.24, 1.26, -0.36), (0.2, 1.1, -0.5))):
        r.b("Patch", lx, ly, z, (0.34, 0.3, 0.05), ("tarp", "old_wood")[k], rot=(0.84, 0, 0.2 - 0.4 * k), outline=0.012)
    r.weeds(10, 0)


def props_hall():
    p = WV(P["hall"][0] + 62, P["hall"][1] - 30)
    cyl("HallPole", (p.x, p.y, 1.5), 0.04, 3.0, "lamp", verts=8, outline=0.006)
    box("HallFlag", (p.x + 0.25, p.y, 2.75), (0.5, 0.03, 0.32), "flag1", outline=0.006)


def props_carp():
    cx, cy = P["carp"]
    for k in range(5):
        q = WV(cx + 70 + (k % 3) * 7, cy + 32 - (k // 3) * 4)
        cyl(f"Log{k}", (q.x, q.y, 0.22 + (k // 3) * 0.3), 0.15, 1.1, "wood", verts=10, rot=(math.radians(90), 0, SCREEN_ROT), outline=0.008)
    q = WV(cx - 60, cy + 40)
    box("SawBench", (q.x, q.y, 0.45), (0.9, 0.4, 0.08), "wood_light", outline=0.008)
    for s in (-1, 1):
        box(f"SawLeg{s}", (q.x + s * 0.35, q.y, 0.22), (0.07, 0.35, 0.44), "wood_dark", outline=0.006)


def props_capt():
    cx, cy = P["capt"]
    q = WV(cx + 48, cy + 30)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.22, minor_radius=0.07, location=(q.x, q.y, 0.85), rotation=(math.radians(90), 0, math.radians(45)))
    finish(bpy.context.active_object, "buoy_red", outline=0.008)


def props_moka():
    cx, cy = P["moka"]
    a, b = WV(cx - 75, cy + 10), WV(cx - 40, cy + 45)
    for i, q in enumerate((a, b)):
        cyl(f"LinePost{i}", (q.x, q.y, 0.7), 0.035, 1.4, "wood_dark", verts=8, outline=0.006)
    for k in range(3):
        q = a.lerp(b, 0.25 + k * 0.25)
        box(f"Laundry{k}", (q.x, q.y, 1.15), (0.28, 0.03, 0.34), ["flower_white", "shutter_blue", "flower_pink"][k],
            rot=(0, 0, math.atan2(b.y - a.y, b.x - a.x)), outline=0.005)


def obj_house(key, house, props):
    def f(st, rng):
        _, size, roof = HOUSE[house]
        if st:
            HOMES[key](house, W(*P[key]), size, rng)
            props()
        else:
            RUINS[key](house + "Old", W(*P[key]), size, rng)
        if key == "hall":
            neighbor("BgHouse4", st)
    return f


def obj_roof(st, rng):
    s = BAKERY_SIZE
    if st:
        home_bakery("Bakery", W(*P["bakery"]), s, rng)
    else:
        ruin_bakery("BakeryOld", W(*P["bakery"]), s, rng)
    for b_ in ("BgHouse1", "BgHouse2"):
        neighbor(b_, st)
    c = WV(*P["bakery"])
    fy = c.y - 1.1 * s / 2
    if st:
        for i in range(7):
            box(f"Awn{i}", (c.x - 0.8 + i * 0.27, fy - 0.3, 1.4), (0.28, 0.62, 0.05),
                "awning_red" if i % 2 == 0 else "awning_white", rot=(math.radians(-25), 0, 0), outline=0.01)
        box("BakSign", (c.x, fy - 0.06, 1.9), (1.0, 0.06, 0.32), "wood_light", outline=0.012)
        ball("BakSignBread", (c.x, fy - 0.1, 1.9), 0.11, "bread", scale=(1.6, 1, 0.7), outline=0.006, sub=1)
        for k, dx in enumerate((-1.2, 1.2)):
            cyl(f"BakPot{k}", (c.x + dx, fy - 0.45, 0.3), 0.16, 0.3, "pot", verts=12, outline=0.008)
            ball(f"BakPotLeaf{k}", (c.x + dx, fy - 0.45, 0.55), 0.22, "leaf", outline=0.008)
    else:
        box("BakTape", (c.x, fy - 0.8, 0.45), (2.4, 0.04, 0.06), "tape", rot=(0, 0, 0.1), outline=0.0)
        cone("BakCone", (c.x + 1.2, fy - 0.7, 0.35), 0.16, 0.02, 0.45, "cone_orange", verts=10, outline=0.008)


def obj_plaza(st, rng):
    c = WV(*P["fountain"])
    if st:
        cyl("FountBase", (c.x, c.y, 0.2), 1.0, 0.3, "stone", verts=28, outline=0.02)
        cyl("FountWater", (c.x, c.y, 0.33), 0.85, 0.06, "water", verts=28, outline=0.0)
        cyl("FountPillar", (c.x, c.y, 0.75), 0.14, 0.9, "stone", verts=12, outline=0.012)
        cyl("FountBowl", (c.x, c.y, 1.2), 0.42, 0.12, "stone", verts=20, outline=0.012)
        cyl("FountBowlW", (c.x, c.y, 1.26), 0.34, 0.04, "water", verts=20, outline=0.0)
        for k in range(8):
            a = math.tau * k / 8
            ball(f"FountDrop{k}", (c.x + math.cos(a) * 0.5, c.y + math.sin(a) * 0.5, 0.75), 0.06, "foam", outline=0.0, sub=1)
        ball("FountTop", (c.x, c.y, 1.45), 0.12, "foam", outline=0.004, sub=1)
    else:
        for k in range(10):
            a = math.tau * k / 10
            if k in (2, 3, 7):
                continue
            box(f"FountSeg{k}", (c.x + math.cos(a) * 0.95, c.y + math.sin(a) * 0.95, 0.17 + rng.uniform(-0.05, 0.03)),
                (0.55, 0.22, 0.26), "stone", rot=(rng.uniform(-0.15, 0.15), 0, a + math.pi / 2), outline=0.012)
        cyl("FountStump", (c.x, c.y, 0.35), 0.15, 0.5, "stone", verts=12, outline=0.012)
        cyl("FountDry", (c.x, c.y, 0.08), 0.85, 0.03, "dry", verts=24, outline=0.0)
        for k in range(5):
            ball(f"FountRock{k}", (c.x + rng.uniform(-1.3, 1.3), c.y + rng.uniform(-1.3, 1.3), 0.12), rng.uniform(0.1, 0.18), "stone", outline=0.008, sub=1)


def obj_crates(st, rng):
    c = WV(*P["stall"])
    if st:
        for sx in (-1, 1):
            for sy in (-1, 1):
                cyl(f"StallPost{sx}{sy}", (c.x + sx * 0.55, c.y + sy * 0.35, 0.75), 0.04, 1.5, "wood_dark", verts=8, outline=0.006)
        box("StallTable", (c.x, c.y, 0.55), (1.3, 0.8, 0.08), "wood_light", outline=0.01)
        for i in range(6):
            box(f"StallAwn{i}", (c.x - 0.6 + i * 0.24, c.y - 0.1, 1.55), (0.24, 1.0, 0.04), "awning_red" if i % 2 == 0 else "awning_white",
                rot=(math.radians(-14), 0, 0), outline=0.008)
        for k, dx in enumerate((-0.35, 0.35)):
            box(f"StallCrate{k}", (c.x + dx, c.y, 0.72), (0.5, 0.45, 0.26), "wood", outline=0.008)
            for j in range(4):
                ball(f"StallBread{k}{j}", (c.x + dx - 0.15 + (j % 2) * 0.3, c.y - 0.1 + (j // 2) * 0.2, 0.9), 0.1,
                     "bread" if k == 0 else "cake", scale=(1.3, 1, 0.8), outline=0.005, sub=1)
        for k in range(2):
            box(f"StallStack{k}", (c.x - 0.9, c.y - 0.5 + k * 0.05, 0.25 + k * 0.4), (0.45, 0.45, 0.38), "wood", outline=0.008)
    else:
        box("StallTableBroken", (c.x, c.y, 0.25), (1.3, 0.8, 0.08), "wood_light", rot=(0.35, 0.1, 0.2), outline=0.01)
        cyl("StallPostUp", (c.x - 0.55, c.y + 0.35, 0.75), 0.04, 1.5, "wood_dark", verts=8, outline=0.006)
        cyl("StallPostDown", (c.x + 0.3, c.y - 0.6, 0.1), 0.04, 1.5, "wood_dark", verts=8, rot=(0, math.radians(88), 0.6), outline=0.006)
        for k in range(3):
            box(f"StallCrateTip{k}", (c.x + rng.uniform(-0.9, 0.9), c.y + rng.uniform(-0.7, 0.5), 0.22), (0.45, 0.42, 0.34), "wood_dark",
                rot=(rng.uniform(-0.6, 0.6), rng.uniform(-0.4, 0.4), rng.uniform(0, 1.5)), outline=0.008)
        for k in range(5):
            box(f"StallPlank{k}", (c.x + rng.uniform(-1.0, 1.0), c.y + rng.uniform(-0.9, 0.6), 0.1), (rng.uniform(0.4, 0.7), 0.1, 0.04), "wood",
                rot=(0, 0, rng.uniform(0, math.pi)), outline=0.006)


def obj_garden(st, rng):
    gx, gy = P["garden"]
    plan = blob(gx, gy, 40, 22, n=24, wob=0.05, seed=12)
    plan_poly("GardenBed", plan, 0.12, 0.08, "soil", outline=0.012)
    pts = plan[::3] + [plan[0]]
    for i in range(len(pts) - 1):
        if not st and i in (1, 4, 5):
            continue
        a = WV(*pts[i])
        box(f"GardenPicket{i}", (a.x, a.y, 0.32), (0.08, 0.08, 0.4) if st else (0.08, 0.08, 0.3), "fence",
            rot=(0, 0, 0) if st else (rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), 0), outline=0.006)
    if st:
        cols = ["flower_pink", "flower_yellow", "flower_white", "flower_pink"]
        for k in range(26):
            a = rng.uniform(0, math.tau)
            r = math.sqrt(rng.uniform(0, 1)) * 0.82
            p = WV(gx + math.cos(a) * 38 * r, gy + math.sin(a) * 20 * r)
            cyl(f"GardenStem{k}", (p.x, p.y, 0.25), 0.015, 0.25, "leaf_dark", verts=5, outline=0.0)
            ball(f"GardenLeaf{k}", (p.x, p.y, 0.2), 0.1, "leaf", scale=(1.3, 1, 0.6), outline=0.005, sub=1)
            ball(f"GardenFl{k}", (p.x, p.y, 0.4), 0.09, cols[k % 4], outline=0.005, sub=1)
        q = WV(gx - 30, gy + 22)
        cyl("GardenCan", (q.x, q.y, 0.25), 0.14, 0.26, "blue_roof", verts=12, outline=0.008)
    else:
        for k in range(12):
            p = WV(gx + rng.uniform(-34, 34), gy + rng.uniform(-15, 15))
            cone(f"GardenWeed{k}", (p.x, p.y, 0.24), 0.09, 0.0, 0.28, rng.choice(["weed", "dry"]), verts=5, outline=0.004)


def obj_pier(st, rng):
    a, b = WV(*P["pier0"]), WV(*P["pier1"])
    d = (b - a).normalized()
    side = Vector((-d.y, d.x, 0))
    n = 11
    for i in range(n):
        if not st and i in (3, 4, 7, 9):
            continue
        p = a.lerp(b, i / (n - 1))
        jit = 0 if st else rng.uniform(-12, 12)
        box(f"PierPlank{i}", (p.x, p.y, 0.3 if st else 0.3 - rng.uniform(0, 0.08)), (1.15, 0.26, 0.07), "wood_light",
            rot=(0, 0, math.atan2(d.y, d.x) + math.radians(90 + jit)), outline=0.012)
    for i, t in enumerate([0.15, 0.5, 0.9]):
        for sgn in (-1, 1):
            q = a.lerp(b, t) + side * 0.6 * sgn
            tilt = (0, 0, 0) if st else (rng.uniform(-0.25, 0.25), rng.uniform(-0.25, 0.25), 0)
            if not st and i == 2 and sgn == 1:
                continue
            cyl(f"PierPost{i}{sgn}", (q.x, q.y, 0.15), 0.09, 0.7, "wood", verts=10, rot=tilt, outline=0.008)
    if st:
        q = b + side * 0.6
        cyl("PierBollard", (q.x, q.y, 0.45), 0.08, 0.25, "wood_dark", verts=10, outline=0.006)


def obj_boat(st, rng):
    c = WV(*P["boat"])
    rot = SCREEN_ROT + math.radians(10)
    if st:
        box("BoatHull", (c.x, c.y, 0.22), (1.4, 0.55, 0.3), "boat", rot=(0, 0, rot), outline=0.016, bevel=0.08)
        box("BoatRim", (c.x, c.y, 0.4), (1.45, 0.6, 0.06), "wood_light", rot=(0, 0, rot), outline=0.01)
        cyl("BoatMast", (c.x, c.y, 1.15), 0.035, 1.5, "wood_dark", verts=8, outline=0.006)
        cone("BoatSail", (c.x + 0.05, c.y + 0.05, 1.15), 0.55, 0.0, 1.2, "sail", verts=3, rot=(0, math.radians(90), rot + math.radians(90)), outline=0.01)
        box("BoatFlag", (c.x, c.y, 1.95), (0.25, 0.02, 0.14), "flag1", rot=(0, 0, rot), outline=0.004)
    else:
        q = WV(P["boat"][0] + 25, shore_y(P["boat"][0] + 25) - 12)
        box("BoatWreck", (q.x, q.y, 0.2), (1.3, 0.5, 0.28), "roof_old", rot=(math.radians(165), 0.1, rot), outline=0.016, bevel=0.06)
        for k in range(3):
            box(f"BoatBoard{k}", (q.x + rng.uniform(-0.8, 0.8), q.y + rng.uniform(-0.6, 0.2), 0.1), (0.6, 0.12, 0.04), "wood_light",
                rot=(0, 0, rng.uniform(0, math.pi)), outline=0.006)
        cyl("BoatMastBroken", (q.x - 0.7, q.y - 0.3, 0.08), 0.035, 0.9, "wood_dark", verts=8, rot=(0, math.radians(90), 0.8), outline=0.006)


OBJ_FUNCS = {"roof": obj_roof, "hall": obj_house("hall", "Hall", props_hall), "carp": obj_house("carp", "Carpentry", props_carp),
             "moka": obj_house("moka", "Moka", props_moka), "capt": obj_house("capt", "Captain", props_capt),
             "plaza": obj_plaza, "crates": obj_crates, "garden": obj_garden, "pier": obj_pier, "boat": obj_boat}

# 퀘스트 말풍선 자리 (오브젝트 위, 월드 높이 z)
QUEST_AT = {"roof": (P["bakery"][0], P["bakery"][1], 3.6),
            **{k: (P[k][0], P[k][1], 3.0) for k in ("hall", "carp", "moka", "capt")},
            "plaza": (P["fountain"][0] + 14, P["fountain"][1], 2.0),
            "crates": (P["stall"][0] - 14, P["stall"][1], 2.0), "garden": (P["garden"][0], P["garden"][1], 1.0),
            "pier": (P["pier0"][0], (P["pier0"][1] + P["pier1"][1]) / 2, 0.9), "boat": (P["boat"][0], P["boat"][1], 2.1)}
# 주민은 자기 건물 문 앞에 가만히 (npcId: 건물). 나비(가이드)는 모카네 앞.
RESIDENT_AT = {"N01": ("bakery", BAKERY_SIZE), "N02": ("capt", 1.55), "N03": ("carp", 1.7), "N04": ("hall", 1.8), "GUIDE": ("moka", 1.5)}
# A14 (12-12): 문 앞 자리가 공사 줄·울타리에 걸리는 주민은 그림(uv) 기준으로 옮긴다 (곰 → 빵집 오른쪽 풀밭, 갈매기 → 울타리 아래 모래)
RESIDENT_UV_NUDGE = {"N01": (0.2575, 0.0248), "N02": (0.0764, -0.0385)}
CHAR_HEIGHT = 1.15  # 캐릭터 키 (월드) ≈ 문 높이 (가십하버·트래블타운 비율: 건물 ≈ 캐릭터 2.5~3배)


# ───────── 빌드 / 렌더 ─────────

def build():
    v1.reset()
    rng = random.Random(21)
    use_collection("BG")
    ground(rng)
    static_houses(rng)
    scenery(rng)
    for key in OBJECTS:
        for st in (0, 1):
            use_collection(f"OBJ_{key}_{st}")
            OBJ_FUNCS[key](st, random.Random(zlib.crc32(key.encode())))
    ic.soften_greenery(random.Random(11))
    ic.crayonize()


def setup_camera():
    sc = bpy.context.scene
    cam = ib.iw.camera(ortho=10.0, res=(RES_X, RES_X), center=Vector(WV(340, 300)))
    # 섬 전체가 들어가도록 화면 크기 맞춤: BG 바운딩 박스 꼭짓점을 카메라 좌표로
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    xs, ys = [], []
    # bound_box 는 월드 축 정렬이라 45° 돌아간 섬은 실제보다 훨씬 크게 잡힌다 → 꼭짓점으로 잰다
    cols = ["BG"] + [f"OBJ_{k}_{st}" for k in OBJECTS for st in (0, 1)]
    for cname in cols:
        for o in bpy.data.collections[cname].all_objects:
            if o.type != "MESH":
                continue
            m = inv @ o.matrix_world
            for v in o.data.vertices:
                p = m @ v.co
                xs.append(p.x)
                ys.append(p.y)
    pad = 0.3
    w = max(xs) - min(xs) + pad * 2
    h = max(ys) - min(ys) + pad * 2
    cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
    cam.location = cam.matrix_world @ Vector((cx, cy, 0))
    cam.data.ortho_scale = max(w, h)
    sc.render.resolution_x = RES_X
    sc.render.resolution_y = int(round(RES_X * h / w))
    if h > w:
        sc.render.resolution_y = RES_X
        sc.render.resolution_x = int(round(RES_X * w / h))
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    if PREVIEW:
        sc.render.resolution_percentage = 35
    return cam


def show_only(visible, holdout_bg):
    vl = bpy.context.view_layer
    for lc in vl.layer_collection.children:
        name = lc.name
        if name == "BG":
            lc.exclude = False
            lc.holdout = holdout_bg
        else:
            lc.exclude = name not in visible
            lc.holdout = False


def render(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED", path, flush=True)


def alpha_bbox(arr):
    a = arr[:, :, 3] > 0.02
    rows = np.where(a.any(axis=1))[0]
    cols = np.where(a.any(axis=0))[0]
    if len(rows) == 0:
        return None
    return cols[0], rows[0], cols[-1] + 1, rows[-1] + 1  # x0,y0,x1,y1 (y 는 아래에서부터)


def load_rgba(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape(h, w, 4)


def save_rgba(arr, path):
    h, w = arr.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.pixels.foreach_set(arr.ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    raw = os.path.join(OUT_DIR, "_raw")
    os.makedirs(raw, exist_ok=True)
    build()
    cam = setup_camera()
    sc = bpy.context.scene
    W_, H_ = sc.render.resolution_x, sc.render.resolution_y

    if PREVIEW:
        # 미리보기: 배경 + 오브젝트 전부(파손) / 전부(복구) 합친 장면 2장
        for st in (0, 1):
            show_only({f"OBJ_{k}_{st}" for k in OBJECTS}, False)
            render(os.path.join(OUT_DIR, f"preview_{st}.png"))
        return

    show_only(set(), False)
    render(os.path.join(OUT_DIR, "bg.png"))
    for k in OBJECTS:
        for st in (0, 1):
            show_only({f"OBJ_{k}_{st}"}, True)
            render(os.path.join(raw, f"{k}_{st}.png"))

    def to_uv(sx, sy, z=0.0):
        p = world_to_camera_view(sc, cam, WV(sx, sy, z))
        return [round(p.x, 4), round(p.y, 4)]

    def door_uv(key, size):
        p = world_to_camera_view(sc, cam, door_front(key, size))
        return round(p.x, 4), round(p.y, 4)

    # 캐릭터 키 = 그림 너비 대비 비율 (정사영: 월드 z 1 → 화면 sin(58°), 화면 긴 변 = ortho_scale)
    char_frac = CHAR_HEIGHT * math.sin(math.radians(58)) / cam.data.ortho_scale * (max(W_, H_) / W_)
    layout = {"size": [W_, H_], "objects": [], "charWidthFrac": round(char_frac, 5),
              "residents": [dict(zip(("id", "x", "y"), (rid,) + door_uv(*v))) for rid, v in RESIDENT_AT.items()]}  # JsonUtility 는 2차원 배열을 못 읽는다
    for k in OBJECTS:
        arrs = [load_rgba(os.path.join(raw, f"{k}_{st}.png")) for st in (0, 1)]
        boxes = [alpha_bbox(a) for a in arrs]
        boxes = [b for b in boxes if b]
        x0 = min(b[0] for b in boxes); y0 = min(b[1] for b in boxes)
        x1 = max(b[2] for b in boxes); y1 = max(b[3] for b in boxes)
        for st, a in enumerate(arrs):
            save_rgba(np.ascontiguousarray(a[y0:y1, x0:x1]), os.path.join(OUT_DIR, f"{k}_{st}.png"))
        qx, qy, qz = QUEST_AT[k]
        layout["objects"].append({
            "id": k,
            "rect": [round(x0 / W_, 4), round(y0 / H_, 4), round(x1 / W_, 4), round(y1 / H_, 4)],
            "quest": to_uv(qx, qy, qz),
        })
    with open(os.path.join(OUT_DIR, "layout.json"), "w", encoding="utf-8") as f:
        json.dump(layout, f, indent=1)
    print("LAYOUT", json.dumps(layout), flush=True)


if __name__ == "__main__":
    main()
