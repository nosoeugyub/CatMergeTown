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
OBJECTS = ["roof", "plaza", "crates", "garden", "pier", "boat"]

for k, v in {
    "blue_roof": (0.45, 0.58, 0.80), "barn": (0.88, 0.45, 0.34), "pink_roof": (0.95, 0.62, 0.62),
    "teal_roof": (0.40, 0.70, 0.66), "ruin_wall": (0.90, 0.82, 0.66), "ruin_roof": (0.72, 0.50, 0.38),
    "tape": (0.98, 0.84, 0.25), "cone_orange": (0.98, 0.55, 0.20), "sea": (0.40, 0.72, 0.84),
    "beach": (0.95, 0.82, 0.55), "rope": (0.85, 0.72, 0.50), "buoy_red": (0.92, 0.30, 0.28),
    "soil": (0.62, 0.42, 0.26), "weed": (0.58, 0.55, 0.25), "dry": (0.80, 0.70, 0.45),
    "foam": (0.95, 0.98, 1.0),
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
        ball(f"SL{name}b", (p.x + 0.3 * s, p.y - 0.3 * s, 1.2 * s), 0.48 * s, "leaf_dark", outline=0.016)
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
    "bakery": (340, 168), "hall": (192, 212), "carp": (488, 212), "moka": (205, 330), "capt": (475, 330),
    "fountain": (340, 280), "stall": (272, 282), "garden": (585, 268),
    "pier0": (340, 388), "pier1": (340, 492), "boat": (425, 458),
    "bg_house1": (262, 104), "bg_house2": (420, 100), "bg_house3": (95, 270), "bg_house4": (110, 160),
    "warehouse": (575, 392), "lighthouse": (105, 405), "moored": (258, 470), "well": (95, 262),
}
HOUSE = {  # 이름: (시안 위치 키, 크기, 지붕색)
    "Hall": ("hall", 1.8, "blue_roof"), "Carpentry": ("carp", 1.7, "barn"), "Moka": ("moka", 1.5, "pink_roof"),
    "Captain": ("capt", 1.55, "teal_roof"), "BgHouse1": ("bg_house1", 1.25, "leaf_roof"), "BgHouse2": ("bg_house2", 1.25, "blue_roof"),
    "BgHouse4": ("bg_house4", 1.2, "pink_roof"),
}
BAKERY_SIZE = 1.9
C.setdefault("leaf_roof", (0.55, 0.66, 0.36))
C.setdefault("cobble", (0.86, 0.78, 0.62))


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
    for name, (key, size, roof) in HOUSE.items():
        ic.cozy_house(name, W(*P[key]), size, ("wall", roof), rot=0.0, door_side=-1)
    # 마을회관 깃대
    p = WV(P["hall"][0] + 62, P["hall"][1] - 30)
    cyl("HallPole", (p.x, p.y, 1.5), 0.04, 3.0, "lamp", verts=8, outline=0.006)
    box("HallFlag", (p.x + 0.25, p.y, 2.75), (0.5, 0.03, 0.32), "flag1", outline=0.006)
    # 목공소: 통나무 더미 + 작업대
    cx, cy = P["carp"]
    for k in range(5):
        q = WV(cx + 70 + (k % 3) * 7, cy + 32 - (k // 3) * 4)
        cyl(f"Log{k}", (q.x, q.y, 0.22 + (k // 3) * 0.3), 0.15, 1.1, "wood", verts=10, rot=(math.radians(90), 0, SCREEN_ROT), outline=0.008)
    q = WV(cx - 60, cy + 40)
    box("SawBench", (q.x, q.y, 0.45), (0.9, 0.4, 0.08), "wood_light", outline=0.008)
    for s in (-1, 1):
        box(f"SawLeg{s}", (q.x + s * 0.35, q.y, 0.22), (0.07, 0.35, 0.44), "wood_dark", outline=0.006)
    # 선장 집: 구명환
    cx, cy = P["capt"]
    q = WV(cx + 48, cy + 30)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.22, minor_radius=0.07, location=(q.x, q.y, 0.85), rotation=(math.radians(90), 0, math.radians(45)))
    finish(bpy.context.active_object, "buoy_red", outline=0.008)
    # 모카네: 빨래줄
    cx, cy = P["moka"]
    a, b = WV(cx - 75, cy + 10), WV(cx - 40, cy + 45)
    for i, q in enumerate((a, b)):
        cyl(f"LinePost{i}", (q.x, q.y, 0.7), 0.035, 1.4, "wood_dark", verts=8, outline=0.006)
    for k in range(3):
        q = a.lerp(b, 0.25 + k * 0.25)
        box(f"Laundry{k}", (q.x, q.y, 1.15), (0.28, 0.03, 0.34), ["flower_white", "shutter_blue", "flower_pink"][k],
            rot=(0, 0, math.atan2(b.y - a.y, b.x - a.x)), outline=0.005)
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
    trees = [(45, 230, 0), (60, 300, 1), (165, 70, 0), (215, 60, 1), (320, 55, 0), (360, 62, 1), (480, 62, 0), (530, 85, 1),
             (590, 120, 0), (630, 200, 1), (640, 300, 0), (40, 360, 0), (620, 350, 1), (70, 110, 1), (175, 130, 0), (515, 135, 0)]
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

def obj_roof(st, rng):
    s = BAKERY_SIZE
    ic.cozy_house("Bakery", W(*P["bakery"]), s, ("wall", "roof") if st else ("ruin_wall", "ruin_roof"), rot=0.0, door_side=-1)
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
        for k in range(8):
            box(f"BakDebris{k}", (c.x + rng.uniform(-1.5, 1.5), fy - rng.uniform(0.3, 0.9), 0.17), (rng.uniform(0.4, 0.8), 0.1, 0.05),
                rng.choice(["wood", "wood_light", "wood_dark"]), rot=(0, 0, rng.uniform(0, math.pi)), outline=0.008)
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


OBJ_FUNCS = {"roof": obj_roof, "plaza": obj_plaza, "crates": obj_crates, "garden": obj_garden, "pier": obj_pier, "boat": obj_boat}

# 퀘스트 말풍선 자리 (오브젝트 위, 월드 높이 z)
QUEST_AT = {"roof": (P["bakery"][0], P["bakery"][1], 3.6), "plaza": (P["fountain"][0] + 14, P["fountain"][1], 2.0),
            "crates": (P["stall"][0] - 14, P["stall"][1], 2.0), "garden": (P["garden"][0], P["garden"][1], 1.0),
            "pier": (P["pier0"][0], (P["pier0"][1] + P["pier1"][1]) / 2, 0.9), "boat": (P["boat"][0], P["boat"][1], 2.1)}
# 주민은 자기 건물 문 앞에 가만히 (npcId: 건물). 나비(가이드)는 모카네 앞.
RESIDENT_AT = {"N01": ("bakery", BAKERY_SIZE), "N02": ("capt", 1.55), "N03": ("carp", 1.7), "N04": ("hall", 1.8), "GUIDE": ("moka", 1.5)}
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
