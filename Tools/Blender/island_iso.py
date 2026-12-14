# CatMergeTown 로비 섬 — 섬 전체를 V01 아이소 마을과 같은 밀도·카메라·크레용 화풍으로 (12-02 5차)
# 피드백: "카메라에 처음 담긴 부분만 이쁘고 주위는 퀄리티가 떨어지면 안 된다, 가십하버 맵처럼 전체가 풍성하게"
#   - 섬 하나에 5지역(강으로 나뉨) × 마을 4개 = 20마을. 마을마다 집 5~6채·광장·랜드마크·소품, 마을 사이는 길·밭·숲·연못·바위로 빈틈없이
#   - V01 빵집 항구는 village01_iso.py 의 마을을 남쪽 해안에 그대로 놓는다 (같은 카메라라 지도와 한 장처럼 이어진다)
#   - V01·V02 복구 오브젝트(마을마다 10개, 파손/복구)는 같은 각도의 확대 카메라로 따로 잘라 게임이 얹는다 (V02 = village02_iso.py)
#   - 속도: 블렌더 ops 대신 메시를 직접 만들고(장면이 커져도 느려지지 않게), 나무·덤불·작물 등 반복 소품은 컬렉션 인스턴스로
#
# 실행:
#   blender -b --factory-startup --python Tools/Blender/island_iso.py -- <out_dir> [preview|full]
#   preview: 섬 전체 2048 한 장 + V01 확대 1장 (빠른 확인)
#   v03prev: 마을 3 파손·복구 미리보기 2장 / v03: 마을 3 그림 + 지도에서 마을 3 둘레 조각 (지도 원본에 덧붙인다). v04prev·v04, v05prev·v05, v06prev·v06, v07prev·v07: 마을 4·5·6·7 같은 방식
#   full   : 지도 4x4 타일(2048, 이어 붙이면 8192) + V01 배경/오브젝트 + V02 3단계 + map.json
import bpy
import bmesh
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
OUT_DIR = os.path.abspath(ARGV[0]) if ARGV else os.path.abspath("island_iso_render")
MODE = ARGV[1] if len(ARGV) > 1 else "full"
ONLY = ARGV[2:]  # v03·v04 뒤에 steps_1 처럼 적으면 그 오브젝트만 다시 그린다 (배경·지도 조각은 그대로)
sys.path.insert(0, TOOLS)
import village01_iso as vi  # noqa: E402  (island_crayon → island_b → village01_bakery_harbor 를 함께 불러온다)

import village02_iso as v2  # noqa: E402  (마을 2 과수원 언덕 복구 오브젝트)
import village03_iso as v3  # noqa: E402  (마을 3 들꽃 골짜기: 섬을 다 만든 뒤 그 자리만 갈아 끼운다)
import village04_iso as v4  # noqa: E402  (마을 4 안개 찻잎 마을)
import village05_iso as v5  # noqa: E402  (마을 5 등대 언덕 마을)
import village06_iso as v6  # noqa: E402  (마을 6 반짝 광산 마을)
import village07_iso as v7  # noqa: E402  (마을 7 눈송이 목장 마을)
import village08_iso as v8  # noqa: E402  (마을 8 달콤 숲 마을)
import village09_iso as v9  # noqa: E402  (마을 9 윙윙 꿀벌 마을)
import village10_iso as v10  # noqa: E402  (마을 10 소복 눈꽃 마을)

ic, ib, v1 = vi.ic, vi.ib, vi.v1
C = v1.C
for k, v in {
    "fruit_red": (0.92, 0.32, 0.28), "fruit_orange": (0.98, 0.62, 0.22), "wheat": (0.96, 0.80, 0.38),
    "cabbage": (0.58, 0.76, 0.36), "hay": (0.95, 0.80, 0.42), "reed": (0.55, 0.62, 0.28), "lily": (0.42, 0.66, 0.30),
    "silo": (0.86, 0.84, 0.78), "mill_wall": (0.97, 0.92, 0.80), "chapel": (0.95, 0.93, 0.88), "bell": (0.95, 0.75, 0.30),
    "soil_row": (0.55, 0.36, 0.22), "sea_light": (0.72, 0.89, 0.92), "rock": (0.74, 0.70, 0.62), "pumpkin": (0.96, 0.58, 0.20), "mushroom": (0.90, 0.34, 0.30), "net": (0.62, 0.55, 0.45),
}.items():
    C.setdefault(k, v)
ic.TINT.setdefault("soil", (0.62, 0.42, 0.26))

def H(t):
    return zlib.crc32(t.encode())


# ───────── 빠른 도형 (bpy.ops 를 안 써서 물체가 수만 개여도 일정한 속도) ─────────


def _obj(name, bm, loc, rot):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = rot
    return o


def _scale(bm, s):
    for v in bm.verts:
        v.co.x *= s[0]
        v.co.y *= s[1]
        v.co.z *= s[2]


def box(name, loc, size, color, rot=(0, 0, 0), outline=0.03, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    _scale(bm, size)
    return v1.finish(_obj(name, bm, loc, rot), color, outline, bevel)


def cyl(name, loc, r, h, color, verts=16, rot=(0, 0, 0), outline=0.03):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=verts, radius1=r, radius2=r, depth=h)
    return v1.finish(_obj(name, bm, loc, rot), color, outline)


def ball(name, loc, r, color, scale=(1, 1, 1), outline=0.03, sub=2):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    _scale(bm, scale)
    return v1.finish(_obj(name, bm, loc, (0, 0, 0)), color, outline)


def cone(name, loc, r1, r2, h, color, verts=4, rot=(0, 0, 0), outline=0.03):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=verts, radius1=r1, radius2=max(r2, 0.0), depth=h)
    return v1.finish(_obj(name, bm, loc, rot), color, outline)


def poly(name, pts, z, depth, color, outline=0.0, side=None):
    """평면 다각형(월드 xy)을 z 에서 depth 만큼 아래로 민 판 (반시계로 맞춰 법선이 바깥을 향하게)."""
    area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
    if area < 0:
        pts = pts[::-1]
    n = len(pts)
    me = bpy.data.meshes.new(name)
    vs = [(x, y, z) for x, y in pts] + [(x, y, z - depth) for x, y in pts]
    faces = [list(range(n)), list(range(n, 2 * n))[::-1]] + [[i, n + i, n + (i + 1) % n, (i + 1) % n] for i in range(n)]
    me.from_pydata(vs, [], faces)
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    v1.finish(o, color, outline)
    if side:
        o.data.materials.append(v1.mat(side))
        idx = len(o.data.materials) - 1
        for p in o.data.polygons:
            if abs(p.normal.z) < 0.5:
                p.material_index = idx
    return o


def prism(name, pts, length, color, loc, rot, outline=0.02):
    n = len(pts)
    me = bpy.data.meshes.new(name)
    vs = [(-length / 2, y, z) for y, z in pts] + [(length / 2, y, z) for y, z in pts]
    faces = [list(range(n))[::-1], list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    me.from_pydata(vs, [], faces)
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (0, 0, rot)
    return v1.finish(o, color, outline)


# 다른 모듈(V01 마을·오두막)의 도형 함수도 전부 빠른 판으로
for mod in (v1, ib, vi):
    mod.box, mod.cyl, mod.ball, mod.cone = box, cyl, ball, cone
vi.poly = poly
ic._prism = prism


def use_collection(name):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(col)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection.children[name]
    return col


# ───────── 좌표: 평면(a = 화면 오른쪽, b = 화면 위쪽 땅) ↔ 월드 ─────────
R2 = 0.70710678


def P2W(a, b):
    return (R2 * (a - b), R2 * (a + b))


def P2V(a, b, z=0.0):
    x, y = P2W(a, b)
    return Vector((x, y, z))


def W2P(x, y):
    return (R2 * (x + y), R2 * (y - x))


def v01_plan(sx, sy):
    """V01 시안 좌표 → 섬 평면 좌표."""
    return ((sx - vi.CENTER[0]) * vi.K + V01_AT[0], -(sy - vi.CENTER[1]) * vi.K * vi.YS + V01_AT[1])


# ───────── 섬 모양 ─────────
ISL_A, ISL_B, ISL_P = 46.0, 76.0, 2.6   # 평면 반지름 (b 는 화면에서 cos58° 로 눌리므로 길게) + 초타원 지수
V01_AT = (6.0, -60.0)                   # V01 마을 중심 (평면)


def island_radius(t):
    """각도 t 방향 섬 반지름 (초타원 + 울퉁불퉁)."""
    c, s = math.cos(t), math.sin(t)
    r = (abs(c / ISL_A) ** ISL_P + abs(s / ISL_B) ** ISL_P) ** (-1.0 / ISL_P)
    return r * (1 + 0.035 * math.sin(5 * t + 1.3) + 0.02 * math.sin(11 * t + 0.4) + 0.012 * math.sin(23 * t))


def build_outline():
    """섬 외곽선 (평면). 남쪽 V01 자리는 V01 해안선을 그대로 잇는다."""
    shore = []
    for i in range(61):
        sx = 40 + 600 * i / 60
        shore.append(v01_plan(sx, vi.shore_y(sx)))
    ta = math.atan2(shore[-1][1], shore[-1][0])  # 오른쪽 끝
    tb = math.atan2(shore[0][1], shore[0][0])    # 왼쪽 끝
    ra, rb = math.hypot(*shore[-1]), math.hypot(*shore[0])
    # 오른쪽 끝에서 반시계로 섬을 돌아 왼쪽 끝까지
    t0 = ta
    t1 = tb + math.tau if tb < ta else tb
    n = 260
    blend = math.radians(28)
    r0, r1 = island_radius(t0), island_radius(t1)
    pts = []
    for i in range(1, n):
        t = t0 + (t1 - t0) * i / n
        wa = max(0.0, 1 - (t - t0) / blend)
        wb = max(0.0, 1 - (t1 - t) / blend)
        r = island_radius(t) + (ra - r0) * wa + (rb - r1) * wb  # 끝에서 V01 해안선과 이어지게
        pts.append((math.cos(t) * r, math.sin(t) * r))
    return pts + shore  # 반시계: 섬 둘레(오른쪽 끝 → 왼쪽 끝) + V01 해안(왼쪽 → 오른쪽)


OUTLINE = []


def inside_island(a, b, margin=0.0):
    """점이 섬 안(해안에서 margin 이상 안쪽)인지. 외곽선 다각형 + 거리."""
    n = len(OUTLINE)
    ins = False
    j = n - 1
    for i in range(n):
        xi, yi = OUTLINE[i]
        xj, yj = OUTLINE[j]
        if (yi > b) != (yj > b) and a < (xj - xi) * (b - yi) / (yj - yi + 1e-12) + xi:
            ins = not ins
        j = i
    if not ins or margin <= 0:
        return ins
    return dist_to_polyline((a, b), OUTLINE, closed=True) >= margin


def dist_seg(p, a, b):
    ax, ay = a
    bx, by = b
    dx, dy = bx - ax, by - ay
    L = dx * dx + dy * dy
    t = 0.0 if L == 0 else max(0.0, min(1.0, ((p[0] - ax) * dx + (p[1] - ay) * dy) / L))
    return math.hypot(p[0] - ax - t * dx, p[1] - ay - t * dy)


def dist_to_polyline(p, pts, closed=False):
    best = 1e9
    m = len(pts) if closed else len(pts) - 1
    for i in range(m):
        d = dist_seg(p, pts[i], pts[(i + 1) % len(pts)])
        if d < best:
            best = d
    return best


def offset_ring(pts, d):
    """닫힌 외곽선을 안쪽(+d)으로 민 점들 (반시계 기준)."""
    n = len(pts)
    out = []
    for i in range(n):
        p0, p1, p2 = pts[i - 1], pts[i], pts[(i + 1) % n]
        tx, ty = p2[0] - p0[0], p2[1] - p0[1]
        L = math.hypot(tx, ty) or 1
        nx, ny = -ty / L, tx / L  # 반시계 → 왼쪽 = 안쪽
        out.append((p1[0] + nx * d, p1[1] + ny * d))
    return out


def strip_mesh(name, left, right, z, color, outline=0.0):
    """왼쪽·오른쪽 점열 사이 띠 (위를 보게)."""
    n = len(left)
    me = bpy.data.meshes.new(name)
    vs = [(*P2W(*p), z) for p in left] + [(*P2W(*p), z) for p in right]
    faces = []
    for i in range(n - 1):
        f = [i, i + 1, n + i + 1, n + i]
        a, b, c = Vector(vs[f[0]]), Vector(vs[f[1]]), Vector(vs[f[2]])
        if (b - a).cross(c - b).z < 0:
            f = f[::-1]
        faces.append(f)
    me.from_pydata(vs, [], faces)
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return v1.finish(o, color, outline)


def smooth(pts, steps=6):
    """Catmull-Rom 으로 부드럽게."""
    if len(pts) < 3:
        out = []
        for i in range(len(pts) - 1):
            for k in range(steps):
                t = k / steps
                out.append((pts[i][0] + (pts[i + 1][0] - pts[i][0]) * t, pts[i][1] + (pts[i + 1][1] - pts[i][1]) * t))
        return out + [pts[-1]]
    P = [pts[0]] + list(pts) + [pts[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(steps):
            t = k / steps
            t2, t3 = t * t, t * t * t
            out.append(tuple(0.5 * (2 * p1[j] + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t2 +
                                    (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t3) for j in range(2)))
    return out + [pts[-1]]


def ribbon_plan(name, pts, width, z, color, outline=0.0):
    """평면 꺾은선 → 폭 width 띠 (길·강)."""
    L, Rr = [], []
    n = len(pts)
    for i in range(n):
        p0 = pts[max(0, i - 1)]
        p2 = pts[min(n - 1, i + 1)]
        tx, ty = p2[0] - p0[0], p2[1] - p0[1]
        Ln = math.hypot(tx, ty) or 1
        nx, ny = -ty / Ln, tx / Ln
        L.append((pts[i][0] + nx * width / 2, pts[i][1] + ny * width / 2))
        Rr.append((pts[i][0] - nx * width / 2, pts[i][1] - ny * width / 2))
    o = strip_mesh(name, L, Rr, z, color, outline)
    for k, p in enumerate((pts[0], pts[-1])):
        q = P2V(*p, z - 0.002)
        cyl(f"{name}Cap{k}", (q.x, q.y, q.z - 0.004), width / 2, 0.01, color, verts=16, outline=0.0)
    return o


# ───────── 점유 (겹치지 않게) ─────────
OCC = []   # (a, b, r)
ROADS = []  # 평면 점열
RIVERS = []


def free(a, b, r):
    for (x, y, rr) in OCC:
        if (a - x) ** 2 + (b - y) ** 2 < (r + rr) ** 2:
            return False
    return True


def occupy(a, b, r):
    OCC.append((a, b, r))


def near_road(a, b, d):
    return any(dist_to_polyline((a, b), r) < d for r in ROADS)


def near_river(a, b, d):
    return any(dist_to_polyline((a, b), r) < d for r in RIVERS)


def in_v01(a, b, margin=0.0):
    sx = (a - V01_AT[0]) / vi.K + vi.CENTER[0]
    sy = -(b - V01_AT[1]) / (vi.K * vi.YS) + vi.CENTER[1]
    return vi.inside(sx, sy, margin) or (sy > vi.shore_y(sx) - 30 and 20 < sx < 660 and sy < 560)


# ───────── 반복 소품 = 컬렉션 인스턴스 ─────────
PROTO = {}


def proto(name, builder):
    col = use_collection("PROTO_" + name)
    builder()
    PROTO[name] = col
    return col


def inst(pname, a, b, z=0.0, rotz=0.0, s=1.0):
    e = bpy.data.objects.new("I_" + pname, None)
    e.instance_type = "COLLECTION"
    e.instance_collection = PROTO[pname]
    x, y = P2W(a, b)
    e.location = (x, y, z)
    e.rotation_euler = (0, 0, rotz)
    e.scale = (s, s, s)
    bpy.context.collection.objects.link(e)
    return e


def build_protos():
    def tree_round(dark=False, fruit=None):
        def f():
            cyl("PTrunk", (0, 0, 0.6), 0.13, 1.1, "trunk", verts=10, outline=0.012)
            ball("SLtop", (0, 0, 1.45), 0.72, "leaf_dark" if dark else "leaf", outline=0.02)
            ball("SLside", (0.3, -0.3, 1.2), 0.48, "leaf_mid", outline=0.016)
            if fruit:
                rr = random.Random(7)
                for k in range(7):
                    a = rr.uniform(0, math.tau)
                    ball(f"PFruit{k}", (math.cos(a) * 0.55, math.sin(a) * 0.55 - 0.2, 1.2 + rr.uniform(-0.2, 0.4)), 0.09, fruit, outline=0.005, sub=1)
        return f

    def pine():
        cyl("PTrunk", (0, 0, 0.35), 0.11, 0.7, "trunk", verts=8, outline=0.01)
        for k, (h, r) in enumerate([(1.0, 0.75), (1.55, 0.58), (2.0, 0.38)]):
            cone(f"PPine{k}", (0, 0, h), r, 0.05, 0.75, "pine", verts=10, outline=0.016)

    def bush(fl):
        def f():
            ball("Bush", (0, 0, 0.3), 0.38, "leaf", scale=(1.25, 1.0, 0.75), outline=0.014)
            if fl:
                rr = random.Random(len(fl))
                for k in range(5):
                    ball(f"BushFl{k}", (rr.uniform(-0.3, 0.3), rr.uniform(-0.25, 0.25), 0.52), 0.07, fl, outline=0.005, sub=1)
        return f

    def rock(k):
        def f():
            rr = random.Random(k)
            for j in range(2 + k):
                ball(f"Rock{j}", (rr.uniform(-0.3, 0.3), rr.uniform(-0.3, 0.3), 0.12), rr.uniform(0.18, 0.34), "rock" if "rock" in C else "stone",
                     scale=(1.2, 1.0, 0.7), outline=0.012, sub=1)
        return f

    def flowers(col):
        def f():
            rr = random.Random(H(col))
            for k in range(9):
                x, y = rr.uniform(-0.5, 0.5), rr.uniform(-0.4, 0.4)
                ball(f"FlLeaf{k}", (x, y, 0.08), 0.1, "leaf", scale=(1.3, 1, 0.6), outline=0.0, sub=1)
                ball(f"Fl{k}", (x, y, 0.18), 0.075, col, outline=0.004, sub=1)
        return f

    def wheat():
        for k in range(5):
            box(f"Wheat{k}", (0, (k - 2) * 0.32, 0.18), (1.0, 0.16, 0.34), "wheat", outline=0.006)

    def cabbage():
        for k in range(4):
            for j in range(2):
                ball(f"Cab{k}{j}", ((k - 1.5) * 0.28, (j - 0.5) * 0.4, 0.12), 0.13, "cabbage", scale=(1, 1, 0.8), outline=0.006, sub=1)

    def pumpkin():
        for k in range(3):
            ball(f"Pump{k}", ((k - 1) * 0.36, 0, 0.13), 0.15, "pumpkin", scale=(1.15, 1.15, 0.85), outline=0.007, sub=1)
            ball(f"PumpLeaf{k}", ((k - 1) * 0.36 + 0.12, 0.15, 0.08), 0.1, "leaf", scale=(1.3, 1, 0.5), outline=0.0, sub=1)

    def haystack():
        cyl("Hay", (0, 0, 0.3), 0.42, 0.6, "hay", verts=14, outline=0.012)
        cone("HayTop", (0, 0, 0.75), 0.44, 0.05, 0.35, "hay", verts=14, outline=0.012)

    def fence_seg():
        for k in range(3):
            box(f"FP{k}", ((k - 1) * 0.45, 0, 0.32), (0.08, 0.08, 0.5), "fence", outline=0.007)
        box("FR", (0, 0, 0.42), (1.0, 0.05, 0.06), "fence", outline=0.005)
        box("FR2", (0, 0, 0.24), (1.0, 0.05, 0.06), "fence", outline=0.005)

    def lamp():
        cyl("Post", (0, 0, 0.9), 0.05, 1.6, "lamp", verts=8, outline=0.008)
        box("Cap", (0, 0, 1.82), (0.24, 0.24, 0.06), "lamp", outline=0.006)
        ball("Glow", (0, 0, 1.7), 0.14, "lamp_light", outline=0.006)

    def barrel():
        cyl("Barrel", (0, 0, 0.3), 0.22, 0.6, "wood", verts=14, outline=0.01)
        for k, h in enumerate((0.12, 0.48)):
            cyl(f"Band{k}", (0, 0, h), 0.225, 0.05, "lamp", verts=14, outline=0.0)

    def crates():
        box("Cr0", (0, 0, 0.22), (0.45, 0.45, 0.42), "wood", outline=0.01)
        box("Cr1", (0.5, 0.05, 0.2), (0.4, 0.4, 0.38), "wood_light", rot=(0, 0, 0.3), outline=0.01)
        box("Cr2", (0.2, 0.0, 0.62), (0.38, 0.38, 0.36), "wood", rot=(0, 0, -0.2), outline=0.01)

    def bench():
        box("Seat", (0, 0, 0.42), (0.9, 0.3, 0.06), "wood_light", outline=0.008)
        box("Back", (0, 0.13, 0.62), (0.9, 0.05, 0.3), "wood_light", outline=0.008)
        for s in (-1, 1):
            box(f"Leg{s}", (s * 0.38, 0, 0.25), (0.06, 0.28, 0.3), "wood_dark", outline=0.006)

    def planter():
        cyl("Pot", (0, 0, 0.18), 0.2, 0.3, "pot", verts=12, outline=0.008)
        ball("PotLeaf", (0, 0, 0.4), 0.2, "leaf", outline=0.008)
        ball("PotFl", (0, 0.05, 0.55), 0.07, "flower_pink", outline=0.004, sub=1)

    def stump():
        cyl("Stump", (0, 0, 0.15), 0.22, 0.3, "trunk", verts=10, outline=0.01)
        cyl("StumpTop", (0, 0, 0.305), 0.19, 0.01, "wood_light", verts=10, outline=0.0)

    def logs():
        for k in range(3):
            cyl(f"Log{k}", ((k - 1) * 0.32, 0, 0.16 + (0.26 if k == 1 else 0)), 0.15, 1.1, "wood", verts=10, rot=(math.radians(90), 0, 0), outline=0.008)

    def reeds():
        rr = random.Random(3)
        for k in range(6):
            cone(f"Reed{k}", (rr.uniform(-0.25, 0.25), rr.uniform(-0.2, 0.2), 0.3), 0.05, 0.0, 0.6, "reed", verts=5, outline=0.004)

    def mushroom():
        for k, (x, y, s) in enumerate([(0, 0, 1.0), (0.2, 0.1, 0.7), (-0.15, 0.12, 0.6)]):
            cyl(f"MuSt{k}", (x, y, 0.08 * s), 0.04 * s, 0.16 * s, "flower_white", verts=6, outline=0.004)
            ball(f"MuCap{k}", (x, y, 0.17 * s), 0.1 * s, "mushroom", scale=(1, 1, 0.6), outline=0.005, sub=1)

    def debris():
        rr = random.Random(5)
        for k in range(5):
            box(f"Deb{k}", (rr.uniform(-0.5, 0.5), rr.uniform(-0.4, 0.4), 0.06), (rr.uniform(0.3, 0.6), 0.09, 0.04),
                rr.choice(["wood", "wood_light", "wood_dark"]), rot=(0, 0, rr.uniform(0, math.pi)), outline=0.006)
        ball("DebRock", (0.2, -0.2, 0.1), 0.15, "stone", outline=0.008, sub=1)

    def weeds():
        rr = random.Random(9)
        for k in range(5):
            cone(f"Weed{k}", (rr.uniform(-0.3, 0.3), rr.uniform(-0.3, 0.3), 0.14), 0.08, 0.0, 0.28, rr.choice(["weed", "dry"]), verts=5, outline=0.004)

    def cones_tape():
        box("Tape", (0, 0, 0.45), (1.6, 0.04, 0.06), "tape", outline=0.0)
        for s in (-1, 1):
            cone(f"Cone{s}", (s * 0.8, 0, 0.25), 0.15, 0.02, 0.45, "cone_orange", verts=10, outline=0.008)

    def cart():
        box("CartBed", (0, 0, 0.5), (1.0, 0.6, 0.25), "wood", outline=0.01)
        for s in (-1, 1):
            cyl(f"Wheel{s}", (0, s * 0.34, 0.28), 0.26, 0.06, "wood_dark", verts=14, rot=(math.radians(90), 0, 0), outline=0.006)
        box("Handle", (0.75, 0, 0.55), (0.6, 0.05, 0.05), "wood_dark", outline=0.004)
        for k in range(3):
            ball(f"CartLoad{k}", ((k - 1) * 0.28, 0, 0.7), 0.14, "fruit_red" if k != 1 else "fruit_orange", outline=0.005, sub=1)

    def boat_small():
        box("Hull", (0, 0, 0.18), (1.2, 0.48, 0.26), "boat", outline=0.014, bevel=0.07)
        box("Rim", (0, 0, 0.33), (1.25, 0.52, 0.05), "wood_light", outline=0.008)

    def lily():
        for k in range(3):
            cyl(f"Lily{k}", ((k - 1) * 0.3, (k % 2) * 0.2, 0.0), 0.14, 0.01, "lily", verts=10, outline=0.0)
        ball("LilyFl", (0, 0, 0.04), 0.05, "flower_pink", outline=0.0, sub=1)

    specs = {
        "tree": tree_round(), "tree_dark": tree_round(dark=True), "tree_apple": tree_round(fruit="fruit_red"),
        "tree_orange": tree_round(fruit="fruit_orange"), "pine": pine, "bush": bush(None), "bush_pink": bush("flower_pink"),
        "bush_yellow": bush("flower_yellow"), "bush_white": bush("flower_white"), "rock0": rock(0), "rock1": rock(1), "rock2": rock(2),
        "fl_pink": flowers("flower_pink"), "fl_yellow": flowers("flower_yellow"), "fl_white": flowers("flower_white"),
        "wheat": wheat, "cabbage": cabbage, "pumpkin": pumpkin, "haystack": haystack, "fence": fence_seg, "lamp": lamp,
        "barrel": barrel, "crates": crates, "bench": bench, "planter": planter, "stump": stump, "logs": logs, "reeds": reeds,
        "mushroom": mushroom, "debris": debris, "weeds": weeds, "tape": cones_tape, "cart": cart, "boat": boat_small, "lily": lily,
    }
    for name, f in specs.items():
        proto(name, f)


# ───────── 마을 ─────────
THEMES = {
    # 지역별: 지붕색, 랜드마크, 밭, 숲 나무
    "harbor": dict(roofs=["teal_roof", "blue_roof", "roof"], land="warehouse", field="none", trees=["tree", "tree_dark"]),
    "orchard": dict(roofs=["barn", "roof", "leaf_roof"], land="barn", field="orchard", trees=["tree_apple", "tree_orange", "tree"]),
    "windmill": dict(roofs=["blue_roof", "pink_roof", "roof"], land="windmill", field="wheat", trees=["tree", "tree_dark"]),
    "forest": dict(roofs=["leaf_roof", "barn", "teal_roof"], land="sawmill", field="pumpkin", trees=["pine", "tree_dark", "pine"]),
    "cliff": dict(roofs=["blue_roof", "teal_roof", "pink_roof"], land="lighthouse", field="cabbage", trees=["pine", "tree"]),
}
REGION_THEME = ["harbor", "orchard", "windmill", "forest", "cliff"]
# 마을 자리 (평면). V01 은 V01_AT. 5지역(아래→위) × 4마을. 렌더하며 다듬은 값
SITES = {
    "V01": V01_AT, "V02": (-24.0, -52.0), "V03": (30.0, -50.0), "V04": (-6.0, -39.0),
    "V05": (-30.0, -13.0), "V06": (-9.0, -15.0), "V07": (13.0, -12.0), "V08": (33.0, -14.0),
    "V09": (-32.0, 13.0), "V10": (-11.0, 11.0), "V11": (11.0, 14.0), "V12": (31.0, 12.0),
    "V13": (-29.0, 38.0), "V14": (-8.0, 40.0), "V15": (13.0, 37.0), "V16": (32.0, 39.0),
    "V17": (-22.0, 61.0), "V18": (-4.0, 64.0), "V19": (14.0, 63.0), "V20": (28.0, 60.0),
}
REGION_OF = {f"V{i:02d}": (i - 1) // 4 for i in range(1, 21)}
RIVER_B = [-27.0, 0.0, 26.0, 51.0]  # 지역 경계 강 (평면 b, 물결 침)
VR = 7.0  # 마을 반지름 (평면)
V03_SITE = V04_SITE = V05_SITE = V06_SITE = V07_SITE = V08_SITE = V09_SITE = V10_SITE = None  # 마을 3~10 자리 (rebuild 결과)
V01_JUNCTION = None  # V01 서쪽 출구 (평면)


class Village:
    def __init__(self, vid, center, theme, state, rng):
        self.vid, self.c, self.theme, self.state, self.rng = vid, center, theme, state, rng
        self.houses = []   # (a, b, size, rot, roof)
        self.road_angles = []
        self.land = None
        self.doors = []


def door_point(a, b, size, rot, out=0.55):
    """cozy_house 문 앞 (평면). 로컬 문 = (-0.12s, -(d/2 + out·s)), d = 1.1s."""
    lx, ly = -0.12 * size, -(0.55 * size + out * size)
    x0, y0 = P2W(a, b)
    c, s = math.cos(rot), math.sin(rot)
    return W2P(x0 + c * lx - s * ly, y0 + s * lx + c * ly)


def plan_village(v):
    rng = v.rng
    ca, cb = v.c
    occupy(ca, cb, 3.2)  # 광장
    th = THEMES[v.theme]
    # 랜드마크: 길이 없는 쪽 (위쪽 우선 = 화면에서 뒤라 집을 가리지 않는다)
    cand = [math.radians(d) for d in (90, 60, 120, 30, 150, 0, 180, 300, 240)]
    for ang in cand:
        if all(abs((ang - r + math.pi) % math.tau - math.pi) > math.radians(35) for r in v.road_angles):
            la, lb = ca + math.cos(ang) * 6.0, cb + math.sin(ang) * 6.0
            if inside_island(la, lb, 3.0) and free(la, lb, 2.2) and not near_river(la, lb, 3.5):
                v.land = (la, lb)
                occupy(la, lb, 2.3)
                break
    # 집 5~6채: 광장 둘레, 길 방향은 비운다
    n = 6
    base = rng.uniform(0, math.tau)
    for k in range(14):
        if len(v.houses) >= n:
            break
        ang = base + k * math.tau / 14 * 1.0 + rng.uniform(-0.1, 0.1)
        if any(abs((ang - r + math.pi) % math.tau - math.pi) < math.radians(28) for r in v.road_angles):
            continue
        dist = rng.uniform(4.4, 5.4)
        a, b = ca + math.cos(ang) * dist, cb + math.sin(ang) * dist
        size = rng.uniform(1.25, 1.6)
        if not inside_island(a, b, 2.5) or not free(a, b, 1.05 * size) or near_river(a, b, 2.2):
            continue
        # 문은 화면 아래(왼쪽 아래 rot 0 / 오른쪽 아래 rot 90°) 중 광장 쪽으로
        rot = 0.0 if math.cos(ang) > 0 else math.radians(90)
        occupy(a, b, 1.05 * size)
        v.houses.append((a, b, size, rot, rng.choice(th["roofs"])))
    v.houses.sort(key=lambda h: -h[1])
    v.doors = [door_point(a, b, s, r) for a, b, s, r, _ in v.houses]


def build_village_static(v):
    """상태와 무관한 바닥 (광장 돌길·문 앞 길)."""
    rng = random.Random(H(v.vid))
    ca, cb = v.c
    pts = [P2W(ca + math.cos(t) * 3.2 * (1 + 0.05 * math.sin(3 * t)), cb + math.sin(t) * 2.6 * (1 + 0.05 * math.cos(5 * t)))
           for t in [math.tau * i / 40 for i in range(40)]]
    poly(f"{v.vid}Plaza", pts, 0.04, 0.02, "cobble")
    for i in range(34):
        t = rng.uniform(0, math.tau)
        rr = math.sqrt(rng.uniform(0.03, 0.9))
        p = P2V(ca + math.cos(t) * 3.0 * rr, cb + math.sin(t) * 2.4 * rr, 0.052)
        box(f"{v.vid}Stone{i}", p, (rng.uniform(0.2, 0.3), rng.uniform(0.15, 0.22), 0.02), rng.choice(["path", "stone", "path"]),
            rot=(0, 0, rng.uniform(0, 1)), outline=0.0)
    for k, d in enumerate(v.doors):
        mid = (ca + (d[0] - ca) * 0.45, cb + (d[1] - cb) * 0.45)
        ribbon_plan(f"{v.vid}Walk{k}", smooth([d, mid], 3), 0.8, 0.035, "cobble")


def house_colors(v, k):
    """0 폐허: 반은 무너진 집, 반은 낡았지만 색 지붕이 남은 집 (잠긴 마을도 단조롭지 않게) / 1 절반 복구 / 2 전부 복구."""
    if v.state == 0:
        return ("ruin_wall", "ruin_roof") if k % 2 == 0 else ("wall_dirty", v.houses[k][4])
    if v.state == 1 and k % 3 == 0:
        return ("ruin_wall", "ruin_roof")
    return ("wall", v.houses[k][4])


def build_village_dynamic(v):
    """상태(0 폐허 / 1 절반 / 2 복구)에 따라 바뀌는 것: 집·랜드마크·소품."""
    rng = random.Random((H(v.vid)) + 77)
    ca, cb = v.c
    for k, (a, b, size, rot, roof) in enumerate(v.houses):
        ic.cozy_house(f"{v.vid}H{k}", P2W(a, b), size, house_colors(v, k), rot=rot, door_side=-1)
        if house_colors(v, k)[0] != "wall":
            d = door_point(a, b, size, rot, 0.9)
            inst("debris", d[0] + rng.uniform(-0.4, 0.4), d[1], rotz=rng.uniform(0, 3))
            if rng.random() < 0.5:
                inst("tape", d[0], d[1] - 0.3, rotz=rng.uniform(-0.3, 0.3))
        else:
            for s in (-1, 1):
                if rng.random() < 0.7:
                    q = door_point(a, b, size, rot, 0.25)
                    inst("planter", q[0] + s * 0.9, q[1] + 0.2, s=0.9)
    build_landmark(v)
    restored = v.state == 2
    # 광장 가운데
    c = P2V(ca, cb)
    if restored or v.state == 1:
        cyl(f"{v.vid}Well", (c.x, c.y, 0.3), 0.5, 0.6, "stone", verts=16, outline=0.012)
        cyl(f"{v.vid}WellW", (c.x, c.y, 0.58), 0.4, 0.04, "water", verts=16, outline=0.0)
        for s in (-1, 1):
            box(f"{v.vid}WellPost{s}", (c.x + s * 0.42, c.y, 0.95), (0.07, 0.07, 1.1), "wood_dark", outline=0.006)
        prism(f"{v.vid}WellRoof", [(-0.55, 1.45), (0.55, 1.45), (0, 1.85)], 1.1, "roof", (c.x, c.y, 0), math.radians(90), outline=0.01)
    else:
        for k in range(6):
            t = math.tau * k / 6
            if k in (1, 4):
                continue
            box(f"{v.vid}WellSeg{k}", (c.x + math.cos(t) * 0.45, c.y + math.sin(t) * 0.45, 0.15), (0.3, 0.18, 0.3), "stone",
                rot=(0, rng.uniform(-0.2, 0.2), t + 1.57), outline=0.01)
        inst("weeds", ca + 0.4, cb - 0.3)
    # 광장 가장자리 소품
    for k in range(7):
        t = math.tau * k / 7 + 0.3
        a, b = ca + math.cos(t) * 2.9, cb + math.sin(t) * 2.3
        if near_road(a, b, 0.9):
            continue
        kind = ["lamp", "bench", "barrel", "planter", "crates", "lamp", "cart"][k] if restored else ["debris", "weeds", "barrel", "crates", "debris", "weeds", "tape"][k]
        inst(kind, a, b, rotz=-math.pi / 4 if kind in ("bench", "cart") else rng.uniform(0, 3), s=rng.uniform(0.85, 1.0))
    # 집 주변 덤불·꽃
    for k, (a, b, size, rot, roof) in enumerate(v.houses):
        for j in range(3):
            t = rng.uniform(0, math.tau)
            pa, pb = a + math.cos(t) * (1.2 * size + 0.5), b + math.sin(t) * (1.2 * size + 0.5)
            if near_road(pa, pb, 0.6) or (pa - ca) ** 2 + (pb - cb) ** 2 < 3.4 ** 2:
                continue
            kind = rng.choice(["bush_pink", "bush_yellow", "bush", "fl_pink", "fl_white"]) if house_colors(v, k)[0] == "wall" else rng.choice(["weeds", "bush", "stump"])
            inst(kind, pa, pb, rotz=rng.uniform(0, 3), s=rng.uniform(0.7, 1.0))


def build_landmark(v):
    if not v.land:
        return
    a, b = v.land
    kind = THEMES[v.theme]["land"]
    ruined = v.state == 0
    p = P2V(a, b)
    n = v.vid
    if kind == "windmill":
        cone(f"{n}MillTower", (p.x, p.y, 1.6), 1.05, 0.7, 3.2, "mill_wall", verts=16, outline=0.02)
        cone(f"{n}MillCap", (p.x, p.y, 3.65), 0.85, 0.05, 1.0, "roof_old" if ruined else "blue_roof", verts=16, outline=0.016)
        box(f"{n}MillDoor", (p.x - 0.5, p.y - 0.75, 0.55), (0.45, 0.05, 0.85), "wood_dark", rot=(0, 0, math.radians(-35)), outline=0.008)
        f = Vector((R2, -R2, 0))  # 카메라 쪽
        hub = p + f * 0.85 + Vector((0, 0, 3.0))
        cyl(f"{n}MillHub", tuple(hub), 0.16, 0.3, "wood_dark", verts=10, rot=(math.radians(90), 0, math.radians(45)), outline=0.008)
        blades = 2 if ruined else 4
        for k in range(blades):
            t = math.radians(20 + 90 * k)
            q = hub + f * 0.12 + Vector((R2 * math.cos(t), R2 * math.cos(t), math.sin(t))) * 1.1
            box(f"{n}Blade{k}", tuple(q), (2.1, 0.06, 0.5), "flower_white" if not ruined else "wood_light",
                rot=(0, -t, math.radians(45)), outline=0.01)
    elif kind == "barn":
        box(f"{n}BarnWall", (p.x, p.y, 0.95), (2.4, 1.8, 1.6), "barn" if not ruined else "ruin_roof", outline=0.02, bevel=0.03)
        prism(f"{n}BarnGable", [(-0.95, 1.75), (0.95, 1.75), (0, 2.65)], 2.4, "barn" if not ruined else "ruin_roof", (p.x, p.y, 0), 0.0, outline=0.016)
        for s in (-1, 1):
            box(f"{n}BarnRoof{s}", (p.x, p.y + s * 0.55, 2.25), (2.6, 1.35, 0.1), "wood_dark" if not ruined else "roof_old",
                rot=(-s * 0.76, 0, 0), outline=0.016)
        box(f"{n}BarnDoor", (p.x, p.y - 0.92, 0.75), (1.0, 0.05, 1.2), "flower_white", outline=0.01)
        box(f"{n}BarnX", (p.x, p.y - 0.95, 0.75), (1.2, 0.04, 0.08), "barn", rot=(0, 0.9, 0), outline=0.0)
        cyl(f"{n}Silo", (p.x + 1.7, p.y + 0.3, 1.5), 0.6, 3.0, "silo", verts=18, outline=0.018)
        ball(f"{n}SiloTop", (p.x + 1.7, p.y + 0.3, 3.0), 0.6, "blue_roof" if not ruined else "roof_old", scale=(1, 1, 0.6), outline=0.016)
        inst("haystack", a - 2.0, b - 0.6)
    elif kind == "lighthouse":
        cyl(f"{n}LBase", (p.x, p.y, 0.3), 0.85, 0.5, "stone", verts=20, outline=0.015)
        cone(f"{n}LTower", (p.x, p.y, 2.1), 0.62, 0.42, 3.2, "flower_white", verts=20, outline=0.016)
        for k, z in enumerate((1.1, 2.2, 3.2)):
            cyl(f"{n}LStripe{k}", (p.x, p.y, z), 0.6 - k * 0.06, 0.32, "flag1" if not ruined else "roof_old", verts=20, outline=0.0)
        cyl(f"{n}LRoom", (p.x, p.y, 3.95), 0.46, 0.5, "glass", verts=16, outline=0.012)
        if not ruined:
            ball(f"{n}LLamp", (p.x, p.y, 3.95), 0.22, "lamp_light", outline=0.0)
        cone(f"{n}LCap", (p.x, p.y, 4.45), 0.56, 0.0, 0.55, "flag1" if not ruined else "roof_old", verts=16, outline=0.012)
    elif kind == "warehouse":
        box(f"{n}WareWall", (p.x, p.y, 0.75), (2.2, 1.5, 1.2), "wood_light", outline=0.02, bevel=0.03)
        prism(f"{n}WareGable", [(-0.8, 1.35), (0.8, 1.35), (0, 2.1)], 2.2, "wood_light", (p.x, p.y, 0), 0.0, outline=0.015)
        for s in (-1, 1):
            box(f"{n}WareRoof{s}", (p.x, p.y + s * 0.48, 1.75), (2.45, 1.2, 0.08), "barn" if not ruined else "roof_old", rot=(-s * 0.78, 0, 0), outline=0.015)
        box(f"{n}WareDoor", (p.x - 0.1, p.y - 0.77, 0.6), (0.9, 0.05, 0.95), "wood_dark", outline=0.01)
        inst("crates", a + 1.6, b - 0.8)
        inst("barrel", a - 1.7, b - 0.6)
        inst("barrel", a - 1.9, b - 0.1)
    elif kind == "sawmill":
        for sx in (-1, 1):
            for sy in (-1, 1):
                cyl(f"{n}SawPost{sx}{sy}", (p.x + sx * 1.0, p.y + sy * 0.7, 0.8), 0.07, 1.6, "wood_dark", verts=8, outline=0.008)
        if not ruined:
            for s in (-1, 1):
                box(f"{n}SawRoof{s}", (p.x, p.y + s * 0.45, 1.8), (2.4, 1.0, 0.08), "leaf_roof", rot=(-s * 0.5, 0, 0), outline=0.014)
        box(f"{n}SawTable", (p.x, p.y, 0.5), (1.6, 0.6, 0.12), "wood_light", outline=0.01)
        cyl(f"{n}SawBlade", (p.x + 0.2, p.y, 0.62), 0.32, 0.03, "stone", verts=16, rot=(math.radians(90), 0, 0), outline=0.006)
        inst("logs", a - 1.8, b - 0.2, rotz=math.radians(45))
        inst("logs", a + 1.9, b + 0.3, rotz=math.radians(45))
        inst("stump", a + 1.0, b - 1.5)
    # 랜드마크 둘레 덤불
    rng = random.Random(H(n))
    for k in range(4):
        t = rng.uniform(0, math.tau)
        inst(rng.choice(["bush", "bush_pink", "fl_yellow"]) if not ruined else "weeds", a + math.cos(t) * 2.4, b + math.sin(t) * 2.0, s=0.8)


# ───────── 밭·숲·연못 (마을 사이 채우기) ─────────

def field(name, a, b, w, h, kind, rot_plan=0.0):
    """평면 (a,b) 중심 w×h 밭: 흙 판 + 줄 작물 + 울타리."""
    c, s = math.cos(rot_plan), math.sin(rot_plan)

    def T(x, y):
        return (a + c * x - s * y, b + s * x + c * y)
    corners = [T(-w / 2, -h / 2), T(w / 2, -h / 2), T(w / 2, h / 2), T(-w / 2, h / 2)]
    poly(name, [P2W(*q) for q in corners], 0.07, 0.06, "soil", outline=0.01)
    if kind == "orchard":
        for i in range(int(w // 1.6)):
            for j in range(int(h // 1.6)):
                q = T(-w / 2 + 0.8 + i * 1.6, -h / 2 + 0.8 + j * 1.6)
                inst(random.choice(["tree_apple", "tree_orange"]), q[0], q[1], z=0.05, rotz=random.uniform(0, 3), s=random.uniform(0.75, 0.9))
    else:
        rows = int(h // 0.75)
        for j in range(rows):
            for i in range(int(w // 1.05)):
                q = T(-w / 2 + 0.55 + i * 1.05, -h / 2 + 0.4 + j * 0.75)
                inst(kind, q[0], q[1], z=0.06, rotz=math.radians(45) + rot_plan, s=0.95)
    # 울타리 (앞 두 변만: 뒤 변은 작물에 가려 안 보인다)
    for (p0, p1) in ((corners[0], corners[1]), (corners[3], corners[0])):
        L = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
        nseg = max(1, int(L // 1.0))
        ang = math.atan2(*reversed([P2W(*p1)[0] - P2W(*p0)[0], P2W(*p1)[1] - P2W(*p0)[1]]))
        for k in range(nseg):
            t = (k + 0.5) / nseg
            inst("fence", p0[0] + (p1[0] - p0[0]) * t, p0[1] + (p1[1] - p0[1]) * t, rotz=ang)


def pond(name, a, b, ra, rb, rng):
    pts = [P2W(a + math.cos(t) * ra * (1 + 0.08 * math.sin(3 * t + 1)), b + math.sin(t) * rb * (1 + 0.08 * math.cos(4 * t)))
           for t in [math.tau * i / 36 for i in range(36)]]
    bank = [P2W(a + math.cos(t) * (ra + 0.5) * (1 + 0.08 * math.sin(3 * t + 1)), b + math.sin(t) * (rb + 0.45) * (1 + 0.08 * math.cos(4 * t)))
            for t in [math.tau * i / 36 for i in range(36)]]
    poly(name + "Bank", bank, 0.03, 0.02, "beach")
    poly(name, pts, 0.045, 0.02, "water", outline=0.012)
    for k in range(4):
        t = rng.uniform(0, math.tau)
        inst("lily", a + math.cos(t) * ra * 0.5, b + math.sin(t) * rb * 0.5, z=0.05, rotz=rng.uniform(0, 3))
    for k in range(6):
        t = rng.uniform(0, math.tau)
        inst("reeds", a + math.cos(t) * (ra + 0.35), b + math.sin(t) * (rb + 0.35), s=rng.uniform(0.8, 1.1))


def river_path(b0, seed):
    """섬 왼쪽 해안 → 오른쪽 해안, b0 근처를 물결치며."""
    rng = random.Random(seed)
    ph = rng.uniform(0, math.tau)
    tilt = rng.uniform(-0.07, 0.07)
    pts = []
    a = -ISL_A - 6
    while a <= ISL_A + 6:
        pts.append((a, b0 + tilt * a + 1.8 * math.sin(a / 8.0 + ph) + 0.6 * math.sin(a / 3.4 + ph * 2)))
        a += 1.2
    # 해안까지만 (바다로 삐져나가지 않게): 섬 안 구간 + 양 끝 한 점
    ins = [i for i, (x, y) in enumerate(pts) if inside_island(x, y)]
    i0, i1 = ins[0], ins[-1]
    return pts[i0:i1 + 1]


def bridge(name, a, b, ang_world, broken):
    p = P2V(a, b)
    c, s = math.cos(ang_world), math.sin(ang_world)
    n = 9
    for k in range(n):
        if broken and k in (3, 4, 5):
            continue
        t = (k - (n - 1) / 2) * 0.42
        box(f"{name}Plank{k}", (p.x + c * t, p.y + s * t, 0.22 + 0.12 * math.cos(t / 2.0)), (0.36, 1.5, 0.08), "wood_light",
            rot=(0, 0, ang_world), outline=0.01)
    for sgn in (-1, 1):
        for k, t in enumerate((-1.7, 0.0, 1.7)):
            if broken and k == 1:
                continue
            box(f"{name}Post{sgn}{k}", (p.x + c * t - s * sgn * 0.78, p.y + s * t + c * sgn * 0.78, 0.45), (0.1, 0.1, 0.6), "wood_dark", outline=0.008)
        if not broken:
            box(f"{name}Rail{sgn}", (p.x - s * sgn * 0.78, p.y + c * sgn * 0.78, 0.68), (3.6, 0.07, 0.07), "wood", rot=(0, 0, ang_world), outline=0.006)


# ───────── 빌드 ─────────
VILLAGES = {}


def mst_edges(nodes):
    keys = list(nodes)
    done = {keys[0]}
    edges = []
    while len(done) < len(keys):
        best = None
        for a in sorted(done):  # 집합 순서는 켤 때마다 달라진다
            for b in keys:
                if b in done:
                    continue
                d = math.dist(nodes[a], nodes[b])
                if best is None or d < best[0]:
                    best = (d, a, b)
        edges.append((best[1], best[2]))
        done.add(best[2])
    return edges


def build_world():
    global OUTLINE
    v1.reset()
    # 크레용 재질은 빛(Shader to RGB)으로 음영을 만든다. 조명이 없으면 전부 그늘색이 되어 섬이 칙칙해진다 (12-03 톤 다운 원인)
    ib.iw.lw.light()
    vi.OFFSET[:] = list(P2W(*V01_AT))
    OUTLINE = build_outline()
    rng = random.Random(2026)
    build_protos()

    use_collection("BG")
    # 바다 + 섬
    bpy.ops.mesh.primitive_plane_add(size=600, location=(0, 0, -0.1))
    v1.finish(bpy.context.active_object, "sea", outline=0.0)
    poly("Island", [P2W(*p) for p in OUTLINE], 0.0, 0.7, "grass", outline=0.03, side="beach")
    inner = offset_ring(OUTLINE, 1.8)
    ring = OUTLINE + [OUTLINE[0]]
    inner_r = inner + [inner[0]]
    strip_mesh("Beach", ring, inner_r, 0.02, "beach")
    foam_o = offset_ring(OUTLINE, -0.7)
    strip_mesh("Foam", ring, foam_o + [foam_o[0]], -0.085, "sea_light")

    # V01 (빵집 항구) — village01_iso 의 마을을 그대로 (섬 땅은 지도 것이라 V01 의 자체 섬·바다는 뺀다)
    v01_ground(rng)
    vi.static_houses(rng)
    vi.scenery(rng)
    for key in vi.OBJECTS:
        for st in (0, 1):
            use_collection(f"OBJ_{key}_{st}")
            vi.OBJ_FUNCS[key](st, random.Random(zlib.crc32(key.encode())))
    use_collection("BG")
    # V01 땅 전체를 점유 (주변 채우기가 들어오지 않게)
    for sx in range(60, 640, 40):
        for sy in range(80, 400, 40):
            if vi.inside(sx, sy, 6):
                a, b = v01_plan(sx, sy)
                occupy(a, b, 1.4)

    # 강 4줄기
    for i, b0 in enumerate(RIVER_B):
        RIVERS.append(river_path(b0, 40 + i))
    # 길: 마을 광장끼리 최소 신장 트리 + 몇 개 더 (V01 은 서쪽 출구)
    global V01_JUNCTION
    V01_JUNCTION = v01_plan(60, 285)
    nodes = {vid: (SITES[vid] if vid != "V01" else V01_JUNCTION) for vid in SITES}
    edges = mst_edges(nodes)
    for extra in (("V04", "V06"), ("V07", "V11"), ("V10", "V14"), ("V15", "V19"), ("V03", "V07")):
        if extra not in edges and extra[::-1] not in edges:
            edges.append(extra)
    road_lines = []
    for a_id, b_id in edges:
        pa, pb = nodes[a_id], nodes[b_id]
        mid = ((pa[0] + pb[0]) / 2 + random.Random(a_id + b_id).uniform(-2, 2), (pa[1] + pb[1]) / 2 + random.Random(b_id).uniform(-2, 2))
        line = smooth([pa, mid, pb], 8)
        road_lines.append((a_id, b_id, line))
        for vid, p, q in ((a_id, pa, pb), (b_id, pb, pa)):
            if vid != "V01":
                VILLAGES.setdefault(vid, []).append(math.atan2(mid[1] - p[1], mid[0] - p[0]))
    # V01 출구 길 (광장 서쪽 → 출구)
    v01_exit = [v01_plan(sx, sy) for sx, sy in ((228, 288), (150, 292), (60, 285))]
    road_lines.append(("V01", "V01", smooth(v01_exit, 6)))
    for _, _, line in road_lines:
        ROADS.append(line)

    # 마을 계획 (상태: V02 는 3단계를 따로, 나머지는 폐허)
    villages = []
    for vid, c in SITES.items():
        if vid == "V01":
            continue
        theme = "orchard" if vid == "V02" else REGION_THEME[REGION_OF[vid]]
        v = Village(vid, c, theme, 0, random.Random(H(vid)))
        v.road_angles = VILLAGES.get(vid, [])
        plan_village(v)
        if vid == "V02":  # 복구 집은 문이 화면 앞(-y)을 본다 (village02_iso 의 폐허·새 집이 그 방향으로 만들어져 있다)
            shift = ((-0.5, 0.5), (0.9, 0.0), (-0.1, -1.0), (0.9, -0.5))  # 앞집이 뒷집·광장을 가리지 않게 벌린다
            v.houses = [(a + dx, b + dy, 1.32, 0.0, roof) for (a, b, _, _, roof), (dx, dy) in zip(v.houses, shift)]
            sp = v2.SPREAD  # 12-05 T-106: 광장에서 바깥으로 더 벌린다
            v.houses = [(v.c[0] + (a - v.c[0]) * sp, v.c[1] + (b - v.c[1]) * sp, s_, r_, roof) for a, b, s_, r_, roof in v.houses]
            for a, b, size, _, _ in v.houses:
                occupy(a, b, size * 1.2)
                occupy(a, b - 2.4, 1.5)
            v.doors = [door_point(a, b, sz, rot) for a, b, sz, rot, _ in v.houses]
            for k in v2.SPOT:
                a, b = v2.plan_of(v, k)
                occupy(a, b, 2.0)
                occupy(a, b - 2.2, 1.6)  # 바로 앞에 나무가 서서 가리지 않게
        villages.append(v)
    VILLAGES.clear()
    for v in villages:
        VILLAGES[v.vid] = v

    # 길 그리기 (마을 광장 안쪽은 광장 돌이 덮는다)
    for i, line in enumerate(ROADS):
        ribbon_plan(f"Road{i}", line, 1.3, 0.03, "path")
        # 길 가장자리 돌
        for k in range(0, len(line), 5):
            a, b = line[k]
            if rng.random() < 0.3 and free(a, b, 0.6):
                inst("rock0", a + rng.uniform(-0.9, 0.9), b + rng.uniform(-0.9, 0.9), s=0.5)
    # 강 (둑 + 물) 과 다리
    for i, rv in enumerate(RIVERS):
        ribbon_plan(f"RiverBank{i}", rv, 3.2, 0.025, "beach")
        ribbon_plan(f"River{i}", rv, 2.3, 0.04, "water", outline=0.0)
        for _, _, line in road_lines:
            for k in range(len(line) - 1):
                p, q = line[k], line[k + 1]
                if dist_to_polyline(p, rv) < 1.0 and dist_to_polyline(q, rv) >= dist_to_polyline(p, rv) - 0.5:
                    wp, wq = P2W(*p), P2W(*q)
                    ang = math.atan2(wq[1] - wp[1], wq[0] - wp[0])
                    bridge(f"Bridge{i}_{k}", p[0], p[1], ang, broken=i >= 0)
                    occupy(p[0], p[1], 2.0)
                    break
        # 강 가장자리 갈대
        for k in range(0, len(rv), 2):
            a, b = rv[k]
            if inside_island(a, b, 2.0) and rng.random() < 0.6:
                side = rng.choice((-1, 1))
                inst("reeds", a + rng.uniform(-0.5, 0.5), b + side * 1.5, s=rng.uniform(0.7, 1.0))

    # 마을: 바닥은 BG, 바뀌는 것은 상태별 컬렉션 (V02 = 3단계, 지도엔 0단계)
    for v in villages:
        use_collection("BG")
        build_village_static(v)
        if v.vid == "V02":
            v2.build(v, P2W, use_collection)
            use_collection("BG")
        else:
            build_village_dynamic(v)

    # 밭: 마을 둘레 빈자리 (지역 테마)
    use_collection("BG")
    frng = random.Random(9)
    random.seed(10)
    for v in villages:
        kind = THEMES[v.theme]["field"]
        if kind == "none":
            continue
        made = 0
        for k in range(80 if v.vid == "V02" else 16):  # 과수원 언덕은 밭 둘이 꼭 있게
            if made >= 2:
                break
            t = frng.uniform(0, math.tau)
            d = frng.uniform(9.0, 11.5)
            a, b = v.c[0] + math.cos(t) * d, v.c[1] + math.sin(t) * d
            w, h = (5.2, 4.0) if kind != "orchard" else (6.4, 4.8)
            r = math.hypot(w, h) / 2
            if not inside_island(a, b, r + 1.5) or not free(a, b, r) or near_road(a, b, r + 0.6) or near_river(a, b, r + 1.8) or in_v01(a, b):
                continue
            field(f"{v.vid}Field{k}", a, b, w, h, "orchard" if kind == "orchard" else kind)
            occupy(a, b, r)
            made += 1
    # 연못 (숲 지역에 둘, 다른 곳에 하나씩)
    prng = random.Random(4)
    ponds = 0
    for k in range(400):
        if ponds >= 6:
            break
        a, b = prng.uniform(-ISL_A, ISL_A), prng.uniform(-ISL_B * 0.6, ISL_B * 0.9)
        ra, rb = prng.uniform(2.0, 3.0), prng.uniform(1.6, 2.4)
        if not inside_island(a, b, 5) or not free(a, b, ra + 1.2) or near_road(a, b, ra + 1.2) or near_river(a, b, ra + 2.5) or in_v01(a, b, -20):
            continue
        pond(f"Pond{ponds}", a, b, ra, rb, prng)
        occupy(a, b, ra + 0.8)
        ponds += 1

    # 나머지 땅 전부: 숲·풀밭 (지역 나무, 큰 노이즈로 숲 덩어리 ↔ 꽃 풀밭)
    srng = random.Random(77)
    step = 1.05
    a = -ISL_A - 2
    count = 0
    while a < ISL_A + 2:
        b = -ISL_B - 2
        while b < ISL_B + 2:
            pa, pb = a + srng.uniform(-0.4, 0.4), b + srng.uniform(-0.4, 0.4)
            b += step
            if not inside_island(pa, pb, 2.3):
                continue
            if in_v01(pa, pb, -4) or near_road(pa, pb, 1.05) or near_river(pa, pb, 1.9) or not free(pa, pb, 0.55):
                continue
            # 마을 둘레(반지름 VR) 안은 성기게
            dv = min(math.dist((pa, pb), vv.c) for vv in villages)
            reg = min(4, max(0, sum(1 for rb_ in RIVER_B if pb > rb_)))
            trees = THEMES[REGION_THEME[reg]]["trees"]
            dens = 0.5 + 0.5 * math.sin(pa / 6.3 + 1.1) * math.sin(pb / 5.1 + 0.3) + 0.25 * math.sin(pa / 2.3 + pb / 3.7)
            if dv < VR + 1.0:
                if srng.random() < 0.35:
                    inst(srng.choice(["bush", "fl_pink", "fl_white", "fl_yellow", "bush_white", "rock1"]), pa, pb, rotz=srng.uniform(0, 3), s=srng.uniform(0.6, 0.9))
                continue
            if dens > 0.55:
                inst(srng.choice(trees), pa, pb, rotz=srng.uniform(0, 3), s=srng.uniform(0.8, 1.15))
                occupy(pa, pb, 0.45)
            else:
                r = srng.random()
                if r < 0.30:
                    inst(srng.choice(["fl_pink", "fl_white", "fl_yellow"]), pa, pb, rotz=srng.uniform(0, 3), s=srng.uniform(0.8, 1.1))
                elif r < 0.50:
                    inst(srng.choice(["bush", "bush_pink", "bush_yellow", "bush_white"]), pa, pb, rotz=srng.uniform(0, 3), s=srng.uniform(0.7, 1.0))
                elif r < 0.60:
                    inst(srng.choice(trees), pa, pb, rotz=srng.uniform(0, 3), s=srng.uniform(0.75, 1.0))
                elif r < 0.66:
                    inst(srng.choice(["rock0", "rock1", "rock2", "stump", "mushroom", "haystack" if reg in (1, 2) else "rock1"]), pa, pb, rotz=srng.uniform(0, 3), s=srng.uniform(0.7, 1.0))
            count += 1
        a += step
    print("SCATTER", count, flush=True)
    # 바다: 배·바위·부표
    for k in range(26):
        t = srng.uniform(0, math.tau)
        r = island_radius(t) + srng.uniform(2.5, 7)
        a, b = math.cos(t) * r, math.sin(t) * r
        if abs(a - V01_AT[0]) < 12 and b < V01_AT[1] + 4:
            continue
        inst(srng.choice(["rock1", "rock2", "boat", "rock0"]), a, b, z=-0.12, rotz=srng.uniform(0, 3), s=srng.uniform(0.9, 1.3))

    # PROTO 컬렉션은 장면에서 뺀다 (인스턴스로만 그린다)
    for name, col in PROTO.items():
        bpy.context.scene.collection.children.unlink(col)
    ic.soften_greenery(random.Random(11))
    global V03_SITE, V04_SITE, V05_SITE, V06_SITE, V07_SITE, V08_SITE, V09_SITE, V10_SITE
    V03_SITE = v3.rebuild(sys.modules[__name__], SITES["V03"])
    V04_SITE = v4.rebuild(sys.modules[__name__], SITES["V04"])
    V05_SITE = v5.rebuild(sys.modules[__name__], SITES["V05"])
    V06_SITE = v6.rebuild(sys.modules[__name__], SITES["V06"])
    V07_SITE = v7.rebuild(sys.modules[__name__], SITES["V07"])
    V08_SITE = v8.rebuild(sys.modules[__name__], SITES["V08"])
    V09_SITE = v9.rebuild(sys.modules[__name__], SITES["V09"])
    V10_SITE = v10.rebuild(sys.modules[__name__], SITES["V10"])
    ic.crayonize()


def v01_ground(rng):
    """V01 의 바닥 중 광장·길·모래만 (섬 땅·바다는 지도 것)."""
    shore = [(sx, vi.shore_y(sx)) for sx in [40 + 600 * i / 40 for i in range(41)]]
    vi.plan_poly("V01Beach", [(x, y - 26) for x, y in shore] + list(reversed(shore)), 0.05, 0.04, "beach")
    vi.plan_poly("Plaza", vi.blob(340, 280, 112, 62, n=48, wob=0.03, seed=8), 0.04, 0.02, "cobble")
    for i in range(110):
        a = rng.uniform(0, math.tau)
        rr = math.sqrt(rng.uniform(0.02, 0.92))
        sx, sy = 340 + math.cos(a) * 106 * rr, 280 + math.sin(a) * 57 * rr
        p = vi.WV(sx, sy)
        box(f"PlazaStone{i}", (p.x, p.y, 0.052), (rng.uniform(0.2, 0.3), rng.uniform(0.15, 0.22), 0.02),
            rng.choice(["path", "stone", "path"]), rot=(0, 0, rng.uniform(0, 1)), outline=0.0)
    for name, (key, size, _) in vi.HOUSE.items():
        if not name.startswith("Bg"):
            dp = vi.door_plan(key, size, 0.3)
            vi.ribbon(f"Path{name}", [dp, (340 + (dp[0] - 340) * 0.55, 280 + (dp[1] - 280) * 0.55)], 20, 0.035, "cobble")
    vi.ribbon("PathBakery", [vi.door_plan("bakery", vi.BAKERY_SIZE, 0.3), (330, 235)], 22, 0.035, "cobble")
    vi.ribbon("PathPier", [(340, 335), (340, 382)], 24, 0.035, "cobble")
    vi.ribbon("PathWare", [(400, 320), (520, 380)], 16, 0.035, "path")
    vi.ribbon("PathLight", [(280, 320), (150, 395)], 14, 0.035, "path")
    for k in range(4):
        p = vi.WV(340, 376 + k * 6)
        box(f"Stair{k}", (p.x, p.y, 0.16 - k * 0.03), (1.0, 0.28, 0.12), "stone", rot=(0, 0, vi.SCREEN_ROT), outline=0.01)


# ───────── 카메라·렌더 ─────────

def scene_setup(cam, res_x, res_y):
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res_x, res_y
    sc.render.resolution_percentage = 100
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"


def map_camera():
    """섬 전체가 정사각 화면에 들어가는 카메라 (외곽선 + 높이 여유)."""
    cam = ib.iw.camera(ortho=100.0, res=(2048, 2048), center=Vector((0, 0, 0)))
    cam.name = "MapCam"
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    xs, ys = [], []
    for a, b in OUTLINE:
        for z in (0.0, 4.5):
            p = inv @ P2V(a, b, z)
            xs.append(p.x)
            ys.append(p.y)
    for sx, sy in ((340, 500), (425, 470)):  # V01 부두·배 끝
        p = inv @ P2V(*v01_plan(sx, sy), 0)
        xs.append(p.x)
        ys.append(p.y)
    pad = 4.0
    w = max(xs) - min(xs) + 2 * pad
    h = max(ys) - min(ys) + 2 * pad
    cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
    cam.location = cam.matrix_world @ Vector((cx, cy, 0))
    cam.data.ortho_scale = max(w, h)
    return cam


def crop_camera(map_cam, world_pts, name, res_long=2048, pad=0.4):
    """map_cam 과 같은 방향, world_pts 를 감싸는 확대 카메라. 지도 uv 중심·너비도 돌려준다."""
    bpy.context.view_layer.update()
    inv = map_cam.matrix_world.inverted()
    loc = [inv @ p for p in world_pts]
    x0, x1 = min(p.x for p in loc) - pad, max(p.x for p in loc) + pad
    y0, y1 = min(p.y for p in loc) - pad, max(p.y for p in loc) + pad
    cam_data = map_cam.data.copy()
    cam = bpy.data.objects.new(name, cam_data)
    bpy.context.scene.collection.objects.link(cam)
    cam.matrix_world = map_cam.matrix_world.copy()
    cam.location = map_cam.matrix_world @ Vector(((x0 + x1) / 2, (y0 + y1) / 2, 0))
    w, h = x1 - x0, y1 - y0
    cam.data.ortho_scale = max(w, h)
    if w >= h:
        rx, ry = res_long, int(round(res_long * h / w))
    else:
        rx, ry = int(round(res_long * w / h)), res_long
    S = map_cam.data.ortho_scale
    u, v = ((x0 + x1) / 2) / S + 0.5, ((y0 + y1) / 2) / S + 0.5
    return cam, (rx, ry), (round(u, 5), round(v, 5)), round(w / S, 5)


def show_only(visible, holdout_bg):
    vl = bpy.context.view_layer
    for lc in vl.layer_collection.children:
        if lc.name == "BG":
            lc.exclude = False
            lc.holdout = holdout_bg
        else:
            lc.exclude = lc.name not in visible
            lc.holdout = False


def render(path, transparent=False):
    sc = bpy.context.scene
    sc.render.film_transparent = transparent
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED", path, flush=True)


def state_set(st):
    """일곱 마을의 복구 오브젝트를 모두 파손(0) 또는 복구(1) 상태로."""
    return {f"OBJ_{k}_{st}" for k in vi.OBJECTS} | {f"OBJ2_{k}_{st}" for k in v2.OBJECTS} | {f"OBJ3_{k}_{st}" for k in v3.OBJECTS} | {f"OBJ4_{k}_{st}" for k in v4.OBJECTS} | {f"OBJ5_{k}_{st}" for k in v5.OBJECTS} | {f"OBJ6_{k}_{st}" for k in v6.OBJECTS} | {f"OBJ7_{k}_{st}" for k in v7.OBJECTS} | {f"OBJ8_{k}_{st}" for k in v8.OBJECTS} | {f"OBJ9_{k}_{st}" for k in v9.OBJECTS} | {f"OBJ10_{k}_{st}" for k in v10.OBJECTS}


def nudged(rid, xy, nudge=None):
    """A14: 마을 1 주민 자리 손보기 (village01_iso.RESIDENT_UV_NUDGE). 다른 마을은 그대로."""
    dx, dy = (nudge if nudge is not None else getattr(vi, "RESIDENT_UV_NUDGE", {})).get(rid, (0.0, 0.0))
    return [round(xy[0] + dx, 4), round(xy[1] + dy, 4)]


def render_village(vdir, cam, res, uv, w, prefix, objects, quest_of, residents):
    """마을 배경(오브젝트 없이) + 오브젝트 파손/복구(배경은 홀드아웃)를 잘라 저장하고 layout.json 을 쓴다."""
    raw = os.path.join(vdir, "_raw")
    os.makedirs(raw, exist_ok=True)
    scene_setup(cam, *res)
    if not ONLY:
        show_only(set(), False)
        render(os.path.join(vdir, "bg.png"))
        feather(os.path.join(vdir, "bg.png"))
    for k in objects:
        for st in (0, 1):
            if ONLY and f"{k}_{st}" not in ONLY:
                continue
            show_only({f"{prefix}{k}_{st}"}, True)
            render(os.path.join(raw, f"{k}_{st}.png"), transparent=True)
    W_, H_ = res
    char_frac = vi.CHAR_HEIGHT * math.sin(math.radians(58)) / cam.data.ortho_scale * (max(W_, H_) / W_)
    layout = {"size": [W_, H_], "mapCenter": list(uv), "mapWidth": w, "charWidthFrac": round(char_frac, 5), "objects": [],
              "residents": [dict(zip(("id", "x", "y"), [rid] + nudged(rid, uv_of(cam, p, res)))) for rid, p in residents.items()]}
    for k in objects:
        arrs = [vi.load_rgba(os.path.join(raw, f"{k}_{st}.png")) for st in (0, 1)]
        boxes = [b for b in (vi.alpha_bbox(a) for a in arrs) if b]
        x0 = min(b[0] for b in boxes); y0 = min(b[1] for b in boxes)
        x1 = max(b[2] for b in boxes); y1 = max(b[3] for b in boxes)
        for st, a in enumerate(arrs):
            vi.save_rgba(np.ascontiguousarray(a[y0:y1, x0:x1]), os.path.join(vdir, f"{k}_{st}.png"))
        layout["objects"].append({"id": k, "rect": [round(x0 / W_, 4), round(y0 / H_, 4), round(x1 / W_, 4), round(y1 / H_, 4)],
                                  "quest": uv_of(cam, quest_of(k), res)})
    with open(os.path.join(vdir, "layout.json"), "w", encoding="utf-8") as f:
        json.dump(layout, f, indent=1)


def feather(path, frac=0.04):
    """배경 잘라낸 그림 가장자리를 투명하게 (지도와 이음새 없이)."""
    arr = vi.load_rgba(path)
    h, w = arr.shape[:2]
    fx, fy = max(2, int(w * frac)), max(2, int(h * frac))
    ax = np.minimum(np.arange(w) / fx, (w - 1 - np.arange(w)) / fx).clip(0, 1)
    ay = np.minimum(np.arange(h) / fy, (h - 1 - np.arange(h)) / fy).clip(0, 1)
    arr[:, :, 3] *= np.outer(ay, ax)
    vi.save_rgba(arr, path)


def uv_of(cam, p, res):
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = res
    q = world_to_camera_view(sc, cam, p)
    return [round(q.x, 4), round(q.y, 4)]


def apply_shingles():
    """(선택, 12-03) 집 지붕 판에 geometry-script 기와 그룹(gn_shingles.py)을 붙인다. CMT_SHINGLES=1 일 때만."""
    import re
    import addon_utils
    addon_utils.enable("bl_ext.user_default.geometry_script", default_set=True)
    from geometry_script import agent
    res = agent.run(os.path.join(TOOLS, "gn_shingles.py"), echo=False)
    group = bpy.data.node_groups.get("CMT Shingles")
    if not res.get("ok") or group is None:
        print("SHINGLES FAILED", res.get("report"), flush=True)
        return
    rx = re.compile(r"H\d+Roof-?1$")
    n = 0
    for o in bpy.data.objects:
        if o.type != "MESH" or not rx.search(o.name):
            continue
        m = o.modifiers.new("Shingles", "NODES")
        m.node_group = group
        o.modifiers.move(len(o.modifiers) - 1, 0)  # 외곽선(Solidify)보다 먼저 → 기와에도 크레용 선
        n += 1
    print("SHINGLES", n, "roofs", flush=True)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    import time
    t0 = time.time()
    build_world()
    print("BUILD", round(time.time() - t0, 1), "s", len(bpy.data.objects), "objects", flush=True)
    if os.environ.get("CMT_SHINGLES") == "1":
        apply_shingles()
    sc = bpy.context.scene
    map_cam = map_camera()
    S = map_cam.data.ortho_scale
    print("MAP ORTHO", round(S, 2), flush=True)

    # V01 확대 영역: V01 섬 모양 + 부두 + 높이
    v01_pts = []
    for sx, sy in vi.ISLAND[::4]:
        for z in (0.0, 4.2):
            v01_pts.append(vi.WV(sx, sy, z))
    for sx, sy in ((340, 500), (425, 470), (258, 478)):
        v01_pts.append(vi.WV(sx, sy, 0))
    v01_cam, v01_res, v01_uv, v01_w = crop_camera(map_cam, v01_pts, "V01Cam")
    v02 = VILLAGES["V02"]
    v02_pts = [P2V(v02.c[0] + math.cos(t) * 9.5 * v2.SPREAD, v02.c[1] + math.sin(t) * 9.5 * v2.SPREAD, z) for t in [math.tau * i / 16 for i in range(16)] for z in (0.0, 4.0)]
    v02_cam, v02_res, v02_uv, v02_w = crop_camera(map_cam, v02_pts, "V02Cam", res_long=2048)

    v03_cam, v03_res, v03_uv, v03_w = crop_camera(map_cam, v3.camera_points(V03_SITE, P2V), "V03Cam", res_long=2048)
    print("V03", v03_res, v03_uv, v03_w, flush=True)

    v04_cam, v04_res, v04_uv, v04_w = crop_camera(map_cam, v4.camera_points(V04_SITE, P2V), "V04Cam", res_long=2048)
    print("V04", v04_res, v04_uv, v04_w, flush=True)
    v05_cam, v05_res, v05_uv, v05_w = crop_camera(map_cam, v5.camera_points(V05_SITE, P2V), "V05Cam", res_long=2048)
    print("V05", v05_res, v05_uv, v05_w, flush=True)
    v06_cam, v06_res, v06_uv, v06_w = crop_camera(map_cam, v6.camera_points(V06_SITE, P2V), "V06Cam", res_long=2048)
    print("V06", v06_res, v06_uv, v06_w, flush=True)
    v07_cam, v07_res, v07_uv, v07_w = crop_camera(map_cam, v7.camera_points(V07_SITE, P2V), "V07Cam", res_long=2048)
    print("V07", v07_res, v07_uv, v07_w, flush=True)
    v08_cam, v08_res, v08_uv, v08_w = crop_camera(map_cam, v8.camera_points(V08_SITE, P2V), "V08Cam", res_long=2048)
    print("V08", v08_res, v08_uv, v08_w, flush=True)
    v09_cam, v09_res, v09_uv, v09_w = crop_camera(map_cam, v9.camera_points(V09_SITE, P2V), "V09Cam", res_long=2048)
    print("V09", v09_res, v09_uv, v09_w, flush=True)
    v10_cam, v10_res, v10_uv, v10_w = crop_camera(map_cam, v10.camera_points(V10_SITE, P2V), "V10Cam", res_long=2048)
    print("V10", v10_res, v10_uv, v10_w, flush=True)
    new_villages = {"v03": (v3, V03_SITE, v03_cam, v03_res, v03_uv, v03_w, "OBJ3_"), "v04": (v4, V04_SITE, v04_cam, v04_res, v04_uv, v04_w, "OBJ4_"),
                    "v05": (v5, V05_SITE, v05_cam, v05_res, v05_uv, v05_w, "OBJ5_"),
                    "v06": (v6, V06_SITE, v06_cam, v06_res, v06_uv, v06_w, "OBJ6_"),
                    "v07": (v7, V07_SITE, v07_cam, v07_res, v07_uv, v07_w, "OBJ7_"),
                    "v08": (v8, V08_SITE, v08_cam, v08_res, v08_uv, v08_w, "OBJ8_"),
                    "v09": (v9, V09_SITE, v09_cam, v09_res, v09_uv, v09_w, "OBJ9_"),
                    "v10": (v10, V10_SITE, v10_cam, v10_res, v10_uv, v10_w, "OBJ10_")}

    def new_render(vid):
        m, site, cam, res, uv, w, prefix = new_villages[vid]
        render_village(os.path.join(OUT_DIR, vid.upper() + "_iso"), cam, res, uv, w, prefix, m.OBJECTS,
                       lambda k: m.quest_point(site, k, P2V), m.resident_points(site, P2V))

    if MODE.endswith("prev") and all(MODE[i:i + 3] in new_villages for i in range(0, len(MODE) - 4, 3)):  # v08prev, v08v09prev 처럼 여러 마을
        for i in range(0, len(MODE) - 4, 3):
            vid = MODE[i:i + 3]
            cam, res = new_villages[vid][2:4]
            for st in (0, 1):
                show_only(state_set(st), False)
                scene_setup(cam, res[0] * 3 // 4, res[1] * 3 // 4)
                render(os.path.join(OUT_DIR, f"{vid}_prev_{st}.png"))
        print("PREVIEW DONE", round(time.time() - t0, 1), flush=True)
        return
    if MODE in new_villages:
        res, uv, w = new_villages[MODE][3:6]
        new_render(MODE)
        if ONLY:
            return
        show_only(state_set(0), False)  # 지도 조각: 마을 그림보다 조금 넓게
        scene_setup(map_cam, 8192, 8192)
        hw, hh = w / 2 + 0.02, w * res[1] / res[0] / 2 + 0.02
        area = (max(0, uv[0] - hw), min(1, uv[0] + hw), max(0, uv[1] - hh), min(1, uv[1] + hh))
        sc.render.use_border = sc.render.use_crop_to_border = True
        sc.render.border_min_x, sc.render.border_max_x, sc.render.border_min_y, sc.render.border_max_y = area
        render(os.path.join(OUT_DIR, f"{MODE}_map_patch.png"))
        with open(os.path.join(OUT_DIR, f"{MODE}_map_patch.json"), "w") as f:
            json.dump(area, f)
        print("ALL DONE", round(time.time() - t0, 1), flush=True)
        return

    if MODE == "preview":
        show_only(state_set(0), False)
        scene_setup(map_cam, 2048, 2048)
        render(os.path.join(OUT_DIR, "map_preview.png"))
        scene_setup(v01_cam, *v01_res)
        render(os.path.join(OUT_DIR, "v01_preview.png"))
        show_only(state_set(1), False)
        scene_setup(v02_cam, *v02_res)
        render(os.path.join(OUT_DIR, "v02_preview_2.png"))
        print("PREVIEW DONE", round(time.time() - t0, 1), flush=True)
        return

    # 1) 지도 4x4 타일 (V01 파손 상태·V02 폐허 상태로)
    show_only(state_set(0), False)
    scene_setup(map_cam, 8192, 8192)
    sc.render.use_border = True
    sc.render.use_crop_to_border = True
    n = 4
    for row in range(n):
        for col in range(n):
            path = os.path.join(OUT_DIR, f"tile_{col}_{row}.png")
            if os.path.exists(path):
                continue
            sc.render.border_min_x, sc.render.border_max_x = col / n, (col + 1) / n
            sc.render.border_min_y, sc.render.border_max_y = 1 - (row + 1) / n, 1 - row / n
            render(path)
    sc.render.use_border = False

    # 2) V01·V02: 배경 + 오브젝트 파손/복구 + layout.json
    render_village(os.path.join(OUT_DIR, "V01_iso"), v01_cam, v01_res, v01_uv, v01_w, "OBJ_", vi.OBJECTS,
                   lambda k: vi.WV(*vi.QUEST_AT[k]), {rid: vi.door_front(*v) for rid, v in vi.RESIDENT_AT.items()})
    render_village(os.path.join(OUT_DIR, "V02_iso"), v02_cam, v02_res, v02_uv, v02_w, "OBJ2_", v2.OBJECTS,
                   lambda k: P2V(*v2.plan_of(v02, k), v2.QUEST_Z[k]), {rid: P2V(*v02.doors[i]) for rid, i in v2.RESIDENT_OF.items()})

    new_render("v03")
    new_render("v04")
    new_render("v05")
    new_render("v06")
    new_render("v07")
    new_render("v08")
    new_render("v09")
    new_render("v10")

    # 4) map.json: 마을 핀(광장 중심, V01·V02 는 확대 그림 중심) + V02 주민(문 앞)
    scene_setup(map_cam, 8192, 8192)
    pins = {}
    for vid, c in SITES.items():
        pins[vid] = uv_of(map_cam, P2V(*c, 0), (8192, 8192))
    pins["V01"], pins["V02"], pins["V03"], pins["V04"], pins["V05"], pins["V06"], pins["V07"], pins["V08"], pins["V09"], pins["V10"] = list(v01_uv), list(v02_uv), list(v03_uv), list(v04_uv), list(v05_uv), list(v06_uv), list(v07_uv), list(v08_uv), list(v09_uv), list(v10_uv)
    spots = {}
    for i, d in enumerate(v02.doors[:4]):
        spots[f"N0{5 + i}"] = uv_of(map_cam, P2V(*d), (8192, 8192))
    out = {"ortho": round(S, 3), "pins": pins, "spots": spots,
           # Unity JsonUtility 는 딕셔너리를 못 읽는다 → 목록으로도
           "pinList": [{"id": k, "x": v[0], "y": v[1]} for k, v in pins.items()],
           "spotList": [{"id": k, "x": v[0], "y": v[1]} for k, v in spots.items()],
           "v01": {"center": list(v01_uv), "width": v01_w},
           "v02": {"center": list(v02_uv), "width": v02_w, "aspect": round(v02_res[1] / v02_res[0], 5)}}
    with open(os.path.join(OUT_DIR, "map.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, indent=1)
    print("MAPJSON", json.dumps(out), flush=True)
    print("ALL DONE", round(time.time() - t0, 1), flush=True)


if __name__ == "__main__":
    main()
